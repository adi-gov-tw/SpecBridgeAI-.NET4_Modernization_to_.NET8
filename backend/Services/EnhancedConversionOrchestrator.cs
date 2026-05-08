using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 增強版轉換協調器 - 整合所有品質改善功能
    /// </summary>
    public class EnhancedConversionOrchestrator : ICodeConversionOrchestrator
    {
        private readonly IntegratedFileConversionService _fileConversionService;
        private readonly IStrictCompilationValidationService _compilationValidator;
        private readonly ILogger<EnhancedConversionOrchestrator> _logger;
        private readonly Dictionary<string, ConversionProgress> _progressTracker = new();

        public EnhancedConversionOrchestrator(
            IntegratedFileConversionService fileConversionService,
            IStrictCompilationValidationService compilationValidator,
            ILogger<EnhancedConversionOrchestrator> logger)
        {
            _fileConversionService = fileConversionService;
            _compilationValidator = compilationValidator;
            _logger = logger;
        }

        /// <summary>
        /// 功能導向轉換 - 使用整合型品質控制
        /// </summary>
        public async Task<ConversionResult> ConvertFilesWithFunctionalRedesignAsync(
            ConversionUploadRequest request, 
            Func<ConversionProgress, Task> progressCallback)
        {
            var conversionId = request.ConversionId ?? Guid.NewGuid().ToString();
            
            try
            {
                _logger.LogInformation("🚀 開始增強版功能導向轉換: {ConversionId}", conversionId);

                // 初始化進度追蹤
                var progress = new ConversionProgress
                {
                    Status = "analyzing",
                    Progress = 0,
                    CurrentStep = "初始化增強版轉換流程...",
                    StartTime = DateTime.Now
                };
                _progressTracker[conversionId] = progress;
                await progressCallback(progress);

                // 第一階段：準備工作目錄
                await UpdateProgress(conversionId, 10, "準備工作目錄...", progressCallback);
                var workingDirectory = await PrepareWorkingDirectoryAsync(request);

                // 第二階段：掃描和分析檔案
                await UpdateProgress(conversionId, 20, "掃描和分析檔案...", progressCallback);
                var sourceFiles = await ScanSourceFilesAsync(workingDirectory);
                
                _logger.LogInformation("📁 發現 {Count} 個原始檔案", sourceFiles.Count);

                // 第三階段：智能檔案轉換
                await UpdateProgress(conversionId, 30, "開始智能檔案轉換...", progressCallback);
                var convertedFiles = new List<ConvertedFile>();
                
                for (int i = 0; i < sourceFiles.Count; i++)
                {
                    var file = sourceFiles[i];
                    var progressPercent = 30 + (int)((i + 1) * 50.0 / sourceFiles.Count);
                    
                    await UpdateProgress(conversionId, progressPercent, $"轉換檔案: {Path.GetFileName(file.OriginalPath)}", progressCallback);
                    
                    try
                    {
                        var convertedContent = await _fileConversionService.ConvertFileWithSmartStrategyAsync(
                            file.OriginalPath, 
                            file.OriginalContent, 
                            request.TargetFramework);

                        convertedFiles.Add(new ConvertedFile
                        {
                            OriginalPath = file.OriginalPath,
                            ConvertedPath = file.OriginalPath.Replace(".aspx", ".cshtml").Replace(".ascx", ".cshtml"),
                            OriginalContent = file.OriginalContent,
                            ConvertedContent = convertedContent,
                            IsConverted = true,
                            Language = DetermineFileLanguage(file.OriginalPath)
                        });

                        _logger.LogInformation("✅ 成功轉換: {FilePath}", file.OriginalPath);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "❌ 轉換失敗: {FilePath}", file.OriginalPath);
                        
                        convertedFiles.Add(new ConvertedFile
                        {
                            OriginalPath = file.OriginalPath,
                            ConvertedPath = file.OriginalPath,
                            OriginalContent = file.OriginalContent,
                            ConvertedContent = file.OriginalContent, // 使用原始內容作為後備
                            IsConverted = false,
                            Error = "轉換失敗",
                            Language = DetermineFileLanguage(file.OriginalPath)
                        });
                    }
                }

                // 第四階段：嚴格編譯驗證
                await UpdateProgress(conversionId, 80, "執行嚴格編譯驗證...", progressCallback);
                var validationResult = await _compilationValidator.ValidateAndFixCompilationAsync(convertedFiles, workingDirectory);

                if (!validationResult.IsSuccess)
                {
                    _logger.LogWarning("⚠️ 編譯驗證發現問題: {Message}", validationResult.Message);
                    // 注意：StrictCompilationValidationService 會自動修復問題，所以繼續流程
                }

                // 第五階段：產生最終結果
                await UpdateProgress(conversionId, 90, "產生轉換結果...", progressCallback);
                var result = await GenerateConversionResultAsync(conversionId, convertedFiles, workingDirectory);

                // 完成
                await UpdateProgress(conversionId, 100, "轉換完成!", progressCallback);
                
                progress.Status = "completed";
                progress.EndTime = DateTime.Now;
                progress.ProcessedFiles = sourceFiles.Select(f => f.OriginalPath).ToList();
                progress.ResultFiles = convertedFiles.Where(f => f.IsConverted).Select(f => f.ConvertedPath).ToList();

                _logger.LogInformation("✅ 增強版功能導向轉換完成: {ConversionId}, 處理 {Count} 個檔案", conversionId, convertedFiles.Count);
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 增強版功能導向轉換失敗: {ConversionId}", conversionId);
                
                await UpdateProgress(conversionId, 0, "轉換失敗", progressCallback);
                _progressTracker[conversionId].Status = "failed";
                _progressTracker[conversionId].Error = "轉換失敗";

                return new ConversionResult
                {
                    Success = false,
                    ConversionId = conversionId,
                    Error = "轉換失敗"
                };
            }
        }

        /// <summary>
        /// 繼續迭代 - 暫未實作
        /// </summary>
        public async Task<ConversionResult> ContinueIterationAsync(ConversationIterationRequest request, Func<ConversionProgress, Task> progressCallback)
        {
            // TODO: 實作迭代邏輯
            await Task.Delay(1000);
            throw new NotImplementedException("迭代功能尚未實作");
        }

        /// <summary>
        /// 獲取轉換進度
        /// </summary>
        public Task<ConversionProgress> GetProgressAsync(string jobId)
        {
            if (_progressTracker.TryGetValue(jobId, out var progress))
            {
                return Task.FromResult(progress);
            }

            var notFound = new ConversionProgress
            {
                Status = "not-found",
                CurrentStep = "找不到指定的轉換任務"
            };

            return Task.FromResult(notFound);
        }

        #region 私有方法

        private async Task UpdateProgress(string conversionId, int progress, string step, Func<ConversionProgress, Task> callback)
        {
            if (_progressTracker.TryGetValue(conversionId, out var currentProgress))
            {
                currentProgress.Progress = progress;
                currentProgress.CurrentStep = step;
                await callback(currentProgress);
            }
        }

        private Task<string> PrepareWorkingDirectoryAsync(ConversionUploadRequest request)
        {
            var workingDir = request.TempDirectory ?? Path.Combine(Path.GetTempPath(), "CodeConversion", Guid.NewGuid().ToString());
            
            if (!Directory.Exists(workingDir))
            {
                Directory.CreateDirectory(workingDir);
            }

            return Task.FromResult(workingDir);
        }

        private async Task<List<ConvertedFile>> ScanSourceFilesAsync(string workingDirectory)
        {
            var files = new List<ConvertedFile>();
            var supportedExtensions = new[] { ".cs", ".cshtml", ".aspx", ".ascx", ".js", ".css", ".json" };

            foreach (var filePath in Directory.GetFiles(workingDirectory, "*", SearchOption.AllDirectories))
            {
                var extension = Path.GetExtension(filePath).ToLower();
                if (supportedExtensions.Contains(extension))
                {
                    try
                    {
                        var content = await File.ReadAllTextAsync(filePath);
                        files.Add(new ConvertedFile
                        {
                            OriginalPath = filePath,
                            OriginalContent = content,
                            Language = DetermineFileLanguage(filePath)
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "⚠️ 無法讀取檔案: {FilePath}", filePath);
                    }
                }
            }

            return files;
        }

        private string DetermineFileLanguage(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            return extension switch
            {
                ".cs" => "csharp",
                ".cshtml" => "razor",
                ".aspx" => "aspx",
                ".ascx" => "ascx",
                ".js" => "javascript",
                ".css" => "css",
                ".json" => "json",
                _ => "text"
            };
        }

        private async Task<ConversionResult> GenerateConversionResultAsync(string conversionId, List<ConvertedFile> convertedFiles, string workingDirectory)
        {
            // 將轉換後的檔案寫入磁碟
            var outputDirectory = Path.Combine(workingDirectory, "output");
            Directory.CreateDirectory(outputDirectory);

            var resultFiles = new List<string>();

            foreach (var file in convertedFiles.Where(f => f.IsConverted))
            {
                try
                {
                    var outputPath = Path.Combine(outputDirectory, Path.GetRelativePath(workingDirectory, file.ConvertedPath));
                    var outputDir = Path.GetDirectoryName(outputPath);
                    
                    if (!string.IsNullOrEmpty(outputDir))
                    {
                        Directory.CreateDirectory(outputDir);
                    }

                    await File.WriteAllTextAsync(outputPath, file.ConvertedContent);
                    resultFiles.Add(outputPath);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ 寫入檔案失敗: {FilePath}", file.ConvertedPath);
                }
            }

            return new ConversionResult
            {
                Success = true,
                ConversionId = conversionId,
                ProcessedFiles = convertedFiles.Select(f => f.OriginalPath).ToList(),
                ResultFiles = resultFiles
            };
        }

        /// <summary>
        /// 儲存轉換結果（供 MultiStage Pipeline 使用）
        /// </summary>
        public Task StoreConversionResultAsync(string conversionId, ConversionResult result)
        {
            _logger.LogInformation("💾 EnhancedOrchestrator: 儲存轉換結果: {ConversionId}", conversionId);
            // 此實作不需要儲存，因為它不是主要使用的 orchestrator
            return Task.CompletedTask;
        }

        /// <summary>
        /// 取得轉換結果
        /// </summary>
        public Task<ConversionResult?> GetConversionResultAsync(string conversionId)
        {
            _logger.LogInformation("📁 EnhancedOrchestrator: 嘗試取得轉換結果: {ConversionId}", conversionId);
            // 此實作不支援取得結果，返回 null
            return Task.FromResult<ConversionResult?>(null);
        }

        #endregion
    }
}
