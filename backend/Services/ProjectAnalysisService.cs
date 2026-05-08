using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Utils;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Services
{
    public class ProjectAnalysisService : IProjectAnalysisService
    {
        private readonly IProjectUploadService _projectUploadService;
        private readonly IProjectScannerService _projectScannerService;
        private readonly IManifestServiceInterface _manifestService;
        private readonly IOpenAiService _openAiService;
        private readonly DependencyRiskService _dependencyRiskService;
        private readonly ITokenizerService _tokenizerService;
        private readonly IFileFilterService _fileFilterService;
        private readonly ISystemDesignDocumentService _systemDesignDocumentService;
        private readonly string _basePath;
        private readonly ILogger<ProjectAnalysisService> _logger;
        private readonly IConfiguration _configuration;
        private readonly PathSecurityService _pathSecurityService;
        
        // 靜態字典來追蹤分析進度
        private static readonly Dictionary<string, AnalysisProgress> _analysisProgressCache = new();

        public ProjectAnalysisService(
            IProjectUploadService projectUploadService, 
            IProjectScannerService projectScannerService, 
            IManifestServiceInterface manifestService, 
            IOpenAiService openAiService, 
            DependencyRiskService dependencyRiskService, 
            ITokenizerService tokenizerService,  
            IFileFilterService fileFilterService, 
            ISystemDesignDocumentService systemDesignDocumentService, 
            IOptions<FileStorageSettings> fileStorageSettings, 
            ILogger<ProjectAnalysisService> logger, 
            IConfiguration configuration,
            PathSecurityService pathSecurityService)
        {
            _projectUploadService = projectUploadService;
            _projectScannerService = projectScannerService;
            _manifestService = manifestService;
            _openAiService = openAiService;
            _dependencyRiskService = dependencyRiskService;
            _tokenizerService = tokenizerService;
            _fileFilterService = fileFilterService;
            _systemDesignDocumentService = systemDesignDocumentService;
            _basePath = fileStorageSettings.Value.BasePath;
            _logger = logger;
            _configuration = configuration;
            _pathSecurityService = pathSecurityService;
        }

        /// <summary>
        /// 🔐 取得安全的 Manifest 目錄路徑
        /// </summary>
        private string GetSafeManifestPath(string fileId)
        {
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                throw new ArgumentException($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            return safePathResult.SafePath!;
        }

        /// <summary>
        /// 🔐 取得安全的上傳目錄路徑
        /// </summary>
        private string GetSafeUploadPath(string fileId, string subFolder = "extracted")
        {
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(_basePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                throw new ArgumentException($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            return Path.Combine(safePathResult.SafePath!, subFolder);
        }

        public async Task<string> UploadAndAnalyzeProjectAsync(IFormFile file, string? huggingfaceApiKey = null, string? huggingfaceModel = null)
        {
            string fileId = await _projectUploadService.UploadProjectArchiveAsync(file);
            string extractedPath = _projectUploadService.ExtractProjectFiles(fileId);

            var directoryTree = _projectScannerService.ScanDirectoryStructure(extractedPath);
            var projectMetadatas = _projectScannerService.ExtractProjectMetadata(extractedPath);

            // 🔐 使用安全的路徑組合
            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileId);
            if (!safePathResult.IsValid)
            {
                throw new InvalidOperationException($"無效的 FileId 路徑: {safePathResult.ErrorMessage}");
            }
            string outputFolder = safePathResult.SafePath!;
            
            _manifestService.GenerateProjectManifest(directoryTree, projectMetadatas, outputFolder);

            var projectManifest = new ProjectManifest
            {
                DirectoryTree = directoryTree,
                Projects = projectMetadatas
            };
            

            string manifestPath = Path.Combine(outputFolder, "manifest.json");
            var serializerOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            string updatedManifestContent = JsonSerializer.Serialize(projectManifest, serializerOptions);
            await File.WriteAllTextAsync(manifestPath, updatedManifestContent);

            // 如果提供了 Huggingface 參數，儲存到配置檔案中
            if (!string.IsNullOrEmpty(huggingfaceApiKey) && !string.IsNullOrEmpty(huggingfaceModel))
            {
                var huggingfaceConfig = new
                {
                    ApiKey = huggingfaceApiKey,
                    Model = huggingfaceModel
                };
                string huggingfaceConfigPath = Path.Combine(outputFolder, "huggingface-config.json");
                string huggingfaceConfigContent = JsonSerializer.Serialize(huggingfaceConfig, serializerOptions);
                await File.WriteAllTextAsync(huggingfaceConfigPath, huggingfaceConfigContent);
                _logger.LogInformation("Huggingface config saved for fileId: {fileId}, model: {model}", fileId, huggingfaceModel);
            }

            return fileId;
        }

        public async Task<string> GetProjectManifestAsync(string fileId)
        {
            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                throw new ArgumentException($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            string outputFolder = safePathResult.SafePath!;
            string manifestPath = Path.Combine(outputFolder, "manifest.json");

            if (!System.IO.File.Exists(manifestPath))
            {
                throw new FileNotFoundException($"Manifest for fileId {fileId} not found.");
            }

            return await System.IO.File.ReadAllTextAsync(manifestPath);
        }

        public async Task<string> GetProjectAnalysisAsync(string fileId)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            _logger.LogInformation("Starting project analysis for fileId: {fileId}", fileId);

            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            // 檢查是否已經有進度追蹤，避免重複初始化
            if (_analysisProgressCache.TryGetValue(fileId, out var existingProgress) && existingProgress.Status == "InProgress")
            {
                _logger.LogWarning("Analysis already in progress for fileId: {fileId}. Skipping duplicate request.", fileId);
                return string.Empty; // 或返回適當的狀態
            }

            // 🔐 使用安全的路徑組合
            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                throw new ArgumentException($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            // 讀取 Huggingface 配置（如果存在）
            string? huggingfaceModelId = null;
            string? huggingfaceApiKey = null;
            string manifestFolder = safePathResult.SafePath!;
            string huggingfaceConfigPath = Path.Combine(manifestFolder, "huggingface-config.json");
            
            if (File.Exists(huggingfaceConfigPath))
            {
                try
                {
                    string huggingfaceConfigContent = await File.ReadAllTextAsync(huggingfaceConfigPath);
                    var huggingfaceConfig = JsonSerializer.Deserialize<JsonElement>(huggingfaceConfigContent);
                    
                    if (huggingfaceConfig.TryGetProperty("Model", out var modelElement))
                    {
                        huggingfaceModelId = modelElement.GetString();
                    }
                    if (huggingfaceConfig.TryGetProperty("ApiKey", out var apiKeyElement))
                    {
                        huggingfaceApiKey = apiKeyElement.GetString();
                    }
                    
                    if (!string.IsNullOrEmpty(huggingfaceModelId) && !string.IsNullOrEmpty(huggingfaceApiKey))
                    {
                        _logger.LogInformation("Using Huggingface model: {model} for analysis", huggingfaceModelId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error reading Huggingface config for fileId: {fileId}", fileId);
                }
            }

            // 初始化進度追蹤
            var analysisProgress = new AnalysisProgress
            {
                FileId = fileId,
                Status = "InProgress",
                StartTime = DateTime.Now,
                CurrentFile = "準備分析...",
                TotalFiles = 0,
                CompletedFiles = 0,
                FailedFiles = 0
            };
            _analysisProgressCache[fileId] = analysisProgress;

            try
            {
                var analysisSettings = _configuration.GetSection("AnalysisSettings");
                var maxConcurrentRequests = analysisSettings.GetValue<int>("MaxConcurrentRequests");

                var promptCache = await LoadPromptsAsync();

                // 🔐 使用安全的路徑取得方法
                string safeManifestFolder = GetSafeManifestPath(fileId);
                string manifestPath = Path.Combine(safeManifestFolder, "manifest.json");
                if (!File.Exists(manifestPath))
                {
                    throw new FileNotFoundException($"Manifest file not found at {manifestPath}.");
                }

                string manifestContent = await File.ReadAllTextAsync(manifestPath);
                var manifest = JsonSerializer.Deserialize<ProjectManifest>(manifestContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (manifest == null || manifest.DirectoryTree == null)
                {
                    throw new InvalidOperationException("Failed to deserialize manifest or manifest is empty.");
                }

                // 🔐 由於安全性考量，FullPath 未序列化到 manifest.json
                // 這裡需要根據目錄結構重建 FullPath
                string extractedPath = GetSafeUploadPath(fileId, "extracted");
                RebuildFullPaths(manifest.DirectoryTree, extractedPath);

                List<string> allFilePaths = GetAllFilePaths(manifest.DirectoryTree);
                var filesToAnalyze = allFilePaths.Where(fp => _fileFilterService.ShouldIncludeFile(fp)).ToList();
                _logger.LogInformation("Found {TotalFiles} total files, {FilesToAnalyze} files will be analyzed after filtering.", allFilePaths.Count, filesToAnalyze.Count);

                // 更新總檔案數
                analysisProgress.TotalFiles = filesToAnalyze.Count;
                analysisProgress.UpdateProgress();

                if (filesToAnalyze.Count == 0)
                {
                    _logger.LogWarning("No relevant files found for analysis in project.");
                    analysisProgress.Status = "Completed";
                    analysisProgress.EndTime = DateTime.Now;
                    analysisProgress.ProgressPercentage = 100;
                    
                    // 即使沒有檔案，也要回傳空的系統設計文件和空的分析結果
                    string emptySystemDesignDocument = "# 系統設計文件\n\n沒有找到可分析的相關檔案。";
                    string emptyOutputFolder = GetSafeManifestPath(fileId);
                    Directory.CreateDirectory(emptyOutputFolder);
                    string emptySystemDesignDocumentPath = Path.Combine(emptyOutputFolder, "system_design_document.md");
                    await File.WriteAllTextAsync(emptySystemDesignDocumentPath, emptySystemDesignDocument);
                    
                    // 建立空的 analysis_results.json，避免後續 API 呼叫 404
                    string emptyAnalysisResultsPath = Path.Combine(emptyOutputFolder, "analysis_results.json");
                    await File.WriteAllTextAsync(emptyAnalysisResultsPath, "[]");
                    
                    return emptySystemDesignDocument;
                }

                // 🔐 使用安全的路徑取得方法
                string projectRootPath = GetSafeUploadPath(fileId, "extracted");
                var semaphore = new SemaphoreSlim(maxConcurrentRequests);

                // 改為逐個分析檔案，而不是並行分析
                var allAnalysisResults = new List<FileAnalysisResult>();
                
                for (int i = 0; i < filesToAnalyze.Count; i++)
                {
                    string filePath = filesToAnalyze[i];
                    analysisProgress.CurrentFile = filePath;
                    
                    try
                    {
                        // ⚠️ 暫時強制使用動態 LLM 配置,不使用舊的 huggingface config
                        var result = await AnalyzeFileAsync(filePath, projectRootPath, promptCache, semaphore, analysisProgress, null, null);
                        if (result != null)
                        {
                            allAnalysisResults.Add(result);
                            if (string.IsNullOrEmpty(result.ErrorMessage))
                            {
                                analysisProgress.CompletedFiles++;
                            }
                            else
                            {
                                analysisProgress.FailedFiles++;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error analyzing file {FilePath}", filePath);
                        analysisProgress.FailedFiles++;
                    }
                    
                    analysisProgress.UpdateProgress();
                    _logger.LogInformation("Progress: {Completed}/{Total} files analyzed ({Percentage:F1}%)", 
                        analysisProgress.CompletedFiles + analysisProgress.FailedFiles, 
                        analysisProgress.TotalFiles, 
                        analysisProgress.ProgressPercentage);
                }

                var successfulResults = allAnalysisResults.Where(r => r != null && string.IsNullOrEmpty(r.ErrorMessage)).ToList();
                var failedResults = allAnalysisResults.Where(r => r != null && !string.IsNullOrEmpty(r.ErrorMessage)).ToList();

                int successCount = successfulResults.Count;
                int errorCount = failedResults.Count;
                int skippedCount = allAnalysisResults.Count - (successCount + errorCount);

                // 🔐 使用安全的路徑取得方法
                string outputFolder = GetSafeManifestPath(fileId);
                Directory.CreateDirectory(outputFolder);
                string analysisResultsPath = Path.Combine(outputFolder, "analysis_results.json");

                var serializerOptions = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                };
                string jsonOutput = JsonSerializer.Serialize(allAnalysisResults.Where(r => r != null), serializerOptions);
                await File.WriteAllTextAsync(analysisResultsPath, jsonOutput);

                // Generate and save System Design Document
                analysisProgress.CurrentFile = "產生系統設計文件...";
                string systemDesignDocument = await _systemDesignDocumentService.GenerateSystemDesignDocument(successfulResults);
                string systemDesignDocumentPath = Path.Combine(outputFolder, "system_design_document.md");
                await File.WriteAllTextAsync(systemDesignDocumentPath, systemDesignDocument);

                // 完成分析
                analysisProgress.Status = "Completed";
                analysisProgress.EndTime = DateTime.Now;
                analysisProgress.CurrentFile = "分析完成";
                analysisProgress.ProgressPercentage = 100;

                stopwatch.Stop();
                
                // 計算總用時
                var totalElapsedTime = stopwatch.Elapsed;
                
                // 記錄詳細的分析總結，包含 token 使用量
                _logger.LogInformation(
                    "🎉 === 程式碼分析完成總結 === \n" +
                    "📂 檔案 ID: {FileId} \n" +
                    "⏱️ 總用時: {TotalMinutes:F1} 分鐘 ({TotalSeconds:F1} 秒) \n" +
                    "📊 檔案統計: 成功 {SuccessCount} | 錯誤 {ErrorCount} | 跳過 {SkippedCount} | 總計 {TotalAnalyzed} \n" +
                    "🔢 Token 統計: 輸入 {TotalInputTokens:N0} | 輸出 {TotalOutputTokens:N0} | 總計 {TotalTokensUsed:N0} \n" +
                    "📡 API 調用: {ApiCallCount} 次 \n" +
                    "💰 平均每次調用: {AvgTokensPerCall:F0} tokens",
                    fileId,
                    totalElapsedTime.TotalMinutes,
                    totalElapsedTime.TotalSeconds,
                    successCount,
                    errorCount,
                    skippedCount,
                    allAnalysisResults.Count,
                    analysisProgress.TotalInputTokens,
                    analysisProgress.TotalOutputTokens,
                    analysisProgress.TotalTokensUsed,
                    analysisProgress.ApiCallCount,
                    analysisProgress.ApiCallCount > 0 ? (double)analysisProgress.TotalTokensUsed / analysisProgress.ApiCallCount : 0
                );

                // 回傳系統設計文件內容（這是前端期望的）
                return systemDesignDocument;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during project analysis for fileId: {fileId}", fileId);
                analysisProgress.Status = "Failed";
                analysisProgress.ErrorMessage = "分析失敗";
                analysisProgress.EndTime = DateTime.Now;
                throw;
            }
        }

        private async Task<Dictionary<string, string>> LoadPromptsAsync()
        {
            var promptCache = new Dictionary<string, string>();
            var promptFiles = new[] { "CSharpAnalysisPrompt.txt", "ConfigAnalysisPrompt.txt", "ViewAnalysisPrompt.txt", "DefaultAnalysisPrompt.txt", "JsonRetryAnalysisPrompt.txt" };
            string promptBasePath = _configuration["PromptSettings:BasePath"] ?? throw new InvalidOperationException("Prompt base path not found in configuration.");

            foreach (var promptFile in promptFiles)
            {
                try
                {
                    string promptTemplatePath = Path.Combine(promptBasePath, promptFile);
                    promptCache[promptFile] = await File.ReadAllTextAsync(promptTemplatePath);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load prompt template: {promptFile}", promptFile);
                }
            }
            return promptCache;
        }

        private async Task<FileAnalysisResult> AnalyzeFileAsync(string filePath, string projectRootPath, Dictionary<string, string> promptCache, SemaphoreSlim semaphore, AnalysisProgress analysisProgress, string? modelId = null, string? apiKey = null)
        {
            await semaphore.WaitAsync();
            string fileName = Path.GetRelativePath(projectRootPath, filePath);
            var startTime = DateTime.UtcNow;
            
            try
            {
                _logger.LogInformation($"開始分析檔案: {fileName}");
                
                string fileContent;
                try
                {
                    fileContent = await File.ReadAllTextAsync(filePath);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error reading file {filePath}. Skipping.", filePath);
                    return new FileAnalysisResult { FileName = fileName, ErrorMessage = "Error reading file." };
                }

                _logger.LogInformation($"分析檔案: {fileName} (大小: {fileContent.Length} 字元)");

                var analysisSettings = _configuration.GetSection("AnalysisSettings");
                var maxRetries = analysisSettings.GetValue<int>("MaxRetries");
                var initialDelay = analysisSettings.GetValue<int>("InitialRetryDelayMilliseconds");
                
                // 增加超時時間，確保有足夠時間完成完整分析
                var timeoutMinutes = 15; // 統一設定為 15 分鐘
                
                string? llmResponse = null;
                string? lastFaultyJson = null;
                string? lastErrorMessage = null;

                for (int attempt = 1; attempt <= maxRetries; attempt++)
                {
                    try
                    {
                        string userContent;
                        if (attempt == 1)
                        {
                            string fileExtension = Path.GetExtension(fileName).ToLowerInvariant();
                            string promptFileName = fileExtension switch
                            {
                                ".cs" => "CSharpAnalysisPrompt.txt",
                                ".json" => "ConfigAnalysisPrompt.txt",
                                ".csproj" => "ConfigAnalysisPrompt.txt",
                                ".cshtml" => "ViewAnalysisPrompt.txt",
                                _ => "DefaultAnalysisPrompt.txt"
                            };
                            string promptTemplate = promptCache[promptFileName];
                            
                            // 使用完整檔案內容，不進行任何截取
                            userContent = promptTemplate.Replace("{{FileName}}", fileName).Replace("{{Content}}", fileContent);
                        }
                        else
                        {
                            string retryPromptTemplate = promptCache["JsonRetryAnalysisPrompt.txt"];
                            userContent = retryPromptTemplate
                                .Replace("{{FileName}}", fileName)
                                .Replace("{{Content}}", fileContent) // 重試時也使用完整內容
                                .Replace("{{faultyJson}}", lastFaultyJson)
                                .Replace("{{errorMessage}}", lastErrorMessage)
                                .Replace("{{expectedSchema}}", GetExpectedSchema());
                        }

                        int tokenCount = _tokenizerService.GetTokenCountAsync(userContent);
                        
                        // 如果 token 超限，記錄警告但仍嘗試處理
                        if (tokenCount > _openAiService.MaxTokensPerPrompt)
                        {
                            _logger.LogWarning($"檔案 {fileName} Token 數量較高 ({tokenCount} > {_openAiService.MaxTokensPerPrompt})，但仍會嘗試完整分析");
                        }

                        // 使用更長的超時時間進行完整分析
                        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(timeoutMinutes));
                        
                        _logger.LogInformation($"開始 LLM 分析檔案: {fileName} (嘗試 {attempt}/{maxRetries})");
                        
                        // 判斷是否使用 Huggingface API
                        if (!string.IsNullOrEmpty(modelId) && !string.IsNullOrEmpty(apiKey))
                        {
                            _logger.LogInformation($"使用 Huggingface 模型: {modelId}");
                            llmResponse = await CallHuggingfaceApiAsync(userContent, apiKey, modelId);
                        }
                        else
                        {
                            llmResponse = await _openAiService.GetAnalysisAsync([userContent], modelId ?? "");
                        }

                        // 追蹤 token 使用量（如果使用 GPT OSS）
                        if (GptOssLLMClient.LastTokenUsage != null)
                        {
                            analysisProgress.AddTokenUsage(
                                GptOssLLMClient.LastTokenUsage.PromptTokens,
                                GptOssLLMClient.LastTokenUsage.CompletionTokens
                            );
                            
                            _logger.LogInformation($"檔案 {fileName} Token 使用: 輸入 {GptOssLLMClient.LastTokenUsage.PromptTokens}, 輸出 {GptOssLLMClient.LastTokenUsage.CompletionTokens}, 總計 {GptOssLLMClient.LastTokenUsage.TotalTokens}");
                            
                            // 清除已使用的 token 記錄
                            GptOssLLMClient.LastTokenUsage = null;
                        }

                        if (string.IsNullOrEmpty(llmResponse))
                        {
                            throw new InvalidOperationException("LLM returned an empty or null response.");
                        }

                        var cleanedJson = JsonCleanUpService.ExtractAndCleanJson(llmResponse);
                        
                        // 使用新的 JSON 修復工具
                        var repairedJson = CodeUpdateAIBackEnd.Utils.JsonRepairUtility.RepairJson(cleanedJson);
                        
                        // 使用更寬鬆的 JSON 反序列化選項
                        var jsonOptions = new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true,
                            AllowTrailingCommas = true,
                            ReadCommentHandling = JsonCommentHandling.Skip,
                            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
                            // 允許額外的屬性，不會因為多餘欄位而失敗
                            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Skip
                        };
                        
                        var result = JsonSerializer.Deserialize<FileAnalysisResult>(repairedJson, jsonOptions);

                        if (result != null)
                        {
                            result.FileName = fileName;
                            return result;
                        }
                        else
                        {
                            throw new JsonException("Deserialization resulted in a null object.");
                        }
                    }
                    catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is TaskCanceledException)
                    {
                        _logger.LogWarning(ex, "Analysis attempt {attempt} for {fileName} failed.", attempt, fileName);
                        
                        // 記錄失敗的 JSON 以便除錯
                        if (!string.IsNullOrEmpty(llmResponse))
                        {
                            var debugPath = Path.Combine(Path.GetTempPath(), $"failed_json_{DateTime.Now:yyyyMMdd_HHmmss}_{Path.GetFileNameWithoutExtension(fileName)}.json");
                            try
                            {
                                await File.WriteAllTextAsync(debugPath, llmResponse);
                                _logger.LogWarning($"Failed JSON saved to: {debugPath}");
                            }
                            catch { /* 忽略日誌寫入錯誤 */ }
                        }
                        
                        lastFaultyJson = llmResponse; // Store the faulty response for the next attempt
                        lastErrorMessage = "分析失敗";

                        if (attempt == maxRetries)
                        {
                            _logger.LogError(ex, "All {maxRetries} analysis attempts failed for {fileName}.", maxRetries, fileName);
                            return new FileAnalysisResult { FileName = fileName, ErrorMessage = $"Analysis failed after {maxRetries} attempts." };
                        }
                        await Task.Delay(initialDelay * (int)Math.Pow(2, attempt - 1));
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "An unexpected error occurred during analysis of {fileName}.", fileName);
                        return new FileAnalysisResult { FileName = fileName, ErrorMessage = "An unexpected error occurred." };
                    }
                }
                return new FileAnalysisResult { FileName = fileName, ErrorMessage = "Analysis failed after all retries." };
            }
            finally
            {
                semaphore.Release();
            }
        }

        private static string GetExpectedSchema()
        {
            var schema = new
            {
                FileName = "string",
                ArchitecturalRole = "string",
                ClassSummary = "string",
                ClassDependencies = new[]
                {
                    new { DependencyName = "string", Usage = "string" }
                },
                Methods = new[]
                {
                    new
                    {
                        MethodSignature = "string",
                        Summary = "string",
                        Parameters = new[]
                        {
                            new { Name = "string", Type = "string", Description = "string" }
                        },
                        ReturnValue = new { Type = "string", Description = "string" },
                        LogicSteps = new[] { "string" }
                    }
                },
                // 新增：支援 CSHTML 頁面功能分析
                PageFunctions = new[]
                {
                    new
                    {
                        FunctionName = "string",
                        Description = "string",
                        UIElements = new[]
                        {
                            new { ElementType = "string", ElementName = "string", Purpose = "string" }
                        },
                        UserActions = new[] { "string" }
                    }
                },
                DataDisplay = new[]
                {
                    new { DataType = "string", DisplayMethod = "string", InteractionLevel = "string" }
                },
                NavigationElements = new[]
                {
                    new { Type = "string", Description = "string" }
                },
                SystemFunctions = new[]
                {
                    new 
                    { 
                        FunctionId = "string", 
                        FunctionName = "string", 
                        Category = "string", 
                        Description = "string", 
                        BusinessValue = "string", 
                        UserRoles = new[] { "string" }, 
                        RelatedPages = new[] { "string" }, 
                        Priority = "string", 
                        ComplexityLevel = "string",
                        FrontendUI = "【必填】前端UI元件（需要的畫面元件，如：輸入框、按鈕、表格、下拉選單等）",
                        BackendLogic = "【必填】後端系統功能（API端點、服務方法、資料處理邏輯等）"
                    }
                },
                QualityAnalysis = new
                {
                    Readability = "string",
                    Maintainability = "string",
                    Security = "string",
                    BestPractices = "string"
                }
            };
            return JsonSerializer.Serialize(schema, new JsonSerializerOptions { WriteIndented = true });
        }

        private static List<string> GetAllFilePaths(DirectoryNode directoryNode)
        {
            var filePaths = new List<string>();
            foreach (var file in directoryNode.Files)
            {
                filePaths.Add(file.FullPath);
            }
            foreach (var subDir in directoryNode.SubDirectories)
            {
                filePaths.AddRange(GetAllFilePaths(subDir));
            }
            return filePaths;
        }

        /// <summary>
        /// 🔐 由於安全性考量，FullPath 使用 [JsonIgnore] 不會序列化到 manifest.json
        /// 此方法在反序列化後根據目錄結構重建 FullPath
        /// </summary>
        private static void RebuildFullPaths(DirectoryNode node, string currentPath)
        {
            // 設定當前目錄的 FullPath
            node.FullPath = currentPath;

            // 重建所有檔案的 FullPath
            foreach (var file in node.Files)
            {
                file.FullPath = Path.Combine(currentPath, file.Name);
            }

            // 遞迴處理子目錄
            foreach (var subDir in node.SubDirectories)
            {
                string subDirPath = Path.Combine(currentPath, subDir.Name);
                RebuildFullPaths(subDir, subDirPath);
            }
        }

        public async Task<IEnumerable<PackageInfo>> GetPackageAnalysisAsync(string fileId)
        {
            // 🔐 使用安全的路徑取得方法
            string manifestFolder = GetSafeManifestPath(fileId);
            string manifestPath = Path.Combine(manifestFolder, "manifest.json");

            if (!System.IO.File.Exists(manifestPath))
            {
                throw new FileNotFoundException("manifest.json not found.");
            }

            string manifestContent = await System.IO.File.ReadAllTextAsync(manifestPath);
            var projectManifest = JsonSerializer.Deserialize<ProjectManifest>(manifestContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidOperationException("Failed to deserialize manifest.");
            var packageInfos = await _openAiService.AnalyzePackageContentAsync(projectManifest.Projects);

            return packageInfos;
        }

        public async Task<(string WebConfigContent, string AppSettingsContent)> GetWebConfigAndConvertAsync(string fileId)
        {
            return await _projectUploadService.GetWebConfigAndConvertAsync(fileId);
        }

        public async Task<object> GetProjectRisksAsync(string fileId)
        {
            // 🔐 使用安全的路徑取得方法
            string extractedPath = GetSafeUploadPath(fileId, "extracted");
            if (!Directory.Exists(extractedPath))
            {
                throw new DirectoryNotFoundException($"Extracted project directory for fileId {fileId} not found.");
            }

            var result = await _dependencyRiskService.AnalyzeDependenciesAsync(extractedPath);
            return result;
        }

        private async Task AnalyzeFilesRecursively(DirectoryNode directoryNode, string projectRootPath, CancellationToken cancellationToken = default)
        {
            foreach (var fileNode in directoryNode.Files)
            {
                if (!_fileFilterService.ShouldIncludeFile(fileNode.FullPath))
                {
                    _logger.LogInformation($"Skipping file based on filter: {fileNode.FullPath}");
                    continue;
                }
            }

            foreach (var subDirectory in directoryNode.SubDirectories)
            {
                await AnalyzeFilesRecursively(subDirectory, projectRootPath, cancellationToken);
            }
        }

        public async Task<List<FileAnalysisResult>> GetAnalysisResultsAsync(string fileId)
        {
            // 🔐 使用安全的路徑取得方法
            string outputFolder = GetSafeManifestPath(fileId);
            string analysisResultsPath = Path.Combine(outputFolder, "analysis_results.json");

            if (!System.IO.File.Exists(analysisResultsPath))
            {
                // 🔐 安全修復：不洩漏實際路徑資訊
                throw new FileNotFoundException($"Analysis results for the specified project not found.");
            }

            string jsonContent = await System.IO.File.ReadAllTextAsync(analysisResultsPath);
            var results = JsonSerializer.Deserialize<List<FileAnalysisResult>>(jsonContent);

            return results ?? [];
        }

        /// <summary>
        /// 調用 Huggingface API 進行分析
        /// </summary>
        private async Task<string> CallHuggingfaceApiAsync(string prompt, string apiKey, string modelId)
        {
            _logger.LogInformation($"Calling Huggingface API with model: {modelId}");
            
            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(10); // 增加超時時間

            // 強化 Prompt，確保輸出完整 JSON
            var enhancedPrompt = $@"{prompt}

重要要求:
1. 請務必輸出完整且有效的 JSON 格式
2. 確保所有的括號、引號都正確閉合
3. 不要截斷輸出，必須完成完整的 JSON 結構
4. JSON 中的所有字串值都要使用雙引號
5. 數組和物件都要正確閉合
6. 不要在 JSON 前後添加任何說明文字，只輸出純 JSON

請現在開始輸出完整的 JSON:";

            // 增加 max_new_tokens 到 8192，確保有足夠空間生成完整 JSON
            var requestBody = new
            {
                inputs = enhancedPrompt,
                parameters = new
                {
                    max_new_tokens = 8192, // 大幅增加 token 限制
                    temperature = 0.3, // 降低溫度以獲得更確定性的輸出
                    return_full_text = false,
                    do_sample = true,
                    top_p = 0.9,
                    repetition_penalty = 1.1
                },
                options = new
                {
                    wait_for_model = true,
                    use_cache = false
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            
            // 使用 Huggingface Inference API 端點
            var apiUrl = $"https://api-inference.huggingface.co/models/{modelId}";
            // 🔐 安全性：不記錄完整 URL 和 request body
            _logger.LogInformation("Huggingface API 請求 - 模型: {ModelId}", modelId);
            _logger.LogDebug("📦 Request body 長度: {Length} 字元", json.Length);
            
            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            };

            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Add("User-Agent", "CodeUpdateAI/1.0");

            try
            {
                var response = await httpClient.SendAsync(request);
                var responseString = await response.Content.ReadAsStringAsync();

                // 如果收到 410 Gone，表示舊端點已棄用，給出明確提示
                if (response.StatusCode == System.Net.HttpStatusCode.Gone)
                {
                    // 🔐 安全性：不記錄回應內容
                    _logger.LogError("Huggingface Inference API endpoint is deprecated.");
                    throw new HttpRequestException(
                        $"❌ Huggingface 免費 Inference API 已不可用\n\n" +
                        $"原因: api-inference.huggingface.co 端點已被棄用\n\n" +
                        $"🔧 解決方案:\n" +
                        $"1. 升級到 Huggingface Pro 訂閱 (https://huggingface.co/pricing)\n" +
                        $"2. 使用本地 LLM (推薦 Ollama: https://ollama.com/)\n" +
                        $"3. 使用其他 API 服務 (OpenAI, Anthropic, 等)\n" +
                        $"4. 部署您自己的模型服務\n\n" +
                        $"目前 Huggingface 已停止提供免費的 Serverless Inference API。"
                    );
                }

                if (!response.IsSuccessStatusCode)
                {
                    // 🔐 安全性：不記錄回應內容
                    _logger.LogError("Huggingface API request failed. Status: {StatusCode}, Model: {ModelId}", response.StatusCode, modelId);
                    
                    // 檢查是否是模型載入中
                    if (responseString.Contains("loading", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new HttpRequestException($"模型 '{modelId}' 正在載入中，請稍後再試（通常需要 20-60 秒）");
                    }
                    
                    var errorMessage = response.StatusCode == System.Net.HttpStatusCode.NotFound
                        ? $"❌ 模型 '{modelId}' 無法使用。\n\n" +
                          $"可能原因：\n" +
                          $"1. 模型名稱錯誤\n" +
                          $"2. 模型不支援免費 Inference API\n" +
                          $"3. 需要付費訂閱或專業版 Token\n\n" +
                          $"🔧 建議解決方案：\n" +
                          $"• 使用確定免費的模型如: gpt2\n" +
                          $"• 或考慮使用 Huggingface Pro 訂閱\n" +
                          $"• 或改用其他 LLM 服務（如本地 Ollama）"
                        : response.StatusCode == System.Net.HttpStatusCode.Forbidden
                        ? $"❌ API Key 權限不足。\n\n請前往 https://huggingface.co/settings/tokens 檢查：\n" +
                          $"1. Token 是否有 'Make calls to the serverless Inference API' 權限\n" +
                          $"2. 是否為 Fine-grained token"
                        : $"Huggingface API 錯誤 {response.StatusCode}";
                    
                    throw new HttpRequestException(errorMessage);
                }

                // 🔐 安全性：不記錄 raw response
                _logger.LogInformation("✅ Huggingface API 回應成功 - 回應長度: {Length} characters", responseString.Length);

                // 解析各種可能的響應格式
                try
                {
                    var responseObject = JsonSerializer.Deserialize<JsonElement>(responseString);

                    // 格式 1: 數組格式 [{ "generated_text": "..." }]
                    if (responseObject.ValueKind == JsonValueKind.Array && responseObject.GetArrayLength() > 0)
                    {
                        var firstResult = responseObject[0];
                        if (firstResult.TryGetProperty("generated_text", out var generatedText))
                        {
                            var result = generatedText.GetString() ?? string.Empty;
                            _logger.LogInformation($"Extracted text from array format, length: {result.Length}");
                            
                            // 檢查是否完整
                            if (!IsCompleteJson(result))
                            {
                                _logger.LogWarning("⚠️ 檢測到 JSON 可能不完整，但將嘗試修復");
                            }
                            
                            return result;
                        }
                    }
                    
                    // 格式 2: 直接對象 { "generated_text": "..." }
                    if (responseObject.TryGetProperty("generated_text", out var directText))
                    {
                        var result = directText.GetString() ?? string.Empty;
                        _logger.LogInformation($"Extracted text from object format, length: {result.Length}");
                        
                        // 檢查是否完整
                        if (!IsCompleteJson(result))
                        {
                            _logger.LogWarning("⚠️ 檢測到 JSON 可能不完整，但將嘗試修復");
                        }
                        
                        return result;
                    }
                    
                    // 格式 3: Chat Completions 格式
                    if (responseObject.TryGetProperty("choices", out var choices) &&
                        choices.ValueKind == JsonValueKind.Array &&
                        choices.GetArrayLength() > 0 &&
                        choices[0].TryGetProperty("message", out var message) &&
                        message.TryGetProperty("content", out var contentProperty))
                    {
                        var result = contentProperty.GetString() ?? string.Empty;
                        _logger.LogInformation($"Extracted text from chat format, length: {result.Length}");
                        
                        // 檢查是否完整
                        if (!IsCompleteJson(result))
                        {
                            _logger.LogWarning("⚠️ 檢測到 JSON 可能不完整，但將嘗試修復");
                        }
                        
                        return result;
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning($"Failed to parse JSON response, treating as plain text: {ex.Message}");
                    // 如果不是 JSON，可能是純文本響應
                    if (!string.IsNullOrWhiteSpace(responseString))
                    {
                        return responseString;
                    }
                }

                // 🔐 安全性：不在例外中包含回應內容
                throw new InvalidOperationException("無法解析 Huggingface API 響應格式。");
            }
            catch (HttpRequestException)
            {
                throw; // 重新拋出已格式化的錯誤訊息
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Unexpected error calling Huggingface API with model: {modelId}");
                throw;
            }
        }

        /// <summary>
        /// 檢查 JSON 字串是否完整（簡單檢查括號是否平衡）
        /// </summary>
        private bool IsCompleteJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return false;

            int openBraces = 0;
            int closeBraces = 0;
            int openBrackets = 0;
            int closeBrackets = 0;
            bool inString = false;
            bool isEscaped = false;

            foreach (char c in json)
            {
                if (isEscaped)
                {
                    isEscaped = false;
                    continue;
                }

                if (c == '\\')
                {
                    isEscaped = true;
                    continue;
                }

                if (c == '"')
                {
                    inString = !inString;
                    continue;
                }

                if (!inString)
                {
                    if (c == '{') openBraces++;
                    else if (c == '}') closeBraces++;
                    else if (c == '[') openBrackets++;
                    else if (c == ']') closeBrackets++;
                }
            }

            // JSON 完整應該括號平衡
            return openBraces == closeBraces && openBrackets == closeBrackets && !inString;
        }

        public object GetAnalysisProgress(string fileId)
        {
            if (_analysisProgressCache.TryGetValue(fileId, out var progress))
            {
                return progress;
            }

            // 🔐 使用安全的路徑取得方法
            // 如果沒有進度記錄，檢查是否已經有分析結果
            string outputFolder = GetSafeManifestPath(fileId);
            string analysisResultsPath = Path.Combine(outputFolder, "analysis_results.json");

            if (System.IO.File.Exists(analysisResultsPath))
            {
                // 分析已完成
                return new AnalysisProgress
                {
                    FileId = fileId,
                    Status = "Completed",
                    ProgressPercentage = 100,
                    TotalFiles = 0,
                    CompletedFiles = 0,
                    CurrentFile = "",
                    EndTime = System.IO.File.GetLastWriteTime(analysisResultsPath)
                };
            }

            // 沒有開始分析
            return new AnalysisProgress
            {
                FileId = fileId,
                Status = "NotStarted",
                ProgressPercentage = 0,
                TotalFiles = 0,
                CompletedFiles = 0,
                CurrentFile = ""
            };
        }
    }
}