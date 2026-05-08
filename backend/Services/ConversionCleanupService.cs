using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 清理取消或失敗的轉換任務資源
    /// 
    /// 功能概述：
    /// - 刪除臨時工作目錄和檔案
    /// - 清理上傳的臨時檔案
    /// - 釋放系統資源
    /// 
    /// 使用場景：
    /// - 轉換任務被取消
    /// - 轉換任務失敗
    /// - 系統定期清理過期資源
    /// </summary>
    public class ConversionCleanupService
    {
        private readonly ILogger<ConversionCleanupService> _logger;
        private readonly PathSecurityService _pathSecurityService;

        public ConversionCleanupService(
            ILogger<ConversionCleanupService> logger,
            PathSecurityService pathSecurityService)
        {
            _logger = logger;
            _pathSecurityService = pathSecurityService;
        }

        /// <summary>
        /// 🔐 驗證並取得安全的目錄路徑（限定於系統臨時目錄）
        /// </summary>
        private (bool IsValid, string? SafePath, string? ErrorMessage) ValidateTempDirectoryPath(string baseTempPath, string subPath)
        {
            // 驗證 subPath（通常是 conversionId）
            var subPathValidation = _pathSecurityService.ValidateFileName(subPath);
            if (!subPathValidation.IsValid)
            {
                return (false, null, subPathValidation.ErrorMessage);
            }

            // 組合路徑並驗證
            var combinedPath = Path.Combine(baseTempPath, subPathValidation.SanitizedValue!);
            var fullPath = Path.GetFullPath(combinedPath);

            // 確保路徑在預期的臨時目錄內
            var expectedBase = Path.GetFullPath(baseTempPath);
            if (!fullPath.StartsWith(expectedBase, StringComparison.OrdinalIgnoreCase))
            {
                return (false, null, "路徑遍歷攻擊被阻止");
            }

            return (true, fullPath, null);
        }

        /// <summary>
        /// 🔐 驗證工作目錄路徑的安全性
        /// </summary>
        private (bool IsValid, string? SafePath, string? ErrorMessage) ValidateWorkingDirectoryPath(string workingDirectory)
        {
            var pathValidation = _pathSecurityService.ValidatePath(workingDirectory);
            if (!pathValidation.IsValid)
            {
                return (false, null, pathValidation.ErrorMessage);
            }

            return (true, pathValidation.NormalizedPath, null);
        }

        /// <summary>
        /// 清理取消的轉換任務資源
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        /// <param name="workingDirectory">工作目錄路徑（可選）</param>
        public async Task CleanupCancelledConversionAsync(string conversionId, string? workingDirectory = null)
        {
            _logger.LogInformation("🧹 開始清理取消的轉換任務: {ConversionId}", conversionId);
            
            // 🔐 驗證 conversionId
            var conversionIdValidation = _pathSecurityService.ValidateFileName(conversionId);
            if (!conversionIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (CleanupCancelledConversionAsync): {Error}, conversionId: {ConversionId}", 
                    conversionIdValidation.ErrorMessage, conversionId);
                return;
            }
            var safeConversionId = conversionIdValidation.SanitizedValue!;

            try
            {
                var cleanedItems = new List<string>();

                // 1. 刪除臨時工作目錄
                if (!string.IsNullOrEmpty(workingDirectory))
                {
                    // 🔐 驗證工作目錄路徑
                    var workingDirValidation = ValidateWorkingDirectoryPath(workingDirectory);
                    if (workingDirValidation.IsValid && Directory.Exists(workingDirValidation.SafePath))
                    {
                        try
                        {
                            Directory.Delete(workingDirValidation.SafePath!, recursive: true);
                            cleanedItems.Add($"工作目錄: {workingDirValidation.SafePath}");
                            _logger.LogInformation("已刪除工作目錄: {Directory}", workingDirValidation.SafePath);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "刪除工作目錄失敗: {Directory}", workingDirValidation.SafePath);
                        }
                    }
                    else if (!workingDirValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 工作目錄路徑驗證失敗: {Error}, 路徑: {Path}", 
                            workingDirValidation.ErrorMessage, workingDirectory);
                    }
                }
                
                // 2. 清理臨時上傳檔案
                var uploadBasePath = Path.Combine(Path.GetTempPath(), "uploads");
                var uploadPathValidation = ValidateTempDirectoryPath(uploadBasePath, safeConversionId);
                if (uploadPathValidation.IsValid && Directory.Exists(uploadPathValidation.SafePath))
                {
                    try
                    {
                        Directory.Delete(uploadPathValidation.SafePath!, recursive: true);
                        cleanedItems.Add($"上傳臨時目錄: {uploadPathValidation.SafePath}");
                        _logger.LogInformation("已刪除上傳臨時目錄: {Directory}", uploadPathValidation.SafePath);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "刪除上傳臨時目錄失敗: {Directory}", uploadPathValidation.SafePath);
                    }
                }

                // 3. 清理轉換輸出臨時目錄
                var outputBasePath = Path.Combine(Path.GetTempPath(), "conversion-output");
                var outputPathValidation = ValidateTempDirectoryPath(outputBasePath, safeConversionId);
                if (outputPathValidation.IsValid && Directory.Exists(outputPathValidation.SafePath))
                {
                    try
                    {
                        Directory.Delete(outputPathValidation.SafePath!, recursive: true);
                        cleanedItems.Add($"輸出臨時目錄: {outputPathValidation.SafePath}");
                        _logger.LogInformation("已刪除輸出臨時目錄: {Directory}", outputPathValidation.SafePath);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "刪除輸出臨時目錄失敗: {Directory}", outputPathValidation.SafePath);
                    }
                }

                // 4. 清理測試驗證臨時目錄
                var testBasePath = Path.Combine(Path.GetTempPath(), "test-validation");
                var testPathValidation = ValidateTempDirectoryPath(testBasePath, safeConversionId);
                if (testPathValidation.IsValid && Directory.Exists(testPathValidation.SafePath))
                {
                    try
                    {
                        Directory.Delete(testPathValidation.SafePath!, recursive: true);
                        cleanedItems.Add($"測試驗證目錄: {testPathValidation.SafePath}");
                        _logger.LogInformation("已刪除測試驗證目錄: {Directory}", testPathValidation.SafePath);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "刪除測試驗證目錄失敗: {Directory}", testPathValidation.SafePath);
                    }
                }
                
                if (cleanedItems.Count > 0)
                {
                    _logger.LogInformation("✅ 清理完成: {ConversionId}, 已清理 {Count} 個項目", 
                        safeConversionId, cleanedItems.Count);
                }
                else
                {
                    _logger.LogInformation("ℹ️ 沒有需要清理的資源: {ConversionId}", safeConversionId);
                }

                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 清理轉換任務時發生錯誤: {ConversionId}", safeConversionId);
            }
        }

        /// <summary>
        /// 清理所有過期的轉換任務資源（定期清理任務使用）
        /// </summary>
        /// <param name="maxAge">資源最大年齡（超過此時間的資源將被清理）</param>
        public async Task CleanupExpiredResourcesAsync(TimeSpan maxAge)
        {
            _logger.LogInformation("🧹 開始清理過期資源，最大年齡: {MaxAge}", maxAge);
            
            try
            {
                var basePaths = new[]
                {
                    Path.Combine(Path.GetTempPath(), "uploads"),
                    Path.Combine(Path.GetTempPath(), "conversion-output"),
                    Path.Combine(Path.GetTempPath(), "test-validation")
                };

                var cleanedCount = 0;
                var cutoffTime = DateTime.UtcNow - maxAge;

                foreach (var basePath in basePaths)
                {
                    if (!Directory.Exists(basePath))
                        continue;

                    try
                    {
                        var directories = Directory.GetDirectories(basePath);
                        
                        foreach (var dir in directories)
                        {
                            try
                            {
                                var dirInfo = new DirectoryInfo(dir);
                                if (dirInfo.LastWriteTimeUtc < cutoffTime)
                                {
                                    Directory.Delete(dir, recursive: true);
                                    cleanedCount++;
                                    _logger.LogInformation("已清理過期目錄: {Directory}", dir);
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, "清理過期目錄失敗: {Directory}", dir);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "掃描目錄失敗: {BasePath}", basePath);
                    }
                }

                _logger.LogInformation("✅ 過期資源清理完成，已清理 {Count} 個目錄", cleanedCount);
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 清理過期資源時發生錯誤");
            }
        }

        /// <summary>
        /// 檢查並返回指定目錄的磁碟使用情況
        /// </summary>
        public long GetDirectorySizeInBytes(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
                return 0;

            try
            {
                var dirInfo = new DirectoryInfo(directoryPath);
                return dirInfo.EnumerateFiles("*", SearchOption.AllDirectories)
                    .Sum(file => file.Length);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "計算目錄大小失敗: {Directory}", directoryPath);
                return 0;
            }
        }
    }
}

