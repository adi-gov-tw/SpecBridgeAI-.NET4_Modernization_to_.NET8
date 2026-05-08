using System.IO.Compression;
using CodeUpdateAI.Interfaces.Service;

namespace CodeUpdateAI.Services
{
    public class FileStorageService : IFileStorageService
    {
        private readonly ILogger<FileStorageService> _logger;
        private readonly string _storagePath;

        public FileStorageService(ILogger<FileStorageService> logger)
        {
            _logger = logger;
            _storagePath = Path.Combine(Path.GetTempPath(), "test-validation");
            Directory.CreateDirectory(_storagePath);
            _logger.LogInformation("FileStorageService initialized. Storage path: {StoragePath}", _storagePath);
        }

        /// <summary>
        /// 儲存檔案
        /// </summary>
        /// <param name="file">檔案</param>
        /// <returns>檔案 ID</returns>
        public async Task<string> SaveFileAsync(IFormFile file)
        {
            var fileId = Guid.NewGuid().ToString();
            var filePath = Path.Combine(_storagePath, fileId);
            Directory.CreateDirectory(filePath);

            _logger.LogInformation("Saving file {FileName} with ID {FileId}", file.FileName, fileId);

            var zipPath = Path.Combine(filePath, "source.zip");
            using (var stream = new FileStream(zipPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // 解壓縮檔案
            var extractPath = Path.Combine(filePath, "extracted");
            try
            {
                ZipFile.ExtractToDirectory(zipPath, extractPath);
                _logger.LogInformation("File extracted successfully to {ExtractPath}", extractPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to extract ZIP file {ZipPath}", zipPath);
                throw new InvalidOperationException("無法解壓縮檔案：請確認檔案格式正確");
            }

            return fileId;
        }

        /// <summary>
        /// 儲存測試專案檔案
        /// </summary>
        /// <param name="file">測試專案檔案</param>
        /// <returns>Job ID</returns>
        public async Task<string> StoreTestProjectAsync(IFormFile file)
        {
            _logger.LogInformation("Storing test project file: {FileName}", file.FileName);
            return await SaveFileAsync(file);
        }

        /// <summary>
        /// 獲取檔案資訊
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>檔案資訊</returns>
        public Task<FileInfo?> GetFileInfoAsync(string fileId)
        {
            var filePath = Path.Combine(_storagePath, fileId, "source.zip");
            if (File.Exists(filePath))
            {
                return Task.FromResult<FileInfo?>(new FileInfo(filePath));
            }
            return Task.FromResult<FileInfo?>(null);
        }

        /// <summary>
        /// 檢查檔案是否存在
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>是否存在</returns>
        public Task<bool> FileExistsAsync(string fileId)
        {
            var filePath = Path.Combine(_storagePath, fileId, "source.zip");
            return Task.FromResult(File.Exists(filePath));
        }

        /// <summary>
        /// 獲取檔案路徑
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>檔案路徑</returns>
        public Task<string?> GetFilePathAsync(string fileId)
        {
            var filePath = Path.Combine(_storagePath, fileId, "source.zip");
            return Task.FromResult(File.Exists(filePath) ? filePath : null);
        }

        /// <summary>
        /// 獲取測試專案路徑
        /// </summary>
        /// <param name="jobId">Job ID</param>
        /// <returns>解壓縮後的專案路徑</returns>
        public string GetTestProjectPath(string jobId)
        {
            var extractPath = Path.Combine(_storagePath, jobId, "extracted");
            if (Directory.Exists(extractPath))
            {
                // 如果 extracted 目錄下只有一個子目錄，返回該子目錄路徑
                var subDirectories = Directory.GetDirectories(extractPath);
                if (subDirectories.Length == 1)
                {
                    return subDirectories[0];
                }
                return extractPath;
            }
            throw new DirectoryNotFoundException($"測試專案目錄不存在: {extractPath}");
        }

        /// <summary>
        /// 刪除檔案
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>是否刪除成功</returns>
        public Task<bool> DeleteFileAsync(string fileId)
        {
            try
            {
                var filePath = Path.Combine(_storagePath, fileId);
                if (Directory.Exists(filePath))
                {
                    Directory.Delete(filePath, true);
                    _logger.LogInformation("Deleted file directory: {FilePath}", filePath);
                    return Task.FromResult(true);
                }
                return Task.FromResult(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to delete file {FileId}", fileId);
                return Task.FromResult(false);
            }
        }

        /// <summary>
        /// 清理過期檔案
        /// </summary>
        /// <param name="olderThanHours">超過多少小時的檔案</param>
        /// <returns>清理的檔案數量</returns>
        public Task<int> CleanupOldFilesAsync(int olderThanHours = 24)
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-olderThanHours);
            var deletedCount = 0;

            try
            {
                if (!Directory.Exists(_storagePath))
                    return Task.FromResult(0);

                var directories = Directory.GetDirectories(_storagePath);
                foreach (var directory in directories)
                {
                    var directoryInfo = new DirectoryInfo(directory);
                    if (directoryInfo.CreationTimeUtc < cutoffTime)
                    {
                        Directory.Delete(directory, true);
                        deletedCount++;
                        _logger.LogInformation("Cleaned up old file directory: {Directory}", directory);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to cleanup old files");
            }

            return Task.FromResult(deletedCount);
        }
    }
}

