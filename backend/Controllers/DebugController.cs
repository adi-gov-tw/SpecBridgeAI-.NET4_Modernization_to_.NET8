using Microsoft.AspNetCore.Mvc;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 🔧 調試控制器
    /// 
    /// 功能概述：
    /// - 提供開發調試功能
    /// - 檢查轉換目錄與檔案狀態
    /// - 協助問題診斷
    /// 
    /// 主要端點：
    /// - GET /api/debug/conversion-directories - 獲取轉換目錄清單
    /// - GET /api/debug/conversion-status/{conversionId} - 獲取詳細轉換狀態
    /// 
    /// 依賴服務：
    /// - ICodeConversionService - 轉換服務
    /// 
    /// 特色功能：
    /// - 詳細的目錄結構分析
    /// - 檔案大小與時間戳記錄
    /// - 轉換狀態的完整診斷
    /// - 開發環境專用工具
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class DebugController : ControllerBase
    {
        private readonly ICodeConversionService _codeConversionService;
        private readonly FileIdSecurityService _fileIdSecurityService;
        private readonly BrowserFingerprintService _browserFingerprintService;
        private readonly ILogger<DebugController> _logger;

        public DebugController(
            ICodeConversionService codeConversionService,
            FileIdSecurityService fileIdSecurityService,
            BrowserFingerprintService browserFingerprintService,
            ILogger<DebugController> logger)
        {
            _codeConversionService = codeConversionService;
            _fileIdSecurityService = fileIdSecurityService;
            _browserFingerprintService = browserFingerprintService;
            _logger = logger;
        }

        [HttpGet("conversion-directories")]
        public IActionResult GetConversionDirectories()
        {
            try
            {
                var tempPath = Path.Combine(Path.GetTempPath(), "CodeConversion");
                var directories = new List<object>();

                if (Directory.Exists(tempPath))
                {
                    foreach (var dir in Directory.GetDirectories(tempPath))
                    {
                        var dirInfo = new DirectoryInfo(dir);
                        var files = dirInfo.GetFiles("*", SearchOption.AllDirectories);
                        
                        directories.Add(new
                        {
                            ConversionId = dirInfo.Name,
                            Path = dir,
                            CreatedTime = dirInfo.CreationTime,
                            FileCount = files.Length,
                            Files = files.Select(f => new 
                            { 
                                Name = f.Name, 
                                Path = f.FullName.Replace(tempPath, ""), 
                                Size = f.Length,
                                LastWriteTime = f.LastWriteTime
                            }).ToList()
                        });
                    }
                }

                return Ok(new { TempPath = tempPath, Directories = directories });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查轉換目錄時發生錯誤");
                return StatusCode(500, "處理請求時發生錯誤");
            }
        }

        [HttpGet("conversion-status/{conversionId}")]
        public async Task<IActionResult> GetDetailedConversionStatus(string conversionId)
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
                var workingDir = Path.Combine(Path.GetTempPath(), "CodeConversion", conversionId);
                
                var result = new
                {
                    ConversionId = conversionId,
                    Status = status,
                    WorkingDirectory = workingDir,
                    DirectoryExists = Directory.Exists(workingDir),
                    Files = Directory.Exists(workingDir) 
                        ? Directory.GetFiles(workingDir, "*", SearchOption.AllDirectories)
                            .Select(f => new { Path = f.Replace(workingDir, ""), Size = new FileInfo(f).Length })
                            .Cast<object>()
                            .ToList()
                        : new List<object>()
                };

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查轉換狀態時發生錯誤: {ConversionId}", conversionId);
                return StatusCode(500, "處理請求時發生錯誤");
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
