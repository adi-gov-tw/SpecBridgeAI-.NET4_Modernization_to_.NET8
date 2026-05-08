using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 下載令牌服務
    /// 
    /// 安全功能：
    /// - 生成一次性下載令牌，防止任意檔案下載漏洞
    /// - 令牌綁定到特定的 conversionId
    /// - 令牌有時效性（預設 30 分鐘）
    /// - 使用後立即失效（一次性使用）
    /// </summary>
    public class DownloadTokenService
    {
        private readonly ILogger<DownloadTokenService> _logger;
        private readonly ConcurrentDictionary<string, DownloadToken> _tokens = new();
        private readonly TimeSpan _tokenExpiration = TimeSpan.FromMinutes(30);

        public DownloadTokenService(ILogger<DownloadTokenService> logger)
        {
            _logger = logger;
            
            // 啟動背景清理任務，定期清理過期的令牌
            Task.Run(async () => await CleanupExpiredTokensAsync());
        }

        /// <summary>
        /// 生成一次性下載令牌
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        /// <param name="sessionId">會話 ID（可選，用於綁定用戶會話）</param>
        /// <returns>下載令牌</returns>
        public string GenerateToken(string conversionId, string? sessionId = null)
        {
            // 生成安全的隨機令牌
            var tokenBytes = RandomNumberGenerator.GetBytes(32);
            var token = Convert.ToBase64String(tokenBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');

            var downloadToken = new DownloadToken
            {
                Token = token,
                ConversionId = conversionId,
                SessionId = sessionId,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.Add(_tokenExpiration),
                IsUsed = false
            };

            _tokens[token] = downloadToken;
            
            _logger.LogInformation("🔑 生成下載令牌: ConversionId={ConversionId}, 有效期至: {ExpiresAt}", 
                conversionId, downloadToken.ExpiresAt);

            return token;
        }

        /// <summary>
        /// 驗證並消費下載令牌（一次性使用）
        /// </summary>
        /// <param name="token">下載令牌</param>
        /// <param name="conversionId">期望的轉換任務 ID</param>
        /// <param name="sessionId">會話 ID（可選，用於驗證會話綁定）</param>
        /// <returns>驗證結果</returns>
        public DownloadTokenValidationResult ValidateAndConsumeToken(string token, string conversionId, string? sessionId = null)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("🔐 令牌驗證失敗: 令牌為空");
                return new DownloadTokenValidationResult { IsValid = false, ErrorMessage = "下載令牌不可為空" };
            }

            if (!_tokens.TryGetValue(token, out var downloadToken))
            {
                _logger.LogWarning("🔐 令牌驗證失敗: 令牌不存在或已被使用 - Token={Token}", MaskToken(token));
                return new DownloadTokenValidationResult { IsValid = false, ErrorMessage = "無效的下載令牌" };
            }

            // 檢查令牌是否已使用
            if (downloadToken.IsUsed)
            {
                _logger.LogWarning("🔐 令牌驗證失敗: 令牌已被使用 - Token={Token}", MaskToken(token));
                _tokens.TryRemove(token, out _);
                return new DownloadTokenValidationResult { IsValid = false, ErrorMessage = "下載令牌已被使用" };
            }

            // 檢查令牌是否過期
            if (DateTime.UtcNow > downloadToken.ExpiresAt)
            {
                _logger.LogWarning("🔐 令牌驗證失敗: 令牌已過期 - Token={Token}", MaskToken(token));
                _tokens.TryRemove(token, out _);
                return new DownloadTokenValidationResult { IsValid = false, ErrorMessage = "下載令牌已過期" };
            }

            // 檢查 conversionId 是否匹配
            if (!string.Equals(downloadToken.ConversionId, conversionId, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("🔐 令牌驗證失敗: ConversionId 不匹配 - 期望={Expected}, 實際={Actual}", 
                    downloadToken.ConversionId, conversionId);
                return new DownloadTokenValidationResult { IsValid = false, ErrorMessage = "下載令牌與資源不匹配" };
            }

            // 檢查會話綁定（如果啟用）
            if (!string.IsNullOrEmpty(downloadToken.SessionId) && 
                !string.Equals(downloadToken.SessionId, sessionId, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("🔐 令牌驗證失敗: SessionId 不匹配");
                return new DownloadTokenValidationResult { IsValid = false, ErrorMessage = "會話驗證失敗" };
            }

            // 標記令牌為已使用並移除
            downloadToken.IsUsed = true;
            _tokens.TryRemove(token, out _);
            
            _logger.LogInformation("✅ 下載令牌驗證成功並已消費: ConversionId={ConversionId}", conversionId);

            return new DownloadTokenValidationResult 
            { 
                IsValid = true, 
                ConversionId = downloadToken.ConversionId 
            };
        }

        /// <summary>
        /// 撤銷指定 conversionId 的所有令牌
        /// </summary>
        public void RevokeTokensForConversion(string conversionId)
        {
            var tokensToRemove = _tokens
                .Where(kvp => kvp.Value.ConversionId == conversionId)
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var token in tokensToRemove)
            {
                _tokens.TryRemove(token, out _);
            }

            _logger.LogInformation("🔐 已撤銷 {Count} 個下載令牌: ConversionId={ConversionId}", 
                tokensToRemove.Count, conversionId);
        }

        /// <summary>
        /// 定期清理過期的令牌
        /// </summary>
        private async Task CleanupExpiredTokensAsync()
        {
            while (true)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(5));

                    var expiredTokens = _tokens
                        .Where(kvp => DateTime.UtcNow > kvp.Value.ExpiresAt)
                        .Select(kvp => kvp.Key)
                        .ToList();

                    foreach (var token in expiredTokens)
                    {
                        _tokens.TryRemove(token, out _);
                    }

                    if (expiredTokens.Any())
                    {
                        _logger.LogInformation("🧹 清理了 {Count} 個過期的下載令牌", expiredTokens.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "清理過期令牌時發生錯誤");
                }
            }
        }

        /// <summary>
        /// 遮罩令牌用於日誌記錄
        /// </summary>
        private static string MaskToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length < 8)
                return "***";
            return $"{token[..4]}...{token[^4..]}";
        }
    }

    /// <summary>
    /// 下載令牌資料結構
    /// </summary>
    public class DownloadToken
    {
        public string Token { get; set; } = string.Empty;
        public string ConversionId { get; set; } = string.Empty;
        public string? SessionId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsUsed { get; set; }
    }

    /// <summary>
    /// 下載令牌驗證結果
    /// </summary>
    public class DownloadTokenValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public string? ConversionId { get; set; }
    }
}
