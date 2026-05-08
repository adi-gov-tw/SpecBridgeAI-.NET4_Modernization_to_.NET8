using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using CodeUpdateAIBackEnd.Hubs;

namespace CodeUpdateAIBackEnd.Services
{
    public class ReportJobService : IReportJobService
    {
        private static ConcurrentDictionary<string, ReportJob> _jobs = new ConcurrentDictionary<string, ReportJob>();
        private readonly IHubContext<ReportHub> _hubContext;

        public ReportJobService(IHubContext<ReportHub> hubContext)
        {
            _hubContext = hubContext;
        }

        public ReportJob CreateJob(string fileId)
        {
            var job = new ReportJob
            {
                FileId = fileId
            };
            _jobs[job.JobId] = job;
            return job;
        }

        public ReportJob CreateJob(string fileId, DocumentType documentType)
        {
            var job = new ReportJob()
            {
                FileId = fileId,
                DocumentType = documentType
            };
            _jobs[job.JobId] = job;
            return job;
        }

        public ReportJob? GetJob(string jobId)
        {
            _jobs.TryGetValue(jobId, out var job);
            return job;
        }

        /// <summary>
        /// 透過 fileId 取得最近一個完成的 Job
        /// </summary>
        public ReportJob? GetJobByFileId(string fileId, DocumentType? documentType = null)
        {
            return _jobs.Values
                .Where(j => j.FileId == fileId && j.Status == JobStatus.Completed)
                .Where(j => documentType == null || j.DocumentType == documentType)
                .OrderByDescending(j => j.UpdatedAt)
                .FirstOrDefault();
        }

        public async void UpdateJobStatus(string jobId, JobStatus status, string? resultFilePath = null, string? errorMessage = null)
        {
            if (_jobs.TryGetValue(jobId, out var job))
            {
                job.Status = status;
                job.UpdatedAt = DateTime.UtcNow;
                if (resultFilePath != null)
                {
                    job.ResultFilePath = resultFilePath;
                }
                if (errorMessage != null)
                {
                    job.ErrorMessage = errorMessage;
                }

                // 🔐 安全性修正：不向客戶端洩漏敏感的系統錯誤資訊
                // 只發送通用錯誤訊息給前端，詳細錯誤已記錄在 job.ErrorMessage 供後端查詢
                var safeErrorMessage = status == JobStatus.Failed ? "處理過程中發生錯誤，請稍後重試" : null;
                await _hubContext.Clients.Group(jobId).SendAsync("ReceiveStatusUpdate", jobId, status.ToString(), resultFilePath, safeErrorMessage);
            }
        }
    }
}
