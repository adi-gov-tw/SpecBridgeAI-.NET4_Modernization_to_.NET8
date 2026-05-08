/**
 * 系統 Log 查詢 Controller
 * 
 * 功能概述：
 * - 提供系統 Log 查詢 API 端點
 * - 支援即時 Log 監控
 * - 支援 Log 篩選、搜尋、分頁
 * - 提供不同 Log Level 的統計資訊
 * 
 * 🔐 安全性功能：
 * - 實施 RBAC 存取控制（需要管理員 API Key）
 * - 敏感資訊遮罩（API Key、密碼、LLM 提示詞、Agent 流程等）
 */

using Microsoft.AspNetCore.Mvc;
using System.Text;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LogController : ControllerBase
    {
        private readonly ILogger<LogController> _logger;
        private readonly IConfiguration _configuration;
        private readonly LogAccessControlService _logAccessControlService;

        // 🔐 敏感資訊關鍵字模式（用於日誌遮罩）
        private static readonly string[] SensitivePatterns = new[]
        {
            "apikey", "api_key", "api-key", "password", "passwd", "pwd",
            "secret", "token", "bearer", "authorization", "credential",
            "connectionstring", "connection_string", "private_key"
        };

        public LogController(
            ILogger<LogController> logger,
            IConfiguration configuration,
            LogAccessControlService logAccessControlService)
        {
            _logger = logger;
            _configuration = configuration;
            _logAccessControlService = logAccessControlService;
        }

        /// <summary>
        /// 🔐 驗證存取權限的輔助方法
        /// </summary>
        private LogAccessValidationResult ValidateLogAccess()
        {
            // 從 Header 或 Query 取得 API Key
            var apiKey = Request.Headers["X-Log-Api-Key"].FirstOrDefault()
                ?? Request.Query["apiKey"].FirstOrDefault();
            
            return _logAccessControlService.ValidateAccess(apiKey);
        }

        /// <summary>
        /// 獲取 Log 檔案列表
        /// </summary>
        [HttpGet("files")]
        public ActionResult<object> GetLogFiles()
        {
            // 🔐 RBAC 存取控制驗證
            var accessResult = ValidateLogAccess();
            if (!accessResult.IsAuthorized)
            {
                return Unauthorized(new { Error = accessResult.ErrorMessage });
            }

            try
            {
                var logDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs");
                
                if (!Directory.Exists(logDirectory))
                {
                    return Ok(new { Files = new List<object>(), Message = "Log 目錄不存在" });
                }

                var files = Directory.GetFiles(logDirectory, "*.log")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTime)
                    .Select(f => new
                    {
                        FileName = f.Name,
                        FilePath = f.FullName,
                        Size = FormatFileSize(f.Length),
                        SizeBytes = f.Length,
                        LastModified = f.LastWriteTime,
                        Created = f.CreationTime
                    })
                    .ToList();

                return Ok(new { Files = files, TotalFiles = files.Count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取 Log 檔案列表時發生錯誤");
                return StatusCode(500, new { Error = "獲取 Log 檔案列表失敗" });
            }
        }

        /// <summary>
        /// 🔐 安全驗證：防止路徑遍歷攻擊 (Path Traversal)
        /// </summary>
        private bool ValidateLogFileName(string fileName, out string safeFilePath, out string errorMessage)
        {
            errorMessage = string.Empty;
            safeFilePath = string.Empty;
            
            if (string.IsNullOrWhiteSpace(fileName))
            {
                errorMessage = "檔案名稱不可為空";
                return false;
            }
            
            // 1. 使用 Path.GetFileName 移除目錄路徑 (防止 ../../../ 攻擊)
            var safeFileName = Path.GetFileName(fileName);
            
            // 2. 驗證副檔名必須是 .log
            if (!safeFileName.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = "只允許讀取 .log 檔案";
                _logger.LogWarning("🔐 Path Traversal 嘗試被阻止: 非法副檔名 - {FileName}", fileName);
                return false;
            }
            
            // 3. 防空性檢查：雖然 GetFileName 已移除路徑，但仍檢查特殊字元
            if (safeFileName.Contains(".."))
            {
                errorMessage = "檔案名稱包含非法字元";
                _logger.LogWarning("🔐 Path Traversal 嘗試被阻止: 非法字元 - {FileName}", fileName);
                return false;
            }
            
            // 4. 🔐 關鍵修正：使用 GetFullPath 正規化 logDirectory
            var logDirectory = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "logs"));
            safeFilePath = Path.GetFullPath(Path.Combine(logDirectory, safeFileName));
            
            // 5. 🔐 關鍵修正：加上目錄分隔符避免 "logs2" 前綴誤判
            if (!safeFilePath.StartsWith(logDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                !safeFilePath.Equals(logDirectory, StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = "存取被拒絕";
                _logger.LogWarning("🔐 Path Traversal 嘗試被阻止: 目錄逃逸 - {FileName} -> {SafePath}", fileName, safeFilePath);
                return false;
            }
            
            return true;
        }

        /// <summary>
        /// 讀取 Log 檔案內容
        /// </summary>
        /// <param name="fileName">Log 檔案名稱</param>
        /// <param name="lines">讀取行數 (預設 500)</param>
        /// <param name="level">Log Level 篩選 (可選)</param>
        [HttpGet("content")]
        public ActionResult<object> GetLogContent(
            [FromQuery] string fileName,
            [FromQuery] int lines = 500,
            [FromQuery] string? level = null)
        {
            // 🔐 RBAC 存取控制驗證
            var accessResult = ValidateLogAccess();
            if (!accessResult.IsAuthorized)
            {
                return Unauthorized(new { Error = accessResult.ErrorMessage });
            }

            try
            {
                // 🔐 Path Traversal 安全驗證
                if (!ValidateLogFileName(fileName, out var filePath, out var errorMessage))
                {
                    return BadRequest(new { Error = errorMessage });
                }

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { Message = $"檔案不存在: {fileName}" });
                }

                // 使用 FileStream 以 FileShare.ReadWrite 模式讀取，允許在 Serilog 寫入時同時讀取
                string[] allLines;
                using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fileStream, System.Text.Encoding.UTF8))
                {
                    var content = reader.ReadToEnd();
                    allLines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                }

                var logEntries = allLines
                    .TakeLast(lines)
                    .Select(line => ParseLogLine(line))
                    .Where(log =>
                    {
                        if (string.IsNullOrEmpty(level)) return true;
                        try
                        {
                            dynamic dynLog = log;
                            return dynLog.Level?.ToString()?.Equals(level, StringComparison.OrdinalIgnoreCase) == true;
                        }
                        catch
                        {
                            return false;
                        }
                    })
                    .ToList();

                var stats = CalculateLogStats(logEntries);

                return Ok(new
                {
                    FileName = fileName,
                    TotalLines = allLines.Length,
                    DisplayedLines = logEntries.Count,
                    Logs = logEntries,
                    Statistics = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "讀取 Log 內容時發生錯誤: {FileName}", fileName);
                return StatusCode(500, new { Error = "讀取 Log 內容失敗" });
            }
        }

        /// <summary>
        /// 搜尋 Log 內容
        /// </summary>
        [HttpGet("search")]
        public ActionResult<object> SearchLogs(
            [FromQuery] string fileName,
            [FromQuery] string keyword,
            [FromQuery] int maxResults = 100)
        {
            // 🔐 RBAC 存取控制驗證
            var accessResult = ValidateLogAccess();
            if (!accessResult.IsAuthorized)
            {
                return Unauthorized(new { Error = accessResult.ErrorMessage });
            }

            try
            {
                // 🔐 Path Traversal 安全驗證
                if (!ValidateLogFileName(fileName, out var filePath, out var errorMessage))
                {
                    return BadRequest(new { Error = errorMessage });
                }

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { Message = $"檔案不存在: {fileName}" });
                }

                // 使用 FileStream 以 FileShare.ReadWrite 模式讀取
                string[] allLines;
                using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fileStream, System.Text.Encoding.UTF8))
                {
                    var content = reader.ReadToEnd();
                    allLines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                }

                var matchingLines = allLines
                    .Select((line, index) => new { Line = line, LineNumber = index + 1 })
                    .Where(x => x.Line.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    .Take(maxResults)
                    .Select(x => new
                    {
                        LineNumber = x.LineNumber,
                        Content = x.Line,
                        Log = ParseLogLine(x.Line)
                    })
                    .ToList();

                return Ok(new
                {
                    FileName = fileName,
                    Keyword = keyword,
                    TotalMatches = matchingLines.Count,
                    Results = matchingLines
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "搜尋 Log 時發生錯誤");
                return StatusCode(500, new { Error = "搜尋 Log 失敗" });
            }
        }

        /// <summary>
        /// 獲取即時 Log (最新內容)
        /// </summary>
        [HttpGet("realtime")]
        public ActionResult<object> GetRealtimeLogs([FromQuery] int lines = 50)
        {
            // 🔐 RBAC 存取控制驗證
            var accessResult = ValidateLogAccess();
            if (!accessResult.IsAuthorized)
            {
                return Unauthorized(new { Error = accessResult.ErrorMessage });
            }

            try
            {
                var logDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs");
                
                if (!Directory.Exists(logDirectory))
                {
                    return Ok(new { Logs = new List<object>(), Message = "Log 目錄不存在" });
                }

                // 取得最新的 Log 檔案
                var latestFile = Directory.GetFiles(logDirectory, "*.log")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTime)
                    .FirstOrDefault();

                if (latestFile == null)
                {
                    return Ok(new { Logs = new List<object>(), Message = "沒有 Log 檔案" });
                }

                // 使用 FileStream 以 FileShare.ReadWrite 模式讀取，允許在 Serilog 寫入時同時讀取
                string[] allLines;
                using (var fileStream = new FileStream(latestFile.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fileStream, System.Text.Encoding.UTF8))
                {
                    var content = reader.ReadToEnd();
                    allLines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                }

                var logEntries = allLines
                    .TakeLast(lines)
                    .Select(line => ParseLogLine(line))
                    .ToList();

                return Ok(new
                {
                    FileName = latestFile.Name,
                    Logs = logEntries,
                    LastUpdate = latestFile.LastWriteTime
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取即時 Log 時發生錯誤");
                return StatusCode(500, new { Error = "獲取即時 Log 失敗" });
            }
        }

        /// <summary>
        /// 清除舊的 Log 檔案
        /// </summary>
        [HttpDelete("cleanup")]
        public ActionResult<object> CleanupOldLogs([FromQuery] int daysToKeep = 7)
        {
            // 🔐 RBAC 存取控制驗證
            var accessResult = ValidateLogAccess();
            if (!accessResult.IsAuthorized)
            {
                return Unauthorized(new { Error = accessResult.ErrorMessage });
            }

            try
            {
                var logDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs");
                
                if (!Directory.Exists(logDirectory))
                {
                    return Ok(new { Message = "Log 目錄不存在", DeletedCount = 0 });
                }

                var cutoffDate = DateTime.Now.AddDays(-daysToKeep);
                var deletedFiles = new List<string>();

                foreach (var file in Directory.GetFiles(logDirectory, "*.log"))
                {
                    var fileInfo = new FileInfo(file);
                    if (fileInfo.LastWriteTime < cutoffDate)
                    {
                        System.IO.File.Delete(file);
                        deletedFiles.Add(fileInfo.Name);
                        _logger.LogInformation("已刪除舊 Log 檔案: {FileName}", fileInfo.Name);
                    }
                }

                return Ok(new
                {
                    Message = $"已清除 {daysToKeep} 天前的 Log 檔案",
                    DeletedCount = deletedFiles.Count,
                    DeletedFiles = deletedFiles
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "清除 Log 時發生錯誤");
                return StatusCode(500, new { Error = "清除 Log 失敗" });
            }
        }

        /// <summary>
        /// 下載 Log 檔案
        /// </summary>
        [HttpGet("download")]
        public IActionResult DownloadLog([FromQuery] string fileName)
        {
            // 🔐 RBAC 存取控制驗證
            var accessResult = ValidateLogAccess();
            if (!accessResult.IsAuthorized)
            {
                return Unauthorized(new { Error = accessResult.ErrorMessage });
            }

            try
            {
                // 🔐 Path Traversal 安全驗證
                if (!ValidateLogFileName(fileName, out var filePath, out var errorMessage))
                {
                    return BadRequest(new { Error = errorMessage });
                }

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { Error = "Log 檔案不存在" });
                }

                var fileBytes = System.IO.File.ReadAllBytes(filePath);
                // 🔐 Header Manipulation 防護：清理檔名以防止 HTTP Response Splitting
                var safeFileName = CodeUpdateAIBackEnd.Services.HeaderSecurityHelper.SanitizeForHeader(fileName);
                return File(fileBytes, "text/plain", safeFileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "下載 Log 檔案時發生錯誤: {FileName}", fileName);
                return StatusCode(500, new { Error = "下載 Log 檔案時發生錯誤" });
            }
        }

        // Helper Methods
        private static string FormatFileSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }

        private static object ParseLogLine(string line)
        {
            try
            {
                // 🔐 遮罩敏感資訊
                var maskedLine = MaskSensitiveInfo(line);
                
                // 嘗試解析標準格式: [Timestamp] [Level] Message
                var parts = maskedLine.Split(new[] { '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
                
                if (parts.Length >= 3)
                {
                    return new
                    {
                        Timestamp = parts[0].Trim(),
                        Level = parts[1].Trim(),
                        Message = string.Join(" ", parts.Skip(2)).Trim(),
                        Raw = maskedLine
                    };
                }
                
                return new
                {
                    Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Level = "INFO",
                    Message = maskedLine,
                    Raw = maskedLine
                };
            }
            catch
            {
                return new
                {
                    Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Level = "UNKNOWN",
                    Message = "***",
                    Raw = "***"
                };
            }
        }

        /// <summary>
        /// 🔐 遮罩日誌中的敏感資訊（包含 LLM 提示詞、Agent 流程等）
        /// </summary>
        private static string MaskSensitiveInfo(string line)
        {
            if (string.IsNullOrEmpty(line))
                return line;

            // 使用完整的敏感資訊遮罩（包含 API Key、密碼、LLM 提示詞、Agent 流程等）
            return SensitiveDataMaskingService.MaskAllSensitiveInfo(line);
        }

        private static object CalculateLogStats(List<object> logs)
        {
            var stats = new Dictionary<string, int>
            {
                ["INFO"] = 0,
                ["WARN"] = 0,
                ["ERROR"] = 0,
                ["DEBUG"] = 0,
                ["TRACE"] = 0
            };

            foreach (dynamic log in logs)
            {
                string level = log.Level?.ToString()?.ToUpper() ?? "UNKNOWN";
                if (stats.ContainsKey(level))
                {
                    stats[level]++;
                }
                else if (level.Contains("INFO"))
                {
                    stats["INFO"]++;
                }
                else if (level.Contains("WARN"))
                {
                    stats["WARN"]++;
                }
                else if (level.Contains("ERROR"))
                {
                    stats["ERROR"]++;
                }
                else if (level.Contains("DEBUG"))
                {
                    stats["DEBUG"]++;
                }
            }

            return new
            {
                Total = logs.Count,
                Info = stats["INFO"],
                Warning = stats["WARN"],
                Error = stats["ERROR"],
                Debug = stats["DEBUG"],
                Trace = stats["TRACE"]
            };
        }
    }
}
