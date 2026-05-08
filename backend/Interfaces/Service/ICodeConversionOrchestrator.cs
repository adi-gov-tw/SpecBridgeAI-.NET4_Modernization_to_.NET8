/*
 * Interface overview: ICodeConversionOrchestrator coordinates multi-stage conversion workflows,
 * managing progress reporting, iteration, and persisted outputs.
 * Methods:
 *   - ConvertFilesWithFunctionalRedesignAsync(request, progressCallback): Executes the primary conversion pipeline.
 *   - ContinueIterationAsync(request, progressCallback): Runs follow-up iterations on an existing job.
 *   - GetProgressAsync(jobId): Fetches the latest conversion progress snapshot.
 *   - StoreConversionResultAsync(conversionId, result): Persists the completed conversion artefacts.
 *   - GetConversionResultAsync(conversionId): Retrieves previously stored results if available.
 */
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// ç¨‹å?ç¢¼è??›ã€Œå?èª¿å™¨?ä??¢ï?
    /// - ç·¨æ?å¤šé?æ®µè??†ã€å?èª¿æ??™ä??“ç??¼å«?‡é€²åº¦äº‹ä»¶??    /// - ?ä?è½‰æ?ä¸»æ?ç¨‹ã€è¿­ä»??ä½œè??²åº¦?¥è©¢ï¼Œä¸¦?½æ?ä¹…å?çµæ???    /// </summary>
    public interface ICodeConversionOrchestrator
    {
        /// <summary>
        /// ä»¥å??½å??‘æ?ç¨‹åŸ·è¡Œæ?æ¡ˆè??›ã€?        /// </summary>
        Task<ConversionResult> ConvertFilesWithFunctionalRedesignAsync(ConversionUploadRequest request, Func<ConversionProgress, Task> progressCallback);

        /// <summary>
        /// ç¹¼ç??¢æ?è½‰æ??„è¿­ä»??ç¨‹ï??¥ç??ä??ˆæœ¬ï¼‰ã€?        /// </summary>
        Task<ConversionResult> ContinueIterationAsync(ConversationIterationRequest request, Func<ConversionProgress, Task> progressCallback);

        /// <summary>
        /// ?¥è©¢?‡å?ä½œæ¥­?„é€²åº¦??        /// </summary>
        Task<ConversionProgress> GetProgressAsync(string jobId);

        /// <summary>
        /// ?²å?è½‰æ?çµæ?ï¼ˆä?å¾Œç??¥è©¢?–ä?è¼‰ï???        /// </summary>
        Task StoreConversionResultAsync(string conversionId, ConversionResult result);

        /// <summary>
        /// ?–å??¢æ??„è??›ç??œï??¥ä?å­˜åœ¨?‡ç‚º null??        /// </summary>
        Task<ConversionResult?> GetConversionResultAsync(string conversionId);
    }
}



