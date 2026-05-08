using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class LLMProviderService : ILLMProviderService
    {
        private string _currentProvider;
        private readonly string[] _supportedProviders = { "OpenAI", "GptOss", "HuggingFace", "Custom" };
        private readonly ILogger<LLMProviderService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IOpenAiService _openAiService;
        private readonly ILLMClient _llmClient;
        private readonly OpenAILLMClient _openAiClient;
        private readonly GptOssLLMClient _gptOssClient;
        private readonly HuggingFaceLLMClient _huggingFaceClient;
        private readonly ILlmConfigService _llmConfigService;

        public LLMProviderService(
            ILogger<LLMProviderService> logger, 
            IConfiguration configuration,
            IOpenAiService openAiService,
            ILLMClient llmClient,
            OpenAILLMClient openAiClient,
            GptOssLLMClient gptOssClient,
            HuggingFaceLLMClient huggingFaceClient,
            ILlmConfigService llmConfigService)
        {
            _logger = logger;
            _configuration = configuration;
            _openAiService = openAiService;
            _llmClient = llmClient;
            _openAiClient = openAiClient;
            _gptOssClient = gptOssClient;
            _huggingFaceClient = huggingFaceClient;
            _llmConfigService = llmConfigService;
            _currentProvider = _configuration["LLMProvider"] ?? "GptOss";
        }

        public string GetCurrentProvider() => _currentProvider;

        public void SetProvider(string provider)
        {
            if (!IsValidProvider(provider))
            {
                throw new ArgumentException($"不支援的 LLM 提供商: {provider}");
            }

            _currentProvider = provider;
            _logger.LogInformation("LLM 提供商已切換為: {Provider}", provider);
        }

        public bool IsValidProvider(string provider)
        {
            return _supportedProviders.Contains(provider, StringComparer.OrdinalIgnoreCase);
        }

        public string[] GetSupportedProviders() => _supportedProviders;

        public async Task<string> SendRequestAsync(string prompt)
        {
            return await SendRequestAsync(prompt, null);
        }
        
        public async Task<string> SendRequestAsync(string prompt, ConversionJob? job)
        {
            // 🎯 決定要使用的模型和 tokens (在外部聲明,供重試使用)
            string modelId = "";
            int maxTokens = 16384;
            
            try
            {
                // 🆕 從動態配置獲取 API Key 和模型設定
                var config = _llmConfigService.GetCurrentConfigInternal();
                
                _logger.LogInformation("🔍 LLMProviderService 動態配置 - Provider: {Provider}, ModelId: {ModelId}", 
                    config.Provider, config.ModelId ?? "(null)");
                
                // 🔍 優先檢查 ConversionJob 中的 Huggingface 設定
                if (job != null && !string.IsNullOrEmpty(job.HuggingfaceModel) && !string.IsNullOrEmpty(job.HuggingfaceApiKey))
                {
                    _logger.LogInformation("🤖 使用 Huggingface 模型（從 Job）: {Model}", job.HuggingfaceModel);
                    return await CallHuggingfaceApiAsync(prompt, job.HuggingfaceApiKey, job.HuggingfaceModel);
                }
                
                // 使用動態配置的 Provider，若為空則使用預設值
                var activeProvider = !string.IsNullOrEmpty(config.Provider) ? config.Provider : _currentProvider;
                _logger.LogInformation("🔍 發送 LLM 請求，當前提供商: {Provider}", activeProvider);
                
                // 🔑 根據 Provider 更新對應的客戶端 API Key
                if (!string.IsNullOrEmpty(config.ApiKey))
                {
                    switch (activeProvider.ToLower())
                    {
                        case "openai":
                            _openAiClient.SetApiKey(config.ApiKey);
                            if (!string.IsNullOrEmpty(config.BaseUrl))
                            {
                                _openAiClient.SetBaseUrl(config.BaseUrl);
                            }
                            _openAiClient.SetTemperature(config.Temperature);
                            _logger.LogInformation("🔑 OpenAI API Key 已從動態配置更新");
                            break;
                        
                        case "gptoss":
                            _gptOssClient.SetApiKey(config.ApiKey);
                            if (!string.IsNullOrEmpty(config.BaseUrl))
                            {
                                _gptOssClient.SetBaseUrl(config.BaseUrl);
                            }
                            _gptOssClient.SetTemperature(config.Temperature);
                            _logger.LogInformation("🔑 GptOss API Key 已從動態配置更新");
                            break;
                        
                        case "huggingface":
                            _huggingFaceClient.SetApiKey(config.ApiKey);
                            if (!string.IsNullOrEmpty(config.BaseUrl))
                            {
                                _huggingFaceClient.SetBaseUrl(config.BaseUrl);
                            }
                            _huggingFaceClient.SetTemperature(config.Temperature);
                            _logger.LogInformation("🔑 HuggingFace API Key 已從動態配置更新");
                            break;
                        
                        case "custom":
                            // Custom 提供商使用 OpenAI 相容格式 (如 TWCC API)
                            _openAiClient.SetApiKey(config.ApiKey);
                            if (!string.IsNullOrEmpty(config.BaseUrl))
                            {
                                _openAiClient.SetBaseUrl(config.BaseUrl);
                            }
                            _openAiClient.SetTemperature(config.Temperature);
                            _logger.LogInformation("🔑 Custom API Key 已從動態配置更新 (使用 OpenAI 相容格式)");
                            break;
                    }
                }
                else
                {
                    _logger.LogWarning("⚠️ 動態配置中的 API Key 為空");
                }
                
                // 🎯 從配置決定要使用的模型
                modelId = !string.IsNullOrEmpty(config.ModelId) ? config.ModelId : "";
                maxTokens = config.MaxTokens > 0 ? config.MaxTokens : 16384;
                
                switch (activeProvider.ToLower())
                {
                    case "openai":
                        _logger.LogInformation("📡 使用 OpenAI Client");
                        if (string.IsNullOrEmpty(modelId))
                        {
                            modelId = _configuration["OpenAIService:ModelId"] ?? "gpt-4o-mini";
                        }
                        if (maxTokens == 16384) // 如果是預設值,從 config 讀取
                        {
                            maxTokens = _configuration.GetValue<int>("TokenSettings:OpenAI:MaxCompletionTokens", 16384);
                        }
                        _logger.LogInformation("🎯 使用 OpenAI 模型: {ModelId}, MaxTokens: {MaxTokens}", modelId, maxTokens);
                        return await _openAiClient.GetCompletionAsync(prompt, modelId, maxTokens);
                    
                    case "huggingface":
                        _logger.LogInformation("📡 使用 HuggingFace Client");
                        if (string.IsNullOrEmpty(modelId))
                        {
                            modelId = _configuration["HuggingFaceService:ModelId"] ?? "";
                        }
                        if (maxTokens == 16384)
                        {
                            maxTokens = _configuration.GetValue<int>("TokenSettings:HuggingFace:DefaultCompletionTokens", 3000);
                        }
                        
                        if (string.IsNullOrEmpty(modelId))
                        {
                            throw new InvalidOperationException("HuggingFace 模型名稱未設定");
                        }
                        
                        _logger.LogInformation("🤖 使用 Huggingface 模型: {Model}, MaxTokens: {MaxTokens}", modelId, maxTokens);
                        return await _huggingFaceClient.GetCompletionAsync(prompt, modelId, maxTokens);
                    
                    case "custom":
                        // Custom 提供商使用 OpenAI 相容格式 (如 TWCC API)
                        _logger.LogInformation("📡 使用 Custom API (OpenAI 相容)");
                        if (string.IsNullOrEmpty(modelId))
                        {
                            throw new InvalidOperationException("Custom 模型名稱未設定。請提供模型名稱。");
                        }
                        if (string.IsNullOrEmpty(config.BaseUrl))
                        {
                            throw new InvalidOperationException("Custom API 的 Base URL 未設定。請提供 API URL。");
                        }
                        // 🔐 安全性：遮罩 URL 中的 IP 地址
                        _logger.LogInformation("🎯 使用 Custom 模型: {ModelId}, MaxTokens: {MaxTokens}, BaseUrl: {BaseUrl}", 
                            modelId, maxTokens, SensitiveDataMaskingService.MaskUrl(config.BaseUrl));
                        return await _openAiClient.GetCompletionAsync(prompt, modelId, maxTokens);
                    
                    case "gptoss":
                    default:
                        _logger.LogInformation("📡 使用 GPT-OSS Client");
                        if (string.IsNullOrEmpty(modelId))
                        {
                            modelId = _configuration["GptOssService:ModelId"] ?? "gpt-oss-120b";
                        }
                        if (maxTokens == 16384)
                        {
                            maxTokens = _configuration.GetValue<int>("TokenSettings:GptOss:MaxCompletionTokens", 130000);
                        }
                        _logger.LogInformation("🎯 使用 GptOss 模型: {ModelId}, MaxTokens: {MaxTokens}", modelId, maxTokens);
                        return await _gptOssClient.GetCompletionAsync(prompt, modelId, maxTokens);
                }
            }
            catch (HttpRequestException ex) when (ex.InnerException?.Message?.Contains("ResponseEnded") == true)
            {
                _logger.LogWarning("⚠️ OpenAI 連線中斷 (ResponseEnded)，嘗試重試...");
                
                // 🔄 自動重試一次
                try
                {
                    _logger.LogInformation("🔄 重試 LLM 請求 (1/1)...");
                    await Task.Delay(2000); // 等待 2 秒
                    
                    // 重新執行請求邏輯
                    return await RetryLlmRequest(prompt, modelId, maxTokens);
                }
                catch (Exception retryEx)
                {
                    _logger.LogError(retryEx, "❌ LLM 重試失敗，提供商: {Provider}", _currentProvider);
                    throw new Exception("LLM 請求失敗 (已重試): 請查看伺服器日誌");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LLM 請求失敗，提供商: {Provider}", _currentProvider);
                throw new Exception("LLM 請求失敗: 請查看伺服器日誌");
            }
        }
        
        /// <summary>
        /// 重試 LLM 請求
        /// </summary>
        private async Task<string> RetryLlmRequest(string prompt, string modelId, int maxTokens)
        {
            switch (_currentProvider.ToLower())
            {
                case "openai":
                case "custom":
                    return await _openAiClient.GetCompletionAsync(prompt, modelId, maxTokens);
                
                case "huggingface":
                    return await _huggingFaceClient.GetCompletionAsync(prompt, modelId, maxTokens);
                
                case "gptoss":
                default:
                    return await _gptOssClient.GetCompletionAsync(prompt, modelId, maxTokens);
            }
        }
        
        /// <summary>
        /// 調用 Huggingface API 進行轉碼
        /// </summary>
        private async Task<string> CallHuggingfaceApiAsync(string prompt, string apiKey, string modelId)
        {
            _logger.LogInformation($"🚀 呼叫 Hugging Face Inference API - 模型: {modelId}");
            
            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(10);

            // 使用 Hugging Face Inference API (直接調用)
            var apiUrl = $"https://api-inference.huggingface.co/models/{modelId}";
            
            var requestBody = new
            {
                inputs = prompt,
                parameters = new
                {
                    max_new_tokens = 8192,
                    temperature = 0.3,
                    return_full_text = false,
                    top_p = 0.95,
                    do_sample = true
                },
                options = new
                {
                    wait_for_model = true,
                    use_cache = false
                }
            };

            var json = System.Text.Json.JsonSerializer.Serialize(requestBody);
            
            _logger.LogInformation($"🚀 端點: {apiUrl}");
            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            };

            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Add("User-Agent", "CodeUpdateAI/1.0");

            try
            {
                var response = await httpClient.SendAsync(request);
                var responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    // 🔐 安全性：不記錄回應內容
                    _logger.LogError("❌ Hugging Face API 請求失敗 - 狀態碼: {StatusCode}, 模型: {ModelId}", response.StatusCode, modelId);
                    
                    if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable || response.StatusCode == (System.Net.HttpStatusCode)503)
                    {
                        _logger.LogWarning($"⏳ 模型正在載入中,等待 20 秒後重試...");
                        await Task.Delay(20000);
                        
                        // 重試一次
                        response = await httpClient.SendAsync(request);
                        responseString = await response.Content.ReadAsStringAsync();
                        
                        if (!response.IsSuccessStatusCode)
                        {
                            throw new HttpRequestException($"Huggingface API 錯誤 {response.StatusCode}");
                        }
                    }
                    else
                    {
                        throw new HttpRequestException($"Huggingface API 錯誤 {response.StatusCode}");
                    }
                }

                _logger.LogInformation($"✅ Hugging Face API 回應長度: {responseString.Length}");

                // 解析響應格式
                var responseObject = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(responseString);

                // 格式1: [{ "generated_text": "..." }]
                if (responseObject.ValueKind == System.Text.Json.JsonValueKind.Array && responseObject.GetArrayLength() > 0)
                {
                    var firstElement = responseObject[0];
                    if (firstElement.TryGetProperty("generated_text", out var generatedText))
                    {
                        return generatedText.GetString() ?? string.Empty;
                    }
                }
                
                // 格式2: { "generated_text": "..." }
                if (responseObject.TryGetProperty("generated_text", out var textField))
                {
                    return textField.GetString() ?? string.Empty;
                }
                
                // 🔐 安全性：不在例外中包含回應內容
                throw new InvalidOperationException("無法解析 Hugging Face API 響應格式");
            }
            catch (HttpRequestException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"呼叫 Hugging Face API 時發生錯誤，模型: {modelId}");
                throw;
            }
        }
    }
}
