/*
 * Interface overview: IEnhancedCompilationValidator performs post-conversion validation and applies
 * automatic fixes to improve build success before packaging results.
 * Methods:
 *   - ValidateAndOptimizeAsync(result): Runs compilation checks and mutates the conversion result if fixes are possible.
 */
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Performs post-conversion compilation checks and applies automated fixes when possible.
    /// </summary>
    public interface IEnhancedCompilationValidator
    {
        /// <summary>
        /// Validates build output, enriches diagnostics, and optionally rewrites files before returning.
        /// </summary>
        /// <param name="result">Conversion result to validate and fix.</param>
        Task<ConversionResult> ValidateAndOptimizeAsync(ConversionResult result);
    }
}



