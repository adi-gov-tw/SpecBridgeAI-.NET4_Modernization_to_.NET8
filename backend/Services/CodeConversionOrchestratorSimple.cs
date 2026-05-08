using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Collections.Concurrent;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 代碼轉換協調器 - 專注於功能導向轉換流程
    /// </summary>
    public class CodeConversionOrchestratorSimple : ICodeConversionOrchestrator
    {
        private readonly IFileAnalysisService _fileAnalysisService;
        private readonly ICodeConversionEngine _conversionEngine;
        private readonly IFilePackagingService _packagingService;
        private readonly IErrorAnalysisService _errorAnalysisService;
        private readonly ILogger<CodeConversionOrchestratorSimple> _logger;

        private readonly ConcurrentDictionary<string, ConversionJob> _jobs = new();

        public CodeConversionOrchestratorSimple(
            IFileAnalysisService fileAnalysisService,
            ICodeConversionEngine conversionEngine,
            IFilePackagingService packagingService,
            IErrorAnalysisService errorAnalysisService,
            ILogger<CodeConversionOrchestratorSimple> logger)
        {
            _fileAnalysisService = fileAnalysisService;
            _conversionEngine = conversionEngine;
            _packagingService = packagingService;
            _errorAnalysisService = errorAnalysisService;
            _logger = logger;
        }

        public async Task<ConversionResult> ContinueIterationAsync(ConversationIterationRequest request, Func<ConversionProgress, Task> progressCallback)
        {
            // 使用功能導向方式進行迭代轉換
            _logger.LogInformation("🔄 繼續迭代轉換（功能導向）");
            
            // 創建功能導向轉換請求
            var uploadRequest = new ConversionUploadRequest
            {
                ConversionMethod = "functional",
                CustomInstructions = $"{request.UserMessage}\n{request.ModificationInstructions}"
            };

            return await ConvertFilesWithFunctionalRedesignAsync(uploadRequest, progressCallback);
        }

        public Task<ConversionProgress> GetProgressAsync(string jobId)
        {
            if (_jobs.TryGetValue(jobId, out var job))
            {
                return Task.FromResult(job.Progress);
            }
            
            return Task.FromResult(new ConversionProgress 
            { 
                Status = "not_found", 
                Progress = 0, 
                CurrentStep = "找不到指定的轉換任務" 
            });
        }

        /// <summary>
        /// 🆕 使用功能導向重新設計方式進行檔案轉換
        /// </summary>
        public async Task<ConversionResult> ConvertFilesWithFunctionalRedesignAsync(ConversionUploadRequest request, Func<ConversionProgress, Task> progressCallback)
        {
            var job = CreateConversionJob();
            
            try
            {
                job.Progress.StartTime = DateTime.Now;
                job.Progress.Status = "analyzing";
                await progressCallback(job.Progress);

                _logger.LogInformation("🎨 開始功能導向重新設計轉換...");

                // 1. 檔案分析階段
                await UpdateProgress(job, "analyzing", 5, "分析專案檔案", progressCallback);
                await _fileAnalysisService.AnalyzeFileStructureAsync(job);

                // 2. 使用功能導向轉換引擎
                await _conversionEngine.ConvertFilesWithFunctionalRedesignAsync(job, progressCallback);

                // 3. 打包結果
                await UpdateProgress(job, "packaging", 90, "打包轉換結果", progressCallback);
                await _packagingService.PackageResultsAsync(job, progressCallback);

                // 轉換完成
                await UpdateProgress(job, "completed", 100, "功能導向轉換已完成", progressCallback);
                job.Progress.EndTime = DateTime.Now;

                _logger.LogInformation("✅ 功能導向轉換完成");
                return CreateConversionResult(job);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 功能導向轉換失敗");
                await UpdateProgress(job, "failed", 0, "轉換失敗", progressCallback);
                job.Progress.Error = "轉換失敗";
                return new ConversionResult { Success = false, ConversionId = job.Id, Error = "轉換失敗" };
            }
        }

        private ConversionJob CreateConversionJob()
        {
            var job = new ConversionJob
            {
                Id = Guid.NewGuid().ToString(),
                Progress = new ConversionProgress
                {
                    Status = "initializing",
                    Progress = 0,
                    CurrentStep = "初始化轉換任務...",
                    StartTime = DateTime.Now,
                    ProcessedFiles = new List<string>(),
                    ResultFiles = new List<string>()
                }
            };

            _jobs.TryAdd(job.Id, job);
            return job;
        }

        private async Task UpdateProgress(ConversionJob job, string status, int progress, string step, Func<ConversionProgress, Task> callback)
        {
            job.Progress.Status = status;
            job.Progress.Progress = progress;
            job.Progress.CurrentStep = step;
            
            await callback(job.Progress);
        }

        private ConversionResult CreateConversionResult(ConversionJob job)
        {
            return new ConversionResult
            {
                Success = job.Progress.Status == "completed",
                ConversionId = job.Id,
                Error = job.Progress.Error,
                ProcessedFiles = job.Progress.ProcessedFiles,
                ResultFiles = job.Progress.ResultFiles
            };
        }

        /// <summary>
        /// 儲存轉換結果（供 MultiStage Pipeline 使用）
        /// </summary>
        public Task StoreConversionResultAsync(string conversionId, ConversionResult result)
        {
            _logger.LogInformation("💾 SimpleOrchestrator: 儲存轉換結果: {ConversionId}", conversionId);
            // 此實作不需要儲存，因為它不是主要使用的 orchestrator
            return Task.CompletedTask;
        }

        /// <summary>
        /// 取得轉換結果
        /// </summary>
        public Task<ConversionResult?> GetConversionResultAsync(string conversionId)
        {
            _logger.LogInformation("📁 SimpleOrchestrator: 嘗試取得轉換結果: {ConversionId}", conversionId);
            
            // 嘗試從 jobs 字典中取得結果
            if (_jobs.TryGetValue(conversionId, out var job))
            {
                var result = CreateConversionResult(job);
                return Task.FromResult<ConversionResult?>(result);
            }
            
            return Task.FromResult<ConversionResult?>(null);
        }
    }
}
