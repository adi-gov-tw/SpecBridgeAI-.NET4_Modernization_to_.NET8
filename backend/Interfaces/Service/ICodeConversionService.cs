/*
 * Interface overview: ICodeConversionService exposes the high-level API used by controllers to
 * upload, convert, iterate, and retrieve conversion jobs.
 * Methods:
 *   - StartConversationIterationAsync(conversionId, request, progressCallback): Launches a refinement pass on an existing job.
 *   - ConvertCodeWithFunctionalRedesignAsync(request, progressCallback): Runs the main functional redesign conversion pipeline.
 *   - GetProgressAsync(conversionId): Returns live progress data for the job.
 *   - GetConversionStatusAsync(conversionId): Returns the last known status or null if unknown.
 *   - GetConvertedFilesAsync(conversionId): Retrieves the packaged conversion artefacts.
 *   - DeleteConversionAsync(conversionId): Cleans up stored artefacts and progress entries.
 */
using System;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// High-level service that orchestrates the upload, conversion, progress tracking, and retrieval of results.
    /// </summary>
    public interface ICodeConversionService
    {
        /// <summary>
        /// Starts an iteration loop on top of an existing conversion (e.g., address feedback and refinements).
        /// </summary>
        /// <param name="conversionId">Identifier of the original conversion job.</param>
        /// <param name="request">Iteration request containing user instructions.</param>
        /// <param name="progressCallback">Progress callback to surface live updates.</param>
        Task StartConversationIterationAsync(string conversionId, ConversationIterationRequest request, Func<ConversionProgress, Task> progressCallback);

        /// <summary>
        /// Performs functional redesign conversion and pushes progress updates via callback.
        /// </summary>
        /// <param name="request">Upload payload and transformation options.</param>
        /// <param name="progressCallback">Progress callback invoked per phase.</param>
        Task ConvertCodeWithFunctionalRedesignAsync(ConversionUploadRequest request, Func<ConversionProgress, Task> progressCallback);

        /// <summary>
        /// Retrieves the current progress snapshot (never null if the job exists).
        /// </summary>
        Task<ConversionProgress> GetProgressAsync(string conversionId);

        /// <summary>
        /// Retrieves the current conversion status or null if the job is unknown.
        /// </summary>
        Task<ConversionProgress?> GetConversionStatusAsync(string conversionId);

        /// <summary>
        /// Retrieves the packaged conversion output (e.g., ZIP) or null if not ready.
        /// </summary>
        Task<ConversionResult?> GetConvertedFilesAsync(string conversionId);

        /// <summary>
        /// Deletes conversion artefacts and progress for the specified job.
        /// </summary>
        Task DeleteConversionAsync(string conversionId);
    }
}



