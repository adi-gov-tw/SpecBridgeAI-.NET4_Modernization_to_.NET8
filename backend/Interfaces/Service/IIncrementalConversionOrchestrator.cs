/*
 * Interface overview: IIncrementalConversionOrchestrator builds on the base orchestrator to manage
 * phased conversions (produce MVP first, then iterate through additional modules).
 * Methods:
 *   - ConvertWithIncrementalApproachAsync(request, progressCallback): Executes conversion in incremental stages.
 */
using System;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Coordinates incremental conversion flows (build MVP first, then add modules).
    /// Extends the base conversion orchestrator with incremental-specific operations.
    /// </summary>
    public interface IIncrementalConversionOrchestrator : ICodeConversionOrchestrator
    {
        /// <summary>
        /// Executes conversion in incremental phases and reports progress events.
        /// </summary>
        /// <param name="request">Upload payload and conversion options.</param>
        /// <param name="progressCallback">Progress callback invoked per phase.</param>
        Task<ConversionResult> ConvertWithIncrementalApproachAsync(
            ConversionUploadRequest request,
            Func<ConversionProgress, Task> progressCallback);
    }
}



