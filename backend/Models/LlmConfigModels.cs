namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// LLM 配置模型
    /// </summary>
    public class LlmConfig
    {
        /// <summary>
        /// LLM 提供商 (OpenAI, GptOss, HuggingFace)
        /// </summary>
        public string Provider { get; set; } = "GptOss";

        /// <summary>
        /// API Key
        /// </summary>
        public string? ApiKey { get; set; }

        /// <summary>
        /// 模型名稱/ID
        /// </summary>
        public string? ModelId { get; set; }

    /// <summary>
    /// API Base URL (可選,用於自定義 endpoint)
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// 模型提供者 (用於 GptOss: "OSS" 或 "OpenAI")
    /// </summary>
    public string? ModelProvider { get; set; }

    /// <summary>
    /// 最大 Token 數量
    /// </summary>
    public int MaxTokens { get; set; } = 16384;        /// <summary>
        /// Temperature 設定
        /// </summary>
        public double Temperature { get; set; } = 0.0;
    }

    /// <summary>
    /// 更新 LLM 配置的請求模型
    /// </summary>
    public class UpdateLlmConfigRequest
    {
        public string Provider { get; set; } = string.Empty;
        public string? ApiKey { get; set; }
        public string? ModelId { get; set; }
        public string? BaseUrl { get; set; }
        public string? ModelProvider { get; set; }
        public int MaxTokens { get; set; } = 16384;
        public double Temperature { get; set; } = 0.0;
    }

    /// <summary>
    /// LLM 配置響應模型
    /// </summary>
    public class LlmConfigResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public LlmConfig? Config { get; set; }
    }

    /// <summary>
    /// 支援的 LLM 提供商列表
    /// </summary>
    public class LlmProvidersResponse
    {
        public string[] Providers { get; set; } = Array.Empty<string>();
        public string CurrentProvider { get; set; } = string.Empty;
    }
}
