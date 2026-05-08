using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    public class OpenAILLMClient : ILLMClient
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly UrlWhitelistService _urlWhitelistService;
        private string _openAiApiKey;
        private string _baseUrl;
        private double _temperature = 0.0;
        private readonly ILogger<OpenAILLMClient> _logger;

        public OpenAILLMClient(HttpClient httpClient, IConfiguration configuration, ILogger<OpenAILLMClient> logger, UrlWhitelistService urlWhitelistService)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _urlWhitelistService = urlWhitelistService;
            
            // 設定 HttpClient 超時時間（預設 20 分鐘，支援大型 LLM 請求）
            var timeoutSeconds = _configuration.GetSection("AnalysisSettings").GetValue<int>("HttpClientTimeoutSeconds", 1200);
            _httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            _logger.LogInformation("⏱️ OpenAILLMClient HttpClient 超時設定: {TimeoutSeconds} 秒", timeoutSeconds);
            
            _openAiApiKey = _configuration["OpenAIService:ApiKey"] ?? "";
            
            // 讀取 BaseUrl,如果沒有設定則使用 OpenAI 的預設 URL
            _baseUrl = _configuration["OpenAIService:BaseUrl"] ?? "https://api.openai.com/v1/chat/completions";
            
            // 確保 URL 格式正確
            if (!_baseUrl.StartsWith("http://") && !_baseUrl.StartsWith("https://"))
            {
                _baseUrl = "https://" + _baseUrl;
            }
            
            // 🔐 安全性：遮罩 URL 中的 IP 地址
            _logger.LogInformation("ＯＰＥＮＡＩ 客戶端初始化完成 - BaseUrl: {BaseUrl}", SensitiveDataMaskingService.MaskUrl(_baseUrl));
        }

        /// <summary>
        /// 動態設定 API Key
        /// </summary>
        public void SetApiKey(string apiKey)
        {
            // 🔐 Header Manipulation 防護：驗證 API Key 格式
            if (!string.IsNullOrEmpty(apiKey) && !HeaderSecurityHelper.ValidateApiKeyFormat(apiKey))
            {
                _logger.LogWarning("🔐 API Key 格式無效，包含不允許的字元");
                return;
            }
            _openAiApiKey = apiKey ?? "";
            _logger.LogInformation("🔑 OpenAI API Key 已更新");
        }

        /// <summary>
        /// 動態設定 Base URL
        /// 🔐 SSRF 防護：使用 UrlWhitelistService 驗證 URL
        /// </summary>
        public void SetBaseUrl(string baseUrl)
        {
            if (string.IsNullOrEmpty(baseUrl)) return;
            
            // 🔐 SSRF 防護：驗證 URL 是否在白名單中，並檢查 DNS Rebinding
            var validation = _urlWhitelistService.ValidateUrl(baseUrl);
            if (!validation.IsValid)
            {
                _logger.LogWarning("🔐 SSRF 防護: 拒絕設定 BaseUrl - {Error}", validation.ErrorMessage);
                throw new InvalidOperationException($"BaseUrl 驗證失敗: {validation.ErrorMessage}");
            }
            
            _baseUrl = baseUrl;
            if (!_baseUrl.StartsWith("http://") && !_baseUrl.StartsWith("https://"))
            {
                _baseUrl = "https://" + _baseUrl;
            }
            // 🔐 安全性：遮罩 URL 中的 IP 地址
            _logger.LogInformation("🌐 OpenAI Base URL 已更新: {BaseUrl}", SensitiveDataMaskingService.MaskUrl(_baseUrl));
        }

        /// <summary>
        /// 動態設定 Temperature
        /// </summary>
        public void SetTemperature(double temperature)
        {
            _temperature = temperature;
            _logger.LogInformation("✅ OpenAI Temperature 已更新: {Temperature}", _temperature);
        }

        // 重試設定常數
        private const int MaxRetryAttempts = 5;
        private const int InitialRetryDelayMs = 1000; // 初始等待 1 秒
        private const int MaxRetryDelayMs = 60000; // 最大等待 60 秒

        public async Task<string> GetCompletionAsync(string prompt, string model, int? maxCompletionTokens = null)
        {
            // 🔒 檢查 API Key
            if (string.IsNullOrEmpty(_openAiApiKey))
            {
                throw new InvalidOperationException("OpenAI API Key 未設定。請透過前端配置或 appsettings.json 提供 API Key。");
            }
            
            // 🔧 如果沒有指定 maxCompletionTokens，使用 OpenAI 的限制
            var actualMaxTokens = maxCompletionTokens 
                ?? _configuration.GetValue<int>("TokenSettings:OpenAI:MaxCompletionTokens", 16384);
            
            // 🔒 確保不超過 OpenAI 的最大限制 (16384 for GPT-4)
            actualMaxTokens = Math.Min(actualMaxTokens, 16384);
            
            _logger.LogDebug("OpenAI 請求 - Model: {Model}, MaxTokens: {MaxTokens}", model, actualMaxTokens);
            
            var requestBody = new
            {
                model,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                max_tokens = actualMaxTokens,
                temperature = _temperature
            };

            var json = JsonSerializer.Serialize(requestBody);
            
            // 🔧 支援動態 URL 模板 (如 TWCC: https://api-ams.twcc.ai/api/models/{model}/chat/completions)
            var requestUrl = _baseUrl;
            if (requestUrl.Contains("{model}"))
            {
                requestUrl = requestUrl.Replace("{model}", model);
                // 🔐 安全性：遮罩 URL 中的 IP 地址
                _logger.LogInformation("🔗 使用動態 URL 模板，實際 URL: {Url}", SensitiveDataMaskingService.MaskUrl(requestUrl));
            }
            
            // 🔄 重試邏輯：處理 429 (Too Many Requests) 和暫時性錯誤
            int retryAttempt = 0;
            int retryDelayMs = InitialRetryDelayMs;
            
            while (true)
            {
                // 每次重試都需要建立新的 HttpRequestMessage（因為它只能發送一次）
                var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };

                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _openAiApiKey);
            
            // 🔧 添加 Accept header (某些 API 需要)
            request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            
            // 🔍 除錯：記錄請求資訊（🔐 遮罩敏感 URL）
            _logger.LogInformation("🚀 發送 API 請求 - URL: {Url}", SensitiveDataMaskingService.MaskUrl(requestUrl));
            // 🔐 安全性：不記錄 API Key 任何部分
            _logger.LogDebug("🔐 Authorization Header 已設定");
            _logger.LogDebug("📦 Request Body Length: {Length} chars", json?.Length ?? 0);

            // 🔐 SSRF 防護：發送請求前再次驗證 URL 白名單
            // 確保非白名單 URL 不會有任何封包發出
            var preRequestValidation = _urlWhitelistService.ValidateUrl(requestUrl);
            if (!preRequestValidation.IsValid)
            {
                _logger.LogWarning("🔐 SSRF 防護: 阻止發送請求到非白名單 URL - {Url}", SensitiveDataMaskingService.MaskUrl(requestUrl));
                throw new InvalidOperationException($"請求被阻止: URL 不在白名單中。{preRequestValidation.ErrorMessage}");
            }

            var networkTimer = Stopwatch.StartNew();
            HttpResponseMessage response;
            
            try
            {
                response = await _httpClient.SendAsync(request);
            }
            catch (TaskCanceledException ex) when (ex.CancellationToken.IsCancellationRequested == false)
            {
                // 超時錯誤，可以重試
                _logger.LogWarning("⏱️ OpenAI 請求超時，嘗試重試 ({Attempt}/{MaxAttempts})", retryAttempt + 1, MaxRetryAttempts);
                if (retryAttempt < MaxRetryAttempts)
                {
                    retryAttempt++;
                    await Task.Delay(retryDelayMs);
                    retryDelayMs = Math.Min(retryDelayMs * 2, MaxRetryDelayMs);
                    continue;
                }
                throw;
            }
            
            networkTimer.Stop();
            _logger.LogInformation("OpenAI response headers received in {ElapsedMs} ms with status {StatusCode}",
                networkTimer.ElapsedMilliseconds, response.StatusCode);

            // 🔄 處理 429 Too Many Requests 和其他可重試的錯誤
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                // 🔐 安全性修正：不記錄完整的錯誤回應（可能包含敏感資訊）
                _logger.LogError("OpenAI API request failed. Status code: {StatusCode}, Error length: {Length} chars", 
                    response.StatusCode, errorContent.Length);
                
                // 檢查是否為可重試的錯誤 (429, 500, 502, 503, 504)
                var statusCode = (int)response.StatusCode;
                bool isRetryable = statusCode == 429 || statusCode >= 500;
                
                if (isRetryable && retryAttempt < MaxRetryAttempts)
                {
                    retryAttempt++;
                    
                    // 嘗試從 Retry-After header 獲取等待時間
                    int waitTime = retryDelayMs;
                    if (response.Headers.TryGetValues("Retry-After", out var retryAfterValues))
                    {
                        var retryAfterStr = retryAfterValues.FirstOrDefault();
                        if (int.TryParse(retryAfterStr, out var retryAfterSeconds))
                        {
                            waitTime = retryAfterSeconds * 1000;
                        }
                    }
                    
                    _logger.LogWarning("🔄 OpenAI API 返回 {StatusCode}，等待 {WaitMs}ms 後重試 ({Attempt}/{MaxAttempts})",
                        response.StatusCode, waitTime, retryAttempt, MaxRetryAttempts);
                    
                    await Task.Delay(waitTime);
                    retryDelayMs = Math.Min(retryDelayMs * 2, MaxRetryDelayMs); // 指數退避
                    continue; // 重試
                }
                
                response.EnsureSuccessStatusCode(); // 無法重試，拋出異常
            }

            var readTimer = Stopwatch.StartNew();
            var responseString = await response.Content.ReadAsStringAsync();
            readTimer.Stop();
            _logger.LogDebug("OpenAI response body read in {ElapsedMs} ms (length {Length})",
                readTimer.ElapsedMilliseconds, responseString?.Length ?? 0);
            // 🔐 安全性修正：不再記錄完整的 API 回應（包含 LLM 生成的敏感內容）
            _logger.LogDebug("OpenAI API 回應摘要 - 長度: {Length} 字元", responseString?.Length ?? 0);
            var responseObject = JsonSerializer.Deserialize<JsonElement>(responseString ?? string.Empty);

            if (responseObject.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("message", out var message) &&
                message.TryGetProperty("content", out var contentProperty))
            {
                var content = contentProperty.GetString() ?? string.Empty;
                
                // 清理 OpenAI 返回的 JSON 字串中的無效跳脫字符
                // OpenAI 有時會返回 \r\n，但這些在 JSON 中是有效的
                // 主要問題是 \_ 這類無效的跳脫字符
                content = content.Replace(@"\_", "_");
                content = content.Replace(@"\-", "-");
                
                return content;
            }

            throw new InvalidOperationException("Invalid response format from OpenAI API.");
            } // end while(true)
        }
    }
}
