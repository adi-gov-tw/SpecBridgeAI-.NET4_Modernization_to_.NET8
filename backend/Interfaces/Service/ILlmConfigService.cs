using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// LLM 配置服務接口
    /// </summary>
    public interface ILlmConfigService
    {
        /// <summary>
        /// 獲取當前的 LLM 配置 (API Key 已遮罩,用於前端顯示)
        /// </summary>
        LlmConfig GetCurrentConfig();

        /// <summary>
        /// 獲取當前的 LLM 配置 (包含未遮罩的 API Key,用於內部調用)
        /// </summary>
        LlmConfig GetCurrentConfigInternal();

        /// <summary>
        /// 更新 LLM 配置
        /// </summary>
        void UpdateConfig(LlmConfig config);

        /// <summary>
        /// 獲取支援的提供商列表
        /// </summary>
        string[] GetSupportedProviders();

        /// <summary>
        /// 驗證配置是否有效
        /// </summary>
        bool ValidateConfig(LlmConfig config, out string errorMessage);
    }
}
