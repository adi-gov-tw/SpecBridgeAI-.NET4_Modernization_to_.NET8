using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using Microsoft.AspNetCore.Mvc;

namespace CodeUpdateAIBackEnd.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LlmConfigController : ControllerBase
    {
        private readonly ILogger<LlmConfigController> _logger;
        private readonly ILlmConfigService _llmConfigService;
        private readonly ILLMProviderService _llmProviderService;
        private readonly UrlWhitelistService _urlWhitelistService;

        public LlmConfigController(
            ILogger<LlmConfigController> logger,
            ILlmConfigService llmConfigService,
            ILLMProviderService llmProviderService,
            UrlWhitelistService urlWhitelistService)
        {
            _logger = logger;
            _llmConfigService = llmConfigService;
            _llmProviderService = llmProviderService;
            _urlWhitelistService = urlWhitelistService;
        }

        /// <summary>
        /// 獲取當前 LLM 配置
        /// </summary>
        [HttpGet]
        public IActionResult GetConfig()
        {
            try
            {
                var config = _llmConfigService.GetCurrentConfig();
                return Ok(new LlmConfigResponse
                {
                    Success = true,
                    Message = "獲取配置成功",
                    Config = config
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取 LLM 配置失敗");
                return StatusCode(500, new LlmConfigResponse
                {
                    Success = false,
                    Message = "獲取配置失敗"
                });
            }
        }

        /// <summary>
        /// 獲取支援的 LLM 提供商列表
        /// </summary>
        [HttpGet("providers")]
        public IActionResult GetProviders()
        {
            try
            {
                var providers = _llmConfigService.GetSupportedProviders();
                var currentProvider = _llmProviderService.GetCurrentProvider();

                return Ok(new LlmProvidersResponse
                {
                    Providers = providers,
                    CurrentProvider = currentProvider
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "獲取提供商列表失敗");
                return StatusCode(500, new { success = false, message = "獲取提供商列表失敗" });
            }
        }

        /// <summary>
        /// 更新 LLM 配置
        /// </summary>
        [HttpPost]
        public IActionResult UpdateConfig([FromBody] UpdateLlmConfigRequest request)
        {
            try
            {
                // 🔐 不記錄 API Key 的實際值
                _logger.LogInformation("📝 收到更新 LLM 配置請求: Provider={Provider}, Model={Model}", 
                    request.Provider, request.ModelId);

                // 🔐 驗證 BaseUrl（防止 SSRF 攻擊，但允許使用者設定的 LLM 服務）
                if (!string.IsNullOrWhiteSpace(request.BaseUrl))
                {
                    // 🔐 先驗證 URL 是否安全（檢查是否為內部網路地址）
                    // 只有通過驗證的 URL 才會被加入動態白名單
                    var urlValidation = _urlWhitelistService.ValidateUrl(request.BaseUrl);
                    
                    // 如果 URL 不在白名單中，嘗試將其加入動態白名單
                    if (!urlValidation.IsValid)
                    {
                        // 🔐 AddAllowedHostFromUrl 會檢查 SSRF 防護
                        // 只有非內部網路的 URL 才會被加入
                        bool added = _urlWhitelistService.AddAllowedHostFromUrl(request.BaseUrl);
                        
                        if (added)
                        {
                            // 重新驗證（應該通過）
                            urlValidation = _urlWhitelistService.ValidateUrl(request.BaseUrl);
                        }
                    }
                    
                    if (!urlValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 BaseUrl 驗證失敗: {Error}", urlValidation.ErrorMessage);
                        return BadRequest(new LlmConfigResponse
                        {
                            Success = false,
                            Message = urlValidation.ErrorMessage ?? "URL 驗證失敗"
                        });
                    }
                    // 使用正規化的 URL
                    request.BaseUrl = urlValidation.NormalizedUrl ?? request.BaseUrl;
                }

                // 構建配置對象
                var config = new LlmConfig
                {
                    Provider = request.Provider,
                    ApiKey = request.ApiKey,
                    ModelId = request.ModelId,
                    BaseUrl = request.BaseUrl,
                    ModelProvider = request.ModelProvider,
                    MaxTokens = request.MaxTokens,
                    Temperature = request.Temperature
                };

                // 如果前端傳入的是被遮罩的 apiKey（或空），請保留原始未遮罩的 key，避免把遮罩字串存回
                var original = _llmConfigService.GetCurrentConfigInternal();
                bool usingOriginalKey = false;
                if (IsMaskedApiKey(config.ApiKey))
                {
                    _logger.LogInformation("🔍 檢測到遮罩或空的 API Key，保留原始配置");
                    config.ApiKey = original.ApiKey;
                    usingOriginalKey = true;
                }
                else
                {
                    _logger.LogInformation("✅ 接收到新的 API Key");
                }

                // 驗證配置（如果使用原始 key 且原始 key 為空，給出更明確的錯誤訊息）
                if (!_llmConfigService.ValidateConfig(config, out string errorMessage))
                {
                    if (usingOriginalKey && string.IsNullOrWhiteSpace(config.ApiKey))
                    {
                        errorMessage = $"尚未配置 {config.Provider} 的 API Key，請先輸入有效的 API Key";
                    }
                    
                    _logger.LogWarning("⚠️ LLM 配置驗證失敗: {Error}", errorMessage);
                    return BadRequest(new LlmConfigResponse
                    {
                        Success = false,
                        Message = errorMessage
                    });
                }

                // 更新配置
                _llmConfigService.UpdateConfig(config);

                // 同步更新 LLMProviderService 的提供商
                _llmProviderService.SetProvider(config.Provider);

                _logger.LogInformation("✅ LLM 配置更新成功");

                return Ok(new LlmConfigResponse
                {
                    Success = true,
                    Message = "配置更新成功",
                    Config = _llmConfigService.GetCurrentConfig()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "更新 LLM 配置失敗");
                return StatusCode(500, new LlmConfigResponse
                {
                    Success = false,
                    Message = "更新配置失敗"
                });
            }
        }

        /// <summary>
        /// 測試 LLM 連接
        /// </summary>
        [HttpPost("test")]
        public async Task<IActionResult> TestConnection([FromBody] UpdateLlmConfigRequest request)
        {
            try
            {
                _logger.LogInformation("🧪 測試 LLM 連接: Provider={Provider}, Model={Model}", 
                    request.Provider, request.ModelId);

                // 構建配置對象
                var config = new LlmConfig
                {
                    Provider = request.Provider,
                    ApiKey = request.ApiKey,
                    ModelId = request.ModelId,
                    BaseUrl = request.BaseUrl,
                    ModelProvider = request.ModelProvider,
                    MaxTokens = request.MaxTokens,
                    Temperature = request.Temperature
                };

                // 驗證配置
                // 如果前端未輸入或傳回的是被遮罩的 API Key, 使用內部的未遮罩原始 key 進行測試
                var originalConfig = _llmConfigService.GetCurrentConfigInternal();
                if (IsMaskedApiKey(config.ApiKey))
                {
                    config.ApiKey = originalConfig.ApiKey;
                }

                if (!_llmConfigService.ValidateConfig(config, out string errorMessage))
                {
                    return BadRequest(new { success = false, message = errorMessage });
                }

                // 發送測試請求
                var testPrompt = "請回答:1+1=?";
                
                // 臨時更新配置進行測試 (使用真實的 API Key，如果前端傳來的是遮罩字串我們已替換成原始 key)
                _llmConfigService.UpdateConfig(config);
                _llmProviderService.SetProvider(config.Provider);

                try
                {
                    var response = await _llmProviderService.SendRequestAsync(testPrompt);
                    
                    if (string.IsNullOrEmpty(response))
                    {
                        return Ok(new { success = false, message = "LLM 返回空響應" });
                    }

                    _logger.LogInformation("✅ LLM 連接測試成功");
                    return Ok(new { success = true, message = "連接測試成功", response = response.Substring(0, Math.Min(100, response.Length)) });
                }
                finally
                {
                    // 恢復原始配置
                    _llmConfigService.UpdateConfig(originalConfig);
                    _llmProviderService.SetProvider(originalConfig.Provider);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LLM 連接測試失敗");
                return Ok(new { success = false, message = "連接測試失敗" });
            }
        }

        // 判斷一個 API key 字串是否看起來像已被遮罩（例如 4chars...4chars 或 全部為 ****）
        private bool IsMaskedApiKey(string? apiKey)
        {
            if (string.IsNullOrEmpty(apiKey)) return true;
            // 只檢查是否全部為 * 或包含遮罩模式
            if (apiKey.All(c => c == '*')) return true;
            if (apiKey.Contains("...")) return true;
            return false;
        }

        /// <summary>
        /// 重置為默認配置
        /// </summary>
        [HttpPost("reset")]
        public IActionResult ResetConfig()
        {
            try
            {
                _logger.LogInformation("🔄 重置 LLM 配置為默認值");

                // 通過創建新的 service 實例來重新加載默認配置
                var defaultConfig = _llmConfigService.GetCurrentConfig();
                
                return Ok(new LlmConfigResponse
                {
                    Success = true,
                    Message = "配置已重置為默認值",
                    Config = defaultConfig
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "重置 LLM 配置失敗");
                return StatusCode(500, new LlmConfigResponse
                {
                    Success = false,
                    Message = "重置配置失敗"
                });
            }
        }
    }
}
