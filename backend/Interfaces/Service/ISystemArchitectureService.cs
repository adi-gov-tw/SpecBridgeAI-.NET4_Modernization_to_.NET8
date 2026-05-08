/*
 * Interface overview: ISystemArchitectureService produces PDF artefacts that describe the system
 * architecture derived from the analysis output.
 * Methods:
 *   - GenerateSystemArchitectureDocumentAsync(fileId): Renders the full architecture report as PDF bytes.
 *   - GeneratePdfFromHtmlAsync(htmlContent): Converts arbitrary HTML into PDF bytes (utility helper).
 */
namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// ç³»çµ±?¶æ??‡ä»¶?¢ç??å?ä»‹é¢??    /// </summary>
    public interface ISystemArchitectureService
    {
        /// <summary>
        /// ?¹æ??†æ?çµæ??¢ç?ç³»çµ±?¶æ??‡ä»¶ï¼ˆPDF äºŒé€²ä??§å®¹ï¼‰ã€?        /// </summary>
        Task<byte[]> GenerateSystemArchitectureDocumentAsync(string fileId);

        /// <summary>
        /// ??HTML ?§å®¹?¢å‡º PDFï¼ˆå?è£?wkhtmltopdf ?–å…¶ä»–è?æª”å·¥?·ï???        /// </summary>
        Task<byte[]> GeneratePdfFromHtmlAsync(string htmlContent);
    }
}


