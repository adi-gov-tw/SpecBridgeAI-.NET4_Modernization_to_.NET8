/*
 * Interface overview: IChunkingService prepares LLM-friendly prompt batches by splitting
 * manifests or raw text into token-budgeted segments.
 * Methods:
 *   - GeneratePromptChunksAsync(manifest, maxTokensPerChunk): Emits prompt segments representing the project structure.
 *   - GeneratePromptChunksAsync(fileContents, maxTokensPerChunk): Builds prompt segments from raw file content.
 *   - SplitTextIntoChunksAsync(text, maxTokensPerChunk, promptTemplate): Generic text splitter with custom wrapping template.
 */
using CodeUpdateAIBackEnd.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// ?ç¤ºè©å??†æ??™ä??¢ï?ä¾?token ä¸Šé?å°‡é•·?§å®¹?‡å??ºå?æ®µæ?ç¤ºè???    /// </summary>
    public interface IChunkingService
    {
        /// <summary>
        /// ?ºæ–¼å°ˆæ? Manifest ?Ÿæ?å¤šæ®µ?ç¤ºè©ã€?        /// </summary>
        Task<List<string>> GeneratePromptChunksAsync(ProjectManifest manifest, int maxTokensPerChunk);

        /// <summary>
        /// ?ºæ–¼å¤šå€‹æ?æ¡ˆå…§å®¹ç??å?æ®µæ?ç¤ºè???        /// </summary>
        Task<List<string>> GeneratePromptChunksAsync(List<string> fileContents, int maxTokensPerChunk);

        /// <summary>
        /// å°‡ä»»?æ?å­—ä??‡å?ä¸Šé??‡æ¨¡?¿å??†ç‚ºå¤šæ®µ??        /// </summary>
        Task<List<string>> SplitTextIntoChunksAsync(string text, int maxTokensPerChunk, string promptTemplate);
    }
}


