using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAI.Services.TestValidation
{
    /// <summary>
    /// Prepares extracted projects before running compilation tests (namespace fixes, folder cleanup, etc.).
    /// </summary>
    public class ProjectPreparationService
    {
        private readonly ILogger<ProjectPreparationService> _logger;
        private readonly CodeSyntaxValidatorService _syntaxValidator;

        public ProjectPreparationService(
            ILogger<ProjectPreparationService> logger,
            CodeSyntaxValidatorService syntaxValidator)
        {
            _logger = logger;
            _syntaxValidator = syntaxValidator;
        }

        public async Task<string> DetectProjectNameAsync(string extractedPath)
        {
            if (!Directory.Exists(extractedPath))
            {
                return ConversionUploadRequest.DefaultProjectName;
            }

            var csprojFiles = Directory.GetFiles(extractedPath, "*.csproj", SearchOption.AllDirectories);
            foreach (var csproj in csprojFiles)
            {
                try
                {
                    var content = await File.ReadAllTextAsync(csproj);
                    var rootNamespaceMatch = Regex.Match(content, @"<RootNamespace>([^<]+)</RootNamespace>");
                    if (rootNamespaceMatch.Success && !string.Equals(rootNamespaceMatch.Groups[1].Value, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal))
                    {
                        _logger.LogInformation("Detected project name from .csproj: {ProjectName}", rootNamespaceMatch.Groups[1].Value);
                        return rootNamespaceMatch.Groups[1].Value;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read {CsprojFile}", csproj);
                }
            }

            var sampleCsFiles = Directory.GetFiles(extractedPath, "*.cs", SearchOption.AllDirectories).Take(20);
            var namespaceCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in sampleCsFiles)
            {
                try
                {
                    var content = File.ReadAllText(file);
                    foreach (Match match in Regex.Matches(content, @"namespace\s+([a-zA-Z_][a-zA-Z0-9_\.]*)"))
                    {
                        var rootNamespace = match.Groups[1].Value.Split('.')[0];
                        if (!string.Equals(rootNamespace, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal) &&
                            !string.Equals(rootNamespace, "System", StringComparison.Ordinal) &&
                            !string.Equals(rootNamespace, "Microsoft", StringComparison.Ordinal))
                        {
                            namespaceCounts[rootNamespace] = namespaceCounts.GetValueOrDefault(rootNamespace) + 1;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to inspect namespaces in {File}", file);
                }
            }

            var detected = namespaceCounts.OrderByDescending(kv => kv.Value).FirstOrDefault().Key;
            if (!string.IsNullOrWhiteSpace(detected))
            {
                _logger.LogInformation("Detected project name from namespaces: {ProjectName}", detected);
                return detected;
            }

            _logger.LogWarning("Failed to detect project name. Falling back to default namespace.");
            return ConversionUploadRequest.DefaultProjectName;
        }

        public async Task PrepareProjectAsync(string extractedPath, string projectName)
        {
            if (!Directory.Exists(extractedPath))
            {
                _logger.LogWarning("Project directory does not exist: {Path}", extractedPath);
                return;
            }

            await ReplacePlaceholderNamespacesAsync(extractedPath, projectName);
            await EnsureServiceUsingsAsync(extractedPath, projectName);
            await FixServiceAccessModifiersAsync(extractedPath);
            await EnsureViewModelStructureAsync(extractedPath, projectName);
            await ApplyRazorSyntaxFixesAsync(extractedPath);
        }

        private async Task ReplacePlaceholderNamespacesAsync(string extractedPath, string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName))
            {
                return;
            }

            var files = Directory.GetFiles(extractedPath, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (files.Count == 0)
            {
                _logger.LogDebug("No files found for namespace replacement in {Path}", extractedPath);
                return;
            }

            _logger.LogInformation("Scanning {FileCount} files for placeholder namespace replacements", files.Count);

            var replacements = 0;

            foreach (var file in files)
            {
                try
                {
                    var content = await File.ReadAllTextAsync(file);
                    var updatedContent = NormalizeNamespaceContent(content, file, projectName);
                    if (!string.Equals(content, updatedContent, StringComparison.Ordinal))
                    {
                        await File.WriteAllTextAsync(file, updatedContent);
                        replacements++;
                        _logger.LogInformation("Replaced placeholder namespace in {File}.", Path.GetRelativePath(extractedPath, file));
                    }
                    else
                    {
                        _logger.LogDebug("No namespace placeholder found in {File}", Path.GetRelativePath(extractedPath, file));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to normalize namespace in {File}", file);
                }
            }

            _logger.LogInformation("Namespace replacement completed. Total files updated: {ReplacementCount}", replacements);
        }

        private async Task ApplyRazorSyntaxFixesAsync(string extractedPath)
        {
            var cshtmlFiles = Directory.GetFiles(extractedPath, "*.cshtml", SearchOption.AllDirectories);
            if (cshtmlFiles.Length == 0)
            {
                return;
            }

            var fixedCount = 0;

            foreach (var file in cshtmlFiles)
            {
                try
                {
                    var original = await File.ReadAllTextAsync(file);
                    var (_, fixedContent, _) = _syntaxValidator.ValidateAndFixCshtml(original, file);

                    if (!string.Equals(fixedContent, original, StringComparison.Ordinal))
                    {
                        await File.WriteAllTextAsync(file, fixedContent);
                        fixedCount++;
                        _logger.LogInformation("Applied Razor fixes to {File}", Path.GetRelativePath(extractedPath, file));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to apply Razor fixes to {File}", Path.GetRelativePath(extractedPath, file));
                }
            }

            if (fixedCount > 0)
            {
                _logger.LogInformation("Total Razor files updated: {Count}", fixedCount);
            }

            await EnsureViewImportsAsync(extractedPath);
        }

        private async Task EnsureViewImportsAsync(string extractedPath)
        {
            var viewsDirectory = Path.Combine(extractedPath, "Views");
            if (!Directory.Exists(viewsDirectory))
            {
                return;
            }

            var viewImportsPath = Path.Combine(viewsDirectory, "_ViewImports.cshtml");
            if (File.Exists(viewImportsPath))
            {
                return;
            }

            try
            {
                var content = @"@using Microsoft.AspNetCore.Http
@inject Microsoft.AspNetCore.Antiforgery.IAntiforgery Antiforgery
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
";
                await File.WriteAllTextAsync(viewImportsPath, content);
                _logger.LogInformation("Created default _ViewImports.cshtml in {ViewsDirectory}", viewsDirectory);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to create _ViewImports.cshtml in {ViewsDirectory}", viewsDirectory);
            }
        }

        private static string NormalizeNamespaceContent(string content, string filePath, string targetRoot)
        {
            var updated = content;
            var extension = Path.GetExtension(filePath);

            if (string.Equals(extension, ".cs", StringComparison.OrdinalIgnoreCase))
            {
                updated = Regex.Replace(
                    updated,
                    @"\bnamespace\s+([A-Za-z_][\w\.]*)",
                    match =>
                    {
                        var captured = match.Groups[1].Value;
                        var replaced = ReplaceRootNamespace(captured, targetRoot);
                        return match.Value.Replace(captured, replaced);
                    },
                    RegexOptions.CultureInvariant);
            }
            else if (string.Equals(extension, ".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                updated = Regex.Replace(
                    updated,
                    @"^\s*@namespace\s+([A-Za-z_][\w\.]*)",
                    match =>
                    {
                        var captured = match.Groups[1].Value;
                        var replaced = ReplaceRootNamespace(captured, targetRoot);
                        return match.Value.Replace(captured, replaced);
                    },
                    RegexOptions.CultureInvariant | RegexOptions.Multiline);
            }
            else if (string.Equals(extension, ".csproj", StringComparison.OrdinalIgnoreCase))
            {
                updated = Regex.Replace(
                    updated,
                    @"<(RootNamespace|AssemblyName)>([^<]+)</\1>",
                    match =>
                    {
                        var captured = match.Groups[2].Value;
                        var replaced = ReplaceRootNamespace(captured, targetRoot);
                        if (string.Equals(captured, replaced, StringComparison.Ordinal))
                        {
                            return match.Value;
                        }

                        return match.Value.Replace(captured, replaced);
                    },
                    RegexOptions.CultureInvariant);
            }

            if (!string.Equals(targetRoot, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal))
            {
                updated = Regex.Replace(updated, @"\bConvertedProject\b", targetRoot, RegexOptions.CultureInvariant);
            }

            return updated;
        }

        private static string ReplaceRootNamespace(string original, string targetRoot)
        {
            if (string.IsNullOrWhiteSpace(original))
            {
                return original;
            }

            var segments = original.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
            {
                return original;
            }

            if (string.Equals(segments[0], targetRoot, StringComparison.Ordinal))
            {
                return original;
            }

            segments[0] = targetRoot;
            return string.Join(".", segments);
        }

        private async Task EnsureServiceUsingsAsync(string extractedPath, string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName))
            {
                return;
            }

            var allCsFiles = Directory.GetFiles(extractedPath, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Services{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (allCsFiles.Count == 0)
            {
                return;
            }

            foreach (var file in allCsFiles)
            {
                try
                {
                    var content = await File.ReadAllTextAsync(file);

                    // Skip files that do not reference service interfaces
                    if (!Regex.IsMatch(content, @"\bI[A-Z][a-zA-Z0-9]*Service\b"))
                    {
                        continue;
                    }

                    if (content.Contains($"using {projectName}.Services;", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var usingRegion = Regex.Match(content, @"^(using\s+[^\r\n;]+;\s*)+", RegexOptions.Multiline);
                    var insertion = $"using {projectName}.Services;{Environment.NewLine}";
                    var updatedContent = usingRegion.Success
                        ? content.Insert(usingRegion.Index + usingRegion.Length, insertion)
                        : $"{insertion}{Environment.NewLine}{content}";

                    await File.WriteAllTextAsync(file, updatedContent);
                    _logger.LogInformation("Added services namespace import to {File}", Path.GetRelativePath(extractedPath, file));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to ensure services using for {File}", file);
                }
            }
        }

        private async Task FixServiceAccessModifiersAsync(string extractedPath)
        {
            var servicesDirectory = Path.Combine(extractedPath, "Services");
            if (!Directory.Exists(servicesDirectory))
            {
                return;
            }

            var authServicePath = Directory.GetFiles(servicesDirectory, "AuthService.cs", SearchOption.AllDirectories).FirstOrDefault();
            if (authServicePath is null)
            {
                return;
            }

            try
            {
                var content = await File.ReadAllTextAsync(authServicePath);
                var regex = new Regex(@"\bprivate\s+(?<static>static\s+)?(?<readonly>readonly\s+)?(?<type>[^\s;=]+(?:\s*<[^;=]+>)?)\s+_users\b", RegexOptions.Multiline);
                var updated = regex.Replace(content, match =>
                {
                    var staticPart = match.Groups["static"].Value;
                    var readonlyPart = match.Groups["readonly"].Value;
                    var typePart = match.Groups["type"].Value.Trim();
                    return $"protected {staticPart}{readonlyPart}{typePart} _users";
                }, 1);

                if (!string.Equals(content, updated, StringComparison.Ordinal))
                {
                    await File.WriteAllTextAsync(authServicePath, updated);
                    _logger.LogInformation("Adjusted access modifier for _users field in {File}", Path.GetRelativePath(extractedPath, authServicePath));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to adjust access modifiers in {File}", authServicePath);
            }
        }

        private async Task EnsureViewModelStructureAsync(string extractedPath, string projectName)
        {
            var csFiles = Directory.GetFiles(extractedPath, "*.cs", SearchOption.AllDirectories);
            var viewModelsReferenced = false;

            foreach (var file in csFiles)
            {
                try
                {
                    var content = await File.ReadAllTextAsync(file);
                    if (content.Contains($"{projectName}.ViewModels", StringComparison.Ordinal) ||
                        Regex.IsMatch(content, @"using\s+[a-zA-Z0-9_\.]*\.ViewModels\s*;", RegexOptions.IgnoreCase))
                    {
                        viewModelsReferenced = true;
                        break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to inspect view model references in {File}", file);
                }
            }

            if (!viewModelsReferenced)
            {
                return;
            }

            var viewModelsDirectory = Path.Combine(extractedPath, "ViewModels");
            if (!Directory.Exists(viewModelsDirectory))
            {
                Directory.CreateDirectory(viewModelsDirectory);
                _logger.LogInformation("Created missing ViewModels directory.");

                var placeholder = Path.Combine(viewModelsDirectory, ".placeholder");
                await File.WriteAllTextAsync(placeholder, "// ViewModels directory created automatically.");
            }
        }
    }
}
