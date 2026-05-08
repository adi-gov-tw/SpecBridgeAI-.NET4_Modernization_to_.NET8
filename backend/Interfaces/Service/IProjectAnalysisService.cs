/*
 * Interface overview: IProjectAnalysisService drives the upload and analysis pipeline, providing
 * access to manifests, summaries, risk assessments, and conversion helpers.
 * Methods:
 *   - UploadAndAnalyzeProjectAsync(file): Stores the archive and kicks off analysis; returns fileId.
 *   - GetProjectManifestAsync(fileId): Retrieves the generated manifest JSON string.
 *   - GetProjectAnalysisAsync(fileId): Retrieves high level analysis results.
 *   - GetPackageAnalysisAsync(fileId): Returns dependency/package insights.
 *   - GetWebConfigAndConvertAsync(fileId): Provides legacy web.config plus converted appsettings.json content.
 *   - GetProjectRisksAsync(fileId): Exposes risk assessment details.
 *   - GetAnalysisResultsAsync(fileId): Returns detailed per-file analysis items.
 *   - GetAnalysisProgress(fileId): Returns current progress state (percentage, step info, etc.).
 */
using CodeUpdateAIBackEnd.Models;
using Microsoft.AspNetCore.Http;
using System.Threading.Tasks;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// 專�??��??��?介面：�?責�??�、�??�、產?��???風險/設�?轉�?等�??��??��?    /// </summary>
    public interface IProjectAnalysisService
    {
        /// <summary>
        /// 上傳專�?壓縮檔並?��??��?，�??��?案�??�碼??        /// </summary>
        Task<string> UploadAndAnalyzeProjectAsync(IFormFile file, string? huggingfaceApiKey = null, string? huggingfaceModel = null);

        /// <summary>
        /// ?��?專�?清單（Manifest）�?        /// </summary>
        Task<string> GetProjectManifestAsync(string fileId);

        /// <summary>
        /// ?��?專�??�整體�??��??��?JSON 字串）�?        /// </summary>
        Task<string> GetProjectAnalysisAsync(string fileId);

        /// <summary>
        /// 套件?��??��?（�?�?NuGet）�??��?        /// </summary>
        Task<IEnumerable<PackageInfo>> GetPackageAnalysisAsync(string fileId);

        /// <summary>
        /// 讀??web.config 並�?試�??�為 appsettings.json??        /// </summary>
        Task<(string WebConfigContent, string AppSettingsContent)> GetWebConfigAndConvertAsync(string fileId);

        /// <summary>
        /// ?��?專�?風險評估（格式�?實�?）�?        /// </summary>
        Task<object> GetProjectRisksAsync(string fileId);

        /// <summary>
        /// ?��?檔�?級�??��??��?        /// </summary>
        Task<List<FileAnalysisResult>> GetAnalysisResultsAsync(string fileId);

        /// <summary>
        /// ?��??��??�度（百?��??�目?�步驟�?）�?        /// </summary>
        object GetAnalysisProgress(string fileId);
    }
}


