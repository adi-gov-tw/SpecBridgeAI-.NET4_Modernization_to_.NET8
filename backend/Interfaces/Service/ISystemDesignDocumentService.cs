/*
 * Interface overview: ISystemDesignDocumentService generates design documentation (e.g. SAD, SDD)
 * from analysed artefacts.
 * Methods:
 *   - GenerateSystemDesignDocument(analysisResults): Produces the design document content from analysis data.
 */
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Produces system design documentation (e.g., architecture or design specs) for a given upload.
    /// </summary>
    public interface ISystemDesignDocumentService
    {
        /// <summary>
        /// Generates the design document content using the supplied analysis results.
        /// </summary>
        /// <param name="analysisResults">Detailed analysis artefacts.</param>
        Task<string> GenerateSystemDesignDocument(List<FileAnalysisResult> analysisResults);
    }
}



