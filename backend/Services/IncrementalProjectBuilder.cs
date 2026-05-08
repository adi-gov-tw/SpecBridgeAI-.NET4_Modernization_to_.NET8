using System.Linq;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Lightweight incremental builder that appends functional modules to an existing conversion result.
    /// </summary>
    public class IncrementalProjectBuilder : IIncrementalProjectBuilder
    {
        private readonly ILogger<IncrementalProjectBuilder> _logger;

        public IncrementalProjectBuilder(ILogger<IncrementalProjectBuilder> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<ConversionResult> BuildIncrementallyAsync(
            ConversionResult baseProject,
            List<FunctionalModule> modules,
            Func<IncrementalProgress, Task> progressCallback)
        {
            var result = baseProject ?? new ConversionResult();
            modules ??= new List<FunctionalModule>();
            progressCallback ??= _ => Task.CompletedTask;

            result.ResultFiles ??= new List<string>();
            result.ProcessedFiles ??= new List<string>();

            if (modules.Count == 0)
            {
                _logger.LogInformation("No functional modules supplied; returning the base project unchanged.");
                await progressCallback(new IncrementalProgress
                {
                    CurrentModule = "Initialization",
                    Progress = 1.0,
                    Message = "No modules were applied."
                });

                return result;
            }

            var existingFiles = new HashSet<string>(result.ResultFiles, StringComparer.OrdinalIgnoreCase);

            for (var index = 0; index < modules.Count; index++)
            {
                var module = modules[index];
                if (module == null)
                {
                    continue;
                }

                var moduleProgress = (index + 1) / (double)modules.Count;
                await progressCallback(new IncrementalProgress
                {
                    CurrentModule = module.Name,
                    Progress = moduleProgress,
                    Message = $"Applying module \"{module.Name}\""
                });

                if (module.Files != null)
                {
                    foreach (var file in module.Files.Where(f => !string.IsNullOrWhiteSpace(f)))
                    {
                        if (existingFiles.Add(file))
                        {
                            result.ResultFiles.Add(file);
                        }
                    }
                }

                result.ProcessedFiles.Add($"Module:{module.Name}");
                _logger.LogInformation("Module {ModuleName} marked as applied.", module.Name);
            }

            await progressCallback(new IncrementalProgress
            {
                CurrentModule = "Completed",
                Progress = 1.0,
                Message = "All modules applied."
            });

            result.Success = true;
            result.Error = null;
            return result;
        }
    }
}
