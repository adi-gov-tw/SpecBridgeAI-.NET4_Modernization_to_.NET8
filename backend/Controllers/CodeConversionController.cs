using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using CodeUpdateAIBackEnd.Hubs;
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Utils;
using System.IO.Compression;
using System.Net.Http.Headers;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 🚀 核心代碼轉換控制器
    /// 
    /// 功能概述：
    /// - 負責處理 .NET Framework 到 .NET 8 的代碼轉換
    /// - 支援多階段 AI Agent Pipeline 轉換流程
    /// - 提供轉換狀態查詢、結果下載、迭代修正等功能
    /// 
    /// 主要端點：
    /// - GET /api/code-conversion/status/{conversionId} - 查詢轉換狀態
    /// - GET /api/code-conversion/download/{conversionId} - 下載轉換結果（需 Session 驗證）
    /// - GET /api/code-conversion/direct-download/{conversionId} - 直接下載（繞過 Session 驗證）
    /// - POST /api/code-conversion/upload-functional - 功能導向轉換
    /// - POST /api/code-conversion/upload-functional-to-directory - 指定輸出目錄轉換
    /// - POST /api/code-conversion/create-download-from-directory - 手動創建下載
    /// - POST /api/code-conversion/iterate/{conversionId} - 迭代修正
    /// - GET /api/code-conversion/debug/stored-results - 調試端點
    /// 
    /// 依賴服務：
    /// - ICodeConversionService - 轉換服務
    /// - ICodeConversionOrchestrator - 轉換協調器
    /// - MultiStageConversionOrchestrator - 多階段轉換協調器
    /// - IProjectAnalysisService - 專案分析服務
    /// - IHubContext<ReportHub> - SignalR 即時通訊
    /// 
    /// 特色功能：
    /// - 支援背景處理的長時間轉換任務
    /// - 即時進度報告透過 SignalR
    /// - 支援指定輸出目錄的直接轉換
    /// - 提供手動修復下載問題的工具
    /// </summary>
    [ApiController]
    [Route("api/code-conversion")]
    public class CodeConversionController : ControllerBase
    {
        private readonly ICodeConversionService _codeConversionService;
        private readonly ICodeConversionOrchestrator _codeConversionOrchestrator;
        private readonly IHubContext<ReportHub> _hubContext;
        private readonly ILogger<CodeConversionController> _logger;
        private readonly MultiStageConversionOrchestrator _multiStageOrchestrator;
        private readonly IProjectAnalysisService _projectAnalysisService;
        private readonly CancellationTokenManager _cancellationTokenManager;
        private readonly ConversionCleanupService _cleanupService;
        private readonly ISystemFunctionListService _systemFunctionListService;
        private readonly DownloadTokenService _downloadTokenService;
        private readonly FileUploadSecurityService _fileUploadSecurityService;
        private readonly PathSecurityService _pathSecurityService;
        private readonly FileIdSecurityService _fileIdSecurityService;
        private readonly BrowserFingerprintService _browserFingerprintService;
        private readonly IIterationReportService _iterationReportService;

        public CodeConversionController(
            ICodeConversionService codeConversionService,
            ICodeConversionOrchestrator codeConversionOrchestrator,
            IHubContext<ReportHub> hubContext,
            ILogger<CodeConversionController> logger,
            MultiStageConversionOrchestrator multiStageOrchestrator,
            IProjectAnalysisService projectAnalysisService,
            CancellationTokenManager cancellationTokenManager,
            ConversionCleanupService cleanupService,
            ISystemFunctionListService systemFunctionListService,
            DownloadTokenService downloadTokenService,
            FileUploadSecurityService fileUploadSecurityService,
            PathSecurityService pathSecurityService,
            FileIdSecurityService fileIdSecurityService,
            BrowserFingerprintService browserFingerprintService,
            IIterationReportService iterationReportService)
        {
            _codeConversionService = codeConversionService;
            _codeConversionOrchestrator = codeConversionOrchestrator;
            _hubContext = hubContext;
            _logger = logger;
            _multiStageOrchestrator = multiStageOrchestrator;
            _projectAnalysisService = projectAnalysisService;
            _cancellationTokenManager = cancellationTokenManager;
            _cleanupService = cleanupService;
            _systemFunctionListService = systemFunctionListService;
            _downloadTokenService = downloadTokenService;
            _fileUploadSecurityService = fileUploadSecurityService;
            _pathSecurityService = pathSecurityService;
            _fileIdSecurityService = fileIdSecurityService;
            _browserFingerprintService = browserFingerprintService;
            _iterationReportService = iterationReportService;
        }

        // 刪除了標準映射轉換端點 - 只保留功能導向轉換

        [HttpGet("status/{conversionId}")]
        public async Task<IActionResult> GetConversionStatus(string conversionId)
        {
            try
            {
                // 🔐 提取 fileId 並驗證瀏覽器指紋
                var fileId = ExtractFileIdFromConversionId(conversionId);
                if (!string.IsNullOrEmpty(fileId))
                {
                    var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                    if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                    {
                        _logger.LogWarning("🔐 ConversionId 存取被拒絕 (瀏覽器指紋不匹配): {ConversionId}", conversionId);
                        return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                    }
                }

                var status = await _codeConversionService.GetConversionStatusAsync(conversionId);
                if (status == null)
                {
                    return NotFound("找不到指定的轉換任務");
                }
                return Ok(status);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "取得轉換狀態時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "取得狀態失敗");
            }
        }

        /// <summary>
        /// 取消正在進行的轉換任務
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        /// <returns>取消結果</returns>
        [HttpPost("cancel/{conversionId}")]
        public async Task<IActionResult> CancelConversion(string conversionId)
        {
            try
            {
                _logger.LogInformation("🛑 收到取消請求: {ConversionId}", conversionId);
                
                // 🔐 提取 fileId 並驗證瀏覽器指紋
                var fileId = ExtractFileIdFromConversionId(conversionId);
                if (!string.IsNullOrEmpty(fileId))
                {
                    var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                    if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                    {
                        _logger.LogWarning("🔐 ConversionId 存取被拒絕 (瀏覽器指紋不匹配): {ConversionId}", conversionId);
                        return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                    }
                }
                
                // 觸發取消令牌
                var cancelled = _cancellationTokenManager.CancelConversion(conversionId);
                
                if (!cancelled)
                {
                    _logger.LogWarning("⚠️ 找不到指定的轉換任務或任務已完成: {ConversionId}", conversionId);
                    return NotFound(new { message = "找不到指定的轉換任務或任務已完成" });
                }
                
                // 通過 SignalR 通知前端
                await _hubContext.Clients.Group(conversionId).SendAsync("ConversionCancelled", new
                {
                    conversionId = conversionId,
                    message = "轉換已被使用者取消",
                    timestamp = DateTime.UtcNow
                });
                
                _logger.LogInformation("✅ 轉換已取消: {ConversionId}", conversionId);
                
                return Ok(new { 
                    success = true, 
                    message = "轉換任務已取消",
                    conversionId = conversionId 
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 取消轉換時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, new { message = "取消失敗", error = "系統處理請求時發生錯誤" });
            }
        }

        [HttpGet("download/{conversionId}")]
        public async Task<IActionResult> DownloadConvertedFiles(string conversionId, [FromQuery] string? token = null)
        {
            try
            {
                _logger.LogInformation("🔽 收到下載請求: {ConversionId}", conversionId);
                
                // 🔐 驗證 conversionId 格式（防止路徑遍歷）
                // 注意：迭代 ID 格式較長 (multistage_{uuid}_timestamp_iter_timestamp)，需要 128 字元
                if (string.IsNullOrWhiteSpace(conversionId) || 
                    conversionId.Contains("..") || 
                    conversionId.Contains("/") || 
                    conversionId.Contains("\\") ||
                    conversionId.Length > 128)
                {
                    _logger.LogWarning("🔐 無效的 ConversionId 格式: {ConversionId}", conversionId);
                    return BadRequest("無效的下載識別碼");
                }

                // 🔐 強制 FileId 存取權限驗證（REVOKED 狀態檢查 + 會話/用戶綁定驗證）
                var sessionId = HttpContext.Session?.Id;
                var fileIdValidation = _fileIdSecurityService.ValidateAccess(conversionId, sessionId);
                if (!fileIdValidation.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取權限驗證失敗: {ConversionId}, 原因: {Reason}", 
                        conversionId, fileIdValidation.ErrorMessage);
                    // 返回 403 Forbidden 或 404 Not Found
                    if (fileIdValidation.ErrorMessage?.Contains("撤銷") == true)
                    {
                        return StatusCode(403, new { error = fileIdValidation.ErrorMessage });
                    }
                    return NotFound(new { error = fileIdValidation.ErrorMessage ?? "存取權限驗證失敗" });
                }

                // 🔐 如果提供了令牌，驗證一次性下載令牌
                if (!string.IsNullOrWhiteSpace(token))
                {
                    var tokenValidation = _downloadTokenService.ValidateAndConsumeToken(token, conversionId);
                    if (!tokenValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 下載令牌驗證失敗: {ConversionId}, 原因: {Reason}", 
                            conversionId, tokenValidation.ErrorMessage);
                        return Unauthorized(tokenValidation.ErrorMessage);
                    }
                }
                
                var result = await _codeConversionService.GetConvertedFilesAsync(conversionId);
                if (result == null)
                {
                    _logger.LogWarning("❌ 找不到轉換結果: {ConversionId}", conversionId);
                    return NotFound("找不到轉換結果");
                }

                if (result.FileData == null || result.FileData.Length == 0)
                {
                    _logger.LogError("❌ 轉換結果沒有檔案資料: {ConversionId}", conversionId);
                    return StatusCode(500, "轉換結果沒有檔案資料");
                }

                _logger.LogInformation("✅ 準備下載檔案: {FileName}, 大小: {Size} bytes", 
                    result.FileName ?? "converted_files.zip", result.FileData.Length);

                var fileName = result.FileName ?? $"converted_dotnet8_{DateTime.Now:yyyy-MM-dd}.zip";
                return File(result.FileData, "application/zip", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "下載轉換檔案時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "下載檔案失敗");
            }
        }

        /// <summary>
        /// 🔐 生成一次性下載令牌
        /// </summary>
        [HttpPost("generate-download-token/{conversionId}")]
        public async Task<IActionResult> GenerateDownloadToken(string conversionId)
        {
            try
            {
                // 🔐 驗證 conversionId 格式
                // 注意：迭代 ID 格式較長，需要 128 字元
                if (string.IsNullOrWhiteSpace(conversionId) || 
                    conversionId.Contains("..") || 
                    conversionId.Contains("/") || 
                    conversionId.Contains("\\") ||
                    conversionId.Length > 128)
                {
                    return BadRequest("無效的轉換識別碼");
                }

                // 🔐 提取 fileId 並驗證瀏覽器指紋
                var fileId = ExtractFileIdFromConversionId(conversionId);
                if (!string.IsNullOrEmpty(fileId))
                {
                    var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                    if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                    {
                        _logger.LogWarning("🔐 ConversionId 存取被拒絕 (瀏覽器指紋不匹配): {ConversionId}", conversionId);
                        return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                    }
                }

                // 檢查轉換結果是否存在
                var status = await _codeConversionService.GetConversionStatusAsync(conversionId);
                if (status == null)
                {
                    return NotFound("找不到指定的轉換任務");
                }

                // 生成一次性下載令牌
                var token = _downloadTokenService.GenerateToken(conversionId);
                
                return Ok(new 
                { 
                    Token = token, 
                    ExpiresIn = "30 minutes",
                    DownloadUrl = $"/api/code-conversion/download/{conversionId}?token={token}"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "生成下載令牌時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "生成下載令牌失敗");
            }
        }

        /// <summary>
        /// � 直接下載 - 簡化的下載方式（仍需通過 FileId 安全驗證）
        /// 驗證 ConversionId 格式、FileId 有效性和 REVOKED 狀態
        /// </summary>
        [HttpGet("direct-download/{conversionId}")]
        public async Task<IActionResult> DirectDownloadConvertedFiles(string conversionId)
        {
            try
            {
                _logger.LogInformation("🔐 收到直接下載請求: {ConversionId}", conversionId);
                
                // 🔐 驗證 conversionId 格式（防止路徑遍歷）
                // 注意：迭代 ID 格式較長，需要 128 字元
                if (string.IsNullOrWhiteSpace(conversionId) || 
                    conversionId.Contains("..") || 
                    conversionId.Contains("/") || 
                    conversionId.Contains("\\") ||
                    conversionId.Length > 128)
                {
                    _logger.LogWarning("🔐 無效的 ConversionId 格式: {ConversionId}", conversionId);
                    return BadRequest("無效的下載識別碼");
                }

                // 🔐 提取 fileId 並驗證瀏覽器指紋
                var fileId = ExtractFileIdFromConversionId(conversionId);
                if (!string.IsNullOrEmpty(fileId))
                {
                    var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                    if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                    {
                        _logger.LogWarning("🔐 ConversionId 存取被拒絕 (瀏覽器指紋不匹配): {ConversionId}", conversionId);
                        return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                    }
                }

                var result = await _codeConversionService.GetConvertedFilesAsync(conversionId);
                if (result == null)
                {
                    _logger.LogWarning("❌ 找不到轉換結果: {ConversionId}", conversionId);
                    return NotFound("找不到轉換結果，請確認轉換 ID 是否正確");
                }

                if (result.FileData == null || result.FileData.Length == 0)
                {
                    _logger.LogError("❌ 轉換結果沒有檔案資料: {ConversionId}", conversionId);
                    return StatusCode(500, "轉換結果沒有檔案資料");
                }

                _logger.LogInformation("✅ 直接下載成功: {FileName}, 大小: {Size} bytes", 
                    result.FileName ?? "converted_files.zip", result.FileData.Length);

                var fileName = result.FileName ?? $"converted_dotnet8_{DateTime.Now:yyyy-MM-dd}.zip";
                return File(result.FileData, "application/zip", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "直接下載轉換檔案時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "下載檔案失敗");
            }
        }

        [HttpDelete("{conversionId}")]
        public async Task<IActionResult> DeleteConversion(string conversionId)
        {
            try
            {
                // 🔐 提取 fileId 並驗證瀏覽器指紋
                var fileId = ExtractFileIdFromConversionId(conversionId);
                if (!string.IsNullOrEmpty(fileId))
                {
                    var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                    if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                    {
                        _logger.LogWarning("🔐 ConversionId 存取被拒絕 (瀏覽器指紋不匹配): {ConversionId}", conversionId);
                        return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                    }
                }

                await _codeConversionService.DeleteConversionAsync(conversionId);
                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "刪除轉換任務時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "刪除失敗");
            }
        }

        /// <summary>
        ///  調試端點：檢查轉換結果存儲狀態
        /// </summary>
        [HttpGet("debug/stored-results")]
        public IActionResult GetStoredResults()
        {
            try
            {
                if (_codeConversionOrchestrator is IncrementalConversionOrchestrator orchestrator)
                {
                    // 使用反射獲取私有字段（僅用於調試）
                    var field = typeof(IncrementalConversionOrchestrator).GetField("_conversionResults", 
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    
                    if (field != null)
                    {
                        var results = field.GetValue(orchestrator) as System.Collections.Concurrent.ConcurrentDictionary<string, ConversionResult>;
                        
                        var summary = results?.Select(kvp => new
                        {
                            ConversionId = kvp.Key,
                            Success = kvp.Value.Success,
                            FileCount = kvp.Value.ResultFiles?.Count ?? 0,
                            HasFileData = kvp.Value.FileData != null && kvp.Value.FileData.Length > 0,
                            OutputDirectory = kvp.Value.OutputDirectory,
                            ProjectName = kvp.Value.ProjectName
                        }).ToList();
                        
                        return Ok(new { 
                            TotalResults = results?.Count ?? 0, 
                            Results = summary 
                        });
                    }
                }
                
                return Ok(new { Message = "無法獲取存儲結果（調試功能）" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取存儲結果時發生錯誤");
                return StatusCode(500, "調試功能失敗：內部錯誤");
            }
        }

        [HttpPost("iterate/{conversionId}")]
        public async Task<IActionResult> IterateConversion(string conversionId, [FromBody] ConversionIterateRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.UserMessage))
                {
                    return BadRequest("使用者訊息不能為空");
                }

                // 🔐 提取 fileId 並驗證瀏覽器指紋
                var fileId = ExtractFileIdFromConversionId(conversionId);
                if (!string.IsNullOrEmpty(fileId))
                {
                    var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                    if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                    {
                        _logger.LogWarning("🔐 ConversionId 存取被拒絕 (瀏覽器指紋不匹配): {ConversionId}", conversionId);
                        return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                    }
                }

                // 檢查原始轉換是否存在
                var status = await _codeConversionService.GetConversionStatusAsync(conversionId);
                if (status == null)
                {
                    return NotFound("找不到指定的轉換任務");
                }

                if (status.Status != "completed")
                {
                    return BadRequest("只能對已完成的轉換進行迭代修正");
                }

                // 生成新的迭代 ID
                var iterationId = $"{conversionId}_v{DateTime.Now:yyyyMMddHHmmss}";
                
                // 🔐 註冊迭代 ID 到 FileIdSecurityService，讓下載端點能夠驗證
                var sessionId = HttpContext.Session?.Id ?? "anonymous";
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                _fileIdSecurityService.RegisterFileId(iterationId, sessionId, browserFingerprint ?? "iteration");
                _logger.LogInformation("🔐 已註冊迭代 ID 到 FileIdSecurityService: {IterationId}", iterationId);
                
                // 在背景開始迭代修正過程
                _ = Task.Run(() => ProcessIterationAsync(conversionId, iterationId, request));

                return Ok(new { IterationId = iterationId, Message = "開始迭代修正", OriginalConversionId = conversionId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "開始迭代修正時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "迭代修正啟動失敗");
            }
        }

        [HttpGet("iteration/status/{iterationId}")]
        public async Task<IActionResult> GetIterationStatus(string iterationId)
        {
            try
            {
                var status = await _codeConversionService.GetConversionStatusAsync(iterationId);
                if (status == null)
                {
                    return NotFound("找不到指定的迭代任務");
                }
                return Ok(status);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "取得迭代狀態時發生錯誤: {IterationId}", iterationId);
                return StatusCode(500, "取得狀態失敗");
            }
        }

        /// <summary>
        /// 🔐 下載迭代修正後的檔案（需通過 FileId 安全驗證）
        /// </summary>
        [HttpGet("iteration/download/{iterationId}")]
        public async Task<IActionResult> DownloadIteratedFiles(string iterationId)
        {
            try
            {
                // 🔐 驗證 iterationId 格式（防止路徑遍歷）
                // 注意：迭代 ID 格式較長 (multistage_{uuid}_timestamp_iter_timestamp)，需要 128 字元
                if (string.IsNullOrWhiteSpace(iterationId) || 
                    iterationId.Contains("..") || 
                    iterationId.Contains("/") || 
                    iterationId.Contains("\\") ||
                    iterationId.Length > 128)
                {
                    _logger.LogWarning("🔐 無效的 IterationId 格式: {IterationId}", iterationId);
                    return BadRequest("無效的迭代識別碼");
                }

                // 🔐 驗證 FileId 存取權限（檢查 REVOKED 狀態和有效期）
                var sessionId = HttpContext.Session?.Id;
                var fileIdValidation = _fileIdSecurityService.ValidateAccess(iterationId, sessionId);
                if (!fileIdValidation.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取權限驗證失敗: {IterationId}, 原因: {Reason}", 
                        iterationId, fileIdValidation.ErrorMessage);
                    
                    if (fileIdValidation.ErrorMessage?.Contains("撤銷") == true)
                    {
                        return StatusCode(403, new { error = fileIdValidation.ErrorMessage });
                    }
                    return NotFound(new { error = fileIdValidation.ErrorMessage ?? "存取權限驗證失敗" });
                }

                var result = await _codeConversionService.GetConvertedFilesAsync(iterationId);
                if (result == null)
                {
                    return NotFound("找不到迭代結果");
                }

                return File(result.FileData, "application/zip", result.FileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "下載迭代檔案時發生錯誤: {IterationId}", iterationId);
                return StatusCode(500, "下載檔案失敗");
            }
        }

        /// <summary>
        /// 🆕 智能迭代修正 - 基於整合報告（資安問題、功能缺失、建置錯誤）執行修正
        /// </summary>
        [HttpPost("run-iteration")]
        public async Task<IActionResult> RunIterationFromReport([FromBody] Models.IterationRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.ConversionId))
                {
                    return BadRequest("ConversionId 不能為空");
                }

                // 🆕 記錄迭代次數
                _logger.LogInformation("🔄 收到智能迭代請求: {ConversionId}, 迭代次數: {IterationNumber}", 
                    request.ConversionId, request.IterationNumber);

                // 🔐 提取 fileId - 迭代請求跳過嚴格的瀏覽器指紋驗證
                // 原因：用戶已經在轉換頁面，且 conversionId 本身就是驗證憑證
                var fileId = ExtractFileIdFromConversionId(request.ConversionId);
                _logger.LogInformation("🔓 迭代請求 - FileId: {FileId}, ConversionId: {ConversionId}", 
                    fileId ?? "null", request.ConversionId);

                // 檢查原始轉換是否存在
                var status = await _codeConversionService.GetConversionStatusAsync(request.ConversionId);
                _logger.LogInformation("📊 轉換狀態查詢結果: ConversionId={ConversionId}, Status={Status}", 
                    request.ConversionId, status?.Status ?? "null");
                
                if (status == null)
                {
                    _logger.LogWarning("❌ 找不到轉換任務: {ConversionId}", request.ConversionId);
                    return NotFound("找不到指定的轉換任務");
                }

                // 🔧 修正：接受 "completed" 或 "Completed" 狀態（不區分大小寫）
                if (!status.Status.Equals("completed", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("❌ 轉換狀態不是 completed: {Status}", status.Status);
                    return BadRequest($"只能對已完成的轉換進行迭代修正 (目前狀態: {status.Status})");
                }

                // 生成新的迭代 ID
                var iterationId = $"{request.ConversionId}_iter_{DateTime.Now:yyyyMMddHHmmss}";

                // 🔐 註冊迭代 ID 到 FileIdSecurityService，讓下載端點能夠驗證
                var sessionId = HttpContext.Session?.Id ?? "anonymous";
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                _fileIdSecurityService.RegisterFileId(iterationId, sessionId, browserFingerprint ?? "iteration");
                _logger.LogInformation("🔐 已註冊迭代 ID 到 FileIdSecurityService: {IterationId}", iterationId);

                // 建構迭代訊息（基於整合報告）
                var iterationMessage = BuildIterationMessage(request);

                // 構造迭代請求 - 包含原始轉換 ID 和迭代次數
                var iterateRequest = new ConversionIterateRequest
                {
                    UserMessage = iterationMessage,
                    AdditionalRequirements = request.UserMessage,
                    OriginalConversionId = request.ConversionId,  // 🔄 傳遞原始轉換 ID
                    IterationNumber = request.IterationNumber > 0 ? request.IterationNumber : 1  // 🆕 傳遞迭代次數
                };
                
                _logger.LogInformation("📊 準備執行第 {IterationNumber} 次迭代", iterateRequest.IterationNumber);

                // 在背景開始迭代修正過程
                _ = Task.Run(() => ProcessIterationAsync(request.ConversionId, iterationId, iterateRequest));

                return Ok(new 
                { 
                    IterationId = iterationId, 
                    Message = $"智能迭代修正已啟動 (第 {iterateRequest.IterationNumber} 次)",
                    OriginalConversionId = request.ConversionId,
                    IterationScope = GetIterationScope(request),
                    IterationNumber = iterateRequest.IterationNumber  // 🆕 返回迭代次數
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "啟動智能迭代修正時發生錯誤: {ConversionId}", request.ConversionId);
                return StatusCode(500, "迭代修正啟動失敗");
            }
        }

        /// <summary>
        /// 建構迭代修正訊息
        /// </summary>
        private string BuildIterationMessage(Models.IterationRequest request)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# 程式碼迭代修正任務");
            sb.AppendLine();
            sb.AppendLine("請根據以下問題清單修正程式碼：");
            sb.AppendLine();

            var hasContent = false;

            // 建置錯誤（最高優先）
            if (!request.FixSecurityOnly && !request.FixFeaturesOnly && 
                request.Report?.BuildErrors?.Count > 0)
            {
                hasContent = true;
                sb.AppendLine("## 🚨 建置錯誤（必須優先修正）");
                sb.AppendLine();
                foreach (var error in request.Report.BuildErrors.Where(e => e.Severity == "error").Take(20))
                {
                    sb.AppendLine($"- **{error.ErrorCode}** 在 `{error.FilePath}` 第 {error.LineNumber} 行");
                    sb.AppendLine($"  錯誤訊息: {error.Message}");
                }
                sb.AppendLine();
            }

            // 資安問題
            if (!request.FixFeaturesOnly && !request.FixBuildErrorsOnly &&
                request.Report?.SecurityScanResult?.VulnerabilitiesRemaining > 0)
            {
                hasContent = true;
                sb.AppendLine("## 🔒 資安弱點");
                sb.AppendLine();
                foreach (var vuln in request.Report.SecurityScanResult.Vulnerabilities.Where(v => !v.IsFixed).Take(20))
                {
                    sb.AppendLine($"- **[{vuln.Severity}] {vuln.Name}** ({vuln.CweId ?? "N/A"})");
                    sb.AppendLine($"  檔案: `{vuln.FilePath}` 第 {vuln.LineNumber} 行");
                    sb.AppendLine($"  問題: {vuln.Description}");
                    sb.AppendLine($"  建議修正: {vuln.Recommendation}");
                    sb.AppendLine();
                }
            }

            // 功能缺失 - 🆕 使用白話文描述
            if (!request.FixSecurityOnly && !request.FixBuildErrorsOnly &&
                request.Report?.FeatureValidationResult != null)
            {
                var missingOrPartial = request.Report.FeatureValidationResult.Features
                    .Where(f => f.Status != Models.ImplementationStatus.Implemented)
                    .ToList();

                if (missingOrPartial.Count > 0)
                {
                    hasContent = true;
                    sb.AppendLine("## 📋 功能缺失");
                    sb.AppendLine();
                    sb.AppendLine("以下功能尚未完整實作，請在對應的 View 檔案中補齊：");
                    sb.AppendLine();
                    
                    foreach (var feature in missingOrPartial)
                    {
                        sb.AppendLine($"### {feature.ModuleName}（{feature.Status}）");
                        sb.AppendLine();
                        sb.AppendLine($"功能說明: {feature.Description}");
                        sb.AppendLine();
                        
                        // 🆕 使用白話文描述缺失的 UI 元素
                        var missingElements = feature.ExpectedUIElements?
                            .Where(e => !e.IsImplemented)
                            .ToList() ?? new List<Models.UIElementValidation>();
                        
                        if (missingElements.Count > 0)
                        {
                            sb.AppendLine("缺失的前端元素（需要在 View 中實作）：");
                            
                            // 按元素類型分組
                            var buttonElements = missingElements.Where(e => 
                                e.Name.StartsWith("btn", StringComparison.OrdinalIgnoreCase) || 
                                e.ElementType == "按鈕").ToList();
                            var inputElements = missingElements.Where(e => 
                                e.ElementType == "輸入欄位" || e.ElementType == "日期選擇器" || 
                                e.ElementType == "下拉選單").ToList();
                            var displayElements = missingElements.Where(e => 
                                e.ElementType == "顯示欄位" || e.ElementType == "功能項目").ToList();
                            var tableColumns = missingElements.Where(e => 
                                e.Name.EndsWith("Column", StringComparison.OrdinalIgnoreCase) || 
                                e.ElementType == "表格欄位").ToList();
                            
                            // 按鈕
                            if (buttonElements.Count > 0)
                            {
                                sb.AppendLine($"  - **按鈕**: {string.Join("、", buttonElements.Select(e => ConvertToFriendlyName(e.Name)))}");
                            }
                            
                            // 輸入欄位
                            if (inputElements.Count > 0)
                            {
                                sb.AppendLine($"  - **輸入欄位**: {string.Join("、", inputElements.Select(e => ConvertToFriendlyName(e.Name)))}");
                            }
                            
                            // 表格欄位（簡化顯示）
                            if (tableColumns.Count > 3)
                            {
                                sb.AppendLine($"  - **資料表格**: 缺少 {tableColumns.Count} 個欄位（請確認表格結構是否完整）");
                            }
                            else if (tableColumns.Count > 0)
                            {
                                sb.AppendLine($"  - **表格欄位**: {string.Join("、", tableColumns.Select(e => ConvertToFriendlyName(e.Name)))}");
                            }
                            
                            // 顯示元素
                            if (displayElements.Count > 0)
                            {
                                sb.AppendLine($"  - **顯示元素**: {string.Join("、", displayElements.Take(5).Select(e => ConvertToFriendlyName(e.Name)))}");
                                if (displayElements.Count > 5)
                                {
                                    sb.AppendLine($"    （還有 {displayElements.Count - 5} 個未列出）");
                                }
                            }
                        }
                        
                        // 相關檔案資訊
                        if (feature.Views?.Count > 0)
                        {
                            sb.AppendLine($"  - 相關 View 檔案: {string.Join(", ", feature.Views.Take(3))}");
                        }
                        
                        sb.AppendLine();
                    }
                }
            }

            if (!hasContent)
            {
                sb.AppendLine("沒有發現需要修正的問題。");
            }
            else
            {
                sb.AppendLine("## 修正要求");
                sb.AppendLine();
                sb.AppendLine("1. 優先修正建置錯誤，確保程式可以編譯");
                sb.AppendLine("2. 修正資安弱點，使用建議的安全程式碼");
                sb.AppendLine("3. 補齊缺失的 UI 元素（按鈕、輸入欄位、表格等）");
                sb.AppendLine("4. 確保修正後的程式碼符合 .NET 8 最佳實踐");
                sb.AppendLine("5. 所有 UI 元素必須有對應的 HTML 標籤和 asp-for 綁定");
            }

            return sb.ToString();
        }

        /// <summary>
        /// 🆕 將技術性元素名稱轉換為白話文描述
        /// </summary>
        private static string ConvertToFriendlyName(string technicalName)
        {
            // 常見按鈕
            var buttonMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "btnQuery", "查詢按鈕" },
                { "btnSearch", "搜尋按鈕" },
                { "btnClear", "清除按鈕" },
                { "btnExport", "匯出按鈕" },
                { "btnDownload", "下載按鈕" },
                { "btnSubmit", "送出按鈕" },
                { "btnSave", "儲存按鈕" },
                { "btnCancel", "取消按鈕" },
                { "btnElectronicSignFormSubmit", "電子簽到送出按鈕" },
                { "DownloadButton", "下載按鈕" },
            };
            
            if (buttonMappings.TryGetValue(technicalName, out var buttonName))
                return buttonName;

            // 常見欄位
            var fieldMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "BeginDate", "開始日期" },
                { "EndDate", "結束日期" },
                { "StartDate", "開始日期" },
                { "EmpID", "員工編號" },
                { "EmpName", "員工姓名" },
                { "SignDeptName", "簽到部門" },
                { "ClockInWayType", "簽到方式" },
                { "ClockInReasonType", "補卡原因" },
                { "ShowClock", "時間顯示" },
                { "searchkey", "搜尋關鍵字" },
                { "PasswordHint", "密碼提示" },
            };
            
            if (fieldMappings.TryGetValue(technicalName, out var fieldName))
                return fieldName;

            // 表格欄位簡化
            if (technicalName.EndsWith("Column"))
            {
                return technicalName.Replace("Column", "") + "欄位";
            }

            return technicalName;
        }

        /// <summary>
        /// 取得迭代範圍描述
        /// </summary>
        private string GetIterationScope(Models.IterationRequest request)
        {
            if (request.FixSecurityOnly) return "僅修正資安問題";
            if (request.FixFeaturesOnly) return "僅補齊功能缺失";
            if (request.FixBuildErrorsOnly) return "僅修正建置錯誤";
            return "完整迭代修正（資安+功能+建置）";
        }

        private async Task ProcessIterationAsync(string originalConversionId, string iterationId, ConversionIterateRequest request)
        {
            try
            {
                // 🆕 取得迭代次數
                var iterationNumber = request.IterationNumber > 0 ? request.IterationNumber : 1;
                _logger.LogInformation("🔄 開始第 {IterationNumber} 次迭代修正: {IterationId}", iterationNumber, iterationId);
                
                await _hubContext.Clients.Group(iterationId).SendAsync("ConversionProgress", new ConversionProgress
                {
                    Status = "analyzing",
                    Progress = 10,
                    CurrentStep = $"準備第 {iterationNumber} 次迭代修正...",
                    StartTime = DateTime.Now
                });

                // 🔄 先取得原始轉換結果，獲取 TaskPlan 供後續功能驗證使用
                TaskPlan? originalTaskPlan = null;
                var originalResult = await _codeConversionService.GetConvertedFilesAsync(originalConversionId);
                if (originalResult?.TaskPlan != null)
                {
                    originalTaskPlan = originalResult.TaskPlan;
                    _logger.LogInformation("📋 從原始轉換結果獲取 TaskPlan, 包含 {Count} 個模組", 
                        originalTaskPlan.Modules?.Count ?? 0);
                }

                // 基於原始轉換進行迭代修正 - 使用功能導向方式
                var conversationRequest = new ConversationIterationRequest
                {
                    OriginalConversionId = originalConversionId,  // 🔄 傳遞原始轉換 ID
                    IterationId = iterationId,  // 🔄 傳遞迭代 ID 用於儲存結果
                    UserMessage = request.UserMessage ?? "請修正程式碼問題",
                    ModificationInstructions = request.AdditionalRequirements ?? string.Empty,
                    PreviousErrors = request.PreviousErrors,
                    BuildOutput = request.BuildOutput,
                    SpecificFiles = request.SpecificFiles,
                    ConversationHistory = request.ConversationHistory,
                    IterationNumber = iterationNumber  // 🆕 傳遞迭代次數
                };
                
                await _codeConversionService.StartConversationIterationAsync(iterationId, conversationRequest, async (progress) =>
                {
                    await _hubContext.Clients.Group(iterationId).SendAsync("ConversionProgress", progress);
                });

                // 🔄 迭代完成後生成新的驗證報告（🆕 使用功能清單進行功能驗證）
                IterationReport? iterationReport = null;
                try
                {
                    // 嘗試取得轉換結果，以便重新生成報告
                    var result = await _codeConversionService.GetConvertedFilesAsync(iterationId);
                    if (result != null && !string.IsNullOrEmpty(result.OutputDirectory) && Directory.Exists(result.OutputDirectory))
                    {
                        _logger.LogInformation("📊 開始為迭代結果生成驗證報告: {IterationId}, 迭代次數: {IterationNumber}", 
                            iterationId, iterationNumber);
                        
                        // 🆕 從 originalConversionId 中提取 fileId
                        // 格式: multistage_{fileId}_{timestamp}
                        string? fileId = null;
                        if (!string.IsNullOrEmpty(originalConversionId) && originalConversionId.StartsWith("multistage_"))
                        {
                            var parts = originalConversionId.Split('_');
                            if (parts.Length >= 2)
                            {
                                fileId = parts[1];
                                _logger.LogInformation("📋 從 originalConversionId 提取 fileId: {FileId}", fileId);
                            }
                        }
                        
                        // 🆕 優先使用基於功能清單的驗證（傳遞迭代次數）
                        if (!string.IsNullOrEmpty(fileId))
                        {
                            iterationReport = await _iterationReportService.GenerateReportFromSystemFunctionsAsync(
                                iterationId,
                                result.OutputDirectory,
                                fileId,
                                null,  // buildErrors
                                iterationNumber  // 🆕 傳遞迭代次數
                            );
                            _logger.LogInformation("✅ 迭代報告生成完成 (基於功能清單), 迭代次數: {IterationNumber}, 需要迭代: {NeedsIteration}, 優先級: {Priority}",
                                iterationNumber, iterationReport.RequiresIteration, iterationReport.PriorityString);
                        }
                        else
                        {
                            // 回退到舊方法
                            iterationReport = await _iterationReportService.GenerateReportAsync(
                                iterationId,
                                result.OutputDirectory,
                                originalTaskPlan,
                                null  // buildErrors
                            );
                            _logger.LogInformation("✅ 迭代報告生成完成 (基於 TaskPlan), 需要迭代: {NeedsIteration}, 優先級: {Priority}",
                                iterationReport.RequiresIteration, iterationReport.PriorityString);
                        }
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ 無法取得迭代結果目錄，跳過報告生成");
                    }
                }
                catch (Exception reportEx)
                {
                    _logger.LogWarning(reportEx, "⚠️ 生成迭代報告時發生錯誤，繼續發送完成通知");
                }

                // 發送完成通知（包含報告）
                await _hubContext.Clients.Group(iterationId).SendAsync("ConversionCompleted", new 
                { 
                    ConversionId = iterationId,
                    Success = true,
                    Mode = "iteration",
                    IterationReport = iterationReport,
                    IterationNumber = iterationNumber  // 🆕 返回迭代次數
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "迭代修正過程發生錯誤: {IterationId}", iterationId);
                // 🔐 安全性修正：不向客戶端洩漏敏感的系統錯誤資訊
                await _hubContext.Clients.Group(iterationId).SendAsync("ConversionProgress", new ConversionProgress
                {
                    Status = "failed",
                    Progress = 0,
                    CurrentStep = "迭代修正失敗，請稍後重試",
                    Error = "處理過程中發生錯誤"
                });
            }
        }

        /// <summary>
        /// 🆕 功能導向轉換 - 上傳檔案並使用 Multi-Stage AI Agent Pipeline 進行高品質轉換
        /// ⭐ 現在使用 6 階段專業 Agent 協作: 架構師 → 分析師 → 設計師 → 程式設計師 → 測試工程師 → 打包
        /// </summary>
        [HttpPost("upload-functional")]
        public async Task<IActionResult> UploadFilesWithFunctionalRedesign([FromForm] ConversionUploadRequest request)
        {
            return await ProcessFunctionalConversion(request);
        }

        /// <summary>
        /// 🆕 功能導向轉換 - 支援指定輸出目錄
        /// ⭐ 直接輸出到指定目錄，不使用臨時目錄和下載機制
        /// </summary>
        [HttpPost("upload-functional-to-directory")]
        public async Task<IActionResult> UploadFilesWithFunctionalRedesignToDirectory([FromForm] ConversionUploadRequest request)
        {
            if (string.IsNullOrEmpty(request.OutputDirectory))
            {
                return BadRequest("必須指定 OutputDirectory 參數");
            }

            return await ProcessFunctionalConversion(request);
        }

        /// <summary>
        /// 🔧 手動創建轉換結果用於下載 - 從指定目錄重新構建
        /// </summary>
        [HttpPost("create-download-from-directory")]
        public async Task<IActionResult> CreateDownloadFromDirectory([FromBody] CreateDownloadRequest request)
        {
            try
            {
                // 🔐 Path Manipulation 防護：驗證輸出目錄路徑
                if (string.IsNullOrEmpty(request.OutputDirectory))
                {
                    return BadRequest("輸出目錄不可為空");
                }

                var pathValidation = _pathSecurityService.ValidatePath(request.OutputDirectory);
                if (!pathValidation.IsValid)
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: {Error}, 路徑: {Path}", 
                        pathValidation.ErrorMessage, request.OutputDirectory);
                    return BadRequest($"無效的目錄路徑: {pathValidation.ErrorMessage}");
                }

                var safeOutputDirectory = pathValidation.NormalizedPath!;
                
                if (!Directory.Exists(safeOutputDirectory))
                {
                    return BadRequest("指定的輸出目錄不存在");
                }

                _logger.LogInformation("🔧 從目錄創建下載: {OutputDirectory}", safeOutputDirectory);

                // 🔐 使用已驗證的安全路徑掃描目錄
                var allFiles = Directory.GetFiles(safeOutputDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(f => !Path.GetFileName(f).StartsWith(".") && !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                    .ToList();

                _logger.LogInformation("📁 找到 {Count} 個檔案", allFiles.Count);

                // 創建轉換結果
                var conversionResult = new ConversionResult
                {
                    Success = true,
                    ConversionId = request.ConversionId ?? Guid.NewGuid().ToString(),
                    ProjectName = Path.GetFileName(safeOutputDirectory),
                    OutputDirectory = safeOutputDirectory,
                    ResultFiles = allFiles
                };

                // 生成 ZIP 檔案
                var zipData = await GenerateZipFromDirectory(safeOutputDirectory);
                conversionResult.FileData = zipData.FileData;
                conversionResult.FileName = zipData.FileName;

                // 存儲結果
                await _codeConversionOrchestrator.StoreConversionResultAsync(conversionResult.ConversionId, conversionResult);

                _logger.LogInformation("✅ 已創建並存儲轉換結果: {ConversionId}", conversionResult.ConversionId);

                return Ok(new { 
                    ConversionId = conversionResult.ConversionId, 
                    Message = "轉換結果已創建，可以下載",
                    FileCount = allFiles.Count,
                    ZipSize = zipData.FileData?.Length ?? 0
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "從目錄創建下載失敗");
                return StatusCode(500, "創建下載失敗");
            }
        }

        private async Task<(byte[] FileData, string FileName)> GenerateZipFromDirectory(string directory)
        {
            using (var memoryStream = new MemoryStream())
            {
                using (var archive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, true))
                {
                    var files = Directory.GetFiles(directory, "*.*", SearchOption.AllDirectories)
                        .Where(f => !Path.GetFileName(f).StartsWith(".") && !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                        .ToList();

                    foreach (var filePath in files)
                    {
                        var relativePath = Path.GetRelativePath(directory, filePath);
                        var entry = archive.CreateEntry(relativePath);
                        
                        using (var entryStream = entry.Open())
                        using (var fileStream = System.IO.File.OpenRead(filePath))
                        {
                            await fileStream.CopyToAsync(entryStream);
                        }
                    }
                }

                return (memoryStream.ToArray(), $"converted_dotnet8_{DateTime.Now:yyyy-MM-dd}.zip");
            }
        }

        private async Task<IActionResult> ProcessFunctionalConversion(ConversionUploadRequest request)
        {
            try
            {
                // 允許只上傳中介 JSON (如果有 IntermediateJson 就不強制要求 SourceFiles)
                if ((request.SourceFiles == null || !request.SourceFiles.Any()) && 
                    (request.IntermediateJson == null || request.IntermediateJson.Length == 0))
                {
                    return BadRequest("需要上傳原始碼檔案或中介 JSON 檔案");
                }

                var fileCount = request.SourceFiles?.Count() ?? 0;
                if (fileCount > 0)
                {
                    _logger.LogInformation("🚀 [Multi-Stage Pipeline] 收到轉換請求,檔案數: {Count}", fileCount);
                }
                else
                {
                    _logger.LogInformation("🚀 [Multi-Stage Pipeline] 收到轉換請求,使用中介 JSON 檔案");
                }

                var conversionId = Guid.NewGuid().ToString();
                
                // 🆕 決定工作目錄：使用指定的輸出目錄或臨時目錄
                string workingDir;
                if (!string.IsNullOrEmpty(request.OutputDirectory))
                {
                    // 🔐 Path Manipulation 防護：驗證輸出目錄路徑
                    var pathValidation = _pathSecurityService.ValidatePath(request.OutputDirectory);
                    if (!pathValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: {Error}, 路徑: {Path}", 
                            pathValidation.ErrorMessage, request.OutputDirectory);
                        return BadRequest($"無效的輸出目錄路徑: {pathValidation.ErrorMessage}");
                    }
                    
                    workingDir = pathValidation.NormalizedPath!;
                    _logger.LogInformation("📂 使用指定輸出目錄: {OutputDirectory}", workingDir);
                    
                    // 確保目錄存在
                    if (!Directory.Exists(workingDir))
                    {
                        Directory.CreateDirectory(workingDir);
                        _logger.LogInformation("✅ 已創建輸出目錄: {OutputDirectory}", workingDir);
                    }
                }
                else
                {
                    workingDir = Path.Combine(Path.GetTempPath(), "CodeConversion", conversionId);
                    Directory.CreateDirectory(workingDir);
                    _logger.LogInformation("📂 使用臨時目錄: {TempDirectory}", workingDir);
                }

                // 保存上傳的檔案到工作目錄
                var savedRequest = new ConversionUploadRequest
                {
                    ConversionId = conversionId, // 🆕 設置轉換 ID
                    SourceFiles = new List<IFormFile>(),
                    SaDocument = request.SaDocument,
                    ConversionMethod = "functional", // 🆕 標記為功能導向轉換
                    LlmOption = request.LlmOption,
                    CustomInstructions = request.CustomInstructions,
                    TempDirectory = workingDir, // 🆕 使用工作目錄
                    OutputDirectory = request.OutputDirectory // 🆕 傳遞輸出目錄
                };

                // 保存原始程式碼檔案
                foreach (var file in request.SourceFiles ?? new List<IFormFile>())
                {
                    if (file.Length > 0)
                    {
                        var rawFileName = ContentDispositionHeaderValue.Parse(file.ContentDisposition).FileName?.Trim('"');
                        var fileNameToUse = rawFileName ?? file.FileName;
                        
                        // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                        var fileNameValidation = _pathSecurityService.ValidateFileName(fileNameToUse);
                        if (!fileNameValidation.IsValid)
                        {
                            _logger.LogWarning("🔐 檔案名稱驗證失敗 (Path Manipulation 防護): {Error}, 檔案名稱: {FileName}", 
                                fileNameValidation.ErrorMessage, fileNameToUse);
                            return BadRequest($"無效的檔案名稱: {fileNameValidation.ErrorMessage}");
                        }
                        
                        // 使用安全的路徑組合
                        var safePathResult = _pathSecurityService.ValidateAndGetSafePath(workingDir, fileNameValidation.SanitizedValue!);
                        if (!safePathResult.IsValid)
                        {
                            _logger.LogWarning("🔐 路徑組合驗證失敗: {Error}", safePathResult.ErrorMessage);
                            return BadRequest($"無效的檔案路徑: {safePathResult.ErrorMessage}");
                        }
                        
                        var filePath = safePathResult.SafePath!;
                        
                        // 確保目錄存在
                        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                        
                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(stream);
                        }
                    }
                }

                // 保存 SA 文件（如果有的話）
                if (request.SaDocument != null && request.SaDocument.Length > 0)
                {
                    var rawSaFileName = ContentDispositionHeaderValue.Parse(request.SaDocument.ContentDisposition).FileName?.Trim('"');
                    var saFileNameToUse = rawSaFileName ?? request.SaDocument.FileName;
                    
                    // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                    var saFileNameValidation = _pathSecurityService.ValidateFileName(saFileNameToUse);
                    if (!saFileNameValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 SA 檔案名稱驗證失敗: {Error}, 檔案名稱: {FileName}", 
                            saFileNameValidation.ErrorMessage, saFileNameToUse);
                        return BadRequest($"無效的 SA 文件名稱: {saFileNameValidation.ErrorMessage}");
                    }
                    
                    var safeSaPath = _pathSecurityService.ValidateAndGetSafePath(workingDir, "SA_" + saFileNameValidation.SanitizedValue!);
                    if (!safeSaPath.IsValid)
                    {
                        _logger.LogWarning("🔐 SA 文件路徑驗證失敗: {Error}", safeSaPath.ErrorMessage);
                        return BadRequest($"無效的 SA 文件路徑: {safeSaPath.ErrorMessage}");
                    }
                    
                    var saFilePath = safeSaPath.SafePath!;
                    
                    using (var stream = new FileStream(saFilePath, FileMode.Create))
                    {
                        await request.SaDocument.CopyToAsync(stream);
                    }
                }

                // 保存中介 JSON 文件（如果有的話）
                string? intermediateFilePath = null;
                if (request.IntermediateJson != null && request.IntermediateJson.Length > 0)
                {
                    var rawIntermediateFileName = ContentDispositionHeaderValue.Parse(request.IntermediateJson.ContentDisposition).FileName?.Trim('"');
                    var intermediateFileNameToUse = rawIntermediateFileName ?? request.IntermediateJson.FileName;
                    
                    // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                    var intermediateFileNameValidation = _pathSecurityService.ValidateFileName(intermediateFileNameToUse);
                    if (!intermediateFileNameValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 中介 JSON 檔案名稱驗證失敗: {Error}, 檔案名稱: {FileName}", 
                            intermediateFileNameValidation.ErrorMessage, intermediateFileNameToUse);
                        return BadRequest($"無效的中介檔案名稱: {intermediateFileNameValidation.ErrorMessage}");
                    }
                    
                    var safeIntermediatePath = _pathSecurityService.ValidateAndGetSafePath(workingDir, "intermediate_" + intermediateFileNameValidation.SanitizedValue!);
                    if (!safeIntermediatePath.IsValid)
                    {
                        _logger.LogWarning("🔐 中介 JSON 路徑驗證失敗: {Error}", safeIntermediatePath.ErrorMessage);
                        return BadRequest($"無效的中介檔案路徑: {safeIntermediatePath.ErrorMessage}");
                    }
                    
                    intermediateFilePath = safeIntermediatePath.SafePath!;
                    
                    using (var stream = new FileStream(intermediateFilePath, FileMode.Create))
                    {
                        await request.IntermediateJson.CopyToAsync(stream);
                    }
                    
                    _logger.LogInformation("📄 已保存中介檔案: {FilePath}", intermediateFilePath);
                }

                _logger.LogInformation("🎨 [Multi-Stage Pipeline] 啟動 6 階段 AI Agent 轉換: {ConversionId}", conversionId);

                // 🔐 創建取消令牌
                var cancellationToken = _cancellationTokenManager.CreateToken(conversionId);
                _logger.LogInformation("🔑 已創建取消令牌: {ConversionId}", conversionId);

                // ⭐ 決定是使用中介 JSON 還是重新分析
                AnalysisResult analysisResult;
                string? fileId = null; // 專案分析的 FileId（如果有重新分析的話）
                
                if (!string.IsNullOrEmpty(intermediateFilePath) && System.IO.File.Exists(intermediateFilePath))
                {
                    // 🎯 使用上傳的中介 JSON 檔案
                    _logger.LogInformation("📋 使用上傳的中介 JSON 檔案: {FilePath}", intermediateFilePath);
                    
                    var jsonContent = await System.IO.File.ReadAllTextAsync(intermediateFilePath);
                    var fileResults = System.Text.Json.JsonSerializer.Deserialize<List<FileAnalysisResult>>(jsonContent, new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    
                    if (fileResults == null || !fileResults.Any())
                    {
                        _logger.LogError("❌ 中介 JSON 檔案格式錯誤或為空");
                        throw new Exception("中介 JSON 檔案格式錯誤");
                    }
                    
                    analysisResult = new AnalysisResult
                    {
                        ProjectName = Path.GetFileNameWithoutExtension(intermediateFilePath),
                        FilesAnalyzed = fileResults.Count,
                        FileResults = fileResults
                    };
                    
                    _logger.LogInformation("✅ 成功從中介 JSON 載入 {Count} 個檔案分析結果", fileResults.Count);
                }
                else
                {
                    // 🔄 重新分析專案檔案
                    _logger.LogInformation("📊 步驟 1/3: 分析專案檔案...");
                    
                    // 將檔案打包成 ZIP 供分析服務使用
                    var zipPath = Path.Combine(workingDir, "source.zip");
                    using (var zipArchive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                    {
                        var files = Directory.GetFiles(workingDir, "*.*", SearchOption.AllDirectories)
                            .Where(f => !f.EndsWith(".zip"));
                        
                        foreach (var file in files)
                        {
                            var entryName = Path.GetRelativePath(workingDir, file);
                            zipArchive.CreateEntryFromFile(file, entryName);
                        }
                    }

                    // 創建 IFormFile 供分析服務使用
                    using var zipStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read);
                    var formFile = new FormFile(zipStream, 0, zipStream.Length, "file", "source.zip")
                    {
                        Headers = new HeaderDictionary(),
                        ContentType = "application/zip"
                    };

                    // 執行專案分析
                    fileId = await _projectAnalysisService.UploadAndAnalyzeProjectAsync(formFile);
                    _logger.LogInformation("✅ 專案上傳完成,FileId: {FileId}", fileId);

                    // ⭐ 觸發實際的 LLM 分析
                    _logger.LogInformation("🤖 開始執行 LLM 專案分析...");
                    await _projectAnalysisService.GetProjectAnalysisAsync(fileId);
                    _logger.LogInformation("✅ LLM 專案分析完成");

                    // ⭐ 步驟 2: 取得分析結果並轉換為 AnalysisResult
                    _logger.LogInformation("📊 步驟 2/3: 取得專案分析結果...");
                    var analysisResultsList = await _projectAnalysisService.GetAnalysisResultsAsync(fileId);
                    
                    if (analysisResultsList == null || !analysisResultsList.Any())
                    {
                        _logger.LogError("❌ 無法取得專案分析結果");
                        throw new Exception("專案分析失敗");
                    }

                    // 🆕 載入使用者定義的錯誤代碼
                    var errorCodes = await _systemFunctionListService.GetErrorCodesAsync(fileId);
                    _logger.LogInformation("📋 載入 {Count} 個使用者定義的錯誤代碼", errorCodes.Count);

                    analysisResult = new AnalysisResult
                    {
                        ProjectName = fileId,
                        FilesAnalyzed = analysisResultsList.Count,
                        FileResults = analysisResultsList,
                        ErrorCodes = errorCodes  // 🆕 加入錯誤代碼
                    };

                    _logger.LogInformation("✅ 分析結果準備完成,共 {Count} 個檔案, {ErrorCodeCount} 個錯誤代碼", 
                        analysisResultsList.Count, errorCodes.Count);
                }

                // ⭐ 步驟 3: 啟動 Multi-Stage AI Agent Pipeline（背景處理）
                _logger.LogInformation("🚀 步驟 3/3: 啟動 Multi-Stage AI Agent Pipeline...");
                
                // 🔧 根據前端選擇決定 LLM Provider
                // ⚠️ 暫時將所有 OSS 請求重定向到 OpenAI (因為 OSS120B 服務異常)
                string selectedProvider = "OpenAI"; // 預設值改為 OpenAI
                if (!string.IsNullOrEmpty(savedRequest.LlmOption))
                {
                    _logger.LogInformation("🔄 前端選擇的 LLM 選項: {LlmOption}", savedRequest.LlmOption);
                    
                    // 映射前端選項到後端 Provider 名稱
                    selectedProvider = savedRequest.LlmOption.ToLower() switch
                    {
                        "gptoss" => "GptOss",           // ✅ 使用 GptOss Client
                        "gptoss120b" => "GptOss",       // ✅ 使用 GptOss Client (./gpt-oss-120b 模型)
                        "huggingface" => "HuggingFace", // ✅ 前端傳 "huggingface"
                        "openai" => "OpenAI",
                        _ => "OpenAI" // 預設使用 OpenAI
                    };
                    
                    _logger.LogInformation("🎯 映射到 Provider: {Provider}", selectedProvider);
                }
                
                // 🆕 解析前端確認的 TaskPlan JSON (如果有的話)
                TaskPlan? confirmedTaskPlan = null;
                if (!string.IsNullOrWhiteSpace(request.TaskPlanJson))
                {
                    try
                    {
                        confirmedTaskPlan = System.Text.Json.JsonSerializer.Deserialize<TaskPlan>(request.TaskPlanJson, new System.Text.Json.JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });
                        
                        if (confirmedTaskPlan != null)
                        {
                            _logger.LogInformation("✅ 成功解析前端確認的 TaskPlan，模組數: {ModuleCount}", confirmedTaskPlan.Modules.Count);
                            
                            // 記錄確認的模組
                            foreach (var module in confirmedTaskPlan.Modules)
                            {
                                _logger.LogInformation("   📋 模組: {ModuleName} - {Description}", module.Name, module.Description);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "⚠️ 解析 TaskPlanJson 失敗，將使用原流程生成 TaskPlan");
                        confirmedTaskPlan = null;
                    }
                }
                
                // 🔧 在進入背景任務前先獲取 IServiceScopeFactory，避免 HttpContext 被釋放
                var scopeFactory = HttpContext.RequestServices.GetRequiredService<IServiceScopeFactory>();
                
                // 🔧 捕獲 confirmedTaskPlan 和 fileId 到局部變數，避免閉包問題
                var capturedTaskPlan = confirmedTaskPlan;
                var capturedFileId = fileId;  // 🆕 捕獲 fileId 供功能驗證使用
                
                _ = Task.Run(async () =>
                {
                    try
                    {
                        // 🔧 在背景執行緒中創建新的服務範圍
                        using var scope = scopeFactory.CreateScope();
                        
                        // 🔧 從新的 scope 中獲取所有需要的服務
                        var llmProviderService = scope.ServiceProvider.GetRequiredService<ILLMProviderService>();
                        var multiStageOrchestrator = scope.ServiceProvider.GetRequiredService<MultiStageConversionOrchestrator>();
                        var codeConversionOrchestrator = scope.ServiceProvider.GetRequiredService<ICodeConversionOrchestrator>();
                        
                        // 設定 LLM Provider
                        llmProviderService.SetProvider(selectedProvider);
                        
                        _logger.LogInformation("✅ 已在背景執行緒設定 LLM Provider: {Provider}", selectedProvider);
                        
                        // 建立進度報告器
                        var progress = new Progress<ConversionProgress>(p =>
                        {
                            _logger.LogInformation("📈 [Multi-Stage] {Status} - {CurrentStep} ({Progress}%)", 
                                p.Status, p.CurrentStep, p.Progress);

                            _ = _hubContext.Clients.All.SendAsync("ConversionProgress", new
                            {
                                ConversionId = conversionId,
                                Progress = p.Progress,
                                Status = p.Status,
                                CurrentStep = p.CurrentStep,
                                Mode = "multi-stage" // ⭐ 標記為 Multi-Stage 模式
                            });
                        });

                        // 執行 6 階段 Pipeline（傳遞取消令牌、確認的 TaskPlan 和 fileId）
                        var result = await multiStageOrchestrator.ConvertWithPipeline(
                            analysisResult, 
                            capturedTaskPlan, 
                            progress, 
                            request.OutputDirectory, 
                            cancellationToken,
                            capturedFileId);  // 🆕 傳遞 fileId 供功能驗證使用

                        // 🔥 儲存轉換結果到記憶體，以便後續下載
                        result.ConversionId = conversionId;
                        await codeConversionOrchestrator.StoreConversionResultAsync(conversionId, result);
                        _logger.LogInformation("💾 已儲存轉換結果: {ConversionId}", conversionId);
                        _logger.LogInformation("📋 IterationReport 狀態: {HasReport}", result.IterationReport != null ? "有報告" : "無報告");

                        // 發送轉換完成事件
                        if (result.Success)
                        {
                            _logger.LogInformation("✅ [Multi-Stage] 轉換成功完成，發送 ConversionCompleted 事件: {ConversionId}", conversionId);
                            
                            await _hubContext.Clients.All.SendAsync("ConversionCompleted", new
                            {
                                ConversionId = conversionId,
                                Success = result.Success,
                                FileCount = result.ResultFiles.Count,
                                Mode = "multi-stage", // ⭐ Multi-Stage 模式
                                Stages = new[] 
                                {
                                    "✅ 階段 1/6: 系統架構設計",
                                    "✅ 階段 2/6: 商業邏輯分析",
                                    "✅ 階段 3/6: UI/UX 設計",
                                    "✅ 階段 4/6: 程式碼生成",
                                    "✅ 階段 5/6: 測試與驗證",
                                    "✅ 階段 6/6: 轉換完成"
                                },
                                // 🔄 包含迭代報告供前端使用
                                IterationReport = result.IterationReport
                            });
                        }
                        else
                        {
                            _logger.LogWarning("⚠️ [Multi-Stage] 轉換失敗: {ConversionId}, 錯誤: {Error}", conversionId, result.Error);
                            
                            await _hubContext.Clients.All.SendAsync("ConversionError", new
                            {
                                ConversionId = conversionId,
                                Error = result.Error ?? "Multi-Stage 轉換過程中發生未知錯誤",
                                Mode = "multi-stage"
                            });
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.LogInformation("🛑 [Multi-Stage] 轉換任務已被取消: {ConversionId}", conversionId);
                        
                        // 清理資源
                        await _cleanupService.CleanupCancelledConversionAsync(conversionId, workingDir);
                        
                        // 通知前端取消完成（如果 SignalR 尚未發送）
                        await _hubContext.Clients.All.SendAsync("ConversionCancelled", new
                        {
                            ConversionId = conversionId,
                            Message = "轉換已被使用者取消",
                            Timestamp = DateTime.UtcNow,
                            Mode = "multi-stage"
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "[Multi-Stage] 轉換失敗: {ConversionId}", conversionId);
                        // 🔐 安全性修正：不向客戶端洩漏敏感的系統錯誤資訊
                        await _hubContext.Clients.All.SendAsync("ConversionError", new
                        {
                            ConversionId = conversionId,
                            Error = "轉換過程中發生錯誤，請稍後重試或聯繫系統管理員",
                            Mode = "multi-stage"
                        });
                    }
                    finally
                    {
                        // 清理取消令牌
                        _cancellationTokenManager.CleanupToken(conversionId);
                        _logger.LogInformation("🧹 已清理取消令牌: {ConversionId}", conversionId);
                    }
                }, cancellationToken);

                return Ok(new { 
                    ConversionId = conversionId,
                    FileId = fileId,
                    Message = "檔案上傳成功，Multi-Stage AI Agent Pipeline (6 階段) 已啟動",
                    Mode = "multi-stage",
                    Description = "使用專業 AI Agent 協作: 架構師 → 商業分析師 → UI設計師 → 程式設計師 → 測試工程師 → 打包"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Multi-Stage] 上傳或啟動失敗");
                return StatusCode(500, "Multi-Stage Pipeline 啟動失敗");
            }
        }

        /// <summary>
        /// 從 ConversionId 中提取 FileId
        /// ConversionId 格式: "multistage_{fileId}_{timestamp}"
        /// </summary>
        private string? ExtractFileIdFromConversionId(string conversionId)
        {
            if (string.IsNullOrEmpty(conversionId))
                return null;

            // 格式: "multistage_{fileId}_{timestamp}"
            var parts = conversionId.Split('_');
            if (parts.Length >= 2 && parts[0] == "multistage")
            {
                // 移除 "multistage_" 前綴和時間戳後綴
                // 重組中間的 fileId 部分（可能包含下劃線）
                var fileIdParts = new List<string>();
                for (int i = 1; i < parts.Length - 1; i++)
                {
                    fileIdParts.Add(parts[i]);
                }
                return string.Join("_", fileIdParts);
            }

            return null;
        }
    }
}
