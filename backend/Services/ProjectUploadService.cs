
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System.Security;
using System.Xml.Linq;

namespace CodeUpdateAIBackEnd.Services
{
    public class ProjectUploadService : IProjectUploadService
    {
        private readonly string _uploadRoot;
        private readonly ILogger<ProjectUploadService> _logger;
        
        public ProjectUploadService(IOptions<FileStorageSettings> fileStorageSettings, ILogger<ProjectUploadService> logger)
        {
            _uploadRoot = fileStorageSettings.Value.BasePath;
            _logger = logger;
            if (!Directory.Exists(_uploadRoot))
            {
                Directory.CreateDirectory(_uploadRoot);
            }
        }

        // 步驟一:接收檔案上傳
        public async Task<string> UploadProjectArchiveAsync(IFormFile file)
        {
            // 驗證檔案格式
            if (file == null || !file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("只接受 zip 壓縮檔案上傳");

            // 驗證檔案大小
            if (file.Length > 1024 * 1024 * 500) // 500MB 限制
                throw new ArgumentException("檔案大小超過上限");

            // 🔒 安全性增強：淫化文件名，防止路徑遍歷政擊
            var sanitizedFileName = SanitizeFileName(file.FileName);
            if (string.IsNullOrWhiteSpace(sanitizedFileName))
            {
                sanitizedFileName = "upload.zip";
            }

            // 產生唯一ID
            string fileId = Guid.NewGuid().ToString("N");
            string uploadDir = Path.Combine(_uploadRoot, "",fileId);
            Directory.CreateDirectory(uploadDir);

            // 🔒 使用淫化後的文件名
            string filePath = Path.Combine(uploadDir, sanitizedFileName);
            
            // 🔒 驗證最終路徑是否在預期目錄內
            var fullPath = Path.GetFullPath(filePath);
            var expectedPath = Path.GetFullPath(uploadDir);
            if (!fullPath.StartsWith(expectedPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new SecurityException("檢測到不安全的檔案路徑");
            }

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // 自動清理舊專案，保留最近 5 個
            CleanupOldProjects(keepCount: 5);

            return fileId; //後續流程皆用此 ID
        }

        // 步驟二:解壓縮專案檔案
        public string ExtractProjectFiles(string fileId)
        {
            // 🔒 驗證 fileId 格式，防止路徑遍歷
            if (!IsValidFileId(fileId))
            {
                throw new ArgumentException("無效的檔案 ID 格式");
            }

            string uploadDir = Path.Combine(_uploadRoot, fileId);

            // 🔒 驗證目錄存在
            if (!Directory.Exists(uploadDir))
            {
                throw new DirectoryNotFoundException($"上傳目錄不存在: {fileId}");
            }

            // 尋找上傳的 zip 檔案
            var zipFiles = Directory.GetFiles(uploadDir, "*.zip");
            if (zipFiles.Length == 0)
            {
                throw new FileNotFoundException("找不到上傳的 zip 檔案");
            }
            string zipFile = zipFiles[0];

            string extractPath = Path.Combine(uploadDir, "extracted");

            // 驗證檔案存在
            if (!File.Exists(zipFile))
                throw new FileNotFoundException("找不到上傳的 zip 檔案");

            // 🔒 ZIP Bomb 防護：限制解壓縮後的總大小為 2GB
            const long maxExtractedSize = 2L * 1024 * 1024 * 1024; // 2GB
            long totalExtractedSize = 0;

            // 解壓縮
            using (var archive = System.IO.Compression.ZipFile.OpenRead(zipFile))
            {
                foreach (var entry in archive.Entries)
                {
                    totalExtractedSize += entry.Length;
                    
                    // 🔒 檢查總大小
                    if (totalExtractedSize > maxExtractedSize)
                    {
                        throw new InvalidOperationException($"解壓縮檔案過大，可能是 ZIP Bomb 攻擊。限制: {maxExtractedSize / (1024 * 1024)}MB");
                    }

                    // 🔒 驗證檔案名安全性
                    var destinationPath = Path.GetFullPath(Path.Combine(extractPath, entry.FullName));
                    var extractPathFull = Path.GetFullPath(extractPath);
                    
                    if (!destinationPath.StartsWith(extractPathFull, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"檢測到不安全的檔案路徑: {entry.FullName}");
                    }
                }
            }

            // 安全檢查通過，執行解壓縮
            System.IO.Compression.ZipFile.ExtractToDirectory(zipFile, extractPath, overwriteFiles: true);

            // 檢查是否解壓成功
            if (!Directory.Exists(extractPath) || System.IO.Directory.GetFiles(extractPath, "*", System.IO.SearchOption.AllDirectories).Length == 0)
                throw new Exception("解壓縮失敗或資料夾為空");

            return extractPath; //回傳解壓縮後根目錄路徑
        }

        public async Task<(string WebConfigContent, string AppSettingsContent)> GetWebConfigAndConvertAsync(string fileId)
        {
            string extractPath = Path.Combine(_uploadRoot, fileId, "extracted");
            string[] webConfigFiles = Directory.GetFiles(extractPath, "web.config", SearchOption.AllDirectories);

            if (webConfigFiles.Length == 0)
            {
                throw new FileNotFoundException("web.config not found in the extracted project.");
            }

            string webConfigPath = webConfigFiles[0];
            string webConfigContent = await File.ReadAllTextAsync(webConfigPath);

            var doc = XDocument.Parse(webConfigContent);
            var appSettings = doc.Descendants("appSettings").Elements("add").ToDictionary(
                e => e.Attribute("key")?.Value ?? string.Empty,
                e => e.Attribute("value")?.Value ?? string.Empty
            );

            var connectionStrings = doc.Descendants("connectionStrings").Elements("add").ToDictionary(
                e => e.Attribute("name")?.Value ?? string.Empty,
                e => e.Attribute("connectionString")?.Value ?? string.Empty
            );

            var appSettingsJson = new
            {
                AppSettings = appSettings,
                ConnectionStrings = connectionStrings
            };

            string jsonContent = JsonConvert.SerializeObject(appSettingsJson, Formatting.Indented);
            string appSettingsPath = Path.Combine(extractPath, "appsettings.json");

            await File.WriteAllTextAsync(appSettingsPath, jsonContent);

            return (webConfigContent, jsonContent);
        }

        /// <summary>
        /// 清理舊專案，保留最近上傳的指定數量的專案資料夾
        /// </summary>
        /// <param name="keepCount">保留的專案數量，預設 5 個</param>
        private void CleanupOldProjects(int keepCount = 5)
        {
            try
            {
                if (!Directory.Exists(_uploadRoot))
                    return;

                // 獲取所有專案資料夾（不包含 CodeUpdateAIManifests）
                var projectDirs = Directory.GetDirectories(_uploadRoot)
                    .Where(dir => !dir.EndsWith("CodeUpdateAIManifests", StringComparison.OrdinalIgnoreCase))
                    .Select(dir => new DirectoryInfo(dir))
                    .OrderByDescending(d => d.CreationTime)
                    .ToList();

                // 如果專案數量超過保留數量，刪除舊的
                if (projectDirs.Count > keepCount)
                {
                    var dirsToDelete = projectDirs.Skip(keepCount).ToList();
                    
                    foreach (var dir in dirsToDelete)
                    {
                        try
                        {
                            // 刪除專案資料夾
                            Directory.Delete(dir.FullName, recursive: true);
                            
                            // 刪除對應的 manifest 資料夾
                            var manifestDir = Path.Combine(_uploadRoot, "CodeUpdateAIManifests", dir.Name);
                            if (Directory.Exists(manifestDir))
                            {
                                Directory.Delete(manifestDir, recursive: true);
                            }
                            
                            // 🔐 System Information Leak 修正：使用 Logger 而非 Console.WriteLine
                            _logger.LogInformation("✅ 已清理舊專案: {ProjectName} (建立於 {CreationTime:yyyy-MM-dd HH:mm:ss})", 
                                dir.Name, dir.CreationTime);
                        }
                        catch (Exception ex)
                        {
                            // 🔐 System Information Leak 修正：不向外部輸出 ex.Message
                            _logger.LogWarning(ex, "⚠️ 清理專案失敗: {ProjectName}", dir.Name);
                        }
                    }
                    
                    // 🔐 System Information Leak 修正：使用 Logger
                    _logger.LogInformation("🗑️ 專案清理完成，保留 {KeepCount} 個最新專案，刪除 {DeleteCount} 個舊專案", 
                        keepCount, dirsToDelete.Count);
                }
            }
            catch (Exception ex)
            {
                // 🔐 System Information Leak 修正：不向外部輸出 ex.Message
                _logger.LogError(ex, "❌ 清理舊專案時發生錯誤");
            }
        }

        /// <summary>
        /// 🔒 淫化文件名，移除危險字元，防止路徑遍歷攻擊
        /// </summary>
        private static string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return string.Empty;

            // 移除路徑分隔符和其他危險字元
            var invalidChars = Path.GetInvalidFileNameChars()
                .Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' })
                .Distinct()
                .ToArray();

            var sanitized = string.Join("", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));

            // 限制文件名長度
            if (sanitized.Length > 200)
            {
                var extension = Path.GetExtension(sanitized);
                sanitized = sanitized.Substring(0, 200 - extension.Length) + extension;
            }

            return sanitized;
        }

        /// <summary>
        /// 🔒 驗證 fileId 格式，防止路徑遍歷攻擊
        /// </summary>
        private static bool IsValidFileId(string fileId)
        {
            // fileId 應該是 32 位的十六進位字串 (Guid.ToString("N"))
            if (string.IsNullOrWhiteSpace(fileId) || fileId.Length != 32)
                return false;

            // 只允許字母和數字
            return fileId.All(c => char.IsLetterOrDigit(c));
        }
    }
}

