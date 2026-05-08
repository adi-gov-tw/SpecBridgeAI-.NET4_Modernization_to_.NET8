/*
 * Interface overview: IRoslynAnalysisService leverages Roslyn to parse and analyse C# files,
 * returning diagnostics useful for migration.
 * Methods:
 *   - AnalyzeCSharpFile(fileName, fileContent): Runs Roslyn analysis and returns a CSharpAnalysisResult.
 */
using System.Threading.Tasks;
using System.Collections.Generic;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// ä½¿ç”¨ Roslyn å°?C# ç¨‹å?ç¢¼é€²è?èªæ?/èªæ??†æ??„æ??™ä??¢ã€?    /// </summary>
    public interface IRoslynAnalysisService
    {
        /// <summary>
        /// ?†æ??®ä? C# æª”æ??§å®¹ï¼Œå??³å??ç??œï?AST/è¨ºæ–·ç­‰ä?å¯¦ä?ï¼‰ã€?        /// </summary>
        /// <param name="fileName">æª”å?ï¼ˆç”¨?¼æ—¥èª?è¨ºæ–·å°æ?ï¼‰ã€?/param>
        /// <param name="fileContent">æª”æ??Ÿå??§å®¹??/param>
        Task<CSharpAnalysisResult> AnalyzeCSharpFile(string fileName, string fileContent);
    }
}


