/*
 * Interface overview: IOpenAiService provides higher-level workflows built on top of the OpenAI client,
 * covering analysis, dependency review, and web.config conversion tasks.
 * Methods:
 *   - MaxTokensPerPrompt: Exposes the configured token ceiling for prompts.
 *   - GetAnalysisAsync(contents, selectedModelId): Runs a batched analysis across supplied payloads.
 *   - AnalyzePackageContentAsync(projects): Reviews NuGet/package metadata for migration insights.
 *   - ConvertWebConfigToAppSettingsAsync(webConfigContent): Converts legacy configuration into appsettings.json JSON.
 */
using System.Threading.Tasks;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// OpenAI å°ˆç”¨é«˜é??å?ä»‹é¢ï¼ˆå?è£å???è½‰æ?ç­‰å·¥ä½œæ?ï¼‰ã€?    /// </summary>
    public interface IOpenAiService
    {
        /// <summary>
        /// æ¯æ¬¡?ç¤º?„æ?å¤§å?è¨?token ?¸ï??—æ¨¡?‹é??¶ï???        /// </summary>
        int MaxTokensPerPrompt { get; }

        /// <summary>
        /// å°å?æ®µå…§å®¹é€²è??†æ?ï¼Œå??³å??´ç??œå?ä¸²ã€?        /// </summary>
        Task<string> GetAnalysisAsync(List<string> contents, string selectedModelId = "");

        /// <summary>
        /// ?å?å°ˆæ?æ¸…å–®?²è?å¥—ä»¶?¸ä??†æ???        /// </summary>
        Task<List<CodeUpdateAIBackEnd.Models.PackageInfo>> AnalyzePackageContentAsync(List<CodeUpdateAIBackEnd.Models.ProjectMetadata> projects);

        /// <summary>
        /// å°?web.config ?§å®¹è½‰æ???appsettings.jsonï¼ˆå?ä¸²ï???        /// </summary>
        Task<string> ConvertWebConfigToAppSettingsAsync(string webConfigContent);
    }
}


