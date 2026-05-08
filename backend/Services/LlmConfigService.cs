using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// LLM 配置服務實作 - 使用記憶體存儲配置
    /// </summary>
    public class LlmConfigService : ILlmConfigService
    {
        private readonly ILogger<LlmConfigService> _logger;
        private readonly IConfiguration _configuration;
        private readonly string[] _supportedProviders = { "OpenAI", "GptOss", "HuggingFace", "Custom" };
        
        // 使用靜態字段存儲配置,實現所有請求共享同一配置
        private static LlmConfig? _currentConfig;
        private static readonly object _lock = new object();

        public LlmConfigService(
            ILogger<LlmConfigService> logger,
            IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            
            // 首次初始化時從配置文件讀取默認值
            if (_currentConfig == null)
            {
                lock (_lock)
                {
                    if (_currentConfig == null)
                    {
                        _currentConfig = LoadDefaultConfig();
                    }
                }
            }
        }

        public LlmConfig GetCurrentConfig()
        {
            lock (_lock)
            {
                if (_currentConfig == null)
                {
                    _currentConfig = LoadDefaultConfig();
                }
                
                // 🔐 返回副本以避免外部修改,並遮罩敏感資訊
                // 遮罩 API Key 和 BaseUrl 中的 IP 地址/敏感資訊
                return new LlmConfig
                {
                    Provider = _currentConfig.Provider,
                    ApiKey = MaskApiKey(_currentConfig.ApiKey),
                    ModelId = _currentConfig.ModelId,
                    BaseUrl = MaskBaseUrl(_currentConfig.BaseUrl),
                    ModelProvider = _currentConfig.ModelProvider,
                    MaxTokens = _currentConfig.MaxTokens,
                    Temperature = _currentConfig.Temperature
                };
            }
        }

        /// <summary>
        /// 獲取當前配置 (包含未遮罩的 API Key,僅供內部使用)
        /// </summary>
        public LlmConfig GetCurrentConfigInternal()
        {
            lock (_lock)
            {
                if (_currentConfig == null)
                {
                    _currentConfig = LoadDefaultConfig();
                }
                
                // 🔐 不記錄 API Key 相關資訊
                _logger.LogDebug("🔍 GetCurrentConfigInternal 返回配置 - Provider: {Provider}, ModelId: {ModelId}", 
                    _currentConfig.Provider, _currentConfig.ModelId);
                
                // 返回副本,但不遮罩 API Key (僅供內部服務使用)
                return new LlmConfig
                {
                    Provider = _currentConfig.Provider,
                    ApiKey = _currentConfig.ApiKey,
                    ModelId = _currentConfig.ModelId,
                    BaseUrl = _currentConfig.BaseUrl,
                    ModelProvider = _currentConfig.ModelProvider,
                    MaxTokens = _currentConfig.MaxTokens,
                    Temperature = _currentConfig.Temperature
                };
            }
        }

        public void UpdateConfig(LlmConfig config)
        {
            lock (_lock)
            {
                // 🔐 不記錄 API Key 的實際值，並遮罩 BaseUrl 中的 IP 地址
                _logger.LogInformation("📝 開始更新配置 - Provider: {Provider}, ModelId: {ModelId}, BaseUrl: {BaseUrl}", 
                    config.Provider, config.ModelId, SensitiveDataMaskingService.MaskUrl(config.BaseUrl));
                
                _currentConfig = new LlmConfig
                {
                    Provider = config.Provider,
                    ApiKey = config.ApiKey,
                    ModelId = config.ModelId,
                    BaseUrl = config.BaseUrl,
                    MaxTokens = config.MaxTokens,
                    Temperature = config.Temperature
                };
                
                _logger.LogInformation("✅ LLM 配置已更新並保存到記憶體: Provider={Provider}, ModelId={ModelId}", 
                    _currentConfig.Provider, _currentConfig.ModelId);
                
                // 🔐 不記錄 API Key 相關的驗證資訊
                _logger.LogDebug("🔍 配置更新完成");
            }
        }

        public string[] GetSupportedProviders()
        {
            return _supportedProviders;
        }

        public bool ValidateConfig(LlmConfig config, out string errorMessage)
        {
            errorMessage = string.Empty;

            // 驗證提供商
            if (!_supportedProviders.Contains(config.Provider, StringComparer.OrdinalIgnoreCase))
            {
                errorMessage = $"不支援的 LLM 提供商: {config.Provider}。支援的提供商: {string.Join(", ", _supportedProviders)}";
                return false;
            }

            // 驗證 ModelId
            if (string.IsNullOrWhiteSpace(config.ModelId))
            {
                errorMessage = "模型名稱不能為空";
                return false;
            }

            // OpenAI、HuggingFace 和 GptOss 需要 API Key
            if ((config.Provider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase) ||
                 config.Provider.Equals("HuggingFace", StringComparison.OrdinalIgnoreCase) ||
                 config.Provider.Equals("GptOss", StringComparison.OrdinalIgnoreCase)) &&
                string.IsNullOrWhiteSpace(config.ApiKey))
            {
                errorMessage = $"{config.Provider} 需要提供 API Key";
                return false;
            }

            // GptOss 需要提供 Base URL (必須以 /v1 結尾)
            if (config.Provider.Equals("GptOss", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(config.BaseUrl))
                {
                    errorMessage = "GptOss 需要提供 Base URL (格式: http://伺服器IP:埠號/v1)";
                    return false;
                }
                
                if (!config.BaseUrl.TrimEnd('/').EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "GptOss Base URL 必須以 /v1 結尾 (例如: http://111.111.111.111:8000/v1)";
                    return false;
                }
            }

            // 驗證 MaxTokens
            if (config.MaxTokens <= 0)
            {
                errorMessage = "最大 Token 數量必須大於 0";
                return false;
            }

            // 驗證 Temperature
            if (config.Temperature < 0 || config.Temperature > 2)
            {
                errorMessage = "Temperature 必須在 0 到 2 之間";
                return false;
            }

            return true;
        }

        /// <summary>
        /// 從配置文件加載默認配置
        /// </summary>
        private LlmConfig LoadDefaultConfig()
        {
            var provider = _configuration["LLMProvider"] ?? "GptOss";
            
            var config = new LlmConfig
            {
                Provider = provider,
                Temperature = 0.0
            };

            // 根據提供商加載對應配置
            switch (provider.ToLower())
            {
                case "openai":
                    config.ApiKey = _configuration["OpenAIService:ApiKey"];
                    config.ModelId = _configuration["OpenAIService:ModelId"] ?? "gpt-4o";
                    config.BaseUrl = _configuration["OpenAIService:BaseUrl"];
                    config.MaxTokens = _configuration.GetValue<int>("TokenSettings:OpenAI:MaxCompletionTokens", 16384);
                    break;

                case "huggingface":
                    config.ApiKey = _configuration["HuggingFaceService:ApiKey"];
                    config.ModelId = _configuration["HuggingFaceService:ModelId"];
                    config.BaseUrl = _configuration["HuggingFaceService:BaseUrl"];
                    config.MaxTokens = _configuration.GetValue<int>("TokenSettings:HuggingFace:DefaultCompletionTokens", 3000);
                    break;

                case "gptoss":
                default:
                    config.ApiKey = _configuration["GptOssService:ApiKey"];
                    config.ModelId = _configuration["GptOssService:ModelId"] ?? "gpt-oss-120b";
                    config.BaseUrl = _configuration["GptOssService:BaseUrl"];
                    config.MaxTokens = _configuration.GetValue<int>("TokenSettings:GptOss:MaxCompletionTokens", 130000);
                    break;
            }

            _logger.LogInformation("📋 加載默認 LLM 配置: Provider={Provider}, Model={Model}", 
                config.Provider, config.ModelId);

            return config;
        }

        /// <summary>
        /// 遮罩 API Key (只顯示前4位和後4位)
        /// </summary>
        private string? MaskApiKey(string? apiKey)
        {
            if (string.IsNullOrEmpty(apiKey) || apiKey.Length <= 8)
            {
                return "****";
            }

            return $"{apiKey.Substring(0, 4)}...{apiKey.Substring(apiKey.Length - 4)}";
        }

        /// <summary>
        /// 🔐 遮罩 BaseUrl 中的敏感資訊（IP 地址、埠號）
        /// 例如: http://192.168.1.100:8000/v1 => http://***.***.***.***:****/v1
        /// </summary>
        private string? MaskBaseUrl(string? baseUrl)
        {
            if (string.IsNullOrEmpty(baseUrl))
            {
                return null;
            }

            try
            {
                var uri = new Uri(baseUrl);
                var host = uri.Host;
                var maskedHost = host;
                
                // 檢查是否為 IP 地址（IPv4）
                if (System.Net.IPAddress.TryParse(host, out var ipAddress))
                {
                    // 遮罩 IP 地址，只顯示格式提示
                    maskedHost = "***.***.***.***";
                }
                else
                {
                    // 對於域名，顯示遮罩後的域名（保留 TLD）
                    var parts = host.Split('.');
                    if (parts.Length >= 2)
                    {
                        // 例如: api.example.com => ***.example.com
                        parts[0] = "***";
                        maskedHost = string.Join(".", parts);
                    }
                    else
                    {
                        maskedHost = "***";
                    }
                }
                
                // 遮罩埠號（如果非標準埠）
                var maskedPort = "";
                if (!uri.IsDefaultPort)
                {
                    maskedPort = ":****";
                }
                
                // 重建 URL
                var maskedUrl = $"{uri.Scheme}://{maskedHost}{maskedPort}{uri.AbsolutePath}";
                
                return maskedUrl.TrimEnd('/') + (baseUrl.EndsWith("/") ? "/" : "");
            }
            catch
            {
                // 如果無法解析 URL，返回完全遮罩的版本
                return "[已遮罩的 URL]";
            }
        }
    }
}
