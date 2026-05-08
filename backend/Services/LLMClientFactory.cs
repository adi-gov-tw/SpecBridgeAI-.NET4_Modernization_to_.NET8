using CodeUpdateAIBackEnd.Interfaces.Service;

namespace CodeUpdateAIBackEnd.Services
{
    public interface ILLMClientFactory
    {
        ILLMClient CreateClient(string? providerOverride = null);
        string GetCurrentProviderName();
    }

    public class LLMClientFactory : ILLMClientFactory
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILLMProviderService _llmProviderService;
        private readonly ILogger<LLMClientFactory> _logger;

        public LLMClientFactory(
            IServiceProvider serviceProvider, 
            ILLMProviderService llmProviderService,
            ILogger<LLMClientFactory> logger)
        {
            _serviceProvider = serviceProvider;
            _llmProviderService = llmProviderService;
            _logger = logger;
        }

        public ILLMClient CreateClient(string? providerOverride = null)
        {
            var provider = providerOverride ?? _llmProviderService.GetCurrentProvider();
            
            _logger.LogDebug("正在創建 LLM 客戶端，提供商: {Provider}", provider);

            // 只支援 GPT OSS
            return CreateGptOssClient();
        }

        public string GetCurrentProviderName()
        {
            return "GptOss";
        }

        private ILLMClient CreateGptOssClient()
        {
            try
            {
                var httpClientFactory = _serviceProvider.GetRequiredService<IHttpClientFactory>();
                var httpClient = httpClientFactory.CreateClient("GptOss");
                var logger = _serviceProvider.GetRequiredService<ILogger<GptOssLLMClient>>();
                var configuration = _serviceProvider.GetRequiredService<IConfiguration>();
                var urlWhitelistService = _serviceProvider.GetRequiredService<UrlWhitelistService>();
                
                return new GptOssLLMClient(httpClient, logger, configuration, urlWhitelistService);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "創建 GPT OSS 客戶端失敗");
                throw;
            }
        }
    }
}
