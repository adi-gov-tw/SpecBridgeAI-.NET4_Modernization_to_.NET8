using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    public class HuggingFaceLLMClient : ILLMClient
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<HuggingFaceLLMClient> _logger;
        private readonly UrlWhitelistService _urlWhitelistService;
        private string _huggingFaceApiKey;
        private string _huggingFaceModelId;
        private string? _customEndpointUrl;
        private double _temperature = 0.3;
        private readonly ITokenizerService _tokenizerService;
        private readonly int _modelContextWindow;
        private readonly int _defaultCompletionTokens;

        public HuggingFaceLLMClient(HttpClient httpClient, IConfiguration configuration, ILogger<HuggingFaceLLMClient> logger, ITokenizerService tokenizerService, UrlWhitelistService urlWhitelistService)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _tokenizerService = tokenizerService;
            _urlWhitelistService = urlWhitelistService;
            _huggingFaceApiKey = _configuration["HuggingFaceService:ApiKey"]
                ?? throw new InvalidOperationException("Hugging Face API Key not found in configuration.");
            _huggingFaceModelId = _configuration["HuggingFaceService:ModelId"]
                ?? throw new InvalidOperationException("Hugging Face Model ID not found in configuration.");
            _customEndpointUrl = _configuration["HuggingFaceService:EndpointUrl"]; // 可選:自定義端點
            _modelContextWindow = _configuration.GetValue<int>("TokenSettings:HuggingFace:ModelContextWindow", 128000);
            _defaultCompletionTokens = _configuration.GetValue<int>("TokenSettings:HuggingFace:DefaultCompletionTokens", 4096);
            
            // 🔐 安全性：不記錄 API Key 任何部分
            _logger.LogInformation("HuggingFace 客戶端初始化完成 - ModelId: {ModelId}, CustomEndpoint: {CustomEndpoint}, ContextWindow: {ContextWindow}, DefaultTokens: {DefaultTokens}", 
                _huggingFaceModelId, _customEndpointUrl ?? "使用預設", _modelContextWindow, _defaultCompletionTokens);
        }

        /// <summary>
        /// 動態設定 API Key
        /// </summary>
        public void SetApiKey(string apiKey)
        {
            if (!string.IsNullOrEmpty(apiKey))
            {
                // 🔐 Header Manipulation 防護：驗證 API Key 格式
                if (!HeaderSecurityHelper.ValidateApiKeyFormat(apiKey))
                {
                    _logger.LogWarning("🔐 API Key 格式無效，包含不允許的字元");
                    return;
                }
                _huggingFaceApiKey = apiKey;
                _logger.LogInformation("✅ HuggingFace API Key 已更新");
            }
        }

        /// <summary>
        /// 動態設定 Base URL (自定義端點)
        /// 🔐 SSRF 防護：使用 UrlWhitelistService 驗證 URL
        /// </summary>
        public void SetBaseUrl(string baseUrl)
        {
            if (!string.IsNullOrEmpty(baseUrl))
            {
                // 🔐 SSRF 防護：驗證 URL 是否在白名單中，並檢查 DNS Rebinding
                var validation = _urlWhitelistService.ValidateUrl(baseUrl);
                if (!validation.IsValid)
                {
                    _logger.LogWarning("🔐 SSRF 防護: 拒絕設定 HuggingFace 端點 - {Error}", validation.ErrorMessage);
                    throw new InvalidOperationException($"HuggingFace 端點驗證失敗: {validation.ErrorMessage}");
                }
                
                _customEndpointUrl = baseUrl;
                // 🔐 安全性：遮罩 URL 中的 IP 地址
                _logger.LogInformation("✅ HuggingFace 自定義端點已更新: {BaseUrl}", SensitiveDataMaskingService.MaskUrl(_customEndpointUrl));
            }
        }

        /// <summary>
        /// 動態設定 Temperature
        /// </summary>
        public void SetTemperature(double temperature)
        {
            _temperature = temperature;
            _logger.LogInformation("✅ HuggingFace Temperature 已更新: {Temperature}", _temperature);
        }

        public async Task<string> GetCompletionAsync(string prompt, string? model = null, int? maxCompletionTokens = null)
        {
            // Use the provided model if available, otherwise use the configured model ID
            string targetModel = model ?? _huggingFaceModelId;

            int promptTokens = _tokenizerService.GetTokenCountAsync(prompt);
            int calculatedMaxCompletionTokens = _modelContextWindow - promptTokens;
            if (calculatedMaxCompletionTokens <= 0) {
                throw new ArgumentException("Prompt is too long to generate a completion.");
            }
            int finalCompletionTokens = maxCompletionTokens.HasValue ? Math.Min(maxCompletionTokens.Value, calculatedMaxCompletionTokens) : Math.Min(_defaultCompletionTokens, calculatedMaxCompletionTokens);

            // 根據官方文檔:使用 OpenAI 相容格式呼叫 hf-inference
            // https://huggingface.co/docs/inference-providers/providers/hf-inference
            // Chat Completion endpoint: https://router.huggingface.co/v1
            var endpoint = !string.IsNullOrEmpty(_customEndpointUrl) 
                ? _customEndpointUrl 
                : "https://router.huggingface.co/v1/chat/completions";
            
            // 使用 OpenAI Chat Completions 格式
            // 模型名稱必須加上 :hf-inference 後綴
            var modelWithProvider = targetModel.Contains(":") ? targetModel : $"{targetModel}:hf-inference";
            
            var requestBody = new
            {
                model = modelWithProvider,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                max_tokens = finalCompletionTokens,
                temperature = _temperature,
                top_p = 0.95,
                stream = false
            };

            var json = JsonSerializer.Serialize(requestBody);
            _logger.LogInformation("📤 HF-Inference 請求 [Endpoint: {Endpoint}] [Model: {Model}] [Prompt長度: {Length}]", 
                endpoint, targetModel, prompt.Length);
            
            var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            // 使用 Bearer token 授權
            request.Headers.Add("Authorization", $"Bearer {_huggingFaceApiKey}");
            
            _logger.LogInformation("📡 呼叫 HF-Inference API - 端點: {Endpoint}, 模型: {Model}, 最大 Token: {MaxTokens}", endpoint, targetModel, finalCompletionTokens);

            var response = await _httpClient.SendAsync(request);
            
            _logger.LogInformation("📥 回應狀態: {StatusCode}", response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                // 🔐 安全性：不記錄錯誤內容，可能包含敏感資訊
                _logger.LogError("❌ HF-Inference API 請求失敗 - 狀態碼: {StatusCode}, 模型: {Model}, 端點: {Endpoint}", response.StatusCode, targetModel, endpoint);
                
                // 400 Bad Request - 通常是 Token 超限
                if (response.StatusCode == System.Net.HttpStatusCode.BadRequest)
                {
                    if (errorContent.Contains("max_tokens") || errorContent.Contains("max_completion_tokens"))
                    {
                        _logger.LogError($"💡 Token 設定錯誤!");
                        _logger.LogError($"   輸入 Tokens: {promptTokens}");
                        _logger.LogError($"   請求 max_tokens: {finalCompletionTokens}");
                        _logger.LogError($"   模型上下文: {_modelContextWindow}");
                        _logger.LogError($"   可用空間: {_modelContextWindow - promptTokens}");
                        _logger.LogError($"   建議: 減少 prompt 長度或降低 DefaultCompletionTokens");
                    }
                }
                // 404 Not Found - 模型不支援 hf-inference
                else if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    _logger.LogError($"💡 模型 '{targetModel}' 不支援 hf-inference provider");
                    _logger.LogError($"   1. 查看支援列表: https://huggingface.co/models?inference_provider=hf-inference");
                    _logger.LogError($"   2. hf-inference 主要支援小型 CPU 模型 (BERT, GPT-2, 嵌入模型等)");
                    _logger.LogError($"   3. 大型 LLM 需使用付費 Inference Endpoints");
                }
                // 503 Service Unavailable - 模型載入中
                else if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
                {
                    _logger.LogWarning($"⏳ 模型正在載入中 (503),等待 20 秒後重試...");
                    await Task.Delay(20000);
                    
                    // 重試一次
                    var retryRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
                    {
                        Content = new StringContent(json, Encoding.UTF8, "application/json")
                    };
                    retryRequest.Headers.Add("Authorization", $"Bearer {_huggingFaceApiKey}");
                    
                    response = await _httpClient.SendAsync(retryRequest);
                    if (!response.IsSuccessStatusCode)
                    {
                        errorContent = await response.Content.ReadAsStringAsync();
                        _logger.LogError($"❌ 重試後仍失敗 - 狀態碼: {response.StatusCode}");
                    }
                    else
                    {
                        _logger.LogInformation($"✅ 重試成功!");
                    }
                }
                // 504 Gateway Timeout - 服務超時
                else if (response.StatusCode == System.Net.HttpStatusCode.GatewayTimeout)
                {
                    _logger.LogWarning($"⏰ 服務超時 (504 Gateway Timeout)");
                    _logger.LogWarning($"   可能原因:");
                    _logger.LogWarning($"   1. 模型冷啟動需要時間");
                    _logger.LogWarning($"   2. hf-inference 免費服務負載過高");
                    _logger.LogWarning($"   3. Prompt 過長導致處理時間過長");
                    _logger.LogWarning($"   建議: 等待 30 秒後重試一次...");
                    
                    await Task.Delay(30000);
                    
                    // 重試一次
                    var retryRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
                    {
                        Content = new StringContent(json, Encoding.UTF8, "application/json")
                    };
                    retryRequest.Headers.Add("Authorization", $"Bearer {_huggingFaceApiKey}");
                    
                    _logger.LogInformation($"🔄 正在重試 (第2次嘗試)...");
                    response = await _httpClient.SendAsync(retryRequest);
                    
                    if (!response.IsSuccessStatusCode)
                    {
                        errorContent = await response.Content.ReadAsStringAsync();
                        _logger.LogError($"❌ 重試後仍超時 - 狀態碼: {response.StatusCode}");
                        _logger.LogError($"💡 建議:");
                        _logger.LogError($"   1. 改用 OpenAI (設定 LLMProvider=OpenAI)");
                        _logger.LogError($"   2. 使用付費 Inference Endpoints");
                        _logger.LogError($"   3. 減少 prompt 長度");
                    }
                    else
                    {
                        _logger.LogInformation($"✅ 重試成功!");
                    }
                }
                // 403/401 Forbidden/Unauthorized
                else if (response.StatusCode == System.Net.HttpStatusCode.Forbidden || response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    _logger.LogError("💡 授權失敗 - 請檢查 API Key 是否正確設定");
                }
            }

            response.EnsureSuccessStatusCode();

            var responseString = await response.Content.ReadAsStringAsync();
            // 🔐 安全性：不記錄回應內容，可能包含敏感資訊
            _logger.LogInformation("✅ HF-Inference 回應成功 - 回應長度: {Length}", responseString.Length);

            var responseObject = JsonSerializer.Deserialize<JsonElement>(responseString);

            // OpenAI 格式: { "choices": [{ "message": { "content": "..." } }] }
            if (responseObject.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var firstChoice = choices[0];
                if (firstChoice.TryGetProperty("message", out var message))
                {
                    if (message.TryGetProperty("content", out var content))
                    {
                        return content.GetString() ?? string.Empty;
                    }
                }
            }

            // 備用:舊 Inference API 格式
            if (responseObject.ValueKind == JsonValueKind.Array && responseObject.GetArrayLength() > 0)
            {
                var firstElement = responseObject[0];
                if (firstElement.TryGetProperty("generated_text", out var generatedText))
                {
                    return generatedText.GetString() ?? string.Empty;
                }
            }

            // 🔐 安全性：不在例外中包含回應內容
            throw new InvalidOperationException("Invalid response format from HF-Inference API.");
        }
    }
}
