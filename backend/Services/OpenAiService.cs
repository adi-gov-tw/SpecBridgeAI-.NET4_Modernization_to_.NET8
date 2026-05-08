using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Services
{
    public class OpenAiService : IOpenAiService
    {
        private readonly ILLMClient _llmClient;
        private readonly OpenAILLMClient _openAiClient;
        private readonly GptOssLLMClient _gptOssClient;
        private readonly HuggingFaceLLMClient _huggingFaceClient;
        private readonly ILogger<OpenAiService> _logger;
        private readonly IConfiguration _configuration;
        private readonly ILlmConfigService _llmConfigService;
        private readonly string _promptBasePath;
        private readonly ITokenizerService _tokenizerService;
        private readonly int _llmCallDelayMilliseconds;
        private readonly int _maxPromptTokens;
        private readonly int _defaultCompletionTokens;
        private string _selectedModelId;
        public int MaxTokensPerPrompt => _maxPromptTokens;

        public OpenAiService(
            ILLMClient llmClient, 
            OpenAILLMClient openAiClient,
            GptOssLLMClient gptOssClient,
            HuggingFaceLLMClient huggingFaceClient,
            ILogger<OpenAiService> logger, 
            IConfiguration configuration, 
            ITokenizerService tokenizerService,
            ILlmConfigService llmConfigService)
        {
            _llmClient = llmClient;
            _openAiClient = openAiClient;
            _gptOssClient = gptOssClient;
            _huggingFaceClient = huggingFaceClient;
            _logger = logger;
            _configuration = configuration;
            _llmConfigService = llmConfigService;
            string llmProvider = _configuration["LLMProvider"]
                ?? throw new ("LLMProvider setting not found in configuration.");

            if (llmProvider.Equals("HuggingFace", StringComparison.OrdinalIgnoreCase))
            {
                _selectedModelId = _configuration["HuggingFaceService:ModelId"]
                    ?? throw new ("Hugging Face Model ID not found in configuration.");
            }
            else if (llmProvider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase))
            {
                _selectedModelId = _configuration["OpenAIService:ModelId"]
                    ?? throw new ("OpenAI Model ID not found in configuration.");
            }
            else if (llmProvider.Equals("GptOss", StringComparison.OrdinalIgnoreCase))
            {
                _selectedModelId = _configuration["GptOssService:ModelId"]
                    ?? throw new ("GPT OSS Model ID not found in configuration.");
            }
            else
            {
                throw new InvalidOperationException($"Unsupported LLMProvider: {llmProvider}");
            }
            _promptBasePath = _configuration["PromptSettings:BasePath"]
                ?? throw new ("Prompt base path not found in configuration.");
            _tokenizerService = tokenizerService;
            _llmCallDelayMilliseconds = _configuration.GetValue<int>("LLMCallDelayMilliseconds");
            _maxPromptTokens = _configuration.GetValue<int>("TokenSettings:MaxPromptTokens");
            _defaultCompletionTokens = _configuration.GetValue<int>("TokenSettings:DefaultCompletionTokens");
        }

        /// <summary>
        /// 🆕 套用動態配置到各個 LLM Client
        /// </summary>
        private void ApplyDynamicClientConfiguration(LlmConfig config, string llmProvider)
        {
            if (string.IsNullOrEmpty(config.ApiKey))
            {
                _logger.LogWarning("⚠️ OpenAiService: 動態配置中沒有 API Key");
                return;
            }

            // 🔐 安全性：不記錄 API Key 相關資訊
            _logger.LogInformation("🔧 OpenAiService 套用動態配置 - Provider: {Provider}, ModelId: {ModelId}",
                config.Provider, config.ModelId ?? "(null)");

            if (llmProvider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase) ||
                llmProvider.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            {
                _openAiClient.SetApiKey(config.ApiKey);
                if (!string.IsNullOrEmpty(config.BaseUrl))
                {
                    _openAiClient.SetBaseUrl(config.BaseUrl);
                    // 🔐 安全性：遮罩 URL 中的 IP 地址
                    _logger.LogInformation("✅ OpenAI Client BaseUrl 已更新: {BaseUrl}", SensitiveDataMaskingService.MaskUrl(config.BaseUrl));
                }
                _logger.LogInformation("✅ OpenAI Client API Key 已更新 (Provider: {Provider})", llmProvider);
            }
            else if (llmProvider.Equals("HuggingFace", StringComparison.OrdinalIgnoreCase))
            {
                _huggingFaceClient.SetApiKey(config.ApiKey);
                _logger.LogInformation("✅ HuggingFace Client API Key 已更新");
            }
            else if (llmProvider.Equals("GptOss", StringComparison.OrdinalIgnoreCase))
            {
                // 設定 API Key
                if (!string.IsNullOrEmpty(config.ApiKey))
                {
                    _gptOssClient.SetApiKey(config.ApiKey);
                    _logger.LogInformation("✅ GptOss Client API Key 已更新");
                }
                
                // 設定 BaseUrl
                if (!string.IsNullOrEmpty(config.BaseUrl))
                {
                    _gptOssClient.SetBaseUrl(config.BaseUrl);
                    // 🔐 安全性：遮罩 URL 中的 IP 地址
                    _logger.LogInformation("✅ GptOss Client BaseUrl 已更新: {BaseUrl}", SensitiveDataMaskingService.MaskUrl(config.BaseUrl));
                }
                
                // 設定 ModelProvider
                if (!string.IsNullOrEmpty(config.ModelProvider))
                {
                    _gptOssClient.SetModelProvider(config.ModelProvider);
                    _logger.LogInformation("✅ GptOss Client ModelProvider 已更新: {ModelProvider}", config.ModelProvider);
                }
            }
        }

        /// <summary>
        /// 文檔分析專用方法 - 支援動態配置
        /// </summary>
        public async Task<string> GetAnalysisAsync(List<string> contents, string selectedModelId = "")
        {
            // 🆕 從動態配置獲取 API Key 和模型設定
            var config = _llmConfigService.GetCurrentConfigInternal();
            // ✅ 優先使用動態配置的 Provider,其次才是配置文件
            string llmProvider = config.Provider ?? _configuration["LLMProvider"] ?? "OpenAI";

            // 🔐 安全性：不記錄 API Key 相關資訊
            _logger.LogInformation("🔍 OpenAiService.GetAnalysisAsync 動態配置 - Provider: {Provider}, ModelId: {ModelId}",
                llmProvider, config.ModelId ?? "(null)");

            // 套用動態配置
            ApplyDynamicClientConfiguration(config, llmProvider);

            // 🔧 決定要使用的模型 ID (優先級：selectedModelId 參數 > 動態配置 > 預設值)
            string modelId;
            if (!string.IsNullOrEmpty(selectedModelId))
            {
                // 1. 使用方法參數傳入的模型
                modelId = selectedModelId;
                _logger.LogInformation("📌 使用參數指定的模型: {Model}", modelId);
            }
            else if (!string.IsNullOrEmpty(config.ModelId))
            {
                // 2. 使用動態配置中的模型
                modelId = config.ModelId;
                _logger.LogInformation("📌 使用動態配置的模型: {Model}", modelId);
            }
            else
            {
                // 3. 使用建構函式中從 appsettings 讀取的預設模型
                modelId = _selectedModelId;
                _logger.LogInformation("📌 使用預設模型: {Model}", modelId);
            }

            StringBuilder combinedContentBuilder = new();
            foreach (var content in contents)
            {
                combinedContentBuilder.Append(content);
            }
            string userContent = combinedContentBuilder.ToString();

            int tokenCount = _tokenizerService.GetTokenCountAsync(userContent);
            _logger.LogInformation($"Project Analysis Prompt Token Count for combined chunk: {tokenCount}");

            // Add delay before calling LLM API
            if (_llmCallDelayMilliseconds > 0)
            {
                await Task.Delay(_llmCallDelayMilliseconds);
            }

            // 🔧 使用動態配置的 MaxTokens，若未設定則使用預設值
            var maxTokens = config.MaxTokens > 0 ? config.MaxTokens : _defaultCompletionTokens;
            _logger.LogInformation("📊 MaxTokens 設定: {MaxTokens} (動態配置: {ConfigMaxTokens}, 預設: {DefaultTokens})", 
                maxTokens, config.MaxTokens, _defaultCompletionTokens);

            // 🔧 根據 Provider 使用對應的 Client (確保使用已更新 API Key 的實例)
            if (llmProvider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase) || 
                llmProvider.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            {
                // Custom provider 使用 OpenAI 相容格式
                return await _openAiClient.GetCompletionAsync(userContent, modelId, maxTokens);
            }
            else if (llmProvider.Equals("HuggingFace", StringComparison.OrdinalIgnoreCase))
            {
                return await _huggingFaceClient.GetCompletionAsync(userContent, modelId, maxTokens);
            }
            else if (llmProvider.Equals("GptOss", StringComparison.OrdinalIgnoreCase))
            {
                return await _gptOssClient.GetCompletionAsync(userContent, modelId, maxTokens);
            }
            else
            {
                // Fallback to _llmClient
                return await _llmClient.GetCompletionAsync(userContent, modelId, maxTokens);
            }
        }

        public async Task<List<PackageInfo>> AnalyzePackageContentAsync(List<ProjectMetadata> projects)
        {
            List<PackageInfo> allPackages = [];

            foreach (var project in projects)
            {
                foreach (var packageRef in project.PackageReferences)
                {
                    allPackages.Add(new PackageInfo
                    {
                        Name = packageRef.Id,
                        InstalledVersion = packageRef.Version,
                        // LatestVersion, Compatibility, Usage, Action, Source, GeminiAnalysis will be filled by GPT or remain default
                    });
                }
            }

            string packageContentJson = JsonSerializer.Serialize(allPackages, new JsonSerializerOptions { WriteIndented = true });

            string promptTemplate = await File.ReadAllTextAsync(Path.Combine(_promptBasePath, "PackageAnalysisPrompt.txt"));
            string userContent = promptTemplate.Replace("{{PackageContentJson}}", packageContentJson);

            int tokenCount = _tokenizerService.GetTokenCountAsync(userContent);
            _logger.LogInformation("Package Analysis Prompt Token Count: {tokenCount}", tokenCount);

            List<PackageInfo> combinedPackageInfos = [];

            if (tokenCount > _maxPromptTokens)
            {
                _logger.LogWarning($"Package analysis prompt exceeds max tokens ({_maxPromptTokens}). Splitting into chunks.");
                List<string> chunks = await _tokenizerService.SplitPromptIntoChunksAsync(userContent, _maxPromptTokens);

                foreach (var chunk in chunks)
                {
                    // Add delay before calling LLM API
                    if (_llmCallDelayMilliseconds > 0)
                    {
                        await Task.Delay(_llmCallDelayMilliseconds);
                    }
                    string chunkResponseContent = await _llmClient.GetCompletionAsync(chunk, _selectedModelId, _defaultCompletionTokens);
                    if (chunkResponseContent != null)
                    {
                        // Remove markdown code block if present
                        if (chunkResponseContent.StartsWith("```json\n") && chunkResponseContent.EndsWith("\n```"))
                        {
                            chunkResponseContent = chunkResponseContent.Substring("```json\n".Length, chunkResponseContent.Length - "```json\n".Length - "\n```".Length);
                        }
                        else if (chunkResponseContent.StartsWith("```json") && chunkResponseContent.EndsWith("```")) // Handle cases without newline after ```json
                        {
                            chunkResponseContent = chunkResponseContent.Substring("```json".Length, chunkResponseContent.Length - "```json".Length - "```".Length);
                        }
                        else if (chunkResponseContent.StartsWith("```") && chunkResponseContent.EndsWith("```")) // Generic markdown block
                        {
                            chunkResponseContent = chunkResponseContent.Substring("```".Length, chunkResponseContent.Length - "```".Length - "```".Length);
                        }

                        try
                        {
                            var deserializedChunk = JsonSerializer.Deserialize<List<PackageInfo>>(chunkResponseContent) ?? new List<PackageInfo>();
                            combinedPackageInfos.AddRange(deserializedChunk);
                        }
                        catch (JsonException ex)
                        {
                            _logger.LogError(ex, $"Failed to deserialize LLM response chunk to List<PackageInfo>. Processed content: {chunkResponseContent}");
                            throw new InvalidOperationException("Invalid JSON format from LLM for PackageInfo list chunk.", ex);
                        }
                    }
                }
                return combinedPackageInfos;
            }
            else
            {
                // Add delay before calling LLM API
                if (_llmCallDelayMilliseconds > 0)
                {
                    await Task.Delay(_llmCallDelayMilliseconds);
                }
                                string responseContent = await _llmClient.GetCompletionAsync(userContent, _selectedModelId, _defaultCompletionTokens);

                if (responseContent != null)
                {
                    // 🔐 安全性：不記錄 LLM 回應內容，可能包含敏感資訊
                    _logger.LogInformation("📦 LLM 回應成功 - 回應長度: {Length}", responseContent.Length);

                    try
                {
                    // Use regex to find the JSON array within the response
                    Match match = Regex.Match(responseContent, @"^\s*```(?:json)?\s*([\s\S]*?)\s*```\s*$");
                    if (match.Success)
                    {
                        responseContent = match.Groups[1].Value.Trim();
                    }

                    return JsonSerializer.Deserialize<List<PackageInfo>>(responseContent) ?? new List<PackageInfo>();
                }
                    catch (JsonException ex)
                    {
                        // 🔐 安全性：不記錄回應內容
                        _logger.LogError(ex, "❌ Failed to deserialize LLM response to List<PackageInfo>.");
                        throw new InvalidOperationException("Invalid JSON format from LLM for PackageInfo list.", ex);
                    }
                }

                throw new InvalidOperationException("Invalid response format from OpenAI API.");
            }
        }

        public async Task<string> ConvertWebConfigToAppSettingsAsync(string webConfigContent)
        {
            string promptTemplate = await File.ReadAllTextAsync(Path.Combine(_promptBasePath, "WebConfigConversionPrompt.txt"));
            string userContent = promptTemplate.Replace("{{WebConfigContent}}", webConfigContent);

            int tokenCount = _tokenizerService.GetTokenCountAsync(userContent);
            _logger.LogInformation($"Web Config Conversion Prompt Token Count: {tokenCount}");

            if (tokenCount > _maxPromptTokens)
            {
                _logger.LogWarning($"Web config conversion prompt exceeds max tokens ({_maxPromptTokens}). Splitting into chunks.");
                List<string> chunks = await _tokenizerService.SplitPromptIntoChunksAsync(userContent, _maxPromptTokens);
                StringBuilder combinedResponse = new StringBuilder();

                foreach (var chunk in chunks)
                {
                    // Add delay before calling LLM API
                    if (_llmCallDelayMilliseconds > 0)
                    {
                        await Task.Delay(_llmCallDelayMilliseconds);
                    }
                    string chunkResponseContent = await _llmClient.GetCompletionAsync(chunk, _selectedModelId, _defaultCompletionTokens);
                    if (chunkResponseContent != null)
                    {
                        // Remove markdown code block if present
                        if (chunkResponseContent.StartsWith("```json\n") && chunkResponseContent.EndsWith("\n```"))
                        {
                            chunkResponseContent = chunkResponseContent.Substring("```json\n".Length, chunkResponseContent.Length - "```json\n".Length - "\n```".Length);
                        }
                        else if (chunkResponseContent.StartsWith("```json") && chunkResponseContent.EndsWith("```")) // Handle cases without newline after ```json
                        {
                            chunkResponseContent = chunkResponseContent.Substring("```json".Length, chunkResponseContent.Length - "```json".Length - "```".Length);
                        }
                        else if (chunkResponseContent.StartsWith("```") && chunkResponseContent.EndsWith("```")) // Generic markdown block
                        {
                            chunkResponseContent = chunkResponseContent.Substring("```".Length, chunkResponseContent.Length - "```".Length - "```".Length);
                        }
                        combinedResponse.Append(chunkResponseContent);
                    }
                }
                return combinedResponse.ToString();
            }
            else
            {
                // Add delay before calling LLM API
                if (_llmCallDelayMilliseconds > 0)
                {
                    await Task.Delay(_llmCallDelayMilliseconds);
                }
                                string responseContent = await _llmClient.GetCompletionAsync(userContent, _selectedModelId, _defaultCompletionTokens);

                if (responseContent != null)
                {
                    // Use regex to find the JSON object within the response
                    Match match = Regex.Match(responseContent, @"^\s*```(?:json)?\s*([\s\S]*?)\s*```\s*$");
                    if (match.Success)
                    {
                        responseContent = match.Groups[1].Value.Trim();
                    }
                    return responseContent;
                }

                throw new InvalidOperationException("Invalid response format from OpenAI API.");
            }
        }
    }
}
