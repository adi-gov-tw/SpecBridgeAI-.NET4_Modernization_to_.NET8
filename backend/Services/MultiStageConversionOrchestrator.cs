using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.Agents;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Coordinates the seven-stage multi-agent conversion pipeline (including Task Planning).
    /// </summary>
    public class MultiStageConversionOrchestrator
    {
        private readonly ILogger<MultiStageConversionOrchestrator> _logger;
        private readonly ILLMProviderService _llmService;
        private readonly IMinimalProjectTemplateService _templateService;
        private readonly PathSecurityService _pathSecurityService;
        private readonly ISecurityScanService _securityScanService;
        private readonly IFeatureValidationService _featureValidationService;
        private readonly IIterationReportService _iterationReportService;

        private readonly TaskPlannerAgent _taskPlannerAgent;
        private readonly ArchitectAgent _architectAgent;
        private readonly BusinessAnalystAgent _businessAnalystAgent;
        private readonly UIDesignerAgent _uiDesignerAgent;
        private readonly DeveloperAgent _developerAgent;
        private readonly ConfigurationAgent _configurationAgent;
        private readonly TestEngineerAgent _testEngineerAgent;
        private readonly SecurityAgent _securityAgent;

        public MultiStageConversionOrchestrator(
            ILogger<MultiStageConversionOrchestrator> logger,
            ILLMProviderService llmService,
            IMinimalProjectTemplateService templateService,
            CodeSyntaxValidatorService syntaxValidator,
            LLMPromptRulesService rulesService,
            PathSecurityService pathSecurityService,
            ISecurityScanService securityScanService,
            IFeatureValidationService featureValidationService,
            IIterationReportService iterationReportService)
        {
            _logger = logger;
            _llmService = llmService;
            _templateService = templateService;
            _pathSecurityService = pathSecurityService;
            _securityScanService = securityScanService;
            _featureValidationService = featureValidationService;
            _iterationReportService = iterationReportService;

            _taskPlannerAgent = new TaskPlannerAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<TaskPlannerAgent>(),
                llmService,
                rulesService);

            _architectAgent = new ArchitectAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<ArchitectAgent>(),
                llmService,
                rulesService);

            _businessAnalystAgent = new BusinessAnalystAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<BusinessAnalystAgent>(),
                llmService);

            _uiDesignerAgent = new UIDesignerAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<UIDesignerAgent>(),
                llmService);

            _developerAgent = new DeveloperAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<DeveloperAgent>(),
                llmService,
                templateService,
                syntaxValidator,
                rulesService);

            _configurationAgent = new ConfigurationAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<ConfigurationAgent>());

            _testEngineerAgent = new TestEngineerAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<TestEngineerAgent>(),
                llmService);

            _securityAgent = new SecurityAgent(
                LoggerFactory.Create(b => b.AddConsole()).CreateLogger<SecurityAgent>(),
                llmService);
        }

        /// <summary>
        /// Executes the full seven-stage conversion pipeline (including Task Planning).
        /// </summary>
        /// <param name="analysisResult">分析結果</param>
        /// <param name="confirmedTaskPlan">前端確認的 TaskPlan (若提供則跳過 TaskPlannerAgent)</param>
        /// <param name="progress">進度回報</param>
        /// <param name="outputDirectory">輸出目錄</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <param name="fileId">檔案 ID (用於功能驗證)</param>
        public async Task<ConversionResult> ConvertWithPipeline(
            AnalysisResult analysisResult,
            TaskPlan? confirmedTaskPlan = null,
            IProgress<ConversionProgress>? progress = null,
            string? outputDirectory = null,
            CancellationToken cancellationToken = default,
            string? fileId = null)
        {
            _logger.LogInformation("Starting multi-stage AI agent pipeline conversion...");
            _logger.LogInformation("Input file count: {FileCount}", analysisResult.AnalyzedFiles.Count);

            // 🆕 如果沒有提供 fileId，嘗試從 analysisResult.ProjectName 取得
            var effectiveFileId = fileId ?? analysisResult.ProjectName;
            _logger.LogInformation("📋 使用 FileId: {FileId}", effectiveFileId);

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 0: Task Planning ============
                TaskPlan taskPlan;

                if (confirmedTaskPlan != null)
                {
                    // 使用前端確認的 TaskPlan
                    _logger.LogInformation("✨ 使用前端確認的功能清單 ({ModuleCount} 個模組)", 
                        confirmedTaskPlan.Modules.Count);
                    
                    taskPlan = confirmedTaskPlan;
                    
                    // 記錄確認的模組
                    _logger.LogInformation("📋 確認的功能模組:");
                    foreach (var module in taskPlan.Modules)
                    {
                        _logger.LogInformation("   - {ModuleName}: {Description}", module.Name, module.Description);
                        _logger.LogInformation("     輸入欄位: {InputCount} 個, 輸出欄位: {OutputCount} 個",
                            module.InputFields.Count, module.OutputFields.Count);
                    }
                }
                else
                {
                    // 原流程: 執行 TaskPlannerAgent
                    progress?.Report(new ConversionProgress
                    {
                        Status = "converting",
                        Progress = 0,
                        CurrentStep = "Stage 0/7: Task Planning - analyzing functional modules and creating task list..."
                    });

                    _logger.LogInformation("Stage 0/7: Task Planner agent started.");
                    taskPlan = await _taskPlannerAgent.PlanTasks(analysisResult);
                    _logger.LogInformation("Stage 0/7 completed. Identified modules: {ModuleCount}", taskPlan.Modules.Count);
                    _logger.LogInformation("Stage 0/7 completed. Generated tasks: {TaskCount}", taskPlan.Tasks.Count);
                    _logger.LogInformation("📝 預設命名空間: {DefaultNamespace}", taskPlan.DefaultNamespace);

                    // 記錄識別出的功能模組
                    _logger.LogInformation("📋 識別出的功能模組:");
                    foreach (var module in taskPlan.Modules)
                    {
                        _logger.LogInformation("   - {ModuleName}: {Description} (優先級: {Priority}, 複雜度: {Complexity})",
                            module.Name, module.Description, module.Priority, module.Complexity);
                    }

                    // 記錄任務清單
                    _logger.LogInformation("📋 任務清單:");
                    foreach (var task in taskPlan.Tasks.OrderBy(t => t.TaskId))
                    {
                        _logger.LogInformation("   Task {TaskId} - {AgentName}: {Title}",
                            task.TaskId, task.AgentName, task.Title);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 1: Architecture Planning ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 10,
                    CurrentStep = "Stage 1/6: Architecture planning - preparing project structure..."
                });

                _logger.LogInformation("Stage 1/6: Architecture agent started.");
                var architecture = await _architectAgent.DesignArchitecture(analysisResult);

                if (!string.IsNullOrWhiteSpace(outputDirectory))
                {
                    architecture.OutputDirectory = outputDirectory;
                    _logger.LogInformation("Output directory set to: {OutputDirectory}", outputDirectory);
                }

                _logger.LogInformation("Stage 1/6 completed. Modules planned: {ModuleCount}", architecture.Modules.Count);

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 2: Business Logic Analysis ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 25,
                    CurrentStep = "Stage 2/6: Business logic analysis - mapping dependencies and workflows..."
                });

                _logger.LogInformation("Stage 2/6: Business analyst agent started.");
                var businessLogic = await _businessAnalystAgent.AnalyzeBusinessLogic(analysisResult, architecture);
                _logger.LogInformation("Stage 2/6 completed. Data flows analyzed: {DataFlowCount}", businessLogic.DataFlows.Count);

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 3: UI/UX Design ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 40,
                    CurrentStep = "Stage 3/6: UI/UX design - drafting page layouts and components..."
                });

                _logger.LogInformation("Stage 3/6: UI/UX designer agent started.");
                var uiDesign = await _uiDesignerAgent.DesignUI(analysisResult, businessLogic);
                _logger.LogInformation("Stage 3/6 completed. Pages designed: {PageCount}", uiDesign.Pages.Count);

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 4: Code Generation ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 55,
                    CurrentStep = "Stage 4/6: Code generation - producing application source files..."
                });

                _logger.LogInformation("Stage 4/6: Developer agent started.");
                var code = await _developerAgent.GenerateCode(taskPlan, architecture, businessLogic, uiDesign);
                _logger.LogInformation("Stage 4/6 completed. Generated files: {FileCount}", code.ResultFiles.Count);
                _logger.LogInformation("Intermediate output directory: {OutputDirectory}", code.OutputDirectory);

                // ============ Stage 4.5: Configuration ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 70,
                    CurrentStep = "Stage 4.5/6: Configuration - updating Program.cs, csproj, and settings..."
                });

                _logger.LogInformation("Stage 4.5/6: Configuration agent started.");
                var configuredCode = await _configurationAgent.ConfigureProject(code);
                _logger.LogInformation("Stage 4.5/6 completed. Project configuration applied.");

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 5: Test Validation ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 85,
                    CurrentStep = "Stage 5/6: Test validation - running syntax checks and auto-fixes..."
                });

                _logger.LogInformation("Stage 5/6: Test engineer agent started.");
                var validatedCode = await _testEngineerAgent.ValidateAndAutoCorrect(configuredCode, architecture, maxIterations: 5);
                _logger.LogInformation("Stage 5/6 completed. Post-validation files: {FileCount}", validatedCode.ResultFiles.Count);

                if (!string.IsNullOrWhiteSpace(validatedCode.OutputDirectory))
                {
                    var detectedProjectName = await DetectActualProjectNameAsync(validatedCode.OutputDirectory);
                    await NormalizeAllNamespacesAsync(validatedCode.OutputDirectory, detectedProjectName);
                    await ValidateAndFixSolutionFileAsync(validatedCode.OutputDirectory);
                }

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 5.5: Security Scan & Feature Validation ============
                progress?.Report(new ConversionProgress
                {
                    Status = "converting",
                    Progress = 90,
                    CurrentStep = "Stage 5.5/6: SecurityAgent - 資安掃描與功能驗證..."
                });

                IterationReport? iterationReport = null;
                if (!string.IsNullOrWhiteSpace(validatedCode.OutputDirectory))
                {
                    _logger.LogInformation("🔒 Stage 5.5/6: SecurityAgent 開始資安掃描與功能驗證...");
                    
                    // 使用 SecurityAgent 執行資安掃描
                    var securityScanResult = await _securityAgent.ExecuteSecurityScanAsync(
                        validatedCode.OutputDirectory, 
                        autoFix: true);

                    _logger.LogInformation("🔒 SecurityAgent 完成掃描: 發現 {Total} 個弱點, 已修正 {Fixed} 個",
                        securityScanResult.TotalVulnerabilitiesFound,
                        securityScanResult.VulnerabilitiesFixed);
                    
                    // 🆕 產生整合報告 (基於功能清單頁面的聚合功能)
                    iterationReport = await _iterationReportService.GenerateReportFromSystemFunctionsAsync(
                        conversionId: Guid.NewGuid().ToString("N"),
                        projectDirectory: validatedCode.OutputDirectory,
                        fileId: effectiveFileId);

                    // 將 SecurityAgent 的結果整合到報告中
                    iterationReport.SecurityScanResult = securityScanResult;

                    // 匯出報告文件
                    try
                    {
                        var reportPath = await _iterationReportService.ExportToTextFileAsync(
                            iterationReport, 
                            validatedCode.OutputDirectory);
                        _logger.LogInformation("📄 整合報告已匯出: {ReportPath}", reportPath);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "無法匯出整合報告");
                    }

                    // 記錄驗證結果
                    if (iterationReport.SecurityScanResult != null)
                    {
                        _logger.LogInformation("🔒 資安掃描: 發現 {Total} 個弱點, 已修正 {Fixed} 個, 剩餘 {Remaining} 個",
                            iterationReport.SecurityScanResult.TotalVulnerabilitiesFound,
                            iterationReport.SecurityScanResult.VulnerabilitiesFixed,
                            iterationReport.SecurityScanResult.VulnerabilitiesRemaining);
                    }

                    if (iterationReport.FeatureValidationResult != null)
                    {
                        _logger.LogInformation("📋 功能驗證: 共 {Total} 個功能, 已實作 {Impl}, 部分實作 {Partial}, 缺失 {Missing}",
                            iterationReport.FeatureValidationResult.TotalFeatures,
                            iterationReport.FeatureValidationResult.ImplementedFeatures,
                            iterationReport.FeatureValidationResult.PartiallyImplementedFeatures,
                            iterationReport.FeatureValidationResult.MissingFeatures);
                    }

                    _logger.LogInformation("Stage 5.5/6 completed. Needs iteration: {NeedsIteration}, Priority: {Priority}",
                        iterationReport.RequiresIteration, iterationReport.Priority);
                }

                cancellationToken.ThrowIfCancellationRequested();

                // ============ Stage 6: Finalization ============
                progress?.Report(new ConversionProgress
                {
                    Status = "completed",
                    Progress = 100,
                    CurrentStep = "Stage 6/6: Packaging complete - finalizing artifacts..."
                });

                _logger.LogInformation("Multi-stage AI agent pipeline conversion complete.");
                _logger.LogInformation("Final file count: {FileCount}", validatedCode.ResultFiles.Count);
                _logger.LogInformation("Output directory: {OutputDirectory}", validatedCode.OutputDirectory);

                if (validatedCode.ResultFiles.Count > 0)
                {
                    _logger.LogInformation("Sample of generated files:");
                    foreach (var file in validatedCode.ResultFiles.Take(20))
                    {
                        _logger.LogInformation("   - {FileName}", Path.GetFileName(file));
                    }

                    if (validatedCode.ResultFiles.Count > 20)
                    {
                        var remaining = validatedCode.ResultFiles.Count - 20;
                        _logger.LogInformation("   ... plus {RemainingCount} additional files.", remaining);
                    }
                }

                // 將整合報告和任務規劃附加到結果中
                validatedCode.IterationReport = iterationReport;
                validatedCode.TaskPlan = taskPlan;

                return validatedCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Multi-stage conversion pipeline failed.");
                throw;
            }
        }

        private async Task<string> DetectActualProjectNameAsync(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
            {
                _logger.LogWarning("Cannot detect project name: output directory missing ({OutputDirectory}).", outputDirectory);
                return ConversionUploadRequest.DefaultProjectName;
            }

            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var pathValidation = _pathSecurityService.ValidatePath(outputDirectory);
            if (!pathValidation.IsValid)
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (DetectActualProjectNameAsync): {Error}, 路徑: {Path}", 
                    pathValidation.ErrorMessage, outputDirectory);
                return ConversionUploadRequest.DefaultProjectName;
            }
            var safeOutputDirectory = pathValidation.NormalizedPath!;

            var csprojFiles = Directory.GetFiles(safeOutputDirectory, "*.csproj", SearchOption.AllDirectories);
            foreach (var csproj in csprojFiles)
            {
                try
                {
                    // 🔐 驗證 csproj 檔案路徑
                    var csprojValidation = _pathSecurityService.ValidatePath(csproj, safeOutputDirectory);
                    if (!csprojValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 跳過可疑的 csproj 檔案路徑: {File}", csproj);
                        continue;
                    }
                    var safeCsprojPath = csprojValidation.NormalizedPath!;

                    var content = await File.ReadAllTextAsync(safeCsprojPath);
                    var match = Regex.Match(content, @"<RootNamespace>([^<]+)</RootNamespace>", RegexOptions.CultureInvariant);
                    if (match.Success)
                    {
                        var candidate = match.Groups[1].Value.Trim();
                        if (!string.Equals(candidate, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal))
                        {
                            _logger.LogInformation("Detected project name from .csproj: {ProjectName}", candidate);
                            return candidate;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to inspect project file {ProjectFile}", csproj);
                }
            }

            var namespaceCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var sourceFiles = Directory.GetFiles(safeOutputDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(f =>
                    f.IndexOf("Controllers", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    f.IndexOf("Services", StringComparison.OrdinalIgnoreCase) >= 0)
                .Take(25)
                .ToList();

            foreach (var file in sourceFiles)
            {
                try
                {
                    // 🔐 驗證 cs 檔案路徑
                    var fileValidation = _pathSecurityService.ValidatePath(file, safeOutputDirectory);
                    if (!fileValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 跳過可疑的 cs 檔案路徑: {File}", file);
                        continue;
                    }
                    var safeFilePath = fileValidation.NormalizedPath!;

                    var content = await File.ReadAllTextAsync(safeFilePath);
                    foreach (Match match in Regex.Matches(content, @"namespace\s+([a-zA-Z_][a-zA-Z0-9_\.]*)", RegexOptions.CultureInvariant))
                    {
                        var root = match.Groups[1].Value.Split('.')[0];
                        if (string.Equals(root, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal) ||
                            string.Equals(root, "System", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(root, "Microsoft", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        namespaceCounts.TryGetValue(root, out var count);
                        namespaceCounts[root] = count + 1;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to scan namespaces in {File}", file);
                }
            }

            if (namespaceCounts.Count > 0)
            {
                var detected = namespaceCounts
                    .OrderByDescending(kv => kv.Value)
                    .First().Key;

                _logger.LogInformation("Detected project name from namespaces: {ProjectName}", detected);
                return detected;
            }

            _logger.LogWarning("Failed to detect project name, falling back to default namespace.");
            return ConversionUploadRequest.DefaultProjectName;
        }

        private async Task NormalizeAllNamespacesAsync(string outputDirectory, string actualProjectName)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
            {
                _logger.LogWarning("Skipping namespace normalization because output directory is invalid: {OutputDirectory}", outputDirectory);
                return;
            }

            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var pathValidation = _pathSecurityService.ValidatePath(outputDirectory);
            if (!pathValidation.IsValid)
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (NormalizeAllNamespacesAsync): {Error}, 路徑: {Path}", 
                    pathValidation.ErrorMessage, outputDirectory);
                return;
            }
            var safeOutputDirectory = pathValidation.NormalizedPath!;

            if (string.IsNullOrWhiteSpace(actualProjectName) ||
                string.Equals(actualProjectName, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal))
            {
                _logger.LogDebug("Skipping namespace normalization because the project name remains the default placeholder.");
                return;
            }

            var targetFiles = Directory.GetFiles(safeOutputDirectory, "*.*", SearchOption.AllDirectories)
                .Where(f =>
                    f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase) ||
                    f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
                    f.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (targetFiles.Count == 0)
            {
                _logger.LogDebug("No files found for namespace normalization in {OutputDirectory}.", safeOutputDirectory);
                return;
            }

            _logger.LogInformation("Normalizing namespaces from ConvertedProject to {ProjectName}", actualProjectName);

            var updatedCount = 0;

                foreach (var file in targetFiles)
                {
                    try
                    {
                        // 🔐 安全性驗證：確保檔案路徑在允許的目錄內
                        var filePathValidation = _pathSecurityService.ValidatePath(file, safeOutputDirectory);
                        if (!filePathValidation.IsValid)
                        {
                            _logger.LogWarning("🔐 跳過可疑檔案路徑: {File}, 原因: {Error}", file, filePathValidation.ErrorMessage);
                            continue;
                        }
                        var safeFilePath = filePathValidation.NormalizedPath!;

                        var content = await File.ReadAllTextAsync(safeFilePath);
                        var updatedContent = NormalizeNamespaceContent(content, safeFilePath, actualProjectName);
                        if (!string.Equals(content, updatedContent, StringComparison.Ordinal))
                        {
                            await File.WriteAllTextAsync(safeFilePath, updatedContent);
                            updatedCount++;
                            var relative = Path.GetRelativePath(safeOutputDirectory, safeFilePath);
                            _logger.LogInformation("Normalized namespace placeholder in {File}", relative);
                        }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to normalize namespace in {File}", file);
                }
            }

            _logger.LogInformation("Namespace normalization complete. Files updated: {FileCount}", updatedCount);
        }

        private async Task ValidateAndFixSolutionFileAsync(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
            {
                return;
            }

            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var pathValidation = _pathSecurityService.ValidatePath(outputDirectory);
            if (!pathValidation.IsValid)
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (ValidateAndFixSolutionFileAsync): {Error}, 路徑: {Path}", 
                    pathValidation.ErrorMessage, outputDirectory);
                return;
            }
            var safeOutputDirectory = pathValidation.NormalizedPath!;

            var slnFiles = Directory.GetFiles(safeOutputDirectory, "*.sln", SearchOption.TopDirectoryOnly);
            if (slnFiles.Length == 0)
            {
                _logger.LogDebug("No solution file found in {OutputDirectory}, skipping validation.", safeOutputDirectory);
                return;
            }

            var slnFile = slnFiles[0];
            
            // 🔐 驗證 sln 檔案路徑
            var slnFileValidation = _pathSecurityService.ValidatePath(slnFile, safeOutputDirectory);
            if (!slnFileValidation.IsValid)
            {
                _logger.LogWarning("🔐 跳過可疑的解決方案檔案: {File}", slnFile);
                return;
            }
            var safeSlnFile = slnFileValidation.NormalizedPath!;

            var actualProjects = Directory.GetFiles(safeOutputDirectory, "*.csproj", SearchOption.AllDirectories)
                .Select(path => new
                {
                    FullPath = path,
                    RelativePath = Path.GetRelativePath(safeOutputDirectory, path),
                    FileName = Path.GetFileName(path),
                    FileNameWithoutExtension = Path.GetFileNameWithoutExtension(path)
                })
                .ToList();

            if (actualProjects.Count == 0)
            {
                _logger.LogWarning("Solution validation skipped because no project files were found in {OutputDirectory}.", safeOutputDirectory);
                return;
            }

            var solutionContent = await File.ReadAllTextAsync(safeSlnFile);
            var projectPattern = new Regex(@"Project\(""(\{[^}]+\})""\)\s*=\s*""([^""]+)""\s*,\s*""([^""]+\.csproj)""\s*,\s*""(\{[^}]+\})""", RegexOptions.CultureInvariant);
            var updated = false;

            var fixedContent = projectPattern.Replace(solutionContent, match =>
            {
                var referencedPath = match.Groups[3].Value;
                var normalizedPath = referencedPath
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar);
                var combinedPath = Path.GetFullPath(Path.Combine(safeOutputDirectory, normalizedPath));

                if (File.Exists(combinedPath))
                {
                    return match.Value;
                }

                _logger.LogWarning("Solution references missing project file: {ProjectPath}", referencedPath);
                var referenceStem = Path.GetFileNameWithoutExtension(referencedPath);
                var matchedProject = actualProjects.FirstOrDefault(p =>
                    string.Equals(p.FileNameWithoutExtension, referenceStem, StringComparison.OrdinalIgnoreCase));

                if (matchedProject == null && actualProjects.Count == 1)
                {
                    matchedProject = actualProjects[0];
                    _logger.LogInformation("Using the only available project file {FileName} to fix solution reference.", matchedProject.FileName);
                }

                if (matchedProject == null)
                {
                    _logger.LogError("Unable to resolve missing project reference {ProjectPath}. Available projects: {Projects}", referencedPath, string.Join(", ", actualProjects.Select(p => p.FileName)));
                    return match.Value;
                }

                var sanitizedRelativePath = matchedProject.RelativePath.Replace(Path.DirectorySeparatorChar, '\\'); // Solution files require single backslashes regardless of OS
                _logger.LogInformation("Updating solution reference from {OldPath} to {NewPath}", referencedPath, sanitizedRelativePath);
                updated = true;
                return $@"Project(""{match.Groups[1].Value}"") = ""{match.Groups[2].Value}"", ""{sanitizedRelativePath}"", ""{match.Groups[4].Value}""";
            });

            if (!updated)
            {
                _logger.LogInformation("Solution file {Solution} already references existing project files.", Path.GetFileName(safeSlnFile));
                return;
            }

            var validationFailures = new List<string>();
            foreach (Match match in projectPattern.Matches(fixedContent))
            {
                var referencedPath = match.Groups[3].Value;
                var normalizedPath = referencedPath
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar);
                var combinedPath = Path.GetFullPath(Path.Combine(safeOutputDirectory, normalizedPath));

                if (!File.Exists(combinedPath))
                {
                    validationFailures.Add(referencedPath);
                }
            }

            if (validationFailures.Count > 0)
            {
                _logger.LogError("Solution fix aborted because the following references are still invalid: {References}", string.Join(", ", validationFailures));
                return;
            }

            await File.WriteAllTextAsync(safeSlnFile, fixedContent);
            _logger.LogInformation("Solution file {Solution} updated successfully.", Path.GetFileName(safeSlnFile));
        }

        private static string NormalizeNamespaceContent(string content, string filePath, string actualProjectName)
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
                        var replaced = ReplaceRootNamespace(captured, actualProjectName);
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
                        var replaced = ReplaceRootNamespace(captured, actualProjectName);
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
                        var replaced = ReplaceRootNamespace(captured, actualProjectName);
                        if (string.Equals(captured, replaced, StringComparison.Ordinal))
                        {
                            return match.Value;
                        }

                        return match.Value.Replace(captured, replaced);
                    },
                    RegexOptions.CultureInvariant);
            }

            if (!string.Equals(actualProjectName, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal))
            {
                updated = Regex.Replace(updated, @"\bConvertedProject\b", actualProjectName, RegexOptions.CultureInvariant);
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
    }
}
