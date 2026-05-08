/*
 * Interface overview: IReportJobService keeps track of long-running document generation jobs,
 * allowing controllers to poll for status and retrieve download links.
 * Methods:
 *   - CreateJob(fileId): Creates a job using the default document type.
 *   - CreateJob(fileId, documentType): Creates a job with an explicit document type.
 *   - GetJob(jobId): Retrieves job metadata or null if not found.
 *   - UpdateJobStatus(jobId, status, resultFilePath, errorMessage): Updates status and optional payloads.
 */
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// ?�件?��??�景任�??�管?��??��?建�??�查詢、更?��??��???    /// </summary>
    public interface IReportJobService
    {
        /// <summary>
        /// 以�?設�?件�??�建立任?��?        /// </summary>
        ReportJob CreateJob(string fileId);

        /// <summary>
        /// 以�?定�?件�??�建立任?��?�?SA/模�?清單）�?        /// </summary>
        ReportJob CreateJob(string fileId, DocumentType documentType);

        /// <summary>
        /// 查詢任務資訊，若不存在回傳 null。
        /// </summary>
        ReportJob? GetJob(string jobId);

        /// <summary>
        /// 透過 fileId 取得最近一個完成的 Job
        /// </summary>
        ReportJob? GetJobByFileId(string fileId, DocumentType? documentType = null);

        /// <summary>
        /// 更新任務狀態並選擇性帶入產出路徑或錯誤訊息。
        /// </summary>
        void UpdateJobStatus(string jobId, JobStatus status, string? resultFilePath = null, string? errorMessage = null);
    }
}


