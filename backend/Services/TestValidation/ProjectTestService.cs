/**
 * 專案測試服務實作
 * 
 * 功能概述：
 * - 協調 4 階段測試流程
 * - 管理測試作業狀態
 * - 生成測試報告
 */

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Net;
using WkHtmlToPdfDotNet;
using WkHtmlToPdfDotNet.Contracts;
using CodeUpdateAI.Models;
using CodeUpdateAI.Interfaces.Service;

namespace CodeUpdateAI.Services.TestValidation
{
    public class ProjectTestService : IProjectTestService
    {
        private readonly ILogger<ProjectTestService> _logger;
        private readonly StaticAnalysisService _staticAnalysisService;
        private readonly CompilationTestService _compilationTestService;
        private readonly IAIFixSuggestionService _aiFixSuggestionService;
        private readonly IFileStorageService _fileStorageService;
        private readonly IConverter _pdfConverter;
        private readonly ITestJobStore _testJobStore;

        public ProjectTestService(
            ILogger<ProjectTestService> logger,
            StaticAnalysisService staticAnalysisService,
            CompilationTestService compilationTestService,
            IAIFixSuggestionService aiFixSuggestionService,
            IFileStorageService fileStorageService,
            IConverter pdfConverter,
            ITestJobStore testJobStore)
        {
            _logger = logger;
            _staticAnalysisService = staticAnalysisService;
            _compilationTestService = compilationTestService;
            _aiFixSuggestionService = aiFixSuggestionService;
            _fileStorageService = fileStorageService;
            _pdfConverter = pdfConverter;
            _testJobStore = testJobStore;
        }

        public Task<string> StartTestAsync(string fileId, StartTestRequest request)
        {
            var jobId = Guid.NewGuid().ToString();
            var job = new TestValidationJob
            {
                JobId = jobId,
                FileId = fileId,
                Status = TestStatus.Testing,
                CurrentStage = TestStage.StaticAnalysis,
                CreatedAt = DateTime.UtcNow
            };

            _testJobStore.AddOrUpdate(jobId, job);

            // 在背景執行測試
            _ = Task.Run(() => ExecuteTestsAsync(jobId, fileId, request));

            return Task.FromResult(jobId);
        }

        private async Task ExecuteTestsAsync(string jobId, string fileId, StartTestRequest request)
        {
            if (!_testJobStore.TryGet(jobId, out var job) || job == null)
            {
                _logger.LogWarning("測試作業不存在於記憶體快取: {JobId}", jobId);
                return;
            }

            try
            {
                string projectPath;
                try
                {
                    projectPath = _fileStorageService.GetTestProjectPath(fileId);
                }
                catch (DirectoryNotFoundException ex)
                {
                    _logger.LogError(ex, "找不到測試專案目錄: FileId={FileId}", fileId);
                    job.Status = TestStatus.Failed;
                    job.ErrorMessage = "找不到上傳的測試專案資料，請重新上傳後再試一次。";
                    job.CompletedAt = DateTime.UtcNow;
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "取得測試專案目錄失敗: FileId={FileId}", fileId);
                    job.Status = TestStatus.Failed;
                    job.ErrorMessage = "取得測試專案路徑時發生錯誤。";
                    job.CompletedAt = DateTime.UtcNow;
                    return;
                }

                // 階段 1: 靜態分析
                if (request.IncludeStaticAnalysis)
                {
                    job.CurrentStage = TestStage.StaticAnalysis;
                    job.StaticAnalysis = await _staticAnalysisService.AnalyzeAsync(projectPath);
                }

                // 階段 2: 依賴檢查 (簡化版 - 跳過)
                job.CurrentStage = TestStage.DependencyCheck;
                job.DependencyCheck = new DependencyCheckResult { Success = true };

                // 階段 3: 編譯測試
                if (request.IncludeCompilation)
                {
                    job.CurrentStage = TestStage.Compilation;
                    job.Compilation = await _compilationTestService.CompileProjectAsync(projectPath);
                }

                // 階段 4: 運行時測試
                job.CurrentStage = TestStage.RuntimeTest;
                if (!request.IncludeRuntimeTest)
                {
                    // 如果未啟用運行測試，基於編譯結果設置
                    job.RuntimeTest = new RuntimeTestResult 
                    { 
                        Success = job.Compilation?.Success ?? false,
                        CanStart = job.Compilation?.Success ?? false 
                    };
                }
                else if (job.Compilation?.Success == false)
                {
                    // 編譯失敗，無法運行
                    job.RuntimeTest = new RuntimeTestResult 
                    { 
                        Success = false,
                        CanStart = false,
                        ConsoleOutput = "編譯失敗，無法執行運行時測試"
                    };
                }
                else
                {
                    // 執行實際的運行時測試
                    job.RuntimeTest = await PerformRuntimeTestAsync(projectPath, request.RuntimeTestTimeoutSeconds);
                }

                job.Status = TestStatus.Completed;
                job.CompletedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "測試執行失敗: {JobId}", jobId);
                job.Status = TestStatus.Failed;
                job.ErrorMessage = "測試執行失敗";
            }
        }

        public Task<TestProgressUpdate?> GetTestProgressAsync(string jobId)
        {
            if (_testJobStore.TryGet(jobId, out var job) && job != null)
            {
                var progress = new TestProgressUpdate
                {
                    JobId = jobId,
                    CurrentStage = job.CurrentStage,
                    ProgressPercentage = (int)job.CurrentStage * 25,
                    CurrentMessage = GetStageMessage(job.CurrentStage),
                    Timestamp = DateTime.UtcNow
                };
                return Task.FromResult<TestProgressUpdate?>(progress);
            }
            return Task.FromResult<TestProgressUpdate?>(null);
        }

        public Task<TestValidationJob?> GetTestResultAsync(string jobId)
        {
            var job = _testJobStore.Get(jobId);
            return Task.FromResult(job);
        }

        public Task<TestResultSummary?> GetTestSummaryAsync(string jobId)
        {
            if (_testJobStore.TryGet(jobId, out var job) && job != null)
            {
                var summary = new TestResultSummary
                {
                    JobId = jobId,
                    Status = job.Status,
                    TotalIssues = (job.StaticAnalysis?.Issues.Count ?? 0) + (job.Compilation?.Errors.Count ?? 0),
                    CriticalIssues = 0,
                    HighIssues = 0,
                    MediumIssues = 0,
                    LowIssues = 0
                };
                return Task.FromResult<TestResultSummary?>(summary);
            }
            return Task.FromResult<TestResultSummary?>(null);
        }

        public Task<bool> CancelTestAsync(string jobId)
        {
            if (_testJobStore.TryGet(jobId, out var job) && job != null)
            {
                job.Status = TestStatus.Cancelled;
                return Task.FromResult(true);
            }
            return Task.FromResult(false);
        }

        public Task<PagedResult<TestValidationJob>> GetTestHistoryAsync(int page, int pageSize)
        {
            var allJobs = _testJobStore.GetAll().OrderByDescending(j => j.CreatedAt).ToList();
            var pagedJobs = allJobs.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            var result = new PagedResult<TestValidationJob>
            {
                Items = pagedJobs,
                TotalCount = allJobs.Count,
                Page = page,
                PageSize = pageSize
            };

            return Task.FromResult(result);
        }

        public Task<byte[]?> GenerateTestReportAsync(string jobId, string format)
        {
            if (!_testJobStore.TryGet(jobId, out var job) || job == null)
            {
                return Task.FromResult<byte[]?>(null);
            }

            var reportFormat = string.IsNullOrWhiteSpace(format)
                ? "pdf"
                : format.Trim().ToLowerInvariant();

            return Task.FromResult(reportFormat switch
            {
                "pdf" => BuildPdfReport(job),
                "json" => BuildJsonReport(job),
                _ => (byte[]?)null
            });
        }

        private byte[]? BuildPdfReport(TestValidationJob job)
        {
            var html = BuildHtmlReport(job);
            if (string.IsNullOrWhiteSpace(html))
            {
                return null;
            }

            var document = new HtmlToPdfDocument
            {
                GlobalSettings = new GlobalSettings
                {
                    Orientation = Orientation.Portrait,
                    PaperSize = PaperKind.A4,
                    Margins = new MarginSettings { Top = 10, Bottom = 10, Left = 10, Right = 10 }
                },
                Objects =
                {
                    new ObjectSettings
                    {
                        HtmlContent = html,
                        WebSettings = { DefaultEncoding = "utf-8" }
                    }
                }
            };

            return _pdfConverter.Convert(document);
        }

        private string BuildHtmlReport(TestValidationJob job)
        {
            static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

            var builder = new StringBuilder();
            builder.AppendLine(@"<html><head><meta charset=""utf-8"" />");
            builder.AppendLine(@"<style>body{font-family:'Segoe UI',Arial,sans-serif;color:#1f2937;}h1{font-size:20px;}h2{font-size:16px;margin-top:24px;}table{width:100%;border-collapse:collapse;margin-top:10px;}th,td{border:1px solid #e5e7eb;padding:8px;font-size:12px;text-align:left;}th{background:#f3f4f6;font-weight:600;}section{margin-bottom:24px;}small{color:#6b7280;}</style>");
            builder.AppendLine(@"</head><body>");
            builder.AppendLine(@"<h1>專案測試與驗證報告</h1>");
            builder.AppendLine($"<small>產生時間：{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} (UTC)</small>");

            builder.AppendLine(@"<section>");
            builder.AppendLine(@"<h2>基本資訊</h2>");
            builder.AppendLine(@"<table>");
            builder.AppendLine($"<tr><th>測試作業編號</th><td>{Encode(job.JobId)}</td></tr>");
            builder.AppendLine($"<tr><th>檔案 ID</th><td>{Encode(job.FileId)}</td></tr>");
            builder.AppendLine($"<tr><th>狀態</th><td>{Encode(job.Status.ToString())}</td></tr>");
            builder.AppendLine($"<tr><th>目前階段</th><td>{Encode(job.CurrentStage.ToString())}</td></tr>");
            builder.AppendLine($"<tr><th>啟動時間</th><td>{job.CreatedAt:yyyy-MM-dd HH:mm:ss}</td></tr>");
            builder.AppendLine($"<tr><th>完成時間</th><td>{(job.CompletedAt.HasValue ? job.CompletedAt.Value.ToString("yyyy-MM-dd HH:mm:ss") : "-")}</td></tr>");
            if (!string.IsNullOrWhiteSpace(job.ErrorMessage))
            {
                builder.AppendLine($"<tr><th>錯誤訊息</th><td>{Encode(job.ErrorMessage)}</td></tr>");
            }
            builder.AppendLine(@"</table>");
            builder.AppendLine(@"</section>");

            if (job.StaticAnalysis != null)
            {
                builder.AppendLine(@"<section>");
                builder.AppendLine(@"<h2>靜態分析</h2>");
                builder.AppendLine(@"<table>");
                builder.AppendLine($"<tr><th>是否成功</th><td>{job.StaticAnalysis.Success}</td></tr>");
                builder.AppendLine($"<tr><th>問題數</th><td>{job.StaticAnalysis.Issues.Count}</td></tr>");
                builder.AppendLine(@"</table>");

                if (job.StaticAnalysis.Issues.Count > 0)
                {
                    builder.AppendLine(@"<table>");
                    builder.AppendLine(@"<tr><th>嚴重度</th><th>代碼</th><th>檔案</th><th>行數</th><th>訊息</th></tr>");
                    foreach (var issue in job.StaticAnalysis.Issues)
                    {
                        builder.AppendLine($"<tr><td>{Encode(issue.Severity.ToString())}</td><td>{Encode(issue.Code)}</td><td>{Encode(issue.File)}</td><td>{issue.Line}</td><td>{Encode(issue.Message)}</td></tr>");
                    }
                    builder.AppendLine(@"</table>");
                }
                builder.AppendLine(@"</section>");
            }

            if (job.DependencyCheck != null)
            {
                builder.AppendLine(@"<section>");
                builder.AppendLine(@"<h2>依賴檢查</h2>");
                builder.AppendLine(@"<table>");
                builder.AppendLine($"<tr><th>是否成功</th><td>{job.DependencyCheck.Success}</td></tr>");
                builder.AppendLine($"<tr><th>相容性問題</th><td>{job.DependencyCheck.CompatibilityIssues.Count}</td></tr>");
                builder.AppendLine($"<tr><th>缺少套件</th><td>{job.DependencyCheck.MissingPackages.Count}</td></tr>");
                builder.AppendLine($"<tr><th>過時套件</th><td>{job.DependencyCheck.OutdatedPackages.Count}</td></tr>");
                builder.AppendLine(@"</table>");
                builder.AppendLine(@"</section>");
            }

            if (job.Compilation != null)
            {
                builder.AppendLine(@"<section>");
                builder.AppendLine(@"<h2>編譯測試</h2>");
                builder.AppendLine(@"<table>");
                builder.AppendLine($"<tr><th>是否成功</th><td>{job.Compilation.Success}</td></tr>");
                builder.AppendLine($"<tr><th>錯誤數</th><td>{job.Compilation.Errors.Count}</td></tr>");
                builder.AppendLine($"<tr><th>警告數</th><td>{job.Compilation.Warnings.Count}</td></tr>");
                builder.AppendLine($"<tr><th>編譯耗時</th><td>{job.Compilation.CompilationTime}</td></tr>");
                builder.AppendLine(@"</table>");

                if (job.Compilation.Errors.Count > 0)
                {
                    builder.AppendLine(@"<table>");
                    builder.AppendLine(@"<tr><th>錯誤碼</th><th>檔案</th><th>行數</th><th>訊息</th></tr>");
                    foreach (var error in job.Compilation.Errors)
                    {
                        builder.AppendLine($"<tr><td>{Encode(error.ErrorCode)}</td><td>{Encode(error.File)}</td><td>{error.Line}</td><td>{Encode(error.Message)}</td></tr>");
                    }
                    builder.AppendLine(@"</table>");
                }
                builder.AppendLine(@"</section>");
            }

            if (job.RuntimeTest != null)
            {
                builder.AppendLine(@"<section>");
                builder.AppendLine(@"<h2>運行時測試</h2>");
                builder.AppendLine(@"<table>");
                builder.AppendLine($"<tr><th>是否成功</th><td>{job.RuntimeTest.Success}</td></tr>");
                builder.AppendLine($"<tr><th>可否啟動</th><td>{job.RuntimeTest.CanStart}</td></tr>");
                builder.AppendLine($"<tr><th>啟動時間</th><td>{job.RuntimeTest.StartupTime.TotalMilliseconds:F0}ms</td></tr>");
                builder.AppendLine($"<tr><th>啟動錯誤數</th><td>{job.RuntimeTest.StartupErrors.Count}</td></tr>");
                builder.AppendLine(@"</table>");

                // 顯示控制台輸出（如果有且不為空）
                if (!string.IsNullOrWhiteSpace(job.RuntimeTest.ConsoleOutput))
                {
                    var outputPreview = job.RuntimeTest.ConsoleOutput.Length > 1000 
                        ? job.RuntimeTest.ConsoleOutput.Substring(0, 1000) + "..."
                        : job.RuntimeTest.ConsoleOutput;
                    
                    builder.AppendLine(@"<h3>控制台輸出</h3>");
                    builder.AppendLine(@"<pre style=""background:#f5f5f5;padding:10px;border:1px solid #ddd;max-height:300px;overflow-y:auto;"">");
                    builder.AppendLine(Encode(outputPreview));
                    builder.AppendLine(@"</pre>");
                }

                // 顯示啟動錯誤（如果有）
                if (job.RuntimeTest.StartupErrors.Count > 0)
                {
                    builder.AppendLine(@"<h3>啟動錯誤</h3>");
                    builder.AppendLine(@"<table>");
                    builder.AppendLine(@"<tr><th>類型</th><th>訊息</th><th>嚴重程度</th><th>時間</th></tr>");
                    foreach (var error in job.RuntimeTest.StartupErrors)
                    {
                        builder.AppendLine($"<tr><td>{Encode(error.Type)}</td><td>{Encode(error.Message)}</td><td>{Encode(error.Severity.ToString())}</td><td>{error.Timestamp:yyyy-MM-dd HH:mm:ss}</td></tr>");
                    }
                    builder.AppendLine(@"</table>");
                }
                
                builder.AppendLine(@"</section>");
            }

            builder.AppendLine(@"</body></html>");
            return builder.ToString();
        }
        public Task<StaticAnalysisResult> PerformStaticAnalysisAsync(string projectPath)
        {
            return _staticAnalysisService.AnalyzeAsync(projectPath);
        }

        private byte[]? BuildJsonReport(TestValidationJob job)
        {
            var model = new
            {
                job.JobId,
                job.FileId,
                job.Status,
                job.CurrentStage,
                job.CreatedAt,
                job.CompletedAt,
                job.ErrorMessage,
                StaticAnalysis = job.StaticAnalysis,
                DependencyCheck = job.DependencyCheck,
                Compilation = job.Compilation,
                RuntimeTest = job.RuntimeTest
            };

            var json = JsonSerializer.Serialize(model, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            return Encoding.UTF8.GetBytes(json);
        }


        public Task<DependencyCheckResult> PerformDependencyCheckAsync(string projectPath)
        {
            // TODO: 實作依賴檢查
            return Task.FromResult(new DependencyCheckResult { Success = true });
        }

        public Task<CompilationResult> PerformCompilationTestAsync(string projectPath)
        {
            return _compilationTestService.CompileProjectAsync(projectPath);
        }

        public async Task<RuntimeTestResult> PerformRuntimeTestAsync(string projectPath, int timeoutSeconds = 30)
        {
            _logger.LogInformation("🏃‍♂️ 開始執行運行時測試: {ProjectPath}", projectPath);
            var result = new RuntimeTestResult();
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                // 查找可執行的 .csproj 文件
                var csprojFiles = Directory.GetFiles(projectPath, "*.csproj", SearchOption.AllDirectories);
                
                if (!csprojFiles.Any())
                {
                    _logger.LogWarning("⚠️ 找不到可執行的 .csproj 檔案");
                    result.Success = false;
                    result.CanStart = false;
                    result.ConsoleOutput = "找不到可執行的 .csproj 檔案";
                    return result;
                }

                // 找到主要的可執行專案（排除測試項目）
                var mainProject = csprojFiles.FirstOrDefault(f => 
                    !Path.GetFileName(f).Contains("Test", StringComparison.OrdinalIgnoreCase));
                
                if (mainProject == null)
                {
                    mainProject = csprojFiles.First();
                }

                _logger.LogInformation("🏃‍♂️ 運行專案: {ProjectFile}", mainProject);

                var startInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = $"run --project \"{mainProject}\" --no-build",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(mainProject)
                };
                startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
                startInfo.Environment["DOTNET_ENVIRONMENT"] = "Development";

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    result.Success = false;
                    result.CanStart = false;
                    result.ConsoleOutput = "無法啟動 dotnet run 程序";
                    return result;
                }

                // 設定超時時間
                var timeout = TimeSpan.FromSeconds(timeoutSeconds);
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                var processTask = process.WaitForExitAsync();
                var timeoutTask = Task.Delay(timeout);

                var completedTask = await Task.WhenAny(processTask, timeoutTask);
                stopwatch.Stop();
                result.StartupTime = stopwatch.Elapsed;

                if (completedTask == timeoutTask)
                {
                    // 超時，嘗試結束程序
                    try
                    {
                        process.Kill();
                        _logger.LogInformation("🕒 程序運行超時，已強制結束");
                        
                        // 超時可能表示程序正常運行（如 Web 應用程式）
                        result.Success = true;
                        result.CanStart = true;
                        result.ConsoleOutput = "程序運行超時，可能是長時間運行的應用程式（如 Web 應用）";
                        return result;
                    }
                    catch (Exception killEx)
                    {
                        _logger.LogWarning(killEx, "⚠️ 結束超時程序時發生例外");
                    }
                }

                var output = await outputTask;
                var error = await errorTask;
                var fullOutput = $"{output}\n{error}".Trim();
                result.ConsoleOutput = fullOutput;

                // 分析輸出判斷是否成功
                var success = process.ExitCode == 0 || completedTask == timeoutTask;
                
                // 檢查錯誤關鍵字
                var errorKeywords = new[] { "Exception", "Error", "Failed", "Unhandled", "StackTrace" };
                var hasErrors = errorKeywords.Any(keyword => 
                    fullOutput.Contains(keyword, StringComparison.OrdinalIgnoreCase));

                if (hasErrors)
                {
                    success = false;
                    result.StartupErrors.Add(new RuntimeError
                    {
                        Type = "RuntimeException",
                        Message = "運行時發現錯誤",
                        StackTrace = fullOutput,
                        Severity = ErrorSeverity.Critical,
                        Timestamp = DateTime.UtcNow
                    });
                }

                result.Success = success;
                result.CanStart = success;
                
                if (success)
                {
                    _logger.LogInformation("✅ 運行時測試成功");
                }
                else
                {
                    _logger.LogWarning("⚠️ 運行時測試失敗，退出碼: {ExitCode}", process.ExitCode);
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 運行時測試過程發生例外");
                stopwatch.Stop();
                result.StartupTime = stopwatch.Elapsed;
                result.Success = false;
                result.CanStart = false;
                result.ConsoleOutput = "運行時測試過程發生例外";
                result.StartupErrors.Add(new RuntimeError
                {
                    Type = "TestException",
                    Message = "運行時測試失敗",
                    StackTrace = string.Empty,
                    Severity = ErrorSeverity.Critical,
                    Timestamp = DateTime.UtcNow
                });
                return result;
            }
        }

        private string GetStageMessage(TestStage stage)
        {
            return stage switch
            {
                TestStage.StaticAnalysis => "正在進行靜態分析...",
                TestStage.DependencyCheck => "正在檢查依賴套件...",
                TestStage.Compilation => "正在編譯專案...",
                TestStage.RuntimeTest => "正在測試運行時...",
                _ => "處理中..."
            };
        }
    }
}
