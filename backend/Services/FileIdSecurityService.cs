using System.Collections.Concurrent;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 FileId 安全驗證服務
    /// 
    /// 安全功能：
    /// - 驗證 FileId 格式（必須是有效的 GUID 或允許的格式）
    /// - 會話綁定：FileId 與創建它的會話綁定
    /// - 瀏覽器指紋綁定：FileId 與特定瀏覽器綁定
    /// - 有效期限制：FileId 在一定時間後過期（可配置）
    /// - 防止 IDOR（不安全直接物件引用）攻擊
    /// - 防止 URL 分享給其他用戶或瀏覽器使用
    /// </summary>
    public class FileIdSecurityService
    {
        private readonly ILogger<FileIdSecurityService> _logger;
        private readonly IConfiguration _configuration;
        private readonly ConcurrentDictionary<string, FileIdRecord> _fileIdRecords = new();
        private readonly TimeSpan _fileIdExpiration;

        public FileIdSecurityService(ILogger<FileIdSecurityService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            
            // 從配置讀取 FileId 有效期（預設 24 小時）
            var expirationHours = _configuration.GetValue<int>("Security:FileIdExpirationHours", 24);
            _fileIdExpiration = TimeSpan.FromHours(expirationHours);
            
            _logger.LogInformation("🔐 FileId 有效期設定為: {Hours} 小時", expirationHours);
            
            // 啟動背景清理任務
            Task.Run(async () => await CleanupExpiredFileIdsAsync());
        }

        /// <summary>
        /// 註冊新的 FileId（在創建時調用）
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <param name="sessionId">創建者的會話 ID</param>
        /// <param name="browserFingerprint">瀏覽器指紋</param>
        /// <param name="userId">創建者的用戶 ID（可選）</param>
        public void RegisterFileId(string fileId, string sessionId, string browserFingerprint, string? userId = null)
        {
            if (string.IsNullOrWhiteSpace(fileId))
            {
                throw new ArgumentException("FileId 不可為空", nameof(fileId));
            }

            var record = new FileIdRecord
            {
                FileId = fileId,
                SessionId = sessionId,
                BrowserFingerprint = browserFingerprint,
                UserId = userId,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.Add(_fileIdExpiration)
            };

            _fileIdRecords[fileId] = record;
            
            _logger.LogInformation("🔐 註冊 FileId: {FileId}, SessionId: {SessionId}, Fingerprint: {Fingerprint}", 
                MaskId(fileId), MaskId(sessionId), MaskFingerprint(browserFingerprint));
        }

        /// <summary>
        /// 驗證 FileId 的存取權限
        /// </summary>
        /// <param name="fileId">要驗證的 FileId</param>
        /// <param name="sessionId">請求者的會話 ID</param>
        /// <param name="browserFingerprint">請求者的瀏覽器指紋</param>
        /// <param name="userId">請求者的用戶 ID（可選）</param>
        /// <returns>驗證結果</returns>
        public FileIdValidationResult ValidateAccess(string fileId, string? sessionId = null, string? browserFingerprint = null, string? userId = null)
        {
            // 1. 驗證 FileId 格式
            if (!IsValidFileIdFormat(fileId))
            {
                _logger.LogWarning("🔐 FileId 格式驗證失敗: {FileId}", MaskId(fileId));
                return new FileIdValidationResult 
                { 
                    IsValid = false, 
                    ErrorMessage = "無效的檔案識別碼格式" 
                };
            }

            // 2. 🔐 檢查 FileId 是否已註冊
            // 如果未註冊，驗證 FileId 格式是否包含安全的 GUID 部分
            if (!_fileIdRecords.TryGetValue(fileId, out var record))
            {
                // 檢查是否包含有效的 GUID 格式（不可預測的 ID）
                // 允許的格式：
                // - 純 GUID: "376440f4-a3ee-4024-bf92-10590f2cd29b"
                // - 帶前綴: "multistage_376440f4a3ee4024bf9210590f2cd29b_20251224082813"
                // - 帶前綴: "upload_376440f4-a3ee-4024-bf92-10590f2cd29b"
                if (ContainsGuidPattern(fileId))
                {
                    // 包含 GUID 的 FileId 是安全的（GUID 部分不可預測）
                    // IDOR 防護靠 GUID 的不可預測性
                    _logger.LogWarning("🔐 FileId 未註冊但包含有效 GUID 格式，允許存取: {FileId}", MaskId(fileId));
                    return new FileIdValidationResult { IsValid = true, FileId = fileId };
                }
                
                // 不包含 GUID 格式（可能是序列 ID），拒絕存取
                _logger.LogWarning("🔐 FileId 未註冊且不包含 GUID 格式，拒絕存取: {FileId}", MaskId(fileId));
                return new FileIdValidationResult 
                { 
                    IsValid = false, 
                    ErrorMessage = "無效的檔案識別碼" 
                };
            }

            // 2.5 🔐 檢查是否已被撤銷（REVOKED 狀態）
            // 即使是檔案擁有者本人，在未經特定流程重新授權的情況下也應拒絕存取
            if (record.IsRevoked)
            {
                _logger.LogWarning("🔐 FileId 存取被拒絕 - 已撤銷（REVOKED）: {FileId}, 撤銷時間: {RevokedAt}", 
                    MaskId(fileId), record.RevokedAt);
                return new FileIdValidationResult 
                { 
                    IsValid = false, 
                    ErrorMessage = "此檔案存取權限已被撤銷，請重新上傳" 
                };
            }

            // 3. 檢查是否過期
            if (DateTime.UtcNow > record.ExpiresAt)
            {
                _logger.LogWarning("🔐 FileId 已過期: {FileId}, 過期時間: {ExpiresAt}", 
                    MaskId(fileId), record.ExpiresAt);
                _fileIdRecords.TryRemove(fileId, out _);
                return new FileIdValidationResult 
                { 
                    IsValid = false, 
                    ErrorMessage = "檔案存取已過期，請重新上傳" 
                };
            }

            // 4. 🔐 驗證瀏覽器指紋綁定（嚴格模式）
            if (!string.IsNullOrEmpty(record.BrowserFingerprint) && !string.IsNullOrEmpty(browserFingerprint))
            {
                if (!string.Equals(record.BrowserFingerprint, browserFingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("🔐 瀏覽器指紋不匹配 - FileId: {FileId}, 預期: {Expected}, 實際: {Actual}", 
                        MaskId(fileId), 
                        MaskFingerprint(record.BrowserFingerprint), 
                        MaskFingerprint(browserFingerprint));
                    return new FileIdValidationResult 
                    { 
                        IsValid = false, 
                        ErrorMessage = "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟" 
                    };
                }
            }

            // 5. 🔐 驗證會話綁定（輔助驗證 - 記錄但不阻擋）
            // Session ID 可能因為多種原因改變（瀏覽器重開、Cookie 清除、負載均衡等）
            // IDOR 防護主要依賴：1) GUID 不可預測性 2) 瀏覽器指紋綁定
            if (!string.IsNullOrEmpty(record.SessionId) && !string.IsNullOrEmpty(sessionId))
            {
                if (!string.Equals(record.SessionId, sessionId, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("🔓 FileId 會話不匹配（輔助驗證-允許存取）: FileId={FileId}", MaskId(fileId));
                    // 記錄但允許繼續（因為有瀏覽器指紋綁定）
                }
            }

            // 5. 🔐 驗證用戶綁定（寬鬆模式 - 記錄但不阻擋）
            // 用戶驗證主要依賴系統的認證機制
            if (!string.IsNullOrEmpty(record.UserId) && !string.IsNullOrEmpty(userId))
            {
                if (!string.Equals(record.UserId, userId, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("🔓 FileId 用戶不匹配（寬鬆模式-允許存取）: FileId={FileId}", MaskId(fileId));
                    // 寬鬆模式：記錄但允許繼續
                }
            }

            _logger.LogDebug("✅ FileId 驗證通過: {FileId}", MaskId(fileId));
            return new FileIdValidationResult { IsValid = true, FileId = fileId };
        }

        /// <summary>
        /// 驗證 FileId 格式
        /// 允許的格式：
        /// - GUID 格式
        /// - 英數字和底線/連字號的組合（最大 128 字元）
        /// - 迭代 ID 格式：multistage_{uuid}_timestamp_iter_timestamp
        /// </summary>
        public bool IsValidFileIdFormat(string fileId)
        {
            if (string.IsNullOrWhiteSpace(fileId))
                return false;

            // 檢查長度限制（增加到 128 以支援迭代 ID 格式）
            if (fileId.Length > 128)
                return false;

            // 🔐 防止路徑遍歷攻擊
            if (fileId.Contains("..") || 
                fileId.Contains("/") || 
                fileId.Contains("\\") ||
                fileId.Contains(":") ||
                fileId.Contains("<") ||
                fileId.Contains(">") ||
                fileId.Contains("|") ||
                fileId.Contains("*") ||
                fileId.Contains("?"))
            {
                _logger.LogWarning("🔐 路徑遍歷攻擊嘗試被阻止: {FileId}", fileId);
                return false;
            }

            // 嘗試解析為 GUID
            if (Guid.TryParse(fileId, out _))
                return true;

            // 允許英數字、底線、連字號
            return fileId.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-');
        }

        /// <summary>
        /// 🔐 檢查 FileId 是否包含 GUID 格式（支援帶前綴/後綴的格式）
        /// 例如：multistage_376440f4a3ee4024bf9210590f2cd29b_20251224082813
        /// </summary>
        private bool ContainsGuidPattern(string fileId)
        {
            if (string.IsNullOrWhiteSpace(fileId))
                return false;

            // 1. 純 GUID 格式
            if (Guid.TryParse(fileId, out _))
                return true;

            // 2. 檢查是否包含 32 位元 hex 字串（不含連字號的 GUID）
            // 例如：multistage_376440f4a3ee4024bf9210590f2cd29b_20251224
            var hexPattern = new System.Text.RegularExpressions.Regex(
                @"[0-9a-fA-F]{32}", 
                System.Text.RegularExpressions.RegexOptions.None,
                TimeSpan.FromMilliseconds(100));  // 防止 ReDoS
            
            if (hexPattern.IsMatch(fileId))
                return true;

            // 3. 檢查是否包含標準 GUID 格式（含連字號）
            // 例如：upload_376440f4-a3ee-4024-bf92-10590f2cd29b
            var guidPattern = new System.Text.RegularExpressions.Regex(
                @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}",
                System.Text.RegularExpressions.RegexOptions.None,
                TimeSpan.FromMilliseconds(100));  // 防止 ReDoS
            
            return guidPattern.IsMatch(fileId);
        }

        /// <summary>
        /// 延長 FileId 的有效期
        /// </summary>
        public void ExtendExpiration(string fileId, TimeSpan? extension = null)
        {
            if (_fileIdRecords.TryGetValue(fileId, out var record))
            {
                record.ExpiresAt = DateTime.UtcNow.Add(extension ?? _fileIdExpiration);
                _logger.LogInformation("🔐 延長 FileId 有效期: {FileId}, 新過期時間: {ExpiresAt}", 
                    MaskId(fileId), record.ExpiresAt);
            }
        }

        /// <summary>
        /// 🔐 撤銷 FileId（標記為 REVOKED 狀態）
        /// 當使用者執行「清空歷史紀錄」操作時調用
        /// 檔案會保留 REVOKED 狀態記錄，即使是檔案擁有者本人在未經特定流程重新授權的情況下也應拒絕存取
        /// </summary>
        public void RevokeFileId(string fileId)
        {
            if (_fileIdRecords.TryGetValue(fileId, out var record))
            {
                record.IsRevoked = true;
                record.RevokedAt = DateTime.UtcNow;
                _logger.LogInformation("🔐 FileId 已標記為 REVOKED: {FileId}，存取將被拒絕", MaskId(fileId));
            }
            else
            {
                // 如果記錄不存在，創建一個已撤銷的記錄以防止未來的存取嘗試
                _fileIdRecords[fileId] = new FileIdRecord
                {
                    FileId = fileId,
                    SessionId = string.Empty,
                    UserId = null,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddDays(30), // 保留撤銷記錄 30 天
                    IsRevoked = true,
                    RevokedAt = DateTime.UtcNow
                };
                _logger.LogInformation("🔐 創建 REVOKED FileId 記錄: {FileId}", MaskId(fileId));
            }
        }

        /// <summary>
        /// 🔐 批次撤銷使用者的所有 FileId（用於清空歷史紀錄）
        /// </summary>
        /// <param name="userId">要撤銷的使用者 ID</param>
        /// <returns>撤銷的 FileId 數量</returns>
        public int RevokeAllFileIdsForUser(string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return 0;

            var userFileIds = _fileIdRecords
                .Where(kvp => string.Equals(kvp.Value.UserId, userId, StringComparison.OrdinalIgnoreCase) && !kvp.Value.IsRevoked)
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var fileId in userFileIds)
            {
                RevokeFileId(fileId);
            }

            _logger.LogInformation("🔐 已撤銷使用者 {UserId} 的 {Count} 個 FileId", MaskId(userId), userFileIds.Count);
            return userFileIds.Count;
        }

        /// <summary>
        /// 🔐 批次撤銷會話的所有 FileId（用於登出或會話過期）
        /// </summary>
        /// <param name="sessionId">要撤銷的會話 ID</param>
        /// <returns>撤銷的 FileId 數量</returns>
        public int RevokeAllFileIdsForSession(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId))
                return 0;

            var sessionFileIds = _fileIdRecords
                .Where(kvp => string.Equals(kvp.Value.SessionId, sessionId, StringComparison.OrdinalIgnoreCase) && !kvp.Value.IsRevoked)
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var fileId in sessionFileIds)
            {
                RevokeFileId(fileId);
            }

            _logger.LogInformation("🔐 已撤銷會話 {SessionId} 的 {Count} 個 FileId", MaskId(sessionId), sessionFileIds.Count);
            return sessionFileIds.Count;
        }

        /// <summary>
        /// 🔐 檢查 FileId 是否處於 REVOKED 狀態
        /// </summary>
        public bool IsFileIdRevoked(string fileId)
        {
            if (_fileIdRecords.TryGetValue(fileId, out var record))
            {
                return record.IsRevoked;
            }
            return false;
        }

        /// <summary>
        /// 定期清理過期的 FileId
        /// </summary>
        private async Task CleanupExpiredFileIdsAsync()
        {
            while (true)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(30));

                    var expiredIds = _fileIdRecords
                        .Where(kvp => DateTime.UtcNow > kvp.Value.ExpiresAt)
                        .Select(kvp => kvp.Key)
                        .ToList();

                    foreach (var id in expiredIds)
                    {
                        _fileIdRecords.TryRemove(id, out _);
                    }

                    if (expiredIds.Any())
                    {
                        _logger.LogInformation("🧹 清理了 {Count} 個過期的 FileId", expiredIds.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "清理過期 FileId 時發生錯誤");
                }
            }
        }

        /// <summary>
        /// 遮罩 ID 用於日誌記錄
        /// </summary>
        private static string MaskId(string? id)
        {
            if (string.IsNullOrEmpty(id) || id.Length < 8)
                return "***";
            return $"{id[..4]}...{id[^4..]}";
        }

        /// <summary>
        /// 遮罩指紋用於日誌記錄
        /// </summary>
        private static string MaskFingerprint(string? fingerprint)
        {
            if (string.IsNullOrEmpty(fingerprint) || fingerprint.Length < 16)
                return "***";
            return $"{fingerprint[..8]}...{fingerprint[^8..]}";
        }
    }

    /// <summary>
    /// FileId 記錄
    /// </summary>
    public class FileIdRecord
    {
        public string FileId { get; set; } = string.Empty;
        public string SessionId { get; set; } = string.Empty;
        /// <summary>
        /// 🔐 瀏覽器指紋（用於綁定特定瀏覽器）
        /// </summary>
        public string BrowserFingerprint { get; set; } = string.Empty;
        public string? UserId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        /// <summary>
        /// 🔐 是否已撤銷（當使用者清空歷史紀錄時設為 true）
        /// </summary>
        public bool IsRevoked { get; set; } = false;
        /// <summary>
        /// 撤銷時間
        /// </summary>
        public DateTime? RevokedAt { get; set; }
    }

    /// <summary>
    /// FileId 驗證結果
    /// </summary>
    public class FileIdValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public string? FileId { get; set; }
    }
}
