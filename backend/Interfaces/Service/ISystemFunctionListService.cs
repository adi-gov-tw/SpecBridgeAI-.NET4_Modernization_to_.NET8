/*
 * Interface overview: ISystemFunctionListService extracts business and UI functions from analysis output
 * and serialises them into Markdown documents for stakeholders.
 * Methods:
 *   - ExtractSystemFunctionsAsync(fileId): Returns structured function metadata.
 *   - GenerateSystemFunctionListDocument(systemFunctions): Serialises functions into Markdown.
 *   - GenerateUIElementListDocumentAsync(fileId): Builds a Markdown list of UI elements.
 *   - GenerateAndSaveUIElementListAsync(fileId): Persists the UI element list and returns the saved path.
 *   - GenerateAndSaveSystemFunctionListAsync(fileId): Persists the system function list and returns the saved path.
 */
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Extracts system/business functions from analysis results and produces consumable documents.
    /// </summary>
    public interface ISystemFunctionListService
    {
        /// <summary>
        /// Parses analysis artefacts and returns a structured list of system functions.
        /// </summary>
        Task<List<SystemFunction>> ExtractSystemFunctionsAsync(string fileId);

        /// <summary>
        /// Converts the supplied function list to a Markdown document.
        /// </summary>
        string GenerateSystemFunctionListDocument(List<SystemFunction> systemFunctions);

        /// <summary>
        /// Creates a Markdown document that lists UI elements derived from the analysis.
        /// </summary>
        Task<string> GenerateUIElementListDocumentAsync(string fileId);

        /// <summary>
        /// Generates the UI element list and persists it to storage, returning the saved path.
        /// </summary>
        Task<string> GenerateAndSaveUIElementListAsync(string fileId);

        /// <summary>
        /// Generates the system function list and persists it to storage, returning the saved path.
        /// </summary>
        Task<string> GenerateAndSaveSystemFunctionListAsync(string fileId);

        /// <summary>
        /// Updates system functions and saves them back to analysis_results.json
        /// </summary>
        Task UpdateSystemFunctionsAsync(string fileId, List<SystemFunction> functions);

        /// <summary>
        /// Gets error codes from error_codes.json
        /// </summary>
        Task<List<string>> GetErrorCodesAsync(string fileId);

        /// <summary>
        /// Saves error codes to error_codes.json
        /// </summary>
        Task SaveErrorCodesAsync(string fileId, List<string> errorCodes);
    }
}



