using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.SignalR;
using CodeUpdateAIBackEnd.Hubs;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 📊 專案分析控制器
    /// 
    /// 功能概述：
    /// - 處理專案檔案上傳與分析
    /// - 提供專案結構分析與文件樹生成
    /// - 支援多種分析結果查詢
    /// 
    /// 主要端點：
    /// - POST /api/project-analysis/upload-and-analyze - 上傳並分析專案
    /// - GET /api/project-analysis/analysis/{fileId} - 獲取分析結果
    /// - GET /api/project-analysis/file-tree/{fileId} - 獲取文件樹結構
    /// - GET /api/project-analysis/analysis-results/{fileId} - 獲取詳細分析結果
    /// 
    /// 依賴服務：
    /// - IProjectAnalysisService - 專案分析服務
    /// - IFileTreeInterface - 文件樹服務
    /// - MultiStageConversionOrchestrator - 多階段轉換協調器
    /// - IHubContext<ReportHub> - SignalR 即時通訊
    /// - PathSecurityService - 路徑安全驗證服務
    /// 
    /// 特色功能：
    /// - 支援 ZIP 檔案上傳與自動解壓
    /// - 提供專案結構的視覺化文件樹
    /// - 整合 LLM 進行智能分析
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class ProjectAnalysisController : ControllerBase
    {
        private readonly IProjectAnalysisService _projectAnalysisService;
        private readonly IFileTreeInterface _fileTreeService;
        private readonly string _basePath;
        private readonly MultiStageConversionOrchestrator _multiStageOrchestrator;
        private readonly IHubContext<ReportHub> _hubContext;
        private readonly ILogger<ProjectAnalysisController> _logger;
        private readonly ICodeConversionOrchestrator _codeConversionOrchestrator;
        private readonly FileUploadSecurityService _fileUploadSecurityService;
        private readonly FileIdSecurityService _fileIdSecurityService;
        private readonly PathSecurityService _pathSecurityService;
        private readonly BrowserFingerprintService _browserFingerprintService;

        public ProjectAnalysisController(
            IProjectAnalysisService projectAnalysisService,
            IFileTreeInterface fileTreeService,
            IOptions<FileStorageSettings> fileStorageSettings,
            MultiStageConversionOrchestrator multiStageOrchestrator,
            IHubContext<ReportHub> hubContext,
            ILogger<ProjectAnalysisController> logger,
            ICodeConversionOrchestrator codeConversionOrchestrator,
            FileUploadSecurityService fileUploadSecurityService,
            FileIdSecurityService fileIdSecurityService,
            PathSecurityService pathSecurityService,
            BrowserFingerprintService browserFingerprintService)
        {
            _projectAnalysisService = projectAnalysisService;
            _fileTreeService = fileTreeService;
            _basePath = fileStorageSettings.Value.BasePath;
            _multiStageOrchestrator = multiStageOrchestrator;
            _hubContext = hubContext;
            _logger = logger;
            _codeConversionOrchestrator = codeConversionOrchestrator;
            _fileUploadSecurityService = fileUploadSecurityService;
            _fileIdSecurityService = fileIdSecurityService;
            _pathSecurityService = pathSecurityService;
            _browserFingerprintService = browserFingerprintService;
        }

        [HttpPost("upload-and-analyze")]
        public async Task<IActionResult> UploadAndAnalyze(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file uploaded.");
            }

            try
            {
                // 🔐 安全驗證：驗證上傳的檔案
                var validationResult = await _fileUploadSecurityService.ValidateFileAsync(file);
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 檔案上傳驗證失敗: {Error}", validationResult.ErrorMessage);
                    return BadRequest(validationResult.ErrorMessage);
                }

                string fileId = await _projectAnalysisService.UploadAndAnalyzeProjectAsync(file);
                
                // 🔐 註冊 FileId 以供後續驗證（綁定會話和瀏覽器指紋）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                _fileIdSecurityService.RegisterFileId(fileId, sessionId, browserFingerprint);
                
                _logger.LogInformation("✅ FileId 已註冊安全綁定: {FileId}", fileId);
                
                return Ok(new { Message = "Project uploaded and analyzed successfully.", fileId });
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "專案上傳分析失敗");
                return StatusCode(500, "Internal server error: 專案分析失敗");
            }
        }

        [HttpGet("file-tree/{fileId}")]
        public IActionResult GetFileTree(string fileId)
        {
            try
            {
                // 🔐 驗證 FileId 格式
                if (!_fileIdSecurityService.IsValidFileIdFormat(fileId))
                {
                    _logger.LogWarning("🔐 無效的 FileId 格式: {FileId}", fileId);
                    return BadRequest("無效的檔案識別碼");
                }

                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }

                // 🔐 安全性驗證：使用 PathSecurityService 防止 Path Manipulation 攻擊
                var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
                var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileId);
                if (!safePathResult.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗 (Path Manipulation 防護): {Error}, FileId: {FileId}", 
                        safePathResult.ErrorMessage, fileId);
                    return BadRequest($"無效的路徑: {safePathResult.ErrorMessage}");
                }

                string outputFolder = safePathResult.SafePath!;
                string manifestPath = Path.Combine(outputFolder, "manifest.json");

                if (!System.IO.File.Exists(manifestPath))
                {
                    return NotFound("找不到指定的專案資料");
                }

                string manifestContent = System.IO.File.ReadAllText(manifestPath);
                var projectManifest = System.Text.Json.JsonSerializer.Deserialize<ProjectManifest>(manifestContent);

                if (projectManifest == null || projectManifest.DirectoryTree == null)
                {
                    return StatusCode(500, "Failed to deserialize manifest or directory tree is missing.");
                }

                var frontendFileTree = _fileTreeService.ConvertDirectoryNodeToFrontendFileNode(projectManifest.DirectoryTree);

                return Ok(frontendFileTree);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "取得檔案樹狀結構時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("manifest/{fileId}")]
        public async Task<IActionResult> GetManifest(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }
                
                string manifestContent = await _projectAnalysisService.GetProjectManifestAsync(fileId);
                return Ok(manifestContent);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "取得 Manifest 時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("analysis/{fileId}")]
        public async Task<IActionResult> GetAnalysis(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }
                
                string analysisResult = await _projectAnalysisService.GetProjectAnalysisAsync(fileId);
                return Ok(analysisResult);
            }
            catch (System.Exception ex)
            {
                // 🔐 System Information Leak 修正：使用 Logger 而非 Console.WriteLine，且不向外部回傳 ex.Message
                _logger.LogError(ex, "取得分析結果時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error: 取得分析結果時發生錯誤");
            }
        }

        [HttpGet("analysis-progress/{fileId}")]
        public IActionResult GetAnalysisProgress(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }
                
                var progress = _projectAnalysisService.GetAnalysisProgress(fileId);
                return Ok(progress);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "取得分析進度時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("start-analysis/{fileId}")]
        public IActionResult StartAnalysis(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }
                
                // 啟動分析但不等待完成
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _projectAnalysisService.GetProjectAnalysisAsync(fileId);
                    }
                    catch (Exception ex)
                    {
                        // 🔐 System Information Leak 修正：使用 Logger 而非 Console.WriteLine
                        _logger.LogError(ex, "Analysis failed for {FileId}", fileId);
                    }
                });

                return Ok(new { Message = "Analysis started", FileId = fileId });
            }
            catch (System.Exception ex)
            {
                // 🔐 System Information Leak 修正：不向外部回傳 ex.Message
                _logger.LogError(ex, "啟動分析時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error: 啟動分析時發生錯誤");
            }
        }

        [HttpGet("analysis-results/{fileId}")]
        public async Task<IActionResult> GetAnalysisResults(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }
                
                var analysisResults = await _projectAnalysisService.GetAnalysisResultsAsync(fileId);
                return Ok(analysisResults);
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogWarning(ex, "找不到分析結果檔案: {FileId}", fileId);
                return NotFound("找不到分析結果");
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "取得分析結果時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPost("set-llm-provider")]
        public IActionResult SetLLMProvider([FromBody] SetLLMProviderRequest request)
        {
            try
            {
                // 驗證提供商是否支援
                var supportedProviders = new[] { "OpenAI", "GptOss", "HuggingFace" };
                if (!supportedProviders.Contains(request.Provider, StringComparer.OrdinalIgnoreCase))
                {
                    return BadRequest($"不支援的 LLM 提供商: {request.Provider}。支援的提供商: {string.Join(", ", supportedProviders)}");
                }

                return Ok(new { 
                    Message = $"請使用對應的啟動腳本來切換 LLM 提供商",
                    RequestedProvider = request.Provider,
                    Note = "目前需要重啟服務來切換提供商。請使用 start-gptoss.bat 或 start-openai.bat"
                });
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "設定 LLM 提供商時發生錯誤");
                return StatusCode(500, "設定 LLM 提供商時發生錯誤");
            }
        }

        /// <summary>
        /// 🆕 多階段轉換 - 使用 6 階段 AI Agent Pipeline 進行高品質轉換
        /// </summary>
        [HttpPost("start-multi-stage-conversion/{fileId}")]
        public async Task<IActionResult> StartMultiStageConversion(string fileId)
        {
            try
            {
                // 🔐 安全性驗證：驗證 FileId 的存取權限（含瀏覽器指紋驗證）
                var sessionId = HttpContext.Session?.Id ?? HttpContext.Connection.Id;
                var browserFingerprint = _browserFingerprintService.GetBrowserFingerprint(Request);
                var validationResult = _fileIdSecurityService.ValidateAccess(fileId, sessionId, browserFingerprint);
                
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning("🔐 FileId 存取驗證失敗 - 拒絕啟動轉換: {Error}, FileId: {FileId}", 
                        validationResult.ErrorMessage, fileId);
                    return StatusCode(403, new { error = validationResult.ErrorMessage });
                }
                
                _logger.LogInformation("🚀 開始多階段轉換流程: {FileId}", fileId);

                // 1. 取得專案分析結果
                var analysisResultsList = await _projectAnalysisService.GetAnalysisResultsAsync(fileId);
                if (analysisResultsList == null || !analysisResultsList.Any())
                {
                    return NotFound($"找不到 FileId {fileId} 的分析結果");
                }

                // 2. 轉換為 AnalysisResult 格式
                var analysisResult = new AnalysisResult
                {
                    ProjectName = fileId,
                    FilesAnalyzed = analysisResultsList.Count,
                    FileResults = analysisResultsList,
                    AnalysisDate = DateTime.Now
                };

                // 3. 生成轉換 ID
                var conversionId = $"multistage_{fileId}_{DateTime.Now:yyyyMMddHHmmss}";

                // 4. 在背景執行多階段轉換
                _ = Task.Run(async () =>
                {
                    try
                    {
                        _logger.LogInformation("📊 階段 0: 準備轉換...");
                        
                        await _hubContext.Clients.All.SendAsync("ConversionProgress", new
                        {
                            ConversionId = conversionId,
                            Progress = 0,
                            Status = "starting",
                            Stage = "準備中",
                            Message = "初始化多階段轉換流程...",
                            Mode = "multi-stage"
                        });

                        // 建立進度報告器 (使用 Models.ConversionProgress)
                        var progress = new Progress<ConversionProgress>(p =>
                        {
                            _logger.LogInformation("📈 進度更新: {Status} - {CurrentStep} ({Progress}%)", 
                                p.Status, p.CurrentStep, p.Progress);

                            _ = _hubContext.Clients.All.SendAsync("ConversionProgress", new
                            {
                                ConversionId = conversionId,
                                Progress = p.Progress,
                                Status = p.Status,
                                CurrentStep = p.CurrentStep,
                                Mode = "multi-stage"
                            });
                        });

                        // 5. 執行多階段 Pipeline（傳遞 fileId 供功能驗證使用）
                        var result = await _multiStageOrchestrator.ConvertWithPipeline(analysisResult, null, progress, null, default, fileId);

                        // 6. 保存轉換結果供下載使用
                        if (result.Success)
                        {
                            _logger.LogInformation("✅ 轉換成功! 生成了 {Count} 個檔案", result.ResultFiles.Count);

                            // 🆕 保存轉換結果到記憶體，以便後續下載
                            result.ConversionId = conversionId;
                            await _codeConversionOrchestrator.StoreConversionResultAsync(conversionId, result);
                            _logger.LogInformation("💾 已儲存轉換結果供下載: {ConversionId}", conversionId);

                            // 🆕 將 IterationReport 轉換為前端友好的 camelCase 格式
                            object? iterationReportForFrontend = null;
                            if (result.IterationReport != null)
                            {
                                var report = result.IterationReport;
                                iterationReportForFrontend = new
                                {
                                    conversionId = report.ConversionId,
                                    generatedAt = report.GeneratedAt,
                                    overallSummary = report.OverallSummary,
                                    requiresIteration = report.RequiresIteration,
                                    priority = report.Priority.ToString(),
                                    securityScanResult = report.SecurityScanResult != null ? new
                                    {
                                        totalFilesScanned = report.SecurityScanResult.TotalFilesScanned,
                                        totalVulnerabilitiesFound = report.SecurityScanResult.TotalVulnerabilitiesFound,
                                        vulnerabilitiesFixed = report.SecurityScanResult.VulnerabilitiesFixed,
                                        vulnerabilitiesRemaining = report.SecurityScanResult.VulnerabilitiesRemaining,
                                        summary = report.SecurityScanResult.Summary,
                                        vulnerabilities = report.SecurityScanResult.Vulnerabilities.Select(v => new
                                        {
                                            id = v.Id,
                                            type = v.Type,
                                            severity = v.Severity.ToString(),
                                            name = v.Name,
                                            description = v.Description,
                                            filePath = v.FilePath,
                                            lineNumber = v.LineNumber,
                                            isFixed = v.IsFixed,
                                            recommendation = v.Recommendation
                                        }).ToList()
                                    } : null,
                                    featureValidationResult = report.FeatureValidationResult != null ? new
                                    {
                                        totalFeatures = report.FeatureValidationResult.TotalFeatures,
                                        implementedFeatures = report.FeatureValidationResult.ImplementedFeatures,
                                        partiallyImplementedFeatures = report.FeatureValidationResult.PartiallyImplementedFeatures,
                                        missingFeatures = report.FeatureValidationResult.MissingFeatures,
                                        implementationRate = report.FeatureValidationResult.ImplementationRate,
                                        summary = report.FeatureValidationResult.Summary,
                                        features = report.FeatureValidationResult.Features.Select(f => new
                                        {
                                            moduleName = f.ModuleName,
                                            description = f.Description,
                                            status = f.Status.ToString(),
                                            missingFeaturePoints = f.MissingFeaturePoints,
                                            controllers = f.Controllers,
                                            services = f.Services,
                                            views = f.Views
                                        }).ToList()
                                    } : null,
                                    buildErrors = report.BuildErrors.Select(e => new
                                    {
                                        errorCode = e.ErrorCode,
                                        message = e.Message,
                                        filePath = e.FilePath,
                                        lineNumber = e.LineNumber
                                    }).ToList()
                                };
                            }

                            await _hubContext.Clients.All.SendAsync("ConversionCompleted", new
                            {
                                ConversionId = conversionId,
                                Success = true,
                                FileCount = result.ResultFiles.Count,
                                Mode = "multi-stage",
                                Message = "多階段轉換成功完成!",
                                // 🆕 傳送迭代報告給前端 (camelCase 格式)
                                iterationReport = iterationReportForFrontend
                            });
                        }
                        else
                        {
                            _logger.LogWarning("⚠️ 轉換失敗: {Error}", result.Error);

                            await _hubContext.Clients.All.SendAsync("ConversionError", new
                            {
                                ConversionId = conversionId,
                                Error = result.Error ?? "轉換過程中發生未知錯誤",
                                Mode = "multi-stage"
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "❌ 多階段轉換失敗: {ConversionId}", conversionId);
                        
                        // 🔐 安全性修正：不向客戶端洩漏敏感的系統錯誤資訊
                        await _hubContext.Clients.All.SendAsync("ConversionError", new
                        {
                            ConversionId = conversionId,
                            Error = "轉換過程中發生錯誤，請稍後重試或聯繫系統管理員",
                            Mode = "multi-stage"
                        });
                    }
                });

                return Ok(new
                {
                    ConversionId = conversionId,
                    Message = "多階段轉換已啟動",
                    FileId = fileId,
                    Mode = "multi-stage",
                    Stages = new[]
                    {
                        "階段 1: 系統架構師設計",
                        "階段 2: 商業邏輯分析",
                        "階段 3: UI/UX 設計",
                        "階段 4: 程式碼生成",
                        "階段 5: 自動測試與修正",
                        "階段 6: 打包交付"
                    }
                });
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogWarning(ex, "找不到分析結果: {FileId}", fileId);
                return NotFound("找不到分析結果");
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "啟動多階段轉換時發生錯誤: {FileId}", fileId);
                return StatusCode(500, "內部伺服器錯誤");
            }
        }

        /// <summary>
        /// 🗑️ 清理舊專案
        /// GET /api/project-analysis/cleanup-old-projects?keepCount=5
        /// 
        /// 手動觸發清理機制，刪除較舊的專案，保留最近的指定數量
        /// </summary>
        /// <param name="keepCount">保留的專案數量，預設 5 個</param>
        [HttpDelete("cleanup-old-projects")]
        public IActionResult CleanupOldProjects([FromQuery] int keepCount = 5)
        {
            try
            {
                if (keepCount < 1)
                {
                    return BadRequest(new { Message = "保留數量必須至少為 1" });
                }

                if (!Directory.Exists(_basePath))
                {
                    return Ok(new { Message = "專案目錄不存在，無需清理", DeletedCount = 0 });
                }

                // 獲取所有專案資料夾（不包含 CodeUpdateAIManifests）
                var projectDirs = Directory.GetDirectories(_basePath)
                    .Where(dir => !dir.EndsWith("CodeUpdateAIManifests", StringComparison.OrdinalIgnoreCase))
                    .Select(dir => new DirectoryInfo(dir))
                    .OrderByDescending(d => d.CreationTime)
                    .ToList();

                var totalProjects = projectDirs.Count;
                
                if (totalProjects <= keepCount)
                {
                    return Ok(new 
                    { 
                        Message = $"目前只有 {totalProjects} 個專案，未超過保留數量 {keepCount}，無需清理",
                        TotalProjects = totalProjects,
                        DeletedCount = 0
                    });
                }

                var dirsToDelete = projectDirs.Skip(keepCount).ToList();
                var deletedDirs = new List<string>();
                var failedDirs = new List<string>();

                foreach (var dir in dirsToDelete)
                {
                    try
                    {
                        // 刪除專案資料夾
                        Directory.Delete(dir.FullName, recursive: true);
                        
                        // 刪除對應的 manifest 資料夾
                        var manifestDir = Path.Combine(_basePath, "CodeUpdateAIManifests", dir.Name);
                        if (Directory.Exists(manifestDir))
                        {
                            Directory.Delete(manifestDir, recursive: true);
                        }
                        
                        deletedDirs.Add(dir.Name);
                        _logger.LogInformation("✅ 已清理舊專案: {DirName} (建立於 {CreationTime})", dir.Name, dir.CreationTime);
                    }
                    catch (Exception ex)
                    {
                        failedDirs.Add(dir.Name);
                        _logger.LogWarning(ex, "⚠️ 清理專案 {DirName} 失敗", dir.Name);
                    }
                }

                return Ok(new
                {
                    Message = $"清理完成，保留 {keepCount} 個最新專案",
                    TotalProjects = totalProjects,
                    DeletedCount = deletedDirs.Count,
                    FailedCount = failedDirs.Count,
                    DeletedProjects = deletedDirs,
                    FailedProjects = failedDirs
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "清理舊專案時發生錯誤");
                return StatusCode(500, new { Error = "清理失敗" });
            }
        }
    }

    public class SetLLMProviderRequest
    {
        public string Provider { get; set; } = string.Empty;
    }
}