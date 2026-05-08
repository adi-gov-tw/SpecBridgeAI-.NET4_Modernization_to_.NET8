using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 🎫 令牌控制器
    /// 
    /// 功能概述：
    /// - 處理令牌計算與分塊
    /// - 支援文件內容的令牌分析
    /// 
    /// 主要端點：
    /// - GET /api/token/calculate-and-chunk/{fileId} - 計算令牌數量
    /// 
    /// 依賴服務：
    /// - ITokenizerService - 令牌化服務
    /// - IOptions<FileStorageSettings> - 檔案儲存設定
    /// - PathSecurityService - 路徑安全驗證服務
    /// 
    /// 特色功能：
    /// - 文件內容令牌計算
    /// - 支援大文件分塊處理
    /// - 系統設計文件的令牌分析
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class TokenController : ControllerBase
    {
        private readonly ITokenizerService _tokenizerService;
        private readonly string _basePath;
        private readonly PathSecurityService _pathSecurityService;
        private readonly FileIdSecurityService _fileIdSecurityService;
        private readonly BrowserFingerprintService _browserFingerprintService;
        private readonly ILogger<TokenController> _logger;

        public TokenController(
            ITokenizerService tokenizerService, 
            IOptions<FileStorageSettings> fileStorageSettings,
            PathSecurityService pathSecurityService,
            FileIdSecurityService fileIdSecurityService,
            BrowserFingerprintService browserFingerprintService,
            ILogger<TokenController> logger)
        {
            _tokenizerService = tokenizerService;
            _basePath = fileStorageSettings.Value.BasePath;
            _pathSecurityService = pathSecurityService;
            _fileIdSecurityService = fileIdSecurityService;
            _browserFingerprintService = browserFingerprintService;
            _logger = logger;
        }

        [HttpGet("calculate-and-chunk/{fileId}")]
        public async Task<IActionResult> CalculateAndChunk(string fileId)
        {
            // 🔐 瀏覽器指紋驗證
            var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
            if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
            {
                _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
            }

            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 FileId 驗證失敗 (Path Manipulation 防護): {Error}, FileId: {FileId}", 
                    fileIdValidation.ErrorMessage, fileId);
                return BadRequest($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                _logger.LogWarning("🔐 路徑驗證失敗: {Error}", safePathResult.ErrorMessage);
                return BadRequest($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            var filePath = Path.Combine(safePathResult.SafePath!, "system_design_document.md");

            if (!System.IO.File.Exists(filePath))
            {
                return NotFound("File not found.");
            }

            var content = await System.IO.File.ReadAllTextAsync(filePath);
            var tokenCount = _tokenizerService.GetTokenCountAsync(content);

            return Ok(new { tokenCount });
        }
    }
}
