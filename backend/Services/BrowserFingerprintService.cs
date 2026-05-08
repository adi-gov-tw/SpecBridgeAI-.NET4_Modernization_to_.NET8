using System.Security.Cryptography;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 瀏覽器指紋識別服務
    /// 
    /// 安全功能：
    /// - 生成基於瀏覽器特徵的唯一指紋
    /// - 綁定 FileId 與特定瀏覽器
    /// - 防止 URL 分享給其他用戶使用
    /// - 防止跨瀏覽器訪問
    /// </summary>
    public class BrowserFingerprintService
    {
        private readonly ILogger<BrowserFingerprintService> _logger;

        public BrowserFingerprintService(ILogger<BrowserFingerprintService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// 從 HTTP 請求中提取瀏覽器指紋
        /// </summary>
        /// <param name="request">HTTP 請求</param>
        /// <returns>瀏覽器指紋哈希</returns>
        public string GetBrowserFingerprint(HttpRequest request)
        {
            // 收集瀏覽器特徵（不包含 IP 地址，因為 IP 可能會改變）
            var userAgent = request.Headers["User-Agent"].ToString();
            var acceptLanguage = request.Headers["Accept-Language"].ToString();
            var acceptEncoding = request.Headers["Accept-Encoding"].ToString();
            var accept = request.Headers["Accept"].ToString();
            
            // 組合特徵字串（移除 clientIp 以避免 IP 變化導致指紋不匹配）
            var fingerprintData = $"{userAgent}|{acceptLanguage}|{acceptEncoding}|{accept}";
            
            // 生成 SHA256 哈希
            var fingerprint = ComputeSha256Hash(fingerprintData);
            
            _logger.LogDebug("🔐 生成瀏覽器指紋: {Fingerprint}", MaskFingerprint(fingerprint));
            
            return fingerprint;
        }

        /// <summary>
        /// 驗證瀏覽器指紋是否匹配
        /// </summary>
        /// <param name="request">當前 HTTP 請求</param>
        /// <param name="expectedFingerprint">預期的指紋</param>
        /// <returns>是否匹配</returns>
        public bool ValidateFingerprint(HttpRequest request, string expectedFingerprint)
        {
            var currentFingerprint = GetBrowserFingerprint(request);
            var isMatch = currentFingerprint.Equals(expectedFingerprint, StringComparison.OrdinalIgnoreCase);
            
            if (!isMatch)
            {
                _logger.LogWarning("🔐 瀏覽器指紋不匹配 - 預期: {Expected}, 實際: {Actual}", 
                    MaskFingerprint(expectedFingerprint), 
                    MaskFingerprint(currentFingerprint));
            }
            
            return isMatch;
        }

        /// <summary>
        /// 獲取客戶端真實 IP 地址（考慮代理和負載均衡器）
        /// </summary>
        private string GetClientIpAddress(HttpRequest request)
        {
            // 檢查常見的代理頭部
            var forwardedFor = request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                // X-Forwarded-For 可能包含多個 IP，取第一個（原始客戶端 IP）
                return forwardedFor.Split(',')[0].Trim();
            }

            var realIp = request.Headers["X-Real-IP"].FirstOrDefault();
            if (!string.IsNullOrEmpty(realIp))
            {
                return realIp;
            }

            // 如果沒有代理頭部，使用直接連接的 IP
            return request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }

        /// <summary>
        /// 計算 SHA256 哈希
        /// </summary>
        private string ComputeSha256Hash(string input)
        {
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(input);
                var hash = sha256.ComputeHash(bytes);
                return Convert.ToHexString(hash).ToLower();
            }
        }

        /// <summary>
        /// 遮罩指紋用於日誌記錄
        /// </summary>
        private static string MaskFingerprint(string fingerprint)
        {
            if (string.IsNullOrEmpty(fingerprint) || fingerprint.Length < 16)
                return "***";
            return $"{fingerprint[..8]}...{fingerprint[^8..]}";
        }
    }
}
