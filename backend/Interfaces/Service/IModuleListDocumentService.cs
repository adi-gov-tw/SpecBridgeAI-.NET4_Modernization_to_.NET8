/*
 * Interface overview: IModuleListDocumentService orchestrates background generation of module list
 * documents (PDF/Markdown) and updates job tracking information.
 * Methods:
 *   - GenerateModuleListDocumentAsync(fileId, job): Produces the document and updates the provided job.
 */
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Ê®°Á?Ê∏ÖÂñÆ?á‰ª∂?¢Á??çÂ?‰ªãÈù¢??    /// </summary>
    public interface IModuleListDocumentService
    {
        /// <summary>
        /// ?¢Á?Ê®°Á?Ê∏ÖÂñÆ?á‰ª∂ÔºàPDF Á≠âÔ?Ôºå‰∏¶?¥Êñ∞?áÂ? Job ?Ä?ã„Ä?        /// </summary>
        Task GenerateModuleListDocumentAsync(string fileId, ReportJob job);
    }
}


