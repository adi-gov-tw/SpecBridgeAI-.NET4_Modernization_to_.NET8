using System.Net;
using System.Net.Sockets;
using CodeUpdateAIBackEnd.Utils;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 URL 白名單驗證服務
    /// 
    /// 安全功能：
    /// - 驗證 LLM BaseUrl 是否在允許的白名單中
    /// - 防止 SSRF（伺服器端請求偽造）攻擊
    /// - 🆕 DNS Rebinding 防護：解析域名後檢查實際 IP 是否為私有 IP
    /// - 支援網域、IP 和埠號的白名單配置
    /// </summary>
    public class UrlWhitelistService
    {
        private readonly ILogger<UrlWhitelistService> _logger;
        private readonly IConfiguration _configuration;
        private readonly HashSet<string> _allowedHosts;
        private readonly HashSet<string> _dynamicAllowedHosts; // 🔐 動態添加的主機（使用者輸入）
        private readonly HashSet<string> _allowedSchemes = new(StringComparer.OrdinalIgnoreCase) { "http", "https" };
        
        // 🔐 預設允許的安全 LLM 服務端點（受信任的 LLM API 服務）
        private static readonly HashSet<string> DefaultAllowedHosts = new(StringComparer.OrdinalIgnoreCase)
        {
            // OpenAI 官方
            "api.openai.com",
            
            // Azure OpenAI
            "*.openai.azure.com",
            
            // Anthropic
            "api.anthropic.com",
            
            // Google AI (Gemini)
            "generativelanguage.googleapis.com",
            
            // Hugging Face
            "api-inference.huggingface.co",
            "huggingface.co",
            "router.huggingface.co",
            
            // TWCC (台灣杉雲端運算)
            "api-ams.twcc.ai",
            "*.twcc.ai",
            
            // Ollama 本地服務
            "localhost",
            "127.0.0.1"
        };

        // 🔐 禁止的內部網路範圍（防止 SSRF 攻擊內部服務）
        private static readonly string[] ForbiddenIpPrefixes = new[]
        {
            "10.",           // 10.0.0.0/8
            "172.16.",       // 172.16.0.0/12
            "172.17.",
            "172.18.",
            "172.19.",
            "172.20.",
            "172.21.",
            "172.22.",
            "172.23.",
            "172.24.",
            "172.25.",
            "172.26.",
            "172.27.",
            "172.28.",
            "172.29.",
            "172.30.",
            "172.31.",
            "192.168.",      // 192.168.0.0/16
            "169.254.",      // 鏈路本地
            "0.",            // 無效地址
            "::1",           // IPv6 localhost
            "fc00:",         // IPv6 私有地址
            "fd00:",         // IPv6 私有地址
            "fe80:"          // IPv6 鏈路本地
        };

        public UrlWhitelistService(ILogger<UrlWhitelistService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            
            // 從配置載入允許的主機列表
            _allowedHosts = LoadAllowedHostsFromConfig();
            // 🔐 初始化動態主機清單
            _dynamicAllowedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            
            _logger.LogInformation("🔐 URL 白名單服務初始化完成，允許的主機數: {Count}", _allowedHosts.Count);
        }

        /// <summary>
        /// 驗證 URL 是否在白名單中
        /// 🆕 已停用白名單限制，只進行基本格式驗證
        /// </summary>
        /// <param name="url">要驗證的 URL</param>
        /// <returns>驗證結果</returns>
        public UrlValidationResult ValidateUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return new UrlValidationResult 
                { 
                    IsValid = false, 
                    ErrorMessage = "URL 不可為空" 
                };
            }

            // 嘗試解析 URL
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                _logger.LogWarning("🔐 URL 格式無效: {Url}", MaskUrl(url));
                return new UrlValidationResult 
                { 
                    IsValid = false, 
                    ErrorMessage = "無效的 URL 格式" 
                };
            }

            // 驗證 scheme
            if (!_allowedSchemes.Contains(uri.Scheme))
            {
                _logger.LogWarning("🔐 不允許的 URL scheme: {Scheme}", uri.Scheme);
                return new UrlValidationResult 
                { 
                    IsValid = false, 
                    // 🔐 XSS 防護：對用戶輸入進行消毒
                    ErrorMessage = $"不允許的協議: {XssSanitizer.HtmlEncode(uri.Scheme)}，只允許 http 或 https" 
                };
            }

            // 🆕 已停用白名單檢查 - 允許所有主機
            // 以下檢查已被註解：
            // - SSRF 內部網路檢查
            // - 主機白名單檢查
            // - DNS Rebinding 防護

            _logger.LogDebug("✅ URL 驗證通過（白名單已停用）: {Url}", MaskUrl(url));
            return new UrlValidationResult 
            { 
                IsValid = true, 
                NormalizedUrl = uri.ToString() 
            };
        }
        
        /// <summary>
        /// 🔐 DNS Rebinding 防護：解析域名並驗證 IP 不是私有地址
        /// 防止攻擊者使用 DNS Rebinding 技術繞過白名單
        /// 例如：openai.com 但 DNS 解析到 192.168.1.1
        /// </summary>
        private UrlValidationResult ValidateDnsResolution(string host)
        {
            // 如果是 localhost，跳過 DNS 檢查（已在白名單中）
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
            {
                return new UrlValidationResult { IsValid = true };
            }
            
            // 如果已經是 IP 地址，直接檢查
            if (IPAddress.TryParse(host, out var directIp))
            {
                if (IsPrivateOrReservedIp(directIp))
                {
                    _logger.LogWarning("🔐 DNS Rebinding 防護：IP 地址為私有地址: {IP}", MaskInternalHost(host));
                    return new UrlValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "不允許使用私有 IP 地址"
                    };
                }
                return new UrlValidationResult { IsValid = true };
            }
            
            try
            {
                // 解析域名獲取 IP 地址
                var addresses = Dns.GetHostAddresses(host);
                
                if (addresses.Length == 0)
                {
                    _logger.LogWarning("🔐 DNS 解析失敗，無法取得 IP 地址: {Host}", host);
                    return new UrlValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = "無法解析域名"
                    };
                }
                
                // 檢查所有解析出的 IP 地址
                foreach (var ip in addresses)
                {
                    if (IsPrivateOrReservedIp(ip))
                    {
                        _logger.LogWarning("🔐 DNS Rebinding 攻擊被阻止: 域名 {Host} 解析到私有 IP {IP}", 
                            host, MaskInternalHost(ip.ToString()));
                        return new UrlValidationResult
                        {
                            IsValid = false,
                            ErrorMessage = $"DNS Rebinding 攻擊被阻止：域名解析到私有 IP 地址"
                        };
                    }
                }
                
                _logger.LogDebug("✅ DNS 解析驗證通過: {Host} -> {IP}", host, addresses[0]);
                return new UrlValidationResult { IsValid = true };
            }
            catch (SocketException ex)
            {
                _logger.LogWarning(ex, "🔐 DNS 解析失敗: {Host}", host);
                return new UrlValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "DNS 解析失敗"
                };
            }
        }
        
        /// <summary>
        /// 🔐 檢查 IP 地址是否為私有或保留地址
        /// </summary>
        private bool IsPrivateOrReservedIp(IPAddress ip)
        {
            // IPv4 處理
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                var bytes = ip.GetAddressBytes();
                
                // 10.0.0.0/8
                if (bytes[0] == 10)
                    return true;
                    
                // 172.16.0.0/12
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    return true;
                    
                // 192.168.0.0/16
                if (bytes[0] == 192 && bytes[1] == 168)
                    return true;
                    
                // 127.0.0.0/8 (Loopback)
                if (bytes[0] == 127)
                    return true;
                    
                // 169.254.0.0/16 (Link-local)
                if (bytes[0] == 169 && bytes[1] == 254)
                    return true;
                    
                // 0.0.0.0/8
                if (bytes[0] == 0)
                    return true;
                    
                // 100.64.0.0/10 (Carrier-grade NAT)
                if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                    return true;
                    
                // 192.0.0.0/24 (IETF Protocol Assignments)
                if (bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 0)
                    return true;
                    
                // 192.0.2.0/24 (TEST-NET-1)
                if (bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 2)
                    return true;
                    
                // 198.51.100.0/24 (TEST-NET-2)
                if (bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100)
                    return true;
                    
                // 203.0.113.0/24 (TEST-NET-3)
                if (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113)
                    return true;
                    
                // 224.0.0.0/4 (Multicast)
                if (bytes[0] >= 224 && bytes[0] <= 239)
                    return true;
                    
                // 240.0.0.0/4 (Reserved)
                if (bytes[0] >= 240)
                    return true;
            }
            // IPv6 處理
            else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                // ::1 (Loopback)
                if (IPAddress.IsLoopback(ip))
                    return true;
                    
                // fe80::/10 (Link-local)
                var bytes = ip.GetAddressBytes();
                if (bytes[0] == 0xfe && (bytes[1] & 0xc0) == 0x80)
                    return true;
                    
                // fc00::/7 (Unique local address)
                if ((bytes[0] & 0xfe) == 0xfc)
                    return true;
                    
                // :: (Unspecified)
                if (ip.Equals(IPAddress.IPv6None))
                    return true;
            }
            
            return false;
        }

        /// <summary>
        /// 檢查主機是否在白名單中
        /// </summary>
        private bool IsHostAllowed(string host)
        {
            // 直接匹配（靜態配置）
            if (_allowedHosts.Contains(host))
                return true;
            
            // 🔐 檢查動態添加的主機（使用者輸入的 LLM URL）
            if (_dynamicAllowedHosts.Contains(host))
                return true;

            // 萬用字元匹配 (*.example.com)
            foreach (var allowedHost in _allowedHosts)
            {
                if (allowedHost.StartsWith("*."))
                {
                    var domain = allowedHost[2..]; // 移除 "*."
                    if (host.EndsWith(domain, StringComparison.OrdinalIgnoreCase) ||
                        host.Equals(domain, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 檢查是否為內部網路地址
        /// </summary>
        private bool IsInternalNetwork(string host)
        {
            // 檢查 localhost 變體
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
            {
                // 🔐 安全修正：預設禁止 localhost（生產環境安全）
                // 只有在 appsettings.json 中明確設定 AllowLocalhost: true 才允許
                var allowLocalhost = _configuration.GetValue<bool>("Security:AllowLocalhost", false);
                if (!allowLocalhost)
                {
                    _logger.LogWarning("🔐 SSRF 防護：阻擋 localhost 存取 - {Host}", host);
                    return true; // 禁止 localhost
                }
                return false; // 明確允許時才放行
            }

            // 檢查私有 IP 範圍
            foreach (var prefix in ForbiddenIpPrefixes)
            {
                if (host.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    // 🔐 只檢查靜態配置中明確允許的內部主機
                    // 不允許動態白名單繞過 SSRF 防護
                    var allowedInternalHosts = _configuration.GetSection("Security:AllowedInternalHosts").Get<string[]>();
                    if (allowedInternalHosts?.Contains(host, StringComparer.OrdinalIgnoreCase) == true)
                    {
                        return false; // 在靜態配置中明確允許
                    }
                    return true; // 禁止內部網路
                }
            }

            return false;
        }

        /// <summary>
        /// 從配置載入允許的主機列表
        /// </summary>
        private HashSet<string> LoadAllowedHostsFromConfig()
        {
            var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            
            // 加入預設的安全主機
            foreach (var host in DefaultAllowedHosts)
            {
                hosts.Add(host);
            }

            // 從配置檔案載入額外的主機
            var configuredHosts = _configuration.GetSection("Security:AllowedLlmHosts").Get<string[]>();
            if (configuredHosts != null)
            {
                foreach (var host in configuredHosts)
                {
                    if (!string.IsNullOrWhiteSpace(host))
                    {
                        hosts.Add(host.Trim());
                        _logger.LogInformation("🔐 從配置載入允許的主機: {Host}", host);
                    }
                }
            }

            // 🔐 從配置載入允許的內部主機（用於企業內部 LLM 服務）
            var internalHosts = _configuration.GetSection("Security:AllowedInternalHosts").Get<string[]>();
            if (internalHosts != null)
            {
                foreach (var host in internalHosts)
                {
                    if (!string.IsNullOrWhiteSpace(host))
                    {
                        hosts.Add(host.Trim());
                        _logger.LogInformation("🔐 從配置載入允許的內部主機: {Host}", MaskInternalHost(host));
                    }
                }
            }

            return hosts;
        }

        /// <summary>
        /// 動態添加允許的主機（用於使用者輸入的 LLM URL）
        /// 🔐 安全說明：此方法僅將主機加入動態白名單，不會影響靜態配置
        /// </summary>
        public void AddAllowedHost(string host)
        {
            if (!string.IsNullOrWhiteSpace(host))
            {
                var trimmedHost = host.Trim();
                _dynamicAllowedHosts.Add(trimmedHost);
                _logger.LogInformation("🔐 動態添加允許的 LLM 主機: {Host}", MaskInternalHost(trimmedHost));
            }
        }
        
        /// <summary>
        /// 🔐 受信任的 LLM 服務商域名後綴白名單
        /// 用於防止 SSRF 攻擊，只允許已知的 LLM 服務商
        /// </summary>
        private static readonly HashSet<string> TrustedLlmProviderSuffixes = new(StringComparer.OrdinalIgnoreCase)
        {
            // OpenAI
            "openai.com",
            "azure.com",
            
            // Google
            "googleapis.com",
            "google.com",
            
            // Anthropic
            "anthropic.com",
            
            // 其他主流 LLM 服務商
            "huggingface.co",
            
            // 本地/自建服務（從配置文件加載）
            // 內部 IP 應該在 AllowedInternalHosts 中配置
        };

        /// <summary>
        /// 🔐 從 URL 提取主機並添加到動態白名單
        /// 用於自動允許使用者輸入的 LLM 服務 URL
        /// 注意：此方法會檢查 SSRF 防護，不允許內部網路地址
        /// 🔒 增強版：只允許受信任的 LLM 服務商域名
        /// </summary>
        public bool AddAllowedHostFromUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;
                
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;
            
            // 只允許 http/https
            if (!_allowedSchemes.Contains(uri.Scheme))
                return false;
            
            var host = uri.Host;
            
            // 🔐 基本安全檢查：不允許 localhost 變體進入動態白名單
            // (localhost 已在靜態白名單中)
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
            {
                return true; // 已在靜態白名單，不需要添加
            }
            
            // 🔐 SSRF 防護：不允許內部網路地址加入動態白名單
            // 這是防止攻擊者透過動態白名單繞過 SSRF 防護的關鍵檢查
            if (IsInternalNetworkStrict(host))
            {
                _logger.LogWarning("🔐 拒絕將內部網路地址加入動態白名單: {Host}", MaskInternalHost(host));
                return false;
            }
            
            // 🔒 新增：檢查是否為受信任的 LLM 服務商
            if (!IsTrustedLlmProvider(host))
            {
                _logger.LogWarning("🔐 拒絕將非受信任的域名加入動態白名單: {Host}。" +
                    "只允許已知的 LLM 服務商或配置文件中明確允許的主機。", host);
                return false;
            }
            
            _dynamicAllowedHosts.Add(host);
            _logger.LogInformation("🔐 從 URL 動態添加允許的 LLM 主機: {Host}", MaskInternalHost(host));
            return true;
        }
        
        /// <summary>
        /// 🔐 檢查域名是否為受信任的 LLM 服務商
        /// </summary>
        private bool IsTrustedLlmProvider(string host)
        {
            // 1. 檢查是否已在靜態白名單中
            if (_allowedHosts.Contains(host))
                return true;
            
            // 2. 檢查是否為受信任的 LLM 服務商域名
            foreach (var trustedSuffix in TrustedLlmProviderSuffixes)
            {
                if (host.Equals(trustedSuffix, StringComparison.OrdinalIgnoreCase) ||
                    host.EndsWith($".{trustedSuffix}", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            
            // 3. 檢查是否在配置文件的額外允許列表中
            var configuredHosts = _configuration.GetSection("Security:AllowedLlmHosts").Get<string[]>();
            if (configuredHosts?.Contains(host, StringComparer.OrdinalIgnoreCase) == true)
            {
                return true;
            }
            
            // 4. 檢查是否為配置文件中允許的內部主機
            var internalHosts = _configuration.GetSection("Security:AllowedInternalHosts").Get<string[]>();
            if (internalHosts?.Contains(host, StringComparer.OrdinalIgnoreCase) == true)
            {
                return true;
            }
            
            return false;
        }
        
        /// <summary>
        /// 🔐 嚴格檢查是否為內部網路地址（不考慮動態白名單）
        /// 用於在添加動態白名單前進行安全檢查
        /// </summary>
        private bool IsInternalNetworkStrict(string host)
        {
            // 檢查私有 IP 範圍
            foreach (var prefix in ForbiddenIpPrefixes)
            {
                if (host.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    // 🔐 只檢查靜態配置，不考慮動態白名單
                    var allowedInternalHosts = _configuration.GetSection("Security:AllowedInternalHosts").Get<string[]>();
                    if (allowedInternalHosts?.Contains(host, StringComparer.OrdinalIgnoreCase) == true)
                    {
                        return false; // 在靜態配置中明確允許
                    }
                    return true; // 禁止內部網路
                }
            }

            return false;
        }

        /// <summary>
        /// 獲取當前允許的主機列表（用於管理介面）
        /// </summary>
        public IReadOnlyCollection<string> GetAllowedHosts()
        {
            return _allowedHosts.ToList().AsReadOnly();
        }
        
        /// <summary>
        /// 獲取動態添加的主機列表
        /// </summary>
        public IReadOnlyCollection<string> GetDynamicAllowedHosts()
        {
            return _dynamicAllowedHosts.ToList().AsReadOnly();
        }

        /// <summary>
        /// 遮罩 URL 用於日誌記錄
        /// </summary>
        private static string MaskUrl(string url)
        {
            try
            {
                var uri = new Uri(url);
                return $"{uri.Scheme}://{uri.Host}:{uri.Port}/***";
            }
            catch
            {
                return "***invalid-url***";
            }
        }

        /// <summary>
        /// 遮罩內部主機用於日誌記錄
        /// </summary>
        private static string MaskInternalHost(string host)
        {
            if (string.IsNullOrEmpty(host) || host.Length < 4)
                return "***";
            
            // 對 IP 地址進行部分遮罩
            var parts = host.Split('.');
            if (parts.Length == 4)
            {
                return $"{parts[0]}.{parts[1]}.***.***";
            }
            
            return host;
        }
    }

    /// <summary>
    /// URL 驗證結果
    /// </summary>
    public class UrlValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public string? NormalizedUrl { get; set; }
    }
}
