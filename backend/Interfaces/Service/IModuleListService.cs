/*
 * Interface overview: IModuleListService works with analysis artefacts to extract module metadata
 * and format it for reports.
 * Methods:
 *   - GetModulesAsync(fileId): Returns discovered modules for the specified upload.
 *   - ToMarkdown(modules): Serialises the list into a Markdown report.
 */
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// æ¨¡ç?æ¸…å–®?†æ??‡å??¾æ??™ä??¢ã€?    /// </summary>
    public interface IModuleListService
    {
        /// <summary>
        /// ?–å?å°ˆæ?æ¨¡ç?æ¸…å–®ï¼ˆå??ç??œï???        /// </summary>
        Task<List<ModuleInfo>> GetModulesAsync(string fileId);

        /// <summary>
        /// å°‡æ¨¡çµ„æ??®è??›ç‚º Markdown ?‡æœ¬??        /// </summary>
        string ToMarkdown(List<ModuleInfo> modules);
    }
}


