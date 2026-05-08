using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 檔案上傳安全驗證服務
    /// 
    /// 安全功能：
    /// - 驗證檔案類型（基於內容而非只是副檔名）
    /// - 副檔名白名單
    /// - 檔案大小限制
    /// - 檔案名稱清理（防止路徑遍歷）
    /// - 隨機化檔案名稱
    /// </summary>
    public class FileUploadSecurityService
    {
        private readonly ILogger<FileUploadSecurityService> _logger;
        private readonly IConfiguration _configuration;

        // 🔐 允許的副檔名白名單
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            // 壓縮檔
            ".zip",
            
            // 程式碼檔案
            ".cs",
            ".csproj",
            ".sln",
            ".config",
            ".json",
            ".xml",
            ".xaml",
            ".cshtml",
            ".razor",
            ".html",
            ".css",
            ".js",
            ".ts",
            ".tsx",
            ".jsx",
            ".vue",
            ".py",
            ".java",
            ".cpp",
            ".c",
            ".h",
            ".hpp",
            ".go",
            ".rs",
            ".rb",
            ".php",
            ".sql",
            ".sh",
            ".bat",
            ".ps1",
            ".yaml",
            ".yml",
            ".md",
            ".txt",
            ".gitignore",
            ".editorconfig",
            ".resx",
            ".settings",
            ".vb",
            ".aspx",
            ".ascx",
            ".asmx",
            ".ashx",
            ".master",
            ".asax"
        };

        // 🔐 危險的副檔名黑名單（即使在白名單中也要額外檢查）
        private static readonly HashSet<string> DangerousExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".exe",
            ".dll",
            ".scr",
            ".msi",
            ".com",
            ".cmd",
            ".vbs",
            ".vbe",
            ".jse",
            ".wsf",
            ".wsh",
            ".pif",
            ".application",
            ".gadget",
            ".msp",
            ".msc",
            ".jar",
            ".hta",
            ".cpl",
            ".msu",
            ".reg"
        };

        // 🔐 ZIP 檔案的 Magic Bytes
        private static readonly byte[] ZipMagicBytes = { 0x50, 0x4B, 0x03, 0x04 };
        private static readonly byte[] ZipEmptyMagicBytes = { 0x50, 0x4B, 0x05, 0x06 };

        // 🔐 檔案名稱清理的正則表達式
        private static readonly Regex InvalidFileNameChars = new(
            @"[<>:""/\\|?*\x00-\x1f]|^\.+$|^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // 🔐 路徑遍歷模式
        private static readonly Regex PathTraversalPattern = new(
            @"(\.\.[\\/])|[\\/]\.\.|(^|\/)\.\.($|[\\/])",
            RegexOptions.Compiled);

        public FileUploadSecurityService(
            ILogger<FileUploadSecurityService> logger,
            IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
        }

        /// <summary>
        /// 驗證上傳的檔案
        /// </summary>
        public async Task<FileValidationResult> ValidateFileAsync(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return new FileValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "檔案不可為空"
                };
            }

            // 1. 驗證檔案大小
            var maxSizeMB = _configuration.GetValue<int>("Security:MaxUploadFileSizeMB", 200);
            var maxSizeBytes = maxSizeMB * 1024 * 1024L;
            if (file.Length > maxSizeBytes)
            {
                _logger.LogWarning("🔐 檔案大小超過限制: {Size}MB > {MaxSize}MB", 
                    file.Length / 1024 / 1024, maxSizeMB);
                return new FileValidationResult
                {
                    IsValid = false,
                    ErrorMessage = $"檔案大小超過限制（最大 {maxSizeMB}MB）"
                };
            }

            // 2. 驗證並清理檔案名稱
            var originalFileName = file.FileName;
            var cleanFileName = SanitizeFileName(originalFileName);
            
            if (string.IsNullOrWhiteSpace(cleanFileName))
            {
                _logger.LogWarning("🔐 無效的檔案名稱: {FileName}", originalFileName);
                return new FileValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "無效的檔案名稱"
                };
            }

            // 3. 驗證副檔名
            var extension = Path.GetExtension(cleanFileName).ToLowerInvariant();
            
            if (DangerousExtensions.Contains(extension))
            {
                _logger.LogWarning("🔐 危險的檔案類型被阻止: {Extension}", extension);
                return new FileValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "不允許上傳此類型的檔案"
                };
            }

            if (!AllowedExtensions.Contains(extension))
            {
                _logger.LogWarning("🔐 不允許的副檔名: {Extension}", extension);
                return new FileValidationResult
                {
                    IsValid = false,
                    ErrorMessage = $"不允許的檔案類型: {extension}"
                };
            }

            // 4. 驗證檔案內容（Magic Bytes）
            if (extension == ".zip")
            {
                var isValidZip = await ValidateZipFileAsync(file);
                if (!isValidZip.IsValid)
                {
                    return isValidZip;
                }
            }

            // 5. 生成安全的檔案名稱
            var safeFileName = GenerateSafeFileName(cleanFileName);

            _logger.LogInformation("✅ 檔案驗證通過: {OriginalName} -> {SafeName}", 
                originalFileName, safeFileName);

            return new FileValidationResult
            {
                IsValid = true,
                OriginalFileName = originalFileName,
                SanitizedFileName = cleanFileName,
                SafeFileName = safeFileName,
                Extension = extension,
                FileSize = file.Length
            };
        }

        /// <summary>
        /// 驗證 ZIP 檔案
        /// </summary>
        private async Task<FileValidationResult> ValidateZipFileAsync(IFormFile file)
        {
            try
            {
                // 讀取檔案頭驗證 Magic Bytes
                using var stream = file.OpenReadStream();
                var buffer = new byte[4];
                var bytesRead = await stream.ReadAsync(buffer.AsMemory(0, 4));
                if (bytesRead < 4)
                {
                    return new FileValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "無法讀取檔案內容"
                    };
                }
                stream.Position = 0;

                // 驗證 ZIP Magic Bytes
                if (!buffer.Take(4).SequenceEqual(ZipMagicBytes) && 
                    !buffer.Take(4).SequenceEqual(ZipEmptyMagicBytes))
                {
                    _logger.LogWarning("🔐 無效的 ZIP 檔案格式（Magic Bytes 不匹配）");
                    return new FileValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "無效的 ZIP 檔案格式"
                    };
                }

                // 驗證 ZIP 內容
                try
                {
                    using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
                    
                    foreach (var entry in archive.Entries)
                    {
                        // 檢查路徑遍歷
                        if (PathTraversalPattern.IsMatch(entry.FullName))
                        {
                            _logger.LogWarning("🔐 ZIP 中發現路徑遍歷攻擊: {EntryName}", entry.FullName);
                            return new FileValidationResult
                            {
                                IsValid = false,
                                ErrorMessage = "ZIP 檔案包含無效的路徑"
                            };
                        }

                        // 檢查危險的副檔名
                        var entryExtension = Path.GetExtension(entry.Name).ToLowerInvariant();
                        if (DangerousExtensions.Contains(entryExtension))
                        {
                            _logger.LogWarning("🔐 ZIP 中包含危險檔案: {EntryName}", entry.FullName);
                            return new FileValidationResult
                            {
                                IsValid = false,
                                ErrorMessage = $"ZIP 檔案包含不允許的檔案類型: {entryExtension}"
                            };
                        }

                        // 檢查解壓後的檔案大小（防止 ZIP 炸彈）
                        var maxUncompressedSizeMB = _configuration.GetValue<int>("Security:MaxUncompressedSizeMB", 500);
                        if (entry.Length > maxUncompressedSizeMB * 1024 * 1024L)
                        {
                            _logger.LogWarning("🔐 ZIP 中的檔案過大: {EntryName} ({Size}MB)", 
                                entry.FullName, entry.Length / 1024 / 1024);
                            return new FileValidationResult
                            {
                                IsValid = false,
                                ErrorMessage = "ZIP 檔案中的單一檔案過大"
                            };
                        }
                    }
                }
                catch (InvalidDataException)
                {
                    _logger.LogWarning("🔐 損壞或無效的 ZIP 檔案");
                    return new FileValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "損壞或無效的 ZIP 檔案"
                    };
                }

                return new FileValidationResult { IsValid = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "驗證 ZIP 檔案時發生錯誤");
                return new FileValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "檔案驗證失敗"
                };
            }
        }

        /// <summary>
        /// 清理檔案名稱
        /// </summary>
        public string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return string.Empty;

            // 1. 只保留檔案名稱部分（移除路徑）
            var name = Path.GetFileName(fileName);

            // 2. 移除或替換無效字元
            name = InvalidFileNameChars.Replace(name, "_");

            // 3. 移除開頭的點（隱藏檔案）
            name = name.TrimStart('.');

            // 4. 限制長度
            if (name.Length > 200)
            {
                var extension = Path.GetExtension(name);
                var nameWithoutExt = Path.GetFileNameWithoutExtension(name);
                name = nameWithoutExt[..(200 - extension.Length)] + extension;
            }

            return name;
        }

        /// <summary>
        /// 生成安全的隨機檔案名稱
        /// </summary>
        public string GenerateSafeFileName(string originalFileName)
        {
            var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
            var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            var randomPart = Guid.NewGuid().ToString("N")[..8];
            
            // 保留原始檔名的一部分用於識別
            var nameWithoutExt = Path.GetFileNameWithoutExtension(originalFileName);
            var safeName = SanitizeFileName(nameWithoutExt);
            if (safeName.Length > 20)
            {
                safeName = safeName[..20];
            }

            return $"{safeName}_{timestamp}_{randomPart}{extension}";
        }

        /// <summary>
        /// 驗證檔案路徑是否安全
        /// </summary>
        public bool IsPathSafe(string path, string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            try
            {
                // 正規化路徑
                var fullPath = Path.GetFullPath(path);
                var fullBase = Path.GetFullPath(baseDirectory);

                // 確保路徑在基礎目錄內
                return fullPath.StartsWith(fullBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                       fullPath.Equals(fullBase, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// 檔案驗證結果
    /// </summary>
    public class FileValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public string? OriginalFileName { get; set; }
        public string? SanitizedFileName { get; set; }
        public string? SafeFileName { get; set; }
        public string? Extension { get; set; }
        public long FileSize { get; set; }
    }
}
