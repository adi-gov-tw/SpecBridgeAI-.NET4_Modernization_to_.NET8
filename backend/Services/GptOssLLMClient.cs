using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Services
{
    public class GptOssLLMClient : ILLMClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<GptOssLLMClient> _logger;
        private readonly IConfiguration _configuration;
        private readonly UrlWhitelistService _urlWhitelistService;
        private string _apiKey = string.Empty;
        private string _baseUrl = string.Empty;
        private double _temperature = 0.0;
        private string _modelProvider = "OSS"; // 新增: 模型提供者 (OSS 或 OpenAI)
        
        // 用於追蹤最近一次 API 調用的 token 使用量
        public static GptOssUsage? LastTokenUsage { get; set; }

        public GptOssLLMClient(HttpClient httpClient, ILogger<GptOssLLMClient> logger, IConfiguration configuration, UrlWhitelistService urlWhitelistService)
        {
            _httpClient = httpClient;
            _logger = logger;
            _configuration = configuration;
            _urlWhitelistService = urlWhitelistService;

            // 設置基礎 URL 和預設標頭
            var configuredBaseUrl = _configuration["GptOssService:BaseUrl"];
            
            // ⚠️ 驗證 BaseUrl 不為空或空白字串
            if (string.IsNullOrWhiteSpace(configuredBaseUrl))
            {
                _baseUrl = "http://203.145.221.86:8000"; // 預設 URL
                // 🔐 安全性：遮罩 URL 中的 IP 地址
                _logger.LogWarning("⚠️ GptOssService:BaseUrl 未設定或為空，使用預設值: {DefaultUrl}", SensitiveDataMaskingService.MaskUrl(_baseUrl));
            }
            else
            {
                _baseUrl = configuredBaseUrl;
            }
            
            _apiKey = _configuration["GptOssService:ApiKey"] ?? "TCSLab";

            // 確保 baseUrl 以斜線結尾，方便後續路徑拼接
            if (!_baseUrl.EndsWith("/"))
            {
                _baseUrl = _baseUrl + "/";
            }

            try
            {
                _httpClient.BaseAddress = new Uri(_baseUrl);
            }
            catch (UriFormatException ex)
            {
                _logger.LogError(ex, "❌ GptOss BaseUrl 格式錯誤: {BaseUrl}", _baseUrl);
                throw new InvalidOperationException($"GptOss BaseUrl 格式無效: {_baseUrl}", ex);
            }
            
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "CodeUpdateAI/1.0");
            
            // 設置超時時間 - 使用配置文件中的設定
            var timeoutSeconds = _configuration.GetValue<int>("AnalysisSettings:HttpClientTimeoutSeconds", 1200); // 預設 20 分鐘
            _httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            
            // 🔐 安全性：遮罩 URL 中的 IP 地址
            _logger.LogInformation("✅ GPT OSS 客戶端初始化完成 - BaseUrl: {BaseUrl}, Timeout: {Timeout}秒", 
                SensitiveDataMaskingService.MaskUrl(_baseUrl), timeoutSeconds);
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
                _apiKey = apiKey;
                _httpClient.DefaultRequestHeaders.Remove("Authorization");
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
                _logger.LogInformation("✅ GPT-OSS API Key 已更新");
            }
        }

        /// <summary>
        /// 動態設定 Base URL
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
                    _logger.LogWarning("🔐 SSRF 防護: 拒絕設定 BaseUrl - {Error}", validation.ErrorMessage);
                    throw new InvalidOperationException($"BaseUrl 驗證失敗: {validation.ErrorMessage}");
                }
                
                _baseUrl = baseUrl.EndsWith("/") ? baseUrl : baseUrl + "/";
                // 不再直接修改 HttpClient.BaseAddress,因為 HttpClient 已經被使用過
                // 改為在後續請求中使用完整 URL
                // 🔐 安全性：遮罩 URL 中的 IP 地址
                _logger.LogInformation("✅ GPT-OSS Base URL 已更新: {BaseUrl}", SensitiveDataMaskingService.MaskUrl(_baseUrl));
            }
        }

        /// <summary>
        /// 動態設定 Temperature
        /// </summary>
        public void SetTemperature(double temperature)
        {
            _temperature = temperature;
            _logger.LogInformation("✅ GPT-OSS Temperature 已更新: {Temperature}", _temperature);
        }

        /// <summary>
        /// 動態設定模型提供者 (OSS 或 OpenAI)
        /// </summary>
        public void SetModelProvider(string modelProvider)
        {
            if (!string.IsNullOrEmpty(modelProvider))
            {
                _modelProvider = modelProvider;
                _logger.LogInformation("✅ GPT-OSS ModelProvider 已更新: {ModelProvider}", _modelProvider);
            }
        }

        public async Task<string> GetCompletionAsync(string prompt, string model, int? maxCompletionTokens = null)
        {
            const int maxRetries = 3;
            const int baseDelayMs = 1000;
            
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    return await GetCompletionInternalAsync(prompt, model, maxCompletionTokens);
                }
                catch (HttpRequestException ex) when (attempt < maxRetries)
                {
                    _logger.LogWarning("GPT OSS API 請求失敗 (嘗試 {Attempt}/{MaxRetries}): {Error}", 
                        attempt, maxRetries, ex.Message);
                    
                    // 指數退避延遲
                    var delay = baseDelayMs * Math.Pow(2, attempt - 1);
                    await Task.Delay(TimeSpan.FromMilliseconds(delay));
                }
            }
            
            // 如果所有嘗試都失敗，重新拋出最後一次的異常
            return await GetCompletionInternalAsync(prompt, model, maxCompletionTokens);
        }

        private async Task<string> GetCompletionInternalAsync(string prompt, string model, int? maxCompletionTokens = null)
        {
            try
            {
                // 使用配置中的模型 ID，如果沒有提供的話
                string selectedModelId = !string.IsNullOrEmpty(model) 
                    ? model 
                    : _configuration["GptOssService:ModelId"] ?? "gpt-oss-120b";

                // 🔧 使用動態設定的 ModelProvider (優先) 或從配置讀取
                var provider = !string.IsNullOrEmpty(_modelProvider) 
                    ? _modelProvider 
                    : _configuration["GptOssService:Provider"] ?? "OSS";
                _logger.LogInformation("🔍 使用 ModelProvider = {Provider}", provider);

                // 🔧 從配置檔讀取 token 限制
                var gptOssMaxTokens = _configuration.GetValue<int>("TokenSettings:GptOss:MaxCompletionTokens", 130000);
                var actualMaxTokens = maxCompletionTokens ?? gptOssMaxTokens;
                
                // 🔧 根據不同提供者和模型調整 max_tokens
                if (provider.Equals("TWSC", StringComparison.OrdinalIgnoreCase) || 
                    selectedModelId.Contains("llama3.3") || 
                    selectedModelId.Contains("32k") ||
                    selectedModelId.Contains("ffm"))
                {
                    // TWSC/Llama 模型：根據 prompt 長度動態調整 max_tokens
                    // TWSC Gateway 有 120 秒超時限制，需要確保能在時間內完成
                    var promptTokenEstimate = prompt.Length / 3; // 粗略估計: 1 token ≈ 3 字元
                    
                    if (promptTokenEstimate > 1500)
                    {
                        actualMaxTokens = Math.Min(actualMaxTokens, 4000);
                        _logger.LogWarning("⚠️ TWSC/Llama 長 Prompt (~{EstTokens} tokens)，限制 MaxTokens 為 4000", promptTokenEstimate);
                    }
                    else if (promptTokenEstimate > 1000)
                    {
                        actualMaxTokens = Math.Min(actualMaxTokens, 6000);
                        _logger.LogInformation("🔧 TWSC/Llama 中等 Prompt (~{EstTokens} tokens)，限制 MaxTokens 為 6000", promptTokenEstimate);
                    }
                    else
                    {
                        actualMaxTokens = Math.Min(actualMaxTokens, 8000);
                        _logger.LogInformation("🔧 TWSC/Llama 短 Prompt (~{EstTokens} tokens)，限制 MaxTokens 為 8000", promptTokenEstimate);
                    }
                }
                else
                {
                    actualMaxTokens = Math.Min(actualMaxTokens, gptOssMaxTokens);
                }
                
                _logger.LogDebug("LLM 請求 - Provider: {Provider}, Model: {Model}, MaxTokens: {MaxTokens}", provider, selectedModelId, actualMaxTokens);
                
                object requestBody;
                string apiPath;
                
                // 🎯 統一使用 Chat API 格式 (messages)，這是最通用的格式
                // 大多數現代 LLM API (OpenAI, TWSC, GPT-OSS) 都支援這種格式
                var messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = prompt
                    }
                };
                
                if (provider.Equals("TWSC", StringComparison.OrdinalIgnoreCase))
                {
                    // TWSC 使用 Chat API 格式
                    requestBody = new
                    {
                        model = selectedModelId ?? "llama3.3-ffm-70b-32k-chat",
                        messages = messages,
                        max_tokens = actualMaxTokens,
                        temperature = _temperature
                    };
                    apiPath = "chat/completions"; // TWSC 也使用 chat/completions
                }
                else
                {
                    // GPT-OSS 和其他提供者使用 Chat API 格式
                    // 注意：移除 reasoning_effort 參數，因為這可能導致某些模型出錯
                    requestBody = new
                    {
                        model = selectedModelId ?? "./gpt-oss-120b",
                        messages = messages,
                        max_tokens = actualMaxTokens,
                        temperature = _temperature
                    };
                    apiPath = "chat/completions";
                }

                // 設置JSON序列化選項，讓中文正常顯示
                var jsonOptions = new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                    WriteIndented = false
                };
                
                var jsonContent = JsonSerializer.Serialize(requestBody, jsonOptions);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // 使用 _baseUrl 變數而非 HttpClient.BaseAddress,因為後者不能動態修改
                // 確保 URL 不重複路徑
                var baseUrlTrimmed = _baseUrl.TrimEnd('/');
                var fullUrl = $"{baseUrlTrimmed}/{apiPath}";
                
                // 📊 詳細的請求日誌（🔐 遮罩 URL 中的 IP 地址）
                var estimatedTokens = prompt.Length / 4; // 粗略估計：1 token ≈ 4 字元
                _logger.LogInformation("📡 GPT OSS API 請求 - Provider: {Provider}, Model: {Model}, URL: {Url}", provider, selectedModelId, SensitiveDataMaskingService.MaskUrl(fullUrl));
                _logger.LogInformation("📊 請求參數 - Prompt 長度: {Length} 字元 (約 {Tokens} tokens), MaxTokens: {MaxTokens}", prompt.Length, estimatedTokens, actualMaxTokens);
                
                // 🔐 安全性修正：不再記錄完整的 JSON 請求（包含敏感的 prompt 內容）
                // 只記錄請求的摘要資訊
                _logger.LogDebug("📝 請求摘要 - JSON 長度: {Length} 字元, 包含 messages 結構", jsonContent.Length);

                // 🔐 SSRF 防護：發送請求前再次驗證 URL 白名單
                // 確保非白名單 URL 不會有任何封包發出
                var preRequestValidation = _urlWhitelistService.ValidateUrl(fullUrl);
                if (!preRequestValidation.IsValid)
                {
                    _logger.LogWarning("🔐 SSRF 防護: 阻止發送請求到非白名單 URL - {Url}", SensitiveDataMaskingService.MaskUrl(fullUrl));
                    throw new InvalidOperationException($"請求被阻止: URL 不在白名單中。{preRequestValidation.ErrorMessage}");
                }

                var response = await _httpClient.PostAsync(fullUrl, content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError("GPT OSS API 錯誤: {StatusCode}", response.StatusCode);
                    
                    // 🔐 安全性修正：不記錄完整的錯誤內容和請求標頭（可能包含敏感資訊）
                    // 只記錄必要的診斷資訊
                    var requestInfo = $"請求 URL: {fullUrl}, 模型: {selectedModelId}";
                    _logger.LogError("錯誤詳情: {RequestInfo}, 錯誤內容長度: {ErrorLength} 字元", requestInfo, errorContent.Length);
                    // 🔐 不再記錄請求標頭（包含 API Key）
                    // _logger.LogError("請求標頭: {Headers}", ...);
                    
                    // 📊 如果是 InternalServerError，可能是 prompt 太大
                    if (response.StatusCode == System.Net.HttpStatusCode.InternalServerError)
                    {
                        _logger.LogError("⚠️ 500 InternalServerError 可能原因: Prompt 太大 ({Length} 字元, 約 {Tokens} tokens) 或模型無法處理請求", 
                            prompt.Length, estimatedTokens);
                    }
                    
                    throw new HttpRequestException($"GPT OSS API 請求失敗: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogDebug("GPT OSS API 回應長度: {Length}", responseContent.Length);
                
                // 🔐 安全性修正：不再記錄完整回應內容（可能包含 LLM 生成的敏感資訊）
                // 只記錄回應的摘要資訊
                _logger.LogDebug("GPT OSS API 回應摘要 - 長度: {Length} 字元, 包含 JSON 結構", responseContent.Length);

                // 檢查空回應
                if (string.IsNullOrWhiteSpace(responseContent))
                {
                    _logger.LogError("GPT OSS API 回傳空內容");
                    throw new InvalidOperationException("GPT OSS API 回傳空內容");
                }

                // 解析回應
                GptOssApiResponse? apiResponse;
                try
                {
                    apiResponse = JsonSerializer.Deserialize<GptOssApiResponse>(responseContent, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                }
                catch (JsonException jsonEx)
                {
                    _logger.LogError(jsonEx, "JSON 解析失敗，原始回應: {Response}", responseContent.Substring(0, Math.Min(500, responseContent.Length)));
                    throw new InvalidOperationException("GPT OSS API 回應 JSON 格式錯誤", jsonEx);
                }
                
                if (apiResponse?.Choices?.Count > 0)
                {
                    var choice = apiResponse.Choices[0];
                    string resultContent;
                    
                    // 支援兩種格式：Chat API (message.content) 和 Completion API (text)
                    if (choice.Message != null && !string.IsNullOrEmpty(choice.Message.Content))
                    {
                        // Chat API 格式
                        resultContent = choice.Message.Content;
                        
                        // 如果包含思考過程，可以選擇是否記錄
                        if (!string.IsNullOrEmpty(choice.Message.ReasoningContent))
                        {
                            _logger.LogDebug("GPT OSS 思考過程: {Reasoning}", choice.Message.ReasoningContent);
                        }
                    }
                    else if (!string.IsNullOrEmpty(choice.Text))
                    {
                        // Completion API 格式
                        resultContent = choice.Text;
                        _logger.LogDebug("使用 Completion API 格式回應 (text 欄位)");
                    }
                    else
                    {
                        _logger.LogError("Choices 存在但找不到內容。Message: {HasMessage}, Text: {HasText}", 
                            choice.Message != null, !string.IsNullOrEmpty(choice.Text));
                        throw new InvalidOperationException("GPT OSS API 回應中的 Choice 沒有內容");
                    }
                    
                    // 記錄 token 使用量
                    if (apiResponse.Usage != null)
                    {
                        _logger.LogInformation("🔢 Token 使用量 - 輸入: {PromptTokens}, 輸出: {CompletionTokens}, 總計: {TotalTokens}", 
                            apiResponse.Usage.PromptTokens, 
                            apiResponse.Usage.CompletionTokens, 
                            apiResponse.Usage.TotalTokens);
                        
                        // 將 token 使用量存儲到靜態變數中，以便 ProjectAnalysisService 可以獲取
                        LastTokenUsage = apiResponse.Usage;
                    }
                    
                    return resultContent;
                }

                // 如果沒有 choices，記錄詳細資訊
                _logger.LogError("GPT OSS API 回應中沒有找到選擇項目。回應結構: Choices={ChoicesCount}, Usage={HasUsage}", 
                    apiResponse?.Choices?.Count ?? 0, 
                    apiResponse?.Usage != null);
                
                if (apiResponse != null)
                {
                    _logger.LogError("完整 API 回應物件: {ApiResponse}", JsonSerializer.Serialize(apiResponse));
                }
                
                throw new InvalidOperationException("GPT OSS API 回應中沒有內容 (Choices 為空或不存在)");
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, "GPT OSS API 請求超時");
                throw new TimeoutException("GPT OSS API 請求超時", ex);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "GPT OSS API HTTP 請求錯誤");
                throw;
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "GPT OSS API 回應 JSON 解析錯誤");
                throw new InvalidOperationException("GPT OSS API 回應格式錯誤", ex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GPT OSS API 未預期錯誤");
                throw;
            }
        }

        // 保留原本的方法以支援多個 prompts
        public async Task<string> GenerateResponseAsync(List<string> prompts, string modelId = "")
        {
            // 將多個 prompts 組合成單一字串
            var combinedPrompt = string.Join("\n\n", prompts);
            return await GetCompletionAsync(combinedPrompt, modelId);
        }

        /// <summary>
        /// 健康檢查方法 - 測試 GPT OSS API 連接
        /// </summary>
        public async Task<bool> HealthCheckAsync()
        {
            try
            {
                _logger.LogInformation("開始 GPT OSS API 健康檢查...");
                
                var response = await GetCompletionAsync("Hello", "./gpt-oss-120b", 10);
                
                _logger.LogInformation("GPT OSS API 健康檢查成功");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GPT OSS API 健康檢查失敗");
                return false;
            }
        }
    }

    // GPT OSS API 回應模型（支援 Chat 和 Completion 格式）
    public class GptOssApiResponse
    {
        [JsonPropertyName("choices")]
        public List<GptOssChoice> Choices { get; set; } = new();

        [JsonPropertyName("usage")]
        public GptOssUsage? Usage { get; set; }
    }

    public class GptOssChoice
    {
        // Chat API 使用 message
        [JsonPropertyName("message")]
        public GptOssMessage? Message { get; set; }

        // Completion API 使用 text
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("finish_reason")]
        public string FinishReason { get; set; } = string.Empty;
    }

    public class GptOssMessage
    {
        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;

        // 🔐 安全修正：不再將 reasoning_content 暴露給前端
        // 此欄位僅用於內部解析，不會返回給客戶端
        [JsonPropertyName("reasoning_content")]
        internal string ReasoningContent { get; set; } = string.Empty;

        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;
    }

    public class GptOssUsage
    {
        [JsonPropertyName("prompt_tokens")]
        public int PromptTokens { get; set; }

        [JsonPropertyName("completion_tokens")]
        public int CompletionTokens { get; set; }

        [JsonPropertyName("total_tokens")]
        public int TotalTokens { get; set; }
    }
}
