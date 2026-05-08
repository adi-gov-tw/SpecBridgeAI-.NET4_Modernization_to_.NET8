using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using static CodeUpdateAIBackEnd.Services.HeaderSecurityHelper;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 📄 文件生成控制器
    /// 
    /// 功能概述：
    /// - 生成系統架構文件 (SA Document)
    /// - 生成模組清單文件 (Module List)
    /// - 提供文件下載與狀態查詢
    /// 
    /// 主要端點：
    /// - POST /api/document/generate-sa/{fileId} - 生成系統架構文件
    /// - POST /api/document/generate-module-list/{fileId} - 生成模組清單
    /// - GET /api/document/job-status/{jobId} - 查詢生成狀態
    /// - GET /api/document/download-sa/{jobId} - 下載 SA 文件
    /// - GET /api/document/download-module-list/{jobId} - 下載模組清單
    /// - GET /api/document/download-analysis-results/{fileId} - 下載分析結果
    /// 
    /// 依賴服務：
    /// - IReportJobService - 報告任務服務
    /// - ISaDocumentService - SA 文件服務
    /// - IModuleListDocumentService - 模組清單服務
    /// - ISystemFunctionListService - 系統功能清單服務
    /// - PathSecurityService - 路徑安全驗證服務
    /// 
    /// 特色功能：
    /// - 背景任務處理，支援長時間文件生成
    /// - 多種文件格式支援 (PDF, JSON, Markdown)
    /// - 即時狀態查詢與進度報告
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class DocumentController : ControllerBase
    {
        private readonly IReportJobService _reportJobService;
        private readonly ISaDocumentService _saDocumentService;
        private readonly IModuleListDocumentService _moduleListDocumentService;
        private readonly ISystemFunctionListService _systemFunctionListService;
        private readonly string _basePath;
        private readonly PathSecurityService _pathSecurityService;
        private readonly FileIdSecurityService _fileIdSecurityService;
        private readonly BrowserFingerprintService _browserFingerprintService;
        private readonly ILogger<DocumentController> _logger;

        public DocumentController(
            IReportJobService reportJobService, 
            ISaDocumentService saDocumentService, 
            IModuleListDocumentService moduleListDocumentService, 
            ISystemFunctionListService systemFunctionListService, 
            IOptions<FileStorageSettings> fileStorageSettings,
            PathSecurityService pathSecurityService,
            FileIdSecurityService fileIdSecurityService,
            BrowserFingerprintService browserFingerprintService,
            ILogger<DocumentController> logger)
        {
            _reportJobService = reportJobService;
            _saDocumentService = saDocumentService;
            _moduleListDocumentService = moduleListDocumentService;
            _systemFunctionListService = systemFunctionListService;
            _basePath = fileStorageSettings.Value.BasePath;
            _pathSecurityService = pathSecurityService;
            _fileIdSecurityService = fileIdSecurityService;
            _browserFingerprintService = browserFingerprintService;
            _logger = logger;
        }

        [HttpPost("generate-sa/{fileId}")]
        public IActionResult GenerateSaDocument(string fileId)
        {
            // 🔐 瀏覽器指紋驗證
            var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
            if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
            }

            var job = _reportJobService.CreateJob(fileId, DocumentType.SystemArchitecture);

            // Trigger the background task for SA document generation
            _ = Task.Run(async () =>
            {
                await _saDocumentService.GenerateSaDocumentAsync(fileId, job);
            });

            return Ok(new { job.JobId, Status = job.Status.ToString() });
        }

        [HttpPost("generate-module-list/{fileId}")]
        public IActionResult GenerateModuleListDocument(string fileId)
        {
            // 🔐 瀏覽器指紋驗證
            var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
            if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
            }

            var job = _reportJobService.CreateJob(fileId, DocumentType.ModuleList);

            // Trigger the background task for module list document generation
            _ = Task.Run(async () =>
            {
                await _moduleListDocumentService.GenerateModuleListDocumentAsync(fileId, job);
            });

            return Ok(new { job.JobId, Status = job.Status.ToString() });
        }
        //[HttpGet("generate-model-list/{fileId}")]
        //public async Task<ActionResult<List<string>>> GenerateModelList(string fileId)
        //{
        //    // TODO: Make the file path configurable
        //    var modules = await _moduleListService.GetModulesAsync(fileId);
        //    var modelMarkdown = _moduleListService.ToMarkdown(modules);
        //    return Ok(modelMarkdown);
        //}
        [HttpGet("job-status/{jobId}")]
        public IActionResult GetJobStatus(string jobId)
        {
            var job = _reportJobService.GetJob(jobId);
            if (job == null)
            {
                return NotFound($"Job with ID {jobId} not found.");
            }

            // 根據文件類型決定下載 URL
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            string downloadUrl = job.DocumentType == DocumentType.ModuleList
                ? $"{baseUrl}/api/Document/download-module-list/{job.JobId}"
                : $"{baseUrl}/api/Document/download-sa/{job.JobId}";

            return Ok(new { job.JobId, Status = job.Status.ToString(), downloadUrl, job.ErrorMessage });
        }

        /// <summary>
        /// 🔐 下載 SA 文件（需通過 FileId 安全驗證）
        /// </summary>
        [HttpGet("download-sa/{jobId}")]
        public IActionResult DownloadSaDocument(string jobId)
        {
            // 🔐 驗證 jobId 格式（防止路徑遍歷）
            if (string.IsNullOrWhiteSpace(jobId) || 
                jobId.Contains("..") || 
                jobId.Contains("/") || 
                jobId.Contains("\\") ||
                jobId.Length > 64)
            {
                _logger.LogWarning("🔐 無效的 JobId 格式: {JobId}", jobId);
                return BadRequest("無效的任務識別碼");
            }

            // 🔐 驗證 FileId 存取權限（檢查 REVOKED 狀態和有效期）
            var sessionId = HttpContext.Session?.Id;
            var fileIdValidation = _fileIdSecurityService.ValidateAccess(jobId, sessionId);
            if (!fileIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取權限驗證失敗: {JobId}, 原因: {Reason}", 
                    jobId, fileIdValidation.ErrorMessage);
                
                if (fileIdValidation.ErrorMessage?.Contains("撤銷") == true)
                {
                    return StatusCode(403, new { error = fileIdValidation.ErrorMessage });
                }
                return NotFound(new { error = fileIdValidation.ErrorMessage ?? "存取權限驗證失敗" });
            }

            var job = _reportJobService.GetJob(jobId);
            if (job == null)
            {
                return NotFound("找不到指定的任務");
            }

            if (job.Status != JobStatus.Completed || string.IsNullOrEmpty(job.ResultFilePath))
            {
                return BadRequest("任務尚未完成或結果檔案不存在");
            }

            if (!System.IO.File.Exists(job.ResultFilePath))
            {
                return NotFound("找不到生成的 PDF 檔案");
            }

            byte[] fileBytes = System.IO.File.ReadAllBytes(job.ResultFilePath);
            // 🔐 Header Manipulation 防護：清理檔名以防止 HTTP Response Splitting
            var safeJobId = HeaderSecurityHelper.SanitizeForHeader(jobId);
            return File(fileBytes, "application/pdf", $"SystemArchitectureDocument_{safeJobId}.pdf");
        }

        /// <summary>
        /// 透過 fileId 下載 SA 文件 (手動下載按鈕使用)
        /// </summary>
        [HttpGet("download-sa-by-fileid/{fileId}")]
        public IActionResult DownloadSaDocumentByFileId(string fileId)
        {
            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 FileId 驗證失敗 (Path Manipulation 防護): {Error}, FileId: {FileId}", 
                    fileIdValidation.ErrorMessage, fileId);
                return BadRequest($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            // 🔐 瀏覽器指紋驗證
            var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
            if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
            }

            // 先從 ReportJobService 查找
            var job = _reportJobService.GetJobByFileId(fileId, DocumentType.SystemArchitecture);
            // 🔐 Header Manipulation 防護：清理檔名以防止 HTTP Response Splitting
            var safeFileId = HeaderSecurityHelper.SanitizeForHeader(fileIdValidation.SanitizedValue);
            if (job != null && !string.IsNullOrEmpty(job.ResultFilePath) && System.IO.File.Exists(job.ResultFilePath))
            {
                byte[] fileBytes = System.IO.File.ReadAllBytes(job.ResultFilePath);
                return File(fileBytes, "application/pdf", $"SystemArchitectureDocument_{safeFileId}.pdf");
            }

            // 如果從 job 找不到，嘗試直接從文件系統查找
            // PDF 通常儲存在 CodeUpdateAIPdfs 目錄
            var pdfDir = Path.Combine(_basePath, "CodeUpdateAIPdfs");
            if (Directory.Exists(pdfDir))
            {
                // 搜索匹配 jobId 的 PDF 文件
                var pdfFiles = Directory.GetFiles(pdfDir, "SystemArchitectureDocument_*.pdf");
                foreach (var pdfFile in pdfFiles.OrderByDescending(f => new FileInfo(f).CreationTime))
                {
                    // 返回最新的 SA 文件
                    byte[] fileBytes = System.IO.File.ReadAllBytes(pdfFile);
                    return File(fileBytes, "application/pdf", $"SystemArchitectureDocument_{safeFileId}.pdf");
                }
            }

            // 也嘗試在 CodeUpdateAIManifests 目錄查找
            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (safePathResult.IsValid)
            {
                var manifestPaths = new[]
                {
                    Path.Combine(safePathResult.SafePath!, "SystemArchitectureDocument.pdf"),
                    Path.Combine(safePathResult.SafePath!, "system_architecture_document.pdf")
                };

                foreach (var path in manifestPaths)
                {
                    if (System.IO.File.Exists(path))
                    {
                        byte[] fileBytes = System.IO.File.ReadAllBytes(path);
                        return File(fileBytes, "application/pdf", $"SystemArchitectureDocument_{safeFileId}.pdf");
                    }
                }
            }

            return NotFound($"No SA document found for fileId: {fileId}. Please generate the document first.");
        }

        /// <summary>
        /// 🔐 下載模組清單文件（需通過 FileId 安全驗證）
        /// </summary>
        [HttpGet("download-module-list/{jobId}")]
        public IActionResult DownloadModuleListDocument(string jobId)
        {
            // 🔐 驗證 jobId 格式（防止路徑遍歷）
            if (string.IsNullOrWhiteSpace(jobId) || 
                jobId.Contains("..") || 
                jobId.Contains("/") || 
                jobId.Contains("\\") ||
                jobId.Length > 64)
            {
                _logger.LogWarning("🔐 無效的 JobId 格式: {JobId}", jobId);
                return BadRequest("無效的任務識別碼");
            }

            // 🔐 驗證 FileId 存取權限（檢查 REVOKED 狀態和有效期）
            var sessionId = HttpContext.Session?.Id;
            var fileIdValidation = _fileIdSecurityService.ValidateAccess(jobId, sessionId);
            if (!fileIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取權限驗證失敗: {JobId}, 原因: {Reason}", 
                    jobId, fileIdValidation.ErrorMessage);
                
                if (fileIdValidation.ErrorMessage?.Contains("撤銷") == true)
                {
                    return StatusCode(403, new { error = fileIdValidation.ErrorMessage });
                }
                return NotFound(new { error = fileIdValidation.ErrorMessage ?? "存取權限驗證失敗" });
            }

            var job = _reportJobService.GetJob(jobId);
            if (job == null)
            {
                return NotFound("找不到指定的任務");
            }

            if (job.Status != JobStatus.Completed || string.IsNullOrEmpty(job.ResultFilePath))
            {
                return BadRequest("任務尚未完成或結果檔案不存在");
            }

            if (!System.IO.File.Exists(job.ResultFilePath))
            {
                return NotFound("找不到生成的 PDF 檔案");
            }

            byte[] fileBytes = System.IO.File.ReadAllBytes(job.ResultFilePath);
            // 🔐 Header Manipulation 防護：清理檔名以防止 HTTP Response Splitting
            var safeJobId = HeaderSecurityHelper.SanitizeForHeader(jobId);
            return File(fileBytes, "application/pdf", $"ModuleListDocument_{safeJobId}.pdf");
        }

        [HttpPost("generate-system-function-list/{fileId}")]
        public async Task<IActionResult> GenerateSystemFunctionList(string fileId)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                var documentPath = await _systemFunctionListService.GenerateAndSaveSystemFunctionListAsync(fileId);
                return Ok(new { 
                    Message = "System function list generated successfully.", 
                    DocumentPath = documentPath,
                    DownloadUrl = $"/api/Document/download-system-function-list/{fileId}"
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "生成系統功能清單失敗 (InvalidOperation): {FileId}", fileId);
                return BadRequest("生成系統功能清單失敗");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "生成系統功能清單時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("download-system-function-list/{fileId}")]
        public IActionResult DownloadSystemFunctionList(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
                if (!fileIdValidation.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 驗證失敗 (Path Manipulation 防護): {Error}, FileId: {FileId}", 
                        fileIdValidation.ErrorMessage, fileId);
                    return BadRequest($"無效的 FileId: {fileIdValidation.ErrorMessage}");
                }

                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
                var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
                if (!safePathResult.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", safePathResult.ErrorMessage);
                    return BadRequest($"無效的路徑: {safePathResult.ErrorMessage}");
                }

                var documentPath = Path.Combine(safePathResult.SafePath!, "system_function_list.md");
                
                if (!System.IO.File.Exists(documentPath))
                {
                    return NotFound($"System function list document not found for fileId: {fileId}");
                }

                byte[] fileBytes = System.IO.File.ReadAllBytes(documentPath);
                // 🔐 Header Manipulation 防護：使用已清理的 fileId 防止 HTTP Response Splitting
                var safeFileId = HeaderSecurityHelper.SanitizeForHeader(fileIdValidation.SanitizedValue);
                return File(fileBytes, "text/markdown", $"SystemFunctionList_{safeFileId}.md");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "下載系統功能清單時發生錯誤");
                return StatusCode(500, "Internal server error: 下載系統功能清單時發生錯誤");
            }
        }

        [HttpGet("system-functions/{fileId}")]
        public async Task<IActionResult> GetSystemFunctions(string fileId)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                var systemFunctions = await _systemFunctionListService.ExtractSystemFunctionsAsync(fileId);
                return Ok(systemFunctions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "取得系統功能清單時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("system-functions/{fileId}")]
        public async Task<IActionResult> SaveSystemFunctions(string fileId, [FromBody] List<SystemFunction> systemFunctions)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                await _systemFunctionListService.UpdateSystemFunctionsAsync(fileId, systemFunctions);
                return Ok(new { Message = "System functions updated successfully." });
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogWarning(ex, "更新系統功能清單時找不到檔案: {FileId}", fileId);
                return NotFound("找不到指定的檔案");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "更新系統功能清單時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("error-codes/{fileId}")]
        public async Task<IActionResult> GetErrorCodes(string fileId)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                var errorCodes = await _systemFunctionListService.GetErrorCodesAsync(fileId);
                return Ok(errorCodes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "取得錯誤代碼清單時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("error-codes/{fileId}")]
        public async Task<IActionResult> SaveErrorCodes(string fileId, [FromBody] List<string> errorCodes)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                await _systemFunctionListService.SaveErrorCodesAsync(fileId, errorCodes);
                return Ok(new { Message = "Error codes saved successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "保存錯誤代碼清單時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("generate-ui-element-list/{fileId}")]
        public IActionResult GenerateUIElementList(string fileId)
        {
            // 🔐 瀏覽器指紋驗證
            var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
            if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
            }

            var job = _reportJobService.CreateJob(fileId);

            // Trigger the background task for UI element list document generation
            _ = Task.Run(async () =>
            {
                try
                {
                    await _systemFunctionListService.GenerateAndSaveUIElementListAsync(fileId);
                    _reportJobService.UpdateJobStatus(job.JobId, JobStatus.Completed);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "生成 UI 元素清單失敗: {FileId}", fileId);
                    _reportJobService.UpdateJobStatus(job.JobId, JobStatus.Failed, "生成 UI 元素清單失敗");
                }
            });

            return Ok(new { job.JobId, Status = job.Status.ToString() });
        }

        [HttpGet("download-ui-element-list/{fileId}")]
        public IActionResult DownloadUIElementList(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
                if (!fileIdValidation.IsValid)
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (DownloadUIElementList): {Error}, FileId: {FileId}", 
                        fileIdValidation.ErrorMessage, fileId);
                    return BadRequest($"無效的 FileId: {fileIdValidation.ErrorMessage}");
                }

                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
                var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
                if (!safePathResult.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗 (DownloadUIElementList): {Error}", safePathResult.ErrorMessage);
                    return BadRequest($"無效的路徑: {safePathResult.ErrorMessage}");
                }

                var documentPath = Path.Combine(safePathResult.SafePath!, "ui_elements_list.md");

                if (!System.IO.File.Exists(documentPath))
                {
                    return NotFound($"UI element list document not found for fileId: {fileId}");
                }

                byte[] fileBytes = System.IO.File.ReadAllBytes(documentPath);
                // 🔐 Header Manipulation 防護：使用已清理的 fileId 防止 HTTP Response Splitting
                var safeFileId = HeaderSecurityHelper.SanitizeForHeader(fileIdValidation.SanitizedValue);
                return File(fileBytes, "text/markdown", $"UIElementList_{safeFileId}.md");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "下載 UI 元素清單時發生錯誤");
                return StatusCode(500, "Internal server error: 下載 UI 元素清單時發生錯誤");
            }
        }

        [HttpGet("ui-element-list/{fileId}")]
        public async Task<IActionResult> GetUIElementList(string fileId)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                var documentContent = await _systemFunctionListService.GenerateUIElementListDocumentAsync(fileId);
                return Ok(new { content = documentContent });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "取得 UI 元素清單內容時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("download-analysis-results/{fileId}")]
        public IActionResult DownloadAnalysisResults(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
                if (!fileIdValidation.IsValid)
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (DownloadAnalysisResults): {Error}, FileId: {FileId}", 
                        fileIdValidation.ErrorMessage, fileId);
                    return BadRequest($"無效的 FileId: {fileIdValidation.ErrorMessage}");
                }

                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                // 🔐 使用安全的路徑組合
                var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
                var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
                if (!safePathResult.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", safePathResult.ErrorMessage);
                    return BadRequest($"無效的路徑: {safePathResult.ErrorMessage}");
                }

                var analysisFilePath = Path.Combine(safePathResult.SafePath!, "analysis_results.json");

                if (!System.IO.File.Exists(analysisFilePath))
                {
                    return NotFound($"Analysis results file not found for fileId: {fileId}");
                }

                byte[] fileBytes = System.IO.File.ReadAllBytes(analysisFilePath);
                // 🔐 Header Manipulation 防護：使用已清理的 fileId 防止 HTTP Response Splitting
                var safeFileId = HeaderSecurityHelper.SanitizeForHeader(fileIdValidation.SanitizedValue);
                return File(fileBytes, "application/json", $"AnalysisResults_{safeFileId}.json");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "下載分析結果時發生錯誤");
                return StatusCode(500, "Internal server error: 下載分析結果時發生錯誤");
            }
        }
    }
}
