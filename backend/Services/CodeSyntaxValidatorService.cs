using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Provides lightweight syntax validation helpers for C# and Razor files.
    /// </summary>
    public class CodeSyntaxValidatorService
    {
        private readonly ILogger<CodeSyntaxValidatorService> _logger;
        private readonly UsingStatementAnalyzer _usingAnalyzer;
        private readonly NullSafetyConverter _nullSafetyConverter;

        public CodeSyntaxValidatorService(
            ILogger<CodeSyntaxValidatorService> logger, 
            UsingStatementAnalyzer usingAnalyzer,
            NullSafetyConverter nullSafetyConverter)
        {
            _logger = logger;
            _usingAnalyzer = usingAnalyzer;
            _nullSafetyConverter = nullSafetyConverter;
        }

        /// <summary>
        /// Attempts to validate a C# source snippet and apply simple automatic fixes when possible.
        /// </summary>
        public (bool IsValid, string FixedCode, List<string> Errors) ValidateAndFixCSharpCode(string code, string fileName = "")
        {
            var errors = new List<string>();
            var fixedCode = code ?? string.Empty;

            try
            {
                fixedCode = PerformBasicTextFixes(fixedCode);

                // Add missing using statements
                fixedCode = _usingAnalyzer.AddMissingUsings(fixedCode);
                _logger.LogDebug("Applied using statement analysis to {File}", fileName);

                var syntaxTree = CSharpSyntaxTree.ParseText(fixedCode);
                var diagnostics = syntaxTree.GetDiagnostics()
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
                    .ToList();

                if (diagnostics.Count > 0)
                {
                    foreach (var diagnostic in diagnostics)
                    {
                        var span = diagnostic.Location.GetLineSpan();
                        var message = $"Line {span.StartLinePosition.Line + 1}: {diagnostic.GetMessage()}";
                        errors.Add(message);
                        _logger.LogDebug("Syntax error detected in {File}: {Message}", fileName, message);
                    }

                    fixedCode = AttemptAutoFixSyntaxErrors(fixedCode, diagnostics);

                    var remainingDiagnostics = CSharpSyntaxTree.ParseText(fixedCode)
                        .GetDiagnostics()
                        .Where(d => d.Severity == DiagnosticSeverity.Error)
                        .ToList();

                    if (remainingDiagnostics.Count > 0)
                    {
                        _logger.LogWarning("Unable to auto-fix all syntax errors in {File}", fileName);
                        return (false, fixedCode, errors);
                    }

                    _logger.LogInformation("Syntax errors in {File} were fixed automatically", fileName);
                }

                fixedCode = RemoveDuplicateMembers(fixedCode, fileName);

                return (true, fixedCode, errors);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to validate syntax for {File}", fileName);
                errors.Add("Syntax validation failed: 內部錯誤");
                return (false, fixedCode, errors);
            }
        }

        private string RemoveDuplicateMembers(string code, string fileName)
        {
            try
            {
                var syntaxTree = CSharpSyntaxTree.ParseText(code);
                var root = syntaxTree.GetRoot();

                var rewriter = new DuplicateMemberRewriter(_logger);
                var newRoot = rewriter.Visit(root);

                if (rewriter.DuplicatesRemoved > 0)
                {
                    _logger.LogInformation("Removed {Count} duplicate member(s) in {File}.", rewriter.DuplicatesRemoved, fileName);
                    return newRoot.ToFullString();
                }

                return code;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to remove duplicate members in {File}.", fileName);
                return code;
            }
        }

        private string PerformBasicTextFixes(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return code;
            }

            var replacements = new Dictionary<string, string>
            {
                ["nnamespace "] = "namespace ",
                ["ppublic "] = "public ",
                ["pprivate "] = "private ",
                ["pprotected "] = "protected ",
                ["sstatic "] = "static ",
                ["aabstract "] = "abstract ",
                ["vvirtual "] = "virtual ",
                ["ooverride "] = "override ",
                ["usning "] = "using ",
                ["nmespace "] = "namespace ",
                ["publc "] = "public ",
                ["privte "] = "private ",
                ["claas "] = "class ",
                ["metod "] = "method ",
                ["retrun "] = "return "
            };

            foreach (var pair in replacements)
            {
                code = code.Replace(pair.Key, pair.Value);
            }

            // Remove stray markdown fences that may appear in generated snippets.
            code = Regex.Replace(code, @"```[^\n]*\n?", string.Empty, RegexOptions.Compiled);
            code = Regex.Replace(code, @"\n```", string.Empty, RegexOptions.Compiled);

            return code;
        }

        private string AttemptAutoFixSyntaxErrors(string code, IEnumerable<Diagnostic> diagnostics)
        {
            var lines = code.Split('\n').ToList();

            foreach (var diagnostic in diagnostics)
            {
                var location = diagnostic.Location.GetLineSpan().StartLinePosition;
                if (location.Line >= lines.Count)
                {
                    continue;
                }

                var originalLine = lines[location.Line];
                var fixedLine = AttemptFixLine(originalLine, diagnostic);

                if (!string.Equals(originalLine, fixedLine, StringComparison.Ordinal))
                {
                    lines[location.Line] = fixedLine;
                    _logger.LogDebug(
                        "Auto-fixed syntax issue on line {Line}: '{Original}' -> '{Fixed}'",
                        location.Line + 1,
                        originalLine.Trim(),
                        fixedLine.Trim());
                }
            }

            return string.Join('\n', lines);
        }

        private string AttemptFixLine(string line, Diagnostic diagnostic)
        {
            switch (diagnostic.Id)
            {
                case "CS1001": // Identifier expected
                    if (line.Contains("namespace ") &&
                        !Regex.IsMatch(line, @"namespace\s+\w+", RegexOptions.Compiled))
                    {
                        var defaultNamespace = $"namespace {ConversionUploadRequest.DefaultProjectName}";
                        line = Regex.Replace(line, @"namespace\s*$", defaultNamespace, RegexOptions.Compiled);
                        line = Regex.Replace(line, @"namespace\s+$", defaultNamespace, RegexOptions.Compiled);
                    }
                    break;

                case "CS1002": // ; expected
                    if (IsStatementRequiringSemicolon(line))
                    {
                        line = line.TrimEnd() + ";";
                    }
                    break;

                case "CS1513": // } expected
                    if (!line.Contains('{') && !line.Contains('}') && line.Trim().Length > 0)
                    {
                        line = line.TrimEnd() + Environment.NewLine + "}";
                    }
                    break;
            }

            return line;
        }

        /// <summary>
        /// Performs basic checks on the file set that should exist in a generated project.
        /// </summary>
        public (bool IsValid, List<string> Issues) ValidateProjectStructure(List<string> filePaths)
        {
            var issues = new List<string>();
            var isValid = true;

            var hasCsprojFile = filePaths.Any(f => f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase));
            var hasProgramFile = filePaths.Any(f => f.EndsWith("Program.cs", StringComparison.OrdinalIgnoreCase));

            if (!hasCsprojFile)
            {
                issues.Add("Missing project file (*.csproj).");
                isValid = false;
            }

            if (!hasProgramFile)
            {
                issues.Add("Missing Program.cs entry point.");
                isValid = false;
            }

            var controllerFiles = filePaths.Where(f => f.IndexOf("Controller", StringComparison.OrdinalIgnoreCase) >= 0 && f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToList();
            var viewFiles = filePaths.Where(f => f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)).ToList();

            if (controllerFiles.Any() && !viewFiles.Any())
            {
                issues.Add("Controllers were found but no Razor views exist.");
            }

            if (viewFiles.Any() && !controllerFiles.Any())
            {
                issues.Add("Razor views were found but no controllers exist.");
            }

            return (isValid, issues);
        }

        /// <summary>
        /// Performs very light validation on Razor files and attempts to add missing closing tags.
        /// </summary>
        public (bool IsValid, string FixedContent, List<string> Errors) ValidateAndFixCshtml(string content, string fileName = "")
        {
            var errors = new List<string>();
            var fixedContent = content ?? string.Empty;

            try
            {
                fixedContent = fixedContent.Replace("@{}", "@{\n}");
                fixedContent = fixedContent.Replace("\r\n", "\n");

                var directiveRegex = new Regex(@"^(model|using|addTagHelper|removeTagHelper|inject|inherits|functions|section|page)\b", RegexOptions.IgnoreCase);
                var assignmentRegex = new Regex(@"^(ViewData|TempData|Layout)\b.*", RegexOptions.IgnoreCase);
                
                // Enhanced patterns for more comprehensive fixing
                var enhancedDirectiveRegex = new Regex(@"^(model|using|addTagHelper|removeTagHelper|inject|inherits|functions|section|page)\b", RegexOptions.IgnoreCase);

                var lines = fixedContent.Split('\n');
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    var trimmed = line.TrimStart();

                    if (string.IsNullOrEmpty(trimmed))
                    {
                        continue;
                    }

                    var indentLength = line.Length - trimmed.Length;
                    var indent = indentLength > 0 ? line[..indentLength] : string.Empty;

                    if (!trimmed.StartsWith("@", StringComparison.Ordinal) && directiveRegex.IsMatch(trimmed))
                    {
                        lines[i] = indent + "@" + trimmed;
                        continue;
                    }

                    if (!trimmed.StartsWith("@", StringComparison.Ordinal) && assignmentRegex.IsMatch(trimmed))
                    {
                        var statement = trimmed.EndsWith(";", StringComparison.Ordinal) ? trimmed : trimmed + ";";
                        lines[i] = indent + "@{ " + statement + " }";
                        continue;
                    }

                    // Additional fixes for common patterns
                    // Fix ViewData/TempData assignments that are not in code blocks
                    if (!trimmed.StartsWith("@") && 
                        (trimmed.Contains("ViewData[") || trimmed.Contains("TempData[")) &&
                        !trimmed.Contains("@{") && !trimmed.Contains("}"))
                    {
                        var statement = trimmed.EndsWith(";", StringComparison.Ordinal) ? trimmed : trimmed + ";";
                        lines[i] = indent + "@{ " + statement + " }";
                        continue;
                    }
                }

                var normalizedContent = string.Join("\n", lines);
                normalizedContent = FixSectionDirectives(normalizedContent);
                normalizedContent = FixInlineControlBlocks(normalizedContent);
                normalizedContent = FixMarkupCodeBlocks(normalizedContent);

                // Fix RZ1010 errors: Remove @{ inside control flow code blocks
                fixedContent = FixNestedCodeBlocks(normalizedContent);

                // Apply null-safety conversions
                fixedContent = _nullSafetyConverter.ConvertToNullSafe(fixedContent);
                _logger.LogDebug("Applied null-safety conversions to {File}", fileName);

                // Fix HTML attribute spacing issues
                fixedContent = FixHtmlAttributes(fixedContent);
                _logger.LogDebug("Applied HTML attribute fixes to {File}", fileName);

                fixedContent = FixBuiltInAccessors(fixedContent);
                fixedContent = FixSectionDirectives(fixedContent);
                _logger.LogDebug("Applied final section directive fixes to {File}", fileName);

                if (!fixedContent.Contains("@") && !fixedContent.Contains("<"))
                {
                    errors.Add("The file does not appear to contain Razor markup.");
                    return (false, fixedContent, errors);
                }

                if (fixedContent.Contains("<div") &&
                    !fixedContent.Contains("</div>"))
                {
                    fixedContent += "\n</div>";
                }

                return (true, fixedContent, errors);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CSHTML validation failed");
                errors.Add("CSHTML validation failed: 內部錯誤");
                return (false, fixedContent, errors);
            }
        }

        /// <summary>
        /// Fixes RZ1010 errors by removing @{ inside control flow code blocks
        /// </summary>
        private string FixNestedCodeBlocks(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return content;
            }

            var builder = new StringBuilder(content.Length);
            var depth = 0;
            var nestedAdjustments = 0;

            var inLineComment = false;
            var inBlockComment = false;
            var inSingleQuote = false;
            var inDoubleQuote = false;

            for (var i = 0; i < content.Length; i++)
            {
                var current = content[i];
                var next = i + 1 < content.Length ? content[i + 1] : '\0';

                if (inLineComment)
                {
                    builder.Append(current);
                    if (current == '\n')
                    {
                        inLineComment = false;
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    builder.Append(current);
                    if (current == '*' && next == '/')
                    {
                        builder.Append(next);
                        i++;
                        inBlockComment = false;
                    }
                    continue;
                }

                if (inSingleQuote || inDoubleQuote)
                {
                    builder.Append(current);

                    if (current == '\\' && next != '\0')
                    {
                        builder.Append(next);
                        i++;
                        continue;
                    }

                    if (inDoubleQuote && current == '"' || inSingleQuote && current == '\'')
                    {
                        inSingleQuote = inDoubleQuote = false;
                    }

                    continue;
                }

                if (current == '/' && next == '/')
                {
                    builder.Append(current).Append(next);
                    i++;
                    inLineComment = true;
                    continue;
                }

                if (current == '/' && next == '*')
                {
                    builder.Append(current).Append(next);
                    i++;
                    inBlockComment = true;
                    continue;
                }

                if (current == '"')
                {
                    inDoubleQuote = true;
                    builder.Append(current);
                    continue;
                }

                if (current == '\'')
                {
                    inSingleQuote = true;
                    builder.Append(current);
                    continue;
                }

                if (current == '@' && next == '{')
                {
                    if (depth > 0)
                    {
                        builder.Append('{');
                        nestedAdjustments++;
                    }
                    else
                    {
                        builder.Append("@{");
                    }

                    depth++;
                    i++;
                    continue;
                }

                if (current == '}' && depth > 0)
                {
                    depth--;
                }

                builder.Append(current);
            }

            if (nestedAdjustments > 0)
            {
                _logger.LogDebug("Removed {Count} nested Razor code block(s).", nestedAdjustments);
            }

            return builder.ToString();
        }

        private string FixSectionDirectives(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return content;
            }

            var updated = Regex.Replace(
                content,
                @"^\s+@section\s+",
                match => "@section ",
                RegexOptions.Multiline | RegexOptions.CultureInvariant);

            return updated;
        }

        private string FixBuiltInAccessors(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return content;
            }

            var updated = Regex.Replace(
                content,
                @"(?<!Context\.)\bRequest\.",
                "Context.Request.",
                RegexOptions.CultureInvariant);

            var antiforgeryPattern = new Regex(@"Antiforgery\.GetAndStoreTokens\s*\(\s*HttpContext\s*\)", RegexOptions.CultureInvariant);
            if (antiforgeryPattern.IsMatch(updated))
            {
                updated = EnsureAntiforgeryInjectDirective(updated);
                updated = antiforgeryPattern.Replace(updated, "Antiforgery.GetAndStoreTokens(Context)");
            }

            return updated;
        }

        private string FixInlineControlBlocks(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return content;
            }

            var lines = content.Split('\n');
            var fixedCount = 0;

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var trimmed = line.TrimStart();

                if (!Regex.IsMatch(trimmed, @"^@(if|for|foreach|while|switch)\s*\(", RegexOptions.CultureInvariant))
                {
                    continue;
                }

                var controlIndex = line.IndexOf(trimmed, StringComparison.Ordinal);
                var atBraceIndex = line.IndexOf("@{", controlIndex, StringComparison.Ordinal);
                if (atBraceIndex < 0)
                {
                    continue;
                }

                lines[i] = line.Remove(atBraceIndex, 2).Insert(atBraceIndex, " {");
                fixedCount++;
            }

            if (fixedCount > 0)
            {
                _logger.LogDebug("Fixed {Count} inline control block(s).", fixedCount);
            }

            return string.Join('\n', lines);
        }

        private string FixMarkupCodeBlocks(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return content;
            }

            var withoutDoubleBraces = Regex.Replace(
                content,
                @"@{\s*{",
                "@{",
                RegexOptions.CultureInvariant);

            var markupPattern = new Regex(
                @"@{\s*(?<markup><[^@]+?)\s*;?\s*}",
                RegexOptions.CultureInvariant | RegexOptions.Singleline);

            var result = markupPattern.Replace(withoutDoubleBraces, m =>
            {
                var markup = m.Groups["markup"].Value;
                return markup;
            });

            return result;
        }

        private string EnsureAntiforgeryInjectDirective(string content)
        {
            if (content.Contains("@inject Microsoft.AspNetCore.Antiforgery.IAntiforgery Antiforgery", StringComparison.Ordinal))
            {
                return content;
            }

            var lines = content.Split('\n').ToList();
            var insertIndex = lines.FindIndex(line =>
                line.TrimStart().StartsWith("@model", StringComparison.Ordinal) ||
                line.TrimStart().StartsWith("@using", StringComparison.Ordinal) ||
                line.TrimStart().StartsWith("@inherits", StringComparison.Ordinal));

            var directive = "@inject Microsoft.AspNetCore.Antiforgery.IAntiforgery Antiforgery";

            if (insertIndex >= 0 && insertIndex + 1 <= lines.Count)
            {
                lines.Insert(insertIndex + 1, directive);
            }
            else
            {
                lines.Insert(0, directive);
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// Fixes HTML attribute spacing issues
        /// </summary>
        private string FixHtmlAttributes(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return content;

            try
            {
                // Pattern 1: Fix missing space between attributes
                // class="form-control"readonly → class="form-control" readonly
                var pattern1 = @"("")([a-zA-Z][a-zA-Z0-9-]*)(\s*=\s*""[^""]*"")";
                content = Regex.Replace(content, pattern1, @"$1$2$3 ");

                // Pattern 2: Fix attributes that are directly adjacent to each other
                // type="text"required → type="text" required
                var pattern2 = @"(""[^""]*"")([a-zA-Z][a-zA-Z0-9-]*\s*=\s*""[^""]*"")";
                content = Regex.Replace(content, pattern2, @"$1 $2");

                // Pattern 3: Fix boolean attributes without proper spacing
                // class="form-control"disabled → class="form-control" disabled
                var booleanAttributes = new[] { "readonly", "disabled", "required", "checked", "selected", "multiple", "autofocus", "autoplay", "controls", "defer", "hidden", "ismap", "loop", "muted", "novalidate", "open", "reversed", "scoped", "seamless" };
                
                foreach (var attr in booleanAttributes)
                {
                    var pattern = $@"(""[^""]*"")({attr})(\s|>|/>)";
                    content = Regex.Replace(content, pattern, @"$1 $2$3", RegexOptions.IgnoreCase);
                }

                // Pattern 4: Fix attributes with values that are adjacent to other attributes
                // class="btn"type="button" → class="btn" type="button"
                var pattern4 = @"(""[^""]*"")([a-zA-Z][a-zA-Z0-9-]*)(\s*=\s*""[^""]*"")";
                content = Regex.Replace(content, pattern4, @"$1 $2$3");

                // Pattern 5: Clean up multiple spaces between attributes within tags only
                content = Regex.Replace(
                    content,
                    @"<[^>]+>",
                    match => Regex.Replace(match.Value, @"\s{2,}", " "),
                    RegexOptions.CultureInvariant);

                _logger.LogDebug("Fixed HTML attribute spacing issues");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error fixing HTML attributes");
            }

            return content;
        }

        /// <summary>
        /// Checks if a line requires a semicolon at the end
        /// </summary>
        private sealed class DuplicateMemberRewriter : CSharpSyntaxRewriter
        {
            private readonly ILogger _logger;
            public int DuplicatesRemoved { get; private set; }

            public DuplicateMemberRewriter(ILogger logger)
            {
                _logger = logger;
            }

            public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node)
            {
                var seenMembers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var members = new List<MemberDeclarationSyntax>();

                foreach (var member in node.Members)
                {
                    var key = GetMemberKey(member);
                    if (string.IsNullOrEmpty(key) || seenMembers.Add(key))
                    {
                        members.Add((MemberDeclarationSyntax)(Visit(member) ?? member));
                    }
                    else
                    {
                        DuplicatesRemoved++;
                        _logger.LogDebug("Removed duplicate member {Member} in class {Class}", key, node.Identifier.ValueText);
                    }
                }

                return node.WithMembers(SyntaxFactory.List(members));
            }

            private static string? GetMemberKey(MemberDeclarationSyntax member)
            {
                return member switch
                {
                    PropertyDeclarationSyntax property => $"property:{property.Identifier.ValueText}",
                    MethodDeclarationSyntax method => $"method:{method.Identifier.ValueText}:{method.ParameterList.Parameters.Count}",
                    FieldDeclarationSyntax field => string.Join(';', field.Declaration.Variables.Select(v => $"field:{v.Identifier.ValueText}")),
                    _ => null
                };
            }
        }

        private bool IsStatementRequiringSemicolon(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return false;

            var trimmed = line.TrimEnd();
            
            // Skip if already has semicolon
            if (trimmed.EndsWith(';'))
                return false;

            // Skip if ends with opening brace (method/class/if/for/while declarations)
            if (trimmed.EndsWith('{'))
                return false;

            // Skip if ends with closing brace
            if (trimmed.EndsWith('}'))
                return false;

            // Skip if is a comment
            if (trimmed.StartsWith("//") || trimmed.StartsWith("/*") || trimmed.StartsWith("*"))
                return false;

            // Skip if is a preprocessor directive
            if (trimmed.StartsWith("#"))
                return false;

            // Skip if is a using statement (should already have semicolon)
            if (trimmed.StartsWith("using "))
                return false;

            // Skip if is a namespace declaration
            if (trimmed.StartsWith("namespace "))
                return false;

            // Check for variable declarations
            if (Regex.IsMatch(trimmed, @"^\s*(var|string|int|long|double|float|decimal|bool|char|object|dynamic)\s+[a-zA-Z_][a-zA-Z0-9_]*\s*=", RegexOptions.IgnoreCase))
                return true;

            // Check for assignment statements
            if (Regex.IsMatch(trimmed, @"^\s*[a-zA-Z_][a-zA-Z0-9_]*(\.[a-zA-Z_][a-zA-Z0-9_]*)*\s*=", RegexOptions.IgnoreCase))
                return true;

            // Check for method calls
            if (Regex.IsMatch(trimmed, @"^\s*[a-zA-Z_][a-zA-Z0-9_]*(\.[a-zA-Z_][a-zA-Z0-9_]*)*\s*\(", RegexOptions.IgnoreCase))
                return true;

            // Check for return statements
            if (trimmed.StartsWith("return "))
                return true;

            // Check for throw statements
            if (trimmed.StartsWith("throw "))
                return true;

            // Check for ViewData/TempData assignments
            if (Regex.IsMatch(trimmed, @"^\s*(ViewData|TempData)\[.*\]\s*=", RegexOptions.IgnoreCase))
                return true;

            return false;
        }
    }
}
