/*
 * Interface overview: ILLMClient wraps a single vendor SDK (OpenAI, GptOss, etc.) and exposes a
 * minimal API for requesting completions.
 * Methods:
 *   - GetCompletionAsync(prompt, model, maxCompletionTokens): Sends the prompt to the vendor and returns the generated text.
 */
using System.Threading.Tasks;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// ä½é? LLM å®¢æˆ¶ç«¯ä??¢ï?å°è?å°å–®ä¸€ä¾›æ???API ?„å‘¼?«ã€?    /// </summary>
    public interface ILLMClient
    {
        /// <summary>
        /// ?å‡ºè£œå…¨/?¨è?è«‹æ???        /// </summary>
        /// <param name="prompt">?ç¤ºè©ã€?/param>
        /// <param name="model">æ¨¡å?ä»??ï¼ˆç©ºå­—ä¸²?‡ä½¿?¨é?è¨­ï???/param>
        /// <param name="maxCompletionTokens">?è??€å¤?token ?¸ï?null è¡¨é?è¨­ï???/param>
        Task<string> GetCompletionAsync(string prompt, string model, int? maxCompletionTokens = null);
    }
}


