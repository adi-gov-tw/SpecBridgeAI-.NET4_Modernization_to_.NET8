/*
 * Interface overview: ITokenizerService exposes token-counting and chunking helpers used to keep
 * prompts within provider limits.
 * Methods:
 *   - GetTokenCountAsync(text): Returns the token estimate for the supplied text.
 *   - SplitPromptIntoChunksAsync(prompt, maxTokensPerChunk): Splits prompts into token-budgeted segments.
 */
using System.Threading.Tasks;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Tokenizer ?å?ä»‹é¢ï¼šè?ç®?token ?¸è?å°‡æ?ç¤ºè??‡å??ºå?æ®µã€?    /// </summary>
    public interface ITokenizerService
    {
        /// <summary>
        /// è¨ˆç??‡å???token ?¸ï??Œæ­¥?‹ç?ï¼‰ã€?        /// </summary>
        int GetTokenCountAsync(string text);

        /// <summary>
        /// ä¾ä??å??·æ?ç¤ºè??‡å??å?æ®µï?ä¾¿æ–¼?†æ‰¹?å…¥ LLM??        /// </summary>
        Task<List<string>> SplitPromptIntoChunksAsync(string prompt, int maxTokensPerChunk);
    }
}


