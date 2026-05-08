/*
 * Interface overview: ILLMProviderService manages which LLM provider is currently active and
 * proxies prompt execution to the selected backend.
 * Methods:
 *   - GetCurrentProvider(): Returns the identifier of the active provider.
 *   - SetProvider(provider): Switches active provider after validation.
 *   - IsValidProvider(provider): Validates whether the provider is supported.
 *   - GetSupportedProviders(): Lists available providers (e.g. OpenAI, GptOss).
 *   - SendRequestAsync(prompt): Dispatches a prompt to the active provider and returns the response.
 *   - SendRequestAsync(prompt, job): Dispatches with job context (Huggingface config).
 */
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// LLM 提供商管理服務，統一驗證和使用不同 LLM 來源發送請求。
    /// </summary>
    public interface ILLMProviderService
    {
        /// <summary>
        /// 取得目前使用中的 LLM 供應商名稱（例如 OpenAI / GptOss）。
        /// </summary>
        string GetCurrentProvider();

        /// <summary>
        /// 設定要使用的 LLM 供應商。
        /// </summary>
        /// <param name="provider">供應商名稱（如 openai、gptoss）。</param>
        void SetProvider(string provider);

        /// <summary>
        /// 檢查供應商名稱是否在支援清單中。
        /// </summary>
        /// <param name="provider">供應商名稱。</param>
        bool IsValidProvider(string provider);

        /// <summary>
        /// 取得支援的 LLM 供應商清單。
        /// </summary>
        string[] GetSupportedProviders();

        /// <summary>
        /// 以目前設定發出 LLM 請求。
        /// </summary>
        /// <param name="prompt">提示詞內容。</param>
        Task<string> SendRequestAsync(string prompt);
        
        /// <summary>
        /// 以目前設定發出 LLM 請求，並考慮 ConversionJob 中的 Huggingface 設定。
        /// </summary>
        /// <param name="prompt">提示詞內容。</param>
        /// <param name="job">轉換任務（包含 Huggingface 設定）。</param>
        Task<string> SendRequestAsync(string prompt, ConversionJob? job);
    }
}



