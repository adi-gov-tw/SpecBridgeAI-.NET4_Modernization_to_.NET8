using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 路徑安全驗證服務
    /// 防止 Path Manipulation（路徑操控）攻擊
    /// 
    /// 功能：
    /// - 驗證路徑是否包含路徑遍歷攻擊模式 (../, ..\, etc.)
    /// - 確保路徑在允許的基底目錄內
    /// - 清理和正規化路徑
    /// - 驗證檔案名稱安全性
    /// </summary>
    public class PathSecurityService
    {
        private readonly ILogger<PathSecurityService> _logger;
        private readonly IConfiguration _configuration;
        
        // 🔐 允許的基底目錄列表（從配置讀取或使用預設值）
        private readonly List<string> _allowedBasePaths;
        
        // 🔐 危險的路徑模式
        private static readonly string[] DangerousPatterns = new[]
        {
            "..",           // 父目錄遍歷
            "..\\",         // Windows 路徑遍歷
            "../",          // Unix 路徑遍歷
            "..%2f",        // URL 編碼的 /
            "..%5c",        // URL 編碼的 \
            "%2e%2e",       // URL 編碼的 ..
            "....\\",       // 雙重遍歷
            "..../",        // 雙重遍歷
            "....//",       // 雙重遍歷
            "..\\..\\",     // 多層遍歷
            "../../",       // 多層遍歷
        };
        
        // 🔐 危險的檔案名稱字元
        private static readonly char[] DangerousFileNameChars = new[]
        {
            '<', '>', ':', '"', '|', '?', '*', '\0',
            '\x01', '\x02', '\x03', '\x04', '\x05', '\x06', '\x07', '\x08',
            '\x09', '\x0A', '\x0B', '\x0C', '\x0D', '\x0E', '\x0F', '\x10',
            '\x11', '\x12', '\x13', '\x14', '\x15', '\x16', '\x17', '\x18',
            '\x19', '\x1A', '\x1B', '\x1C', '\x1D', '\x1E', '\x1F'
        };

        public PathSecurityService(
            ILogger<PathSecurityService> logger,
            IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            
            // 初始化允許的基底目錄
            _allowedBasePaths = new List<string>
            {
                // 從配置讀取
                _configuration["FileStorageSettings:BasePath"] ?? "/app/data",
                // 系統臨時目錄
                Path.GetTempPath(),
                // 應用程式目錄
                AppDomain.CurrentDomain.BaseDirectory
            };
            
            // 正規化所有路徑
            _allowedBasePaths = _allowedBasePaths
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => NormalizePath(p))
                .ToList();
            
            _logger.LogInformation("🔐 PathSecurityService 初始化完成，允許的基底目錄: {Count} 個", _allowedBasePaths.Count);
        }

        /// <summary>
        /// 🔐 驗證路徑是否安全
        /// </summary>
        public PathValidationResult ValidatePath(string? path, string? requiredBasePath = null)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "路徑不可為空"
                };
            }

            // 1. 檢查危險模式
            var lowerPath = path.ToLowerInvariant();
            foreach (var pattern in DangerousPatterns)
            {
                if (lowerPath.Contains(pattern.ToLowerInvariant()))
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: 偵測到危險模式 '{Pattern}' 在路徑 '{Path}'", 
                        pattern, path);
                    return new PathValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "路徑包含不允許的字元或模式",
                        DetectedThreat = $"危險模式: {pattern}"
                    };
                }
            }

            // 2. 正規化路徑
            string normalizedPath;
            try
            {
                normalizedPath = NormalizePath(path);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("🔐 路徑正規化失敗: {Path}, 錯誤: {Error}", path, ex.Message);
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "無效的路徑格式"
                };
            }

            // 3. 如果指定了必要的基底路徑，確保路徑在其下
            if (!string.IsNullOrWhiteSpace(requiredBasePath))
            {
                var normalizedBasePath = NormalizePath(requiredBasePath);
                if (!normalizedPath.StartsWith(normalizedBasePath, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: 路徑 '{Path}' 不在允許的基底目錄 '{BasePath}' 內", 
                        path, requiredBasePath);
                    return new PathValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "路徑超出允許的範圍",
                        DetectedThreat = "路徑遍歷嘗試"
                    };
                }
            }
            else
            {
                // 4. 檢查是否在任何允許的基底目錄內
                var isInAllowedPath = _allowedBasePaths.Any(basePath => 
                    normalizedPath.StartsWith(basePath, StringComparison.OrdinalIgnoreCase));
                
                if (!isInAllowedPath)
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: 路徑 '{Path}' 不在任何允許的基底目錄內", path);
                    return new PathValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "路徑不在允許的範圍內",
                        DetectedThreat = "未授權的路徑存取"
                    };
                }
            }

            return new PathValidationResult
            {
                IsValid = true,
                NormalizedPath = normalizedPath
            };
        }

        /// <summary>
        /// 🔐 驗證並取得安全的檔案路徑
        /// </summary>
        public PathValidationResult ValidateAndGetSafePath(string basePath, string relativePath)
        {
            // 驗證相對路徑不包含危險模式
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "相對路徑不可為空"
                };
            }

            // 檢查相對路徑的危險模式
            var lowerRelativePath = relativePath.ToLowerInvariant();
            foreach (var pattern in DangerousPatterns)
            {
                if (lowerRelativePath.Contains(pattern.ToLowerInvariant()))
                {
                    _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: 相對路徑包含危險模式 '{Pattern}'", pattern);
                    return new PathValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "相對路徑包含不允許的字元",
                        DetectedThreat = $"危險模式: {pattern}"
                    };
                }
            }

            // 組合路徑
            string combinedPath;
            try
            {
                combinedPath = Path.GetFullPath(Path.Combine(basePath, relativePath));
            }
            catch (Exception ex)
            {
                _logger.LogWarning("🔐 路徑組合失敗: Base={BasePath}, Relative={RelativePath}, Error={Error}", 
                    basePath, relativePath, ex.Message);
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "無效的路徑格式"
                };
            }

            // 確保組合後的路徑仍在基底目錄內
            var normalizedBasePath = NormalizePath(basePath);
            if (!combinedPath.StartsWith(normalizedBasePath, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止: 組合路徑 '{CombinedPath}' 逃出基底目錄 '{BasePath}'", 
                    combinedPath, basePath);
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "路徑超出允許的範圍",
                    DetectedThreat = "路徑遍歷嘗試"
                };
            }

            return new PathValidationResult
            {
                IsValid = true,
                NormalizedPath = combinedPath
            };
        }

        /// <summary>
        /// 🔐 驗證檔案名稱是否安全
        /// </summary>
        public PathValidationResult ValidateFileName(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "檔案名稱不可為空"
                };
            }

            // 檢查危險字元
            if (fileName.IndexOfAny(DangerousFileNameChars) >= 0)
            {
                _logger.LogWarning("🔐 不安全的檔案名稱被阻止: 包含危險字元 '{FileName}'", fileName);
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "檔案名稱包含不允許的字元"
                };
            }

            // 檢查路徑分隔符
            if (fileName.Contains('/') || fileName.Contains('\\'))
            {
                _logger.LogWarning("🔐 不安全的檔案名稱被阻止: 包含路徑分隔符 '{FileName}'", fileName);
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "檔案名稱不可包含路徑分隔符"
                };
            }

            // 檢查路徑遍歷
            if (fileName.Contains(".."))
            {
                _logger.LogWarning("🔐 不安全的檔案名稱被阻止: 路徑遍歷嘗試 '{FileName}'", fileName);
                return new PathValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "檔案名稱包含不允許的模式",
                    DetectedThreat = "路徑遍歷嘗試"
                };
            }

            // 清理檔案名稱
            var safeFileName = SanitizeFileName(fileName);

            return new PathValidationResult
            {
                IsValid = true,
                NormalizedPath = safeFileName
            };
        }

        /// <summary>
        /// 🔐 清理檔案名稱，移除危險字元
        /// </summary>
        public string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return string.Empty;

            // 只保留檔案名稱部分（移除任何路徑）
            fileName = Path.GetFileName(fileName);

            // 移除危險字元
            foreach (var c in DangerousFileNameChars)
            {
                fileName = fileName.Replace(c.ToString(), "");
            }

            // 移除路徑遍歷字元
            fileName = fileName.Replace("..", "");
            
            // 使用正則表達式只保留安全字元
            fileName = Regex.Replace(fileName, @"[^\w\.\-\s\u4e00-\u9fff]", "_");

            return fileName.Trim();
        }

        /// <summary>
        /// 🔐 正規化路徑
        /// </summary>
        public string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            // 取得完整路徑（會解析 .. 等相對路徑）
            var fullPath = Path.GetFullPath(path);
            
            // 確保路徑分隔符一致
            fullPath = fullPath.Replace('/', Path.DirectorySeparatorChar);
            
            // 移除結尾的分隔符（除了根目錄）
            if (fullPath.Length > 1 && fullPath.EndsWith(Path.DirectorySeparatorChar))
            {
                fullPath = fullPath.TrimEnd(Path.DirectorySeparatorChar);
            }

            return fullPath;
        }

        /// <summary>
        /// 🔐 添加允許的基底目錄
        /// </summary>
        public void AddAllowedBasePath(string basePath)
        {
            if (!string.IsNullOrWhiteSpace(basePath))
            {
                var normalizedPath = NormalizePath(basePath);
                if (!_allowedBasePaths.Contains(normalizedPath, StringComparer.OrdinalIgnoreCase))
                {
                    _allowedBasePaths.Add(normalizedPath);
                    _logger.LogInformation("🔐 已添加允許的基底目錄: {BasePath}", normalizedPath);
                }
            }
        }
    }

    /// <summary>
    /// 路徑驗證結果
    /// </summary>
    public class PathValidationResult
    {
        public bool IsValid { get; set; }
        public string? NormalizedPath { get; set; }
        public string? ErrorMessage { get; set; }
        public string? DetectedThreat { get; set; }
        
        /// <summary>
        /// 安全的路徑（NormalizedPath 的別名）
        /// </summary>
        public string? SafePath => NormalizedPath;
        
        /// <summary>
        /// 清理後的值（NormalizedPath 的別名，用於檔案名稱驗證）
        /// </summary>
        public string? SanitizedValue => NormalizedPath;
    }

    /// <summary>
    /// 🔐 HTTP Header 安全工具類
    /// 用於防止 Header Manipulation 攻擊（CWE-113）
    /// </summary>
    public static class HeaderSecurityHelper
    {
        // 🔐 Header Manipulation 危險字元（CR/LF 等）
        private static readonly char[] HeaderDangerousChars = new[]
        {
            '\r', '\n',         // CR, LF - HTTP Response Splitting
            '\0',               // Null byte
            '%',                // URL encoding
        };

        /// <summary>
        /// 🔐 清理檔案名稱以用於 HTTP Header（Content-Disposition）
        /// 防止 Header Manipulation / HTTP Response Splitting 攻擊
        /// </summary>
        public static string SanitizeForHeader(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "download";

            // 移除所有 Header 危險字元
            var sanitized = value;
            foreach (var c in HeaderDangerousChars)
            {
                sanitized = sanitized.Replace(c.ToString(), "");
            }

            // 移除 URL 編碼的危險字元
            sanitized = sanitized
                .Replace("%0d", "", StringComparison.OrdinalIgnoreCase)
                .Replace("%0a", "", StringComparison.OrdinalIgnoreCase)
                .Replace("%00", "", StringComparison.OrdinalIgnoreCase);

            // 只保留安全字元：字母、數字、點、底線、連字號
            sanitized = System.Text.RegularExpressions.Regex.Replace(
                sanitized, 
                @"[^\w\.\-]", 
                "_"
            );

            // 確保不為空
            return string.IsNullOrWhiteSpace(sanitized) ? "download" : sanitized.Trim();
        }

        /// <summary>
        /// 🔐 驗證 API Key 格式（防止 Header Injection）
        /// </summary>
        public static bool ValidateApiKeyFormat(string? apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                return false;

            // API Key 不應包含控制字元或 Header 危險字元
            foreach (var c in apiKey)
            {
                if (char.IsControl(c) || c == '\r' || c == '\n')
                    return false;
            }

            return true;
        }
    }
}
