using Microsoft.AspNetCore.Mvc;
using CodeUpdateAIBackEnd.Services.Agents;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 功能清單 API - 提供從分析結果生成 TaskPlan 的端點
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class TaskPlanController : ControllerBase
    {
        private readonly IMemoryCache _cache;
        private readonly TaskPlannerAgent _taskPlannerAgent;
        private readonly FileIdSecurityService _fileIdSecurityService;
        private readonly BrowserFingerprintService _browserFingerprintService;
        private readonly ILogger<TaskPlanController> _logger;

        public TaskPlanController(
            IMemoryCache cache,
            TaskPlannerAgent taskPlannerAgent,
            FileIdSecurityService fileIdSecurityService,
            BrowserFingerprintService browserFingerprintService,
            ILogger<TaskPlanController> logger)
        {
            _cache = cache;
            _taskPlannerAgent = taskPlannerAgent;
            _fileIdSecurityService = fileIdSecurityService;
            _browserFingerprintService = browserFingerprintService;
            _logger = logger;
        }

        /// <summary>
        /// 從分析結果生成功能清單 (TaskPlan)
        /// </summary>
        /// <param name="fileId">檔案 ID (用於從 cache 取得 AnalysisResult)</param>
        /// <returns>TaskPlan JSON</returns>
        [HttpGet("{fileId}")]
        public async Task<IActionResult> GetTaskPlan(string fileId)
        {
            try
            {
                // 🔐 瀏覽器指紋驗證
                var currentFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                if (!_fileIdSecurityService.ValidateAccess(fileId, null, currentFingerprint).IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取被拒絕 (瀏覽器指紋不匹配): {FileId}", fileId);
                    return StatusCode(403, "此連結只能在原始瀏覽器中使用，無法在其他瀏覽器或設備上開啟。");
                }

                _logger.LogInformation("開始生成功能清單，fileId: {FileId}", fileId);

                // 從 cache 取得 AnalysisResult
                var cacheKey = $"analysis_{fileId}";
                if (!_cache.TryGetValue(cacheKey, out AnalysisResult? analysisResult) || analysisResult == null)
                {
                    _logger.LogWarning("找不到分析結果: {CacheKey}", cacheKey);
                    return NotFound(new { error = "找不到對應的分析結果，請重新上傳檔案" });
                }

                _logger.LogInformation("找到分析結果，檔案數: {FileCount}", analysisResult.FileResults.Count);

                // 執行 TaskPlannerAgent 生成 TaskPlan
                var taskPlan = await _taskPlannerAgent.PlanTasks(analysisResult);
                
                _logger.LogInformation("✅ 功能清單生成完成，模組數: {ModuleCount}，任務數: {TaskCount}",
                    taskPlan.Modules.Count, taskPlan.Tasks.Count);

                // 記錄生成的模組
                foreach (var module in taskPlan.Modules)
                {
                    _logger.LogInformation("   - {ModuleName}: {Description}",
                        module.Name, module.Description);
                    _logger.LogInformation("     輸入欄位: {InputCount} 個, 輸出欄位: {OutputCount} 個",
                        module.InputFields.Count, module.OutputFields.Count);
                }

                // 將 TaskPlan 快取起來，方便後續查詢
                var taskPlanCacheKey = $"taskplan_{fileId}";
                _cache.Set(taskPlanCacheKey, taskPlan, TimeSpan.FromHours(1));
                _logger.LogInformation("TaskPlan 已快取: {CacheKey}", taskPlanCacheKey);

                // 回傳 TaskPlan JSON
                return Ok(taskPlan);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "生成功能清單時發生錯誤");
                return StatusCode(500, new { error = "生成功能清單失敗" });
            }
        }

        /// <summary>
        /// 驗證 TaskPlan JSON 格式
        /// </summary>
        /// <param name="taskPlan">TaskPlan 物件</param>
        /// <returns>驗證結果</returns>
        [HttpPost("validate")]
        public IActionResult ValidateTaskPlan([FromBody] TaskPlan taskPlan)
        {
            try
            {
                _logger.LogInformation("開始驗證 TaskPlan，模組數: {ModuleCount}", taskPlan.Modules.Count);

                var errors = new List<string>();

                // 驗證基本結構
                if (string.IsNullOrWhiteSpace(taskPlan.ProjectName))
                {
                    errors.Add("ProjectName 不可為空");
                }

                if (taskPlan.Modules.Count == 0)
                {
                    errors.Add("至少需要一個功能模組");
                }

                // 驗證每個模組
                for (int i = 0; i < taskPlan.Modules.Count; i++)
                {
                    var module = taskPlan.Modules[i];
                    
                    if (string.IsNullOrWhiteSpace(module.Name))
                    {
                        errors.Add($"模組 #{i + 1}: Name 不可為空");
                    }

                    if (string.IsNullOrWhiteSpace(module.Description))
                    {
                        errors.Add($"模組 #{i + 1} ({module.Name}): Description 不可為空");
                    }

                    // 驗證欄位定義
                    foreach (var field in module.InputFields)
                    {
                        if (string.IsNullOrWhiteSpace(field.Name))
                        {
                            errors.Add($"模組 {module.Name}: 輸入欄位的 Name 不可為空");
                        }
                    }

                    foreach (var field in module.OutputFields)
                    {
                        if (string.IsNullOrWhiteSpace(field.Name))
                        {
                            errors.Add($"模組 {module.Name}: 輸出欄位的 Name 不可為空");
                        }
                    }
                }

                if (errors.Count > 0)
                {
                    _logger.LogWarning("TaskPlan 驗證失敗，錯誤數: {ErrorCount}", errors.Count);
                    return BadRequest(new { valid = false, errors });
                }

                _logger.LogInformation("✅ TaskPlan 驗證通過");
                return Ok(new { valid = true, message = "TaskPlan 格式正確" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "驗證 TaskPlan 時發生錯誤");
                return StatusCode(500, new { error = "驗證失敗" });
            }
        }
    }
}
