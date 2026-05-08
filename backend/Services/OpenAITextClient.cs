using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    public class OpenAITextClient : ILLMClient
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly string _openAiApiKey;
        private readonly ILogger<OpenAITextClient> _logger;

        public OpenAITextClient(HttpClient httpClient, IConfiguration configuration, ILogger<OpenAITextClient> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _openAiApiKey = _configuration["OpenAIService:ApiKey"]
                ?? throw new ("OpenAI API Key not found in configuration.");
            _logger = logger;
        }

        public async Task<string> GetCompletionAsync(string prompt, string model, int? maxCompletionTokens = null)
        {
            return await GetCompletionAsync(prompt, model, maxCompletionTokens, false);
        }

        public async Task<string> GetCompletionAsync(string prompt, string model, int? maxCompletionTokens = null, bool requireJsonFormat = false)
        {
            var requestBody = new
            {
                model,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                max_tokens = maxCompletionTokens
                // 不包含 response_format，讓它返回普通文本
            };

            var json = JsonSerializer.Serialize(requestBody);
            var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _openAiApiKey);

            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                // 🔐 安全性：不記錄錯誤回應內容
                _logger.LogError("OpenAI API request failed. Status code: {StatusCode}", response.StatusCode);
                response.EnsureSuccessStatusCode();
            }

            var responseString = await response.Content.ReadAsStringAsync();
            // 🔐 安全性：不記錄 raw response
            _logger.LogInformation("✅ OpenAI API 回應成功 - 回應長度: {Length}", responseString.Length);
            var responseObject = JsonSerializer.Deserialize<JsonElement>(responseString);

            if (responseObject.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("message", out var message) &&
                message.TryGetProperty("content", out var contentProperty))
            {
                var content = contentProperty.GetString() ?? string.Empty;
                
                // 清理 OpenAI 返回的 JSON 字串中的無效跳脫字符
                content = content.Replace(@"\_", "_");
                content = content.Replace(@"\-", "-");
                
                return content;
            }

            throw new InvalidOperationException("Invalid response format from OpenAI API.");
        }
    }
}
