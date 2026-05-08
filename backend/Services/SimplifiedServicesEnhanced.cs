using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Incrementally enriches a minimal project by delegating module expansion tasks to an LLM provider.
    /// </summary>
    public class IncrementalProjectBuilderEnhanced : IIncrementalProjectBuilder
    {
        private readonly ILogger<IncrementalProjectBuilderEnhanced> _logger;
        private readonly ILLMProviderService _llmProvider;

        public IncrementalProjectBuilderEnhanced(
            ILogger<IncrementalProjectBuilderEnhanced> logger,
            ILLMProviderService llmProvider)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _llmProvider = llmProvider ?? throw new ArgumentNullException(nameof(llmProvider));
        }

        public async Task<ConversionResult> BuildIncrementallyAsync(
            ConversionResult baseProject,
            List<FunctionalModule> modules,
            Func<IncrementalProgress, Task> progressCallback)
        {
            if (baseProject == null)
            {
                throw new ArgumentNullException(nameof(baseProject));
            }

            modules ??= new List<FunctionalModule>();
            progressCallback ??= _ => Task.CompletedTask;

            EnsureOutputDirectory(baseProject);
            baseProject.ProcessedFiles ??= new List<string>();
            baseProject.ResultFiles ??= new List<string>();

            var existingFiles = new HashSet<string>(baseProject.ResultFiles, StringComparer.OrdinalIgnoreCase);

            await progressCallback(new IncrementalProgress
            {
                CurrentModule = "Initialization",
                Progress = 0.0,
                Message = "Preparing incremental module execution."
            });

            if (!modules.Any())
            {
                _logger.LogInformation("No functional modules were supplied; returning the base project unchanged.");
                await progressCallback(new IncrementalProgress
                {
                    CurrentModule = "Initialization",
                    Progress = 1.0,
                    Message = "Incremental build completed. No modules were applied."
                });

                return baseProject;
            }

            const double preparationPortion = 0.1;
            const double modulePortion = 0.8;
            const double finalizationPortion = 0.1;

            var sanitizedModules = modules
                .Where(m => m != null)
                .ToList();

            for (var index = 0; index < sanitizedModules.Count; index++)
            {
                var module = sanitizedModules[index];
                var moduleStartProgress = preparationPortion + modulePortion * (index / (double)sanitizedModules.Count);
                await progressCallback(new IncrementalProgress
                {
                    CurrentModule = module.Name,
                    Progress = moduleStartProgress,
                    Message = $"Applying module \"{module.Name}\"."
                });

                var response = await ExecuteModuleAsync(baseProject, module, existingFiles);

                var moduleCompletionProgress = preparationPortion + modulePortion * ((index + 1) / (double)sanitizedModules.Count);
                var truncatedSummary = response.Summary.Length > 240
                    ? response.Summary[..240] + "..."
                    : response.Summary;

                await progressCallback(new IncrementalProgress
                {
                    CurrentModule = module.Name,
                    Progress = moduleCompletionProgress,
                    Message = response.Success
                        ? $"Module \"{module.Name}\" applied. {truncatedSummary}"
                        : $"Module \"{module.Name}\" failed: {truncatedSummary}"
                });

                if (!response.Success)
                {
                    baseProject.Success = false;
                    baseProject.Error = $"Module \"{module.Name}\" failed: {response.Summary}";
                    _logger.LogWarning("Module {ModuleName} failed: {Summary}", module.Name, response.Summary);
                    return baseProject;
                }

                foreach (var file in response.GeneratedFiles)
                {
                    if (existingFiles.Add(file))
                    {
                        baseProject.ResultFiles.Add(file);
                    }
                }

                baseProject.ProcessedFiles.Add($"Module:{module.Name}");
            }

            await progressCallback(new IncrementalProgress
            {
                CurrentModule = "Finalization",
                Progress = preparationPortion + modulePortion + finalizationPortion,
                Message = "Incremental build completed successfully."
            });

            baseProject.Success = true;
            baseProject.Error = null;
            return baseProject;
        }

        private async Task<ModuleExecutionResult> ExecuteModuleAsync(
            ConversionResult baseProject,
            FunctionalModule module,
            HashSet<string> existingFiles)
        {
            try
            {
                var prompt = BuildPrompt(baseProject, module, existingFiles);
                _logger.LogInformation("Sending module \"{ModuleName}\" prompt to provider {Provider}.", module.Name, _llmProvider.GetCurrentProvider());

                var response = await _llmProvider.SendRequestAsync(prompt);
                var cleanedResponse = NormalizeResponse(response);

                var planPath = await PersistModulePlanAsync(baseProject.OutputDirectory, module.Name, cleanedResponse);

                return new ModuleExecutionResult(
                    true,
                    cleanedResponse,
                    new[] { planPath });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to execute module {ModuleName}.", module.Name);
                return new ModuleExecutionResult(false, "模組執行失敗，請查看伺服器日誌", Array.Empty<string>());
            }
        }

        private static string BuildPrompt(
            ConversionResult baseProject,
            FunctionalModule module,
            HashSet<string> existingFiles)
        {
            var builder = new StringBuilder();

            builder.AppendLine("You are assisting with incrementally enhancing an ASP.NET Core project.");
            builder.AppendLine($"Project: {baseProject.ProjectName}");
            builder.AppendLine($"Module Name: {module.Name}");

            if (!string.IsNullOrWhiteSpace(module.Description))
            {
                builder.AppendLine($"Module Description: {module.Description}");
            }

            if (!string.IsNullOrWhiteSpace(module.FunctionalRequirements))
            {
                builder.AppendLine("Functional Requirements:");
                builder.AppendLine(module.FunctionalRequirements);
            }

            if (module.RequiredFiles?.Any() == true)
            {
                builder.AppendLine("Required Files:");
                foreach (var file in module.RequiredFiles)
                {
                    builder.AppendLine($"- {file}");
                }
            }

            if (module.Dependencies?.Any() == true)
            {
                builder.AppendLine("Dependencies:");
                foreach (var dependency in module.Dependencies)
                {
                    builder.AppendLine($"- {dependency}");
                }
            }

            if (existingFiles.Any())
            {
                builder.AppendLine();
                builder.AppendLine("Current project files (subset):");
                foreach (var file in existingFiles.Take(20))
                {
                    builder.AppendLine($"- {Path.GetFileName(file)}");
                }
            }

            builder.AppendLine();
            builder.AppendLine("Return actionable steps or code snippets required to implement the module.");
            builder.AppendLine("Focus on C# source files, Razor views, configuration changes, and package updates.");

            return builder.ToString();
        }

        private static string NormalizeResponse(string? response)
        {
            if (string.IsNullOrWhiteSpace(response))
            {
                return "The LLM provider returned an empty response.";
            }

            return response.Trim();
        }

        private static async Task<string> PersistModulePlanAsync(string outputDirectory, string moduleName, string content)
        {
            var sanitizedName = SanitizeFileName(moduleName);
            var directory = Path.Combine(outputDirectory, "plans");
            Directory.CreateDirectory(directory);

            var filePath = Path.Combine(directory, $"{sanitizedName}.md");
            await File.WriteAllTextAsync(filePath, content, Encoding.UTF8);
            return filePath;
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "module";
            }

            var invalidChars = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(name.Length);
            foreach (var character in name)
            {
                builder.Append(invalidChars.Contains(character) ? '_' : character);
            }

            return builder.ToString().Trim('_');
        }

        private static void EnsureOutputDirectory(ConversionResult result)
        {
            if (string.IsNullOrWhiteSpace(result.OutputDirectory))
            {
                result.OutputDirectory = Path.Combine(Path.GetTempPath(), $"CodeUpdateAI_{Guid.NewGuid():N}");
            }

            Directory.CreateDirectory(result.OutputDirectory);
        }

        private sealed class ModuleExecutionResult
        {
            public ModuleExecutionResult(bool success, string summary, IEnumerable<string> generatedFiles)
            {
                Success = success;
                Summary = summary ?? string.Empty;
                GeneratedFiles = generatedFiles?.ToList() ?? new List<string>();
            }

            public bool Success { get; }

            public string Summary { get; }

            public IReadOnlyCollection<string> GeneratedFiles { get; }
        }
    }
}
