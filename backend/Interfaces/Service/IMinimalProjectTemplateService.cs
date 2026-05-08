/*
 * Interface overview: IMinimalProjectTemplateService creates the starting project skeleton used
 * before incremental modules are applied.
 * Methods:
 *   - CreateMinimumViableProjectAsync(request): Builds the minimal project and returns the initial conversion artefacts.
 */
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Creates a minimal viable project (MVP) layout used as the starting point for incremental conversions.
    /// </summary>
    public interface IMinimalProjectTemplateService
    {
        /// <summary>
        /// Generates the minimal project structure and returns the initial conversion result.
        /// </summary>
        /// <param name="request">Upload payload and transformation settings.</param>
        Task<ConversionResult> CreateMinimumViableProjectAsync(ConversionUploadRequest request);
    }
}



