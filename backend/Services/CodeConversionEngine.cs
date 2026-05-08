using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Provides the contract for the conversion engine.
    /// </summary>
    public interface ICodeConversionEngine
    {
        Task ConvertFilesAsync(ConversionJob job, Func<ConversionProgress, Task> progressCallback, CancellationToken cancellationToken = default);
        Task ConvertFilesWithFunctionalRedesignAsync(ConversionJob job, Func<ConversionProgress, Task> progressCallback, CancellationToken cancellationToken = default);
        Task<FileStructurePlan> GenerateFileStructurePlanAsync(ConversionJob job, CancellationToken cancellationToken = default);
        Task<FunctionalRedesignPlan> GenerateFunctionalRedesignPlanAsync(ConversionJob job, CancellationToken cancellationToken = default);
        Task CreateTargetFileStructureAsync(ConversionJob job, FileStructurePlan plan, CancellationToken cancellationToken = default);
        Task ReconstructFilesAsync(ConversionJob job, Func<ConversionProgress, Task> progressCallback, CancellationToken cancellationToken = default);
        Task<string> ConvertSingleFileAsync(ConvertedFile file, ConversionJob job, Func<int, Task>? progressCallback = null, CancellationToken cancellationToken = default);
        Task<string> ConvertWithAutoErrorDetectionAsync(ConvertedFile file, ConversionJob job, string initialPrompt, Func<int, Task>? progressCallback = null, CancellationToken cancellationToken = default);
        Task<string> ModernizeCsprojFileAsync(ConvertedFile file, ConversionJob job, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Coordinates the end-to-end code conversion workflow that upgrades legacy projects to .NET 8.
    /// </summary>
    public class CodeConversionEngine : ICodeConversionEngine
    {
        private readonly ILogger<CodeConversionEngine> _logger;
        private readonly ILLMProviderService _llmProvider;
        private readonly IPromptGenerationService _promptService;
        private readonly IErrorAnalysisService _errorAnalysisService;
        private readonly ICompilationValidationService _compilationValidationService;
        private readonly PromptLoaderService _promptLoader;
        private readonly IPromptBasedQualityService _qualityService;
        private readonly IStrictCompilationValidationService _strictCompilationValidator;
        private readonly IProjectScannerService _projectScanner;
        private readonly CodeSyntaxValidatorService _syntaxValidator;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public CodeConversionEngine(
            ILogger<CodeConversionEngine> logger,
            ILLMProviderService llmProvider,
            IPromptGenerationService promptService,
            IErrorAnalysisService errorAnalysisService,
            ICompilationValidationService compilationValidationService,
            PromptLoaderService promptLoader,
            IPromptBasedQualityService qualityService,
            IStrictCompilationValidationService strictCompilationValidator,
            IProjectScannerService projectScanner,
            CodeSyntaxValidatorService syntaxValidator)
        {
            _logger = logger;
            _llmProvider = llmProvider;
            _promptService = promptService;
            _errorAnalysisService = errorAnalysisService;
            _compilationValidationService = compilationValidationService;
            _promptLoader = promptLoader;
            _qualityService = qualityService;
            _strictCompilationValidator = strictCompilationValidator;
            _projectScanner = projectScanner;
            _syntaxValidator = syntaxValidator ?? throw new ArgumentNullException(nameof(syntaxValidator));
        }

        /// <summary>
        /// Converts the files that are already part of the <paramref name="job"/> into their .NET 8 equivalents.
        /// </summary>
        public async Task ConvertFilesAsync(ConversionJob job, Func<ConversionProgress, Task> progressCallback, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(job);
            ArgumentNullException.ThrowIfNull(progressCallback);

            EnsureJobState(job);

            // 在轉碼早期提取專案名稱，確保命名空間一致性
            await EnsureProjectNameExtractedAsync(job);

            // 檢查是否已取消
            cancellationToken.ThrowIfCancellationRequested();

            await UpdateProgressAsync(job, "converting", 5, "Preparing conversion pipeline", progressCallback);

            if (job.OriginalFiles == null || job.OriginalFiles.Count == 0)
            {
                _logger.LogWarning("Conversion job {JobId} does not contain source files.", job.Id);
                await UpdateProgressAsync(job, "converting", 100, "No files were supplied for conversion.", progressCallback);
                return;
            }

            var totalFiles = job.OriginalFiles.Count;
            var processedFiles = 0;

            foreach (var sourceFile in job.OriginalFiles)
            {
                // 在處理每個檔案前檢查取消狀態
                cancellationToken.ThrowIfCancellationRequested();

                processedFiles++;
                await UpdateProgressAsync(job, "converting", CalculateProgress(10, 70, processedFiles, totalFiles), $"Converting {sourceFile.OriginalPath}", progressCallback);

                try
                {
                    var convertedContent = await ConvertSingleFileAsync(sourceFile, job, null, cancellationToken);

                    sourceFile.ConvertedContent = convertedContent;
                    sourceFile.ConvertedPath = DetermineTargetPath(sourceFile);
                    sourceFile.IsConverted = true;

                    if (!job.ConvertedFiles.Contains(sourceFile))
                    {
                        job.ConvertedFiles.Add(sourceFile);
                    }

                    job.Progress.ProcessedFiles.Add(sourceFile.OriginalPath);
                    job.Progress.ResultFiles.Add(sourceFile.ConvertedPath ?? sourceFile.OriginalPath);
                }
                catch (OperationCanceledException)
                {
                    _logger.LogInformation("Conversion cancelled for file {FilePath}", sourceFile.OriginalPath);
                    throw; // 重新拋出取消異常
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to convert file {FilePath}.", sourceFile.OriginalPath);
                    job.Progress.Error = "轉換檔案時發生錯誤";
                }
            }

            // 檢查是否已取消
            cancellationToken.ThrowIfCancellationRequested();

            await UpdateProgressAsync(job, "converting", 82, "Running quality checks", progressCallback);
            await RunQualityChecksAsync(job);

            cancellationToken.ThrowIfCancellationRequested();

            await UpdateProgressAsync(job, "converting", 90, "Running compilation validation", progressCallback);
            await ValidateCompilationAsync(job);

            // Log auto-fix summary
            LogAutoFixSummary(job);

            await UpdateProgressAsync(job, "completed", 100, "Conversion completed", progressCallback);
        }

        /// <summary>
        /// Runs the conversion pipeline but starts by producing a functional redesign plan.
        /// </summary>
        public async Task ConvertFilesWithFunctionalRedesignAsync(ConversionJob job, Func<ConversionProgress, Task> progressCallback, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(job);
            ArgumentNullException.ThrowIfNull(progressCallback);

            EnsureJobState(job);

            cancellationToken.ThrowIfCancellationRequested();

            await UpdateProgressAsync(job, "converting", 5, "Requesting functional redesign plan", progressCallback);
            var plan = await GenerateFunctionalRedesignPlanAsync(job, cancellationToken);

            job.AuxiliaryFiles["functional-redesign.json"] = JsonSerializer.Serialize(plan, JsonOptions);

            await ConvertFilesAsync(job, progressCallback, cancellationToken);
        }

        public async Task<FileStructurePlan> GenerateFileStructurePlanAsync(ConversionJob job, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(job);
            cancellationToken.ThrowIfCancellationRequested();

            var prompt = _promptService.BuildFileStructurePlanningPrompt(job);
            var response = await _llmProvider.SendRequestAsync(prompt, job);  // 傳遞 job 以使用 Huggingface 設定

            var plan = DeserializeFromResponse<FileStructurePlan>(response);
            if (plan != null)
            {
                _logger.LogInformation("Generated file structure plan with {DirectoryCount} directories.", plan.Directories.Count);
                return plan;
            }

            _logger.LogWarning("LLM did not return a parsable file structure plan. Falling back to default layout.");
            return BuildDefaultStructurePlan(job);
        }

        public async Task<FunctionalRedesignPlan> GenerateFunctionalRedesignPlanAsync(ConversionJob job, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(job);
            cancellationToken.ThrowIfCancellationRequested();

            var prompt = _promptService.BuildFunctionalRedesignPrompt(job);
            var response = await _llmProvider.SendRequestAsync(prompt, job);  // 傳遞 job 以使用 Huggingface 設定

            var plan = DeserializeFromResponse<FunctionalRedesignPlan>(response);
            if (plan != null)
            {
                _logger.LogInformation("Generated functional redesign plan with {AreaCount} functional areas.", plan.FunctionalAreas.Count);
                return plan;
            }

            _logger.LogWarning("LLM did not return a parsable functional redesign plan. Using a minimal fallback plan.");
            return new FunctionalRedesignPlan
            {
                ProjectName = job.Settings.ProjectName,
                Description = "Fallback redesign plan generated by CodeConversionEngine.",
                FunctionalAreas =
                {
                    new FunctionalArea
                    {
                        Name = "CoreApplication",
                        Description = "Baseline functionality migrated to ASP.NET Core.",
                        OriginalFiles = job.OriginalFiles?.Select(f => f.OriginalPath).ToList() ?? new List<string>(),
                        NewImplementation = "Create equivalent ASP.NET Core controllers, views, and services."
                    }
                }
            };
        }

        public async Task CreateTargetFileStructureAsync(ConversionJob job, FileStructurePlan plan, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(job);
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(plan);

            if (string.IsNullOrWhiteSpace(job.WorkingDirectory))
            {
                _logger.LogWarning("Working directory is not set; skipping file structure creation.");
                return;
            }

            foreach (var directory in plan.Directories)
            {
                var target = Path.Combine(job.WorkingDirectory, directory.Path);
                Directory.CreateDirectory(target);
            }

            foreach (var directory in plan.DirectoryPlans)
            {
                var target = Path.Combine(job.WorkingDirectory, directory.Name);
                Directory.CreateDirectory(target);
            }

            foreach (var file in plan.Files)
            {
                var target = Path.Combine(job.WorkingDirectory, file.TargetPath);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);

                if (!File.Exists(target))
                {
                    await File.WriteAllTextAsync(target, $"// Placeholder generated for {file.FileType}: {file.TargetPath}");
                }
            }
        }

        public async Task ReconstructFilesAsync(ConversionJob job, Func<ConversionProgress, Task> progressCallback, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(job);
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(progressCallback);

            EnsureJobState(job);

            if (string.IsNullOrWhiteSpace(job.WorkingDirectory))
            {
                _logger.LogWarning("Working directory is not set. Unable to reconstruct files.");
                return;
            }

            var filesToWrite = job.ConvertedFiles.Where(f => f.IsConverted && !string.IsNullOrEmpty(f.ConvertedContent)).ToList();
            var totalFiles = filesToWrite.Count;
            var index = 0;

            foreach (var file in filesToWrite)
            {
                index++;
                await UpdateProgressAsync(job, "reconstructing", CalculateProgress(0, 100, index, totalFiles), $"Writing {file.OriginalPath}", progressCallback);

                var targetPath = file.ConvertedPath ?? file.OriginalPath;
                var absolutePath = Path.Combine(job.WorkingDirectory, targetPath);
                Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);

                var contentToWrite = file.ConvertedContent;
                
                // Apply final Razor syntax validation before writing to disk
                if ((file.ConvertedPath ?? file.OriginalPath).EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
                {
                    var originalContent = contentToWrite;
                    contentToWrite = ApplyRazorFixes(contentToWrite, file, job);
                    
                    if (contentToWrite != originalContent)
                    {
                        _logger.LogInformation(
                            "Final Razor fix applied to {File} before writing", 
                            file.OriginalPath
                        );
                        file.ConvertedContent = contentToWrite;
                    }
                }

                contentToWrite = ReplacePlaceholderNamespace(contentToWrite, job);

                await File.WriteAllTextAsync(absolutePath, contentToWrite);
                _logger.LogInformation("Wrote reconstructed file to {Path}.", absolutePath);
            }
        }

        public async Task<string> ConvertSingleFileAsync(ConvertedFile file, ConversionJob job, Func<int, Task>? progressCallback = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(job);

            var prompt = _promptService.BuildConversionPrompt(file, job);
            progressCallback ??= _ => Task.CompletedTask;

            await progressCallback(10);
            var response = await _llmProvider.SendRequestAsync(prompt, job);  // 傳遞 job 以使用 Huggingface 設定
            await progressCallback(80);

            var normalizedResponse = NormalizeModelOutput(response);

            // Apply Razor syntax fixes if this is a Razor file
            if (file.OriginalPath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                normalizedResponse = ApplyRazorFixes(normalizedResponse, file, job);
            }

            normalizedResponse = ReplacePlaceholderNamespace(normalizedResponse, job);

            await progressCallback(100);

            return normalizedResponse;
        }

        public async Task<string> ConvertWithAutoErrorDetectionAsync(ConvertedFile file, ConversionJob job, string initialPrompt, Func<int, Task>? progressCallback = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(job);

            progressCallback ??= _ => Task.CompletedTask;

            var response = await _llmProvider.SendRequestAsync(initialPrompt, job);  // 傳遞 job 以使用 Huggingface 設定
            var normalizedResponse = NormalizeModelOutput(response);

            await progressCallback(70);

            var compilationErrors = await _errorAnalysisService.CheckCompilationErrorsAsync(normalizedResponse, file.OriginalPath);

            if (compilationErrors is { Count: > 0 })
            {
                _logger.LogInformation("Detected {Count} compilation errors for {FilePath}. Requesting fix from LLM.", compilationErrors.Count, file.OriginalPath);
                var fixPrompt = _promptService.BuildErrorCorrectionPrompt(file, normalizedResponse, compilationErrors, new List<string>(), job);
                normalizedResponse = NormalizeModelOutput(await _llmProvider.SendRequestAsync(fixPrompt, job));  // 傳遞 job 以使用 Huggingface 設定

                if (file.OriginalPath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
                {
                    normalizedResponse = ApplyRazorFixes(normalizedResponse, file, job);
                }
            }

            normalizedResponse = ReplacePlaceholderNamespace(normalizedResponse, job);

            await progressCallback(100);
            return normalizedResponse;
        }

        public async Task<string> ModernizeCsprojFileAsync(ConvertedFile file, ConversionJob job, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(job);

            var prompt = _promptService.BuildCompleteRewritePrompt(file, job);
            var response = await _llmProvider.SendRequestAsync(prompt, job);  // 傳遞 job 以使用 Huggingface 設定
            var normalized = NormalizeModelOutput(response);
            normalized = ReplacePlaceholderNamespace(normalized, job);
            return normalized;
        }

        #region Helper Methods

        private static string DetermineTargetPath(ConvertedFile file)
        {
            if (string.IsNullOrWhiteSpace(file.OriginalPath))
            {
                return file.ConvertedPath ?? "ConvertedFile.cs";
            }

            var extension = Path.GetExtension(file.OriginalPath).ToLowerInvariant();
            return extension switch
            {
                ".aspx" or ".ascx" => Path.ChangeExtension(file.OriginalPath, ".cshtml"),
                ".cs" => file.OriginalPath,
                _ => file.OriginalPath
            };
        }

        private async Task RunQualityChecksAsync(ConversionJob job)
        {
            if (job.ConvertedFiles.Count == 0)
            {
                return;
            }

            try
            {
                await _qualityService.ApplyQualityCheckToAllFilesAsync(job.ConvertedFiles, job.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Quality checks failed but the conversion will continue.");
            }
        }

        private async Task ValidateCompilationAsync(ConversionJob job)
        {
            try
            {
                var validationResult = await _compilationValidationService.ValidateCompilationAsync(job);
                if (!validationResult.IsSuccess)
                {
                    _logger.LogWarning("Compilation validation failed with {ErrorCount} errors.", validationResult.Errors.Count);
                }
                else
                {
                    _logger.LogInformation("Compilation validation succeeded.");
                }

                if (!string.IsNullOrWhiteSpace(job.WorkingDirectory))
                {
                    var strictResult = await _strictCompilationValidator.ValidateAndFixCompilationAsync(job.ConvertedFiles, job.WorkingDirectory);
                    if (!strictResult.IsSuccess)
                    {
                        _logger.LogWarning("Strict compilation validation failed: {Message}", strictResult.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Compilation validation encountered an unexpected error.");
            }
        }

        private static void EnsureJobState(ConversionJob job)
        {
            job.Progress ??= new ConversionProgress();
            job.Progress.ProcessedFiles ??= new List<string>();
            job.Progress.ResultFiles ??= new List<string>();

            job.ConvertedFiles ??= new List<ConvertedFile>();
            job.OriginalFiles ??= new List<ConvertedFile>();
            job.AuxiliaryFiles ??= new Dictionary<string, string>();
        }

        private static async Task UpdateProgressAsync(ConversionJob job, string status, int progress, string step, Func<ConversionProgress, Task> callback)
        {
            job.Progress.Status = status;
            job.Progress.Progress = progress;
            job.Progress.CurrentStep = step;

            await callback(job.Progress);
        }

        private static int CalculateProgress(int start, int range, int current, int total)
        {
            if (total == 0)
            {
                return start;
            }

            var ratio = Math.Clamp(current / (double)total, 0, 1);
            return start + (int)(range * ratio);
        }

        private static T? DeserializeFromResponse<T>(string response) where T : class
        {
            if (string.IsNullOrWhiteSpace(response))
            {
                return null;
            }

            var json = ExtractJson(response);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<T>(json, JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        private static string? ExtractJson(string response)
        {
            var start = response.IndexOf('{');
            var end = response.LastIndexOf('}');

            if (start < 0 || end <= start)
            {
                return null;
            }

            return response[start..(end + 1)];
        }

        private static FileStructurePlan BuildDefaultStructurePlan(ConversionJob job)
        {
            return new FileStructurePlan
            {
                ProjectName = job.Settings.ProjectName,
                RootDirectory = job.WorkingDirectory ?? string.Empty,
                TargetFramework = job.Settings.TargetFramework,
                OutputType = "Web Application",
                Directories =
                {
                    new PlannedDirectory { Path = "Controllers", Purpose = "MVC controllers" },
                    new PlannedDirectory { Path = "Models", Purpose = "Domain models" },
                    new PlannedDirectory { Path = "Views", Purpose = "Razor views" },
                    new PlannedDirectory { Path = "Views/Shared", Purpose = "Shared layouts" }
                },
                Files =
                {
                    new PlannedFile
                    {
                        TargetPath = "Program.cs",
                        FileType = "Program",
                        ConversionPlan = "Create minimal Program.cs compatible with .NET 8"
                    },
                    new PlannedFile
                    {
                        TargetPath = $"{job.Settings.ProjectName}.csproj",
                        FileType = "Project",
                        ConversionPlan = "Modernize project file for SDK-style format"
                    }
                }
            };
        }

        /// <summary>
        /// 確保已從原始專案中提取專案名稱，用於保持命名空間一致性
        /// </summary>
        private async Task EnsureProjectNameExtractedAsync(ConversionJob job)
        {
            // 如果已經提取過且不是預設值，則不需要再次提取
            if (!string.IsNullOrEmpty(job.ExtractedProjectName) &&
                job.ExtractedProjectName != ConversionUploadRequest.DefaultProjectName)
            {
                _logger.LogInformation("專案名稱已提取: {ProjectName}", job.ExtractedProjectName);
                return;
            }

            try
            {
                // 嘗試從原始檔案中尋找 .csproj 檔案
                var csprojFile = job.OriginalFiles?
                    .FirstOrDefault(f => f.OriginalPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase));

                if (csprojFile != null && !string.IsNullOrEmpty(csprojFile.OriginalContent))
                {
                    // 建立臨時檔案來解析 .csproj
                    var tempCsprojPath = Path.Combine(Path.GetTempPath(), $"temp_{Guid.NewGuid()}.csproj");
                    try
                    {
                        await File.WriteAllTextAsync(tempCsprojPath, csprojFile.OriginalContent);
                        var extractedName = _projectScanner.ExtractProjectNameFromCsproj(tempCsprojPath);
                        
                        if (!string.IsNullOrEmpty(extractedName))
                        {
                            job.ExtractedProjectName = extractedName;
                            _logger.LogInformation("從 .csproj 檔案提取專案名稱: {ProjectName}", extractedName);
                        }
                    }
                    finally
                    {
                        if (File.Exists(tempCsprojPath))
                        {
                            File.Delete(tempCsprojPath);
                        }
                    }
                }

                // 如果仍未提取到，嘗試從工作目錄提取
                if ((string.IsNullOrEmpty(job.ExtractedProjectName) || 
                     job.ExtractedProjectName == ConversionUploadRequest.DefaultProjectName) &&
                    !string.IsNullOrEmpty(job.WorkingDirectory) && 
                    Directory.Exists(job.WorkingDirectory))
                {
                    var extractedName = _projectScanner.ExtractProjectNameFromDirectory(job.WorkingDirectory);
                    if (!string.IsNullOrEmpty(extractedName) && 
                        extractedName != ConversionUploadRequest.DefaultProjectName)
                    {
                        job.ExtractedProjectName = extractedName;
                        _logger.LogInformation("從工作目錄提取專案名稱: {ProjectName}", extractedName);
                    }
                }

                // 如果仍未成功，使用預設值
                if (string.IsNullOrEmpty(job.ExtractedProjectName))
                {
                    job.ExtractedProjectName = ConversionUploadRequest.DefaultProjectName;
                    _logger.LogWarning("無法提取專案名稱，使用預設值: {ProjectName}", job.ExtractedProjectName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "提取專案名稱時發生錯誤");
                job.ExtractedProjectName = ConversionUploadRequest.DefaultProjectName;
            }
        }

        private void LogAutoFixSummary(ConversionJob job)
        {
            if (job.AutoFixedFiles.Count == 0)
            {
                return;
            }

            _logger.LogInformation(
                "=== Razor Auto-Fix Summary ===\n" +
                "Total files auto-fixed: {FixedCount}\n" +
                "Files: {Files}\n" +
                "Total issues resolved: {IssueCount}",
                job.AutoFixedFiles.Count,
                string.Join(", ", job.AutoFixedFiles),
                job.RazorSyntaxWarnings.Values.Sum(v => v.Count)
            );

            if (job.RazorSyntaxWarnings.Any())
            {
                _logger.LogInformation("Files with warnings requiring manual review:");
                foreach (var kvp in job.RazorSyntaxWarnings)
                {
                    _logger.LogInformation("  - {File}: {WarningCount} warnings", kvp.Key, kvp.Value.Count);
                }
            }
        }

        private string ApplyRazorFixes(string content, ConvertedFile file, ConversionJob? job = null)
        {
            if (string.IsNullOrEmpty(content))
            {
                return content;
            }

            var (isValid, fixedContent, errors) = _syntaxValidator.ValidateAndFixCshtml(content, file.OriginalPath);

            if (!string.Equals(content, fixedContent, StringComparison.Ordinal))
            {
                _logger.LogInformation(
                    "Auto-fixed Razor syntax in {File}: {ErrorCount} issues resolved", 
                    file.OriginalPath, 
                    errors.Count
                );
                
                // Track that this file was auto-fixed
                file.SyntaxWasAutoFixed = true;
                file.SyntaxFixDetails.AddRange(errors);
                
                // Add to job tracking if job is provided
                if (job != null)
                {
                    if (!job.AutoFixedFiles.Contains(file.OriginalPath))
                    {
                        job.AutoFixedFiles.Add(file.OriginalPath);
                    }
                    
                    if (errors.Count > 0)
                    {
                        job.RazorSyntaxWarnings[file.OriginalPath] = errors;
                    }
                }
            }

            if (!isValid && errors.Count > 0)
            {
                _logger.LogWarning(
                    "Razor validation found unresolvable issues in {File}: {Issues}", 
                    file.OriginalPath, 
                    string.Join("; ", errors)
                );
            }

            if (job != null)
            {
                fixedContent = ReplacePlaceholderNamespace(fixedContent, job);
            }

            return fixedContent;
        }

        private string ReplacePlaceholderNamespace(string content, ConversionJob? job)
        {
            if (string.IsNullOrWhiteSpace(content) || job == null)
            {
                return content;
            }

            var projectName = job.ExtractedProjectName;
            if (string.IsNullOrWhiteSpace(projectName) || projectName == ConversionUploadRequest.DefaultProjectName)
            {
                return content;
            }

            var replaced = Regex.Replace(content, @"\bConvertedProject\b", projectName);

            if (!string.Equals(content, replaced, StringComparison.Ordinal))
            {
                _logger.LogDebug("Replaced placeholder namespace with {ProjectName}.", projectName);
            }

            return replaced;
        }

        private static string NormalizeModelOutput(string response)
        {
            if (string.IsNullOrWhiteSpace(response))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(response.Length);

            using var reader = new StringReader(response);
            string? line;
            var insideCodeBlock = false;

            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith("```", StringComparison.Ordinal))
                {
                    insideCodeBlock = !insideCodeBlock;
                    continue;
                }

                if (insideCodeBlock)
                {
                    builder.AppendLine(line);
                }
            }

            var normalized = builder.Length > 0 ? builder.ToString() : response;
            return normalized.Trim();
        }

        #endregion
    }
}
