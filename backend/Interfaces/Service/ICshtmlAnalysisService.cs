/*
 * Interface overview: ICshtmlAnalysisService inspects Razor view files to extract API usage,
 * script references, and other metadata needed for migration.
 * Methods:
 *   - AnalyzeCshtmlFile(filePath, fileContent): Returns structured information (e.g. API calls) discovered in the view.
 */
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Analyses CSHTML (Razor view) files to extract API usage, scripts, and other metadata.
    /// </summary>
    public interface ICshtmlAnalysisService
    {
        /// <summary>
        /// Parses the specified CSHTML file and returns structured insights (e.g., API calls).
        /// </summary>
        /// <param name="filePath">Original file path (used for diagnostics).</param>
        /// <param name="fileContent">Raw CSHTML content.</param>
        Task<List<ApiCallInfo>> AnalyzeCshtmlFile(string filePath, string fileContent);
    }
}



