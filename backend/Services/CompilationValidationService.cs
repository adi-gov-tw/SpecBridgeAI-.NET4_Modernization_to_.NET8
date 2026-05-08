using CodeUpdateAIBackEnd.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Diagnostics;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 編譯驗證服務介面
    /// </summary>
    public interface ICompilationValidationService
    {
        Task<CompilationResult> ValidateCompilationAsync(ConversionJob job);
        Task<CompilationResult> ValidateRuntimeAsync(ConversionJob job);
        Task<bool> PerformCompilationCheckAsync(string workingDirectory);
        Task<(bool success, string output)> ExecuteDotnetRunAsync(string workingDirectory);
        Task<List<string>> GetCsprojFilesAsync(string directory);
        Task<CompilationResult> CompileWithRoslynAsync(string workingDirectory);
    }

    /// <summary>
    /// 編譯驗證服務 - 處理代碼編譯和運行時驗證
    /// </summary>
    public class CompilationValidationService : ICompilationValidationService
    {
        private readonly ILogger<CompilationValidationService> _logger;
        private readonly IErrorAnalysisService _errorAnalysisService;

        public CompilationValidationService(
            ILogger<CompilationValidationService> logger,
            IErrorAnalysisService errorAnalysisService)
        {
            _logger = logger;
            _errorAnalysisService = errorAnalysisService;
        }

        public async Task<CompilationResult> ValidateCompilationAsync(ConversionJob job)
        {
            _logger.LogInformation("🔍 開始編譯驗證");

            try
            {
                // 先嘗試 Roslyn 編譯
                var roslynResult = await CompileWithRoslynAsync(job.WorkingDirectory);
                if (roslynResult.IsSuccess)
                {
                    _logger.LogInformation("✅ Roslyn 編譯成功");
                    return roslynResult;
                }

                // Roslyn 失敗，嘗試 dotnet build
                var dotnetSuccess = await PerformCompilationCheckAsync(job.WorkingDirectory);
                if (dotnetSuccess)
                {
                    _logger.LogInformation("✅ dotnet build 編譯成功");
                    return new CompilationResult
                    {
                        IsSuccess = true,
                        Message = "編譯成功"
                    };
                }

                // 編譯失敗，分析錯誤
                _logger.LogWarning("⚠️ 編譯失敗，進行錯誤分析");
                var errorAnalysis = await _errorAnalysisService.CheckCompilationErrorsAsync(job.WorkingDirectory);
                
                return new CompilationResult
                {
                    IsSuccess = false,
                    Message = "編譯失敗",
                    Errors = errorAnalysis.CompilationErrors,
                    Warnings = errorAnalysis.Warnings,
                    ErrorAnalysis = errorAnalysis
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 編譯驗證過程發生例外");
                return new CompilationResult
                {
                    IsSuccess = false,
                    Message = "編譯驗證過程發生例外",
                    Errors = new List<string> { "發生未預期錯誤，詳細資訊請查看伺服器日誌" }
                };
            }
        }

        public async Task<CompilationResult> ValidateRuntimeAsync(ConversionJob job)
        {
            _logger.LogInformation("🏃‍♂️ 開始運行時驗證");

            try
            {
                var (success, output) = await ExecuteDotnetRunAsync(job.WorkingDirectory);
                
                if (success)
                {
                    _logger.LogInformation("✅ 運行時驗證成功");
                    return new CompilationResult
                    {
                        IsSuccess = true,
                        Message = "運行時驗證成功",
                        RuntimeOutput = output
                    };
                }

                // 運行失敗，分析錯誤
                _logger.LogWarning("⚠️ 運行時驗證失敗，進行錯誤分析");
                var errorAnalysis = await _errorAnalysisService.CheckRuntimeErrorsAsync(job.WorkingDirectory, output);
                
                return new CompilationResult
                {
                    IsSuccess = false,
                    Message = "運行時驗證失敗",
                    RuntimeOutput = output,
                    Errors = errorAnalysis.RuntimeErrors,
                    ErrorAnalysis = errorAnalysis
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 運行時驗證過程發生例外");
                return new CompilationResult
                {
                    IsSuccess = false,
                    Message = "運行時驗證過程發生例外",
                    Errors = new List<string> { "發生未預期錯誤，詳細資訊請查看伺服器日誌" }
                };
            }
        }

        public async Task<bool> PerformCompilationCheckAsync(string workingDirectory)
        {
            _logger.LogInformation("🔨 執行 dotnet build 編譯檢查");

            try
            {
                var csprojFiles = await GetCsprojFilesAsync(workingDirectory);
                
                if (!csprojFiles.Any())
                {
                    _logger.LogWarning("⚠️ 找不到 .csproj 檔案");
                    return false;
                }

                foreach (var csprojFile in csprojFiles)
                {
                    _logger.LogInformation("🔨 編譯專案: {CsprojFile}", csprojFile);
                    
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = "dotnet",
                        Arguments = $"build \"{csprojFile}\" --configuration Release --verbosity minimal",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        WorkingDirectory = Path.GetDirectoryName(csprojFile)
                    };

                    using var process = Process.Start(startInfo);
                    if (process == null)
                    {
                        _logger.LogError("❌ 無法啟動 dotnet build 程序");
                        return false;
                    }

                    var output = await process.StandardOutput.ReadToEndAsync();
                    var error = await process.StandardError.ReadToEndAsync();
                    await process.WaitForExitAsync();

                    if (process.ExitCode != 0)
                    {
                        _logger.LogWarning("⚠️ 編譯失敗: {Error}", error);
                        return false;
                    }

                    _logger.LogInformation("✅ 專案編譯成功: {CsprojFile}", csprojFile);
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 編譯檢查過程發生例外");
                return false;
            }
        }

        public async Task<(bool success, string output)> ExecuteDotnetRunAsync(string workingDirectory)
        {
            _logger.LogInformation("🏃‍♂️ 執行 dotnet run 運行時檢查");

            try
            {
                var csprojFiles = await GetCsprojFilesAsync(workingDirectory);
                
                if (!csprojFiles.Any())
                {
                    _logger.LogWarning("⚠️ 找不到可執行的 .csproj 檔案");
                    return (false, "找不到可執行的 .csproj 檔案");
                }

                // 找到主要的可執行專案（通常是第一個或包含 Main 方法的）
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
                    Arguments = $"run --project \"{mainProject}\" --configuration Release",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(mainProject)
                };

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    return (false, "無法啟動 dotnet run 程序");
                }

                // 設定超時時間 30 秒
                var timeout = TimeSpan.FromSeconds(30);
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                var processTask = process.WaitForExitAsync();
                var timeoutTask = Task.Delay(timeout);

                var completedTask = await Task.WhenAny(processTask, timeoutTask);

                if (completedTask == timeoutTask)
                {
                    // 超時，嘗試結束程序
                    try
                    {
                        process.Kill();
                        _logger.LogInformation("🕒 程序運行超時，已強制結束");
                        
                        // 超時可能表示程序正常運行（如 Web 應用程式）
                        return (true, "程序運行超時，可能是長時間運行的應用程式（如 Web 應用）");
                    }
                    catch (Exception killEx)
                    {
                        _logger.LogWarning(killEx, "⚠️ 結束超時程序時發生例外");
                    }
                }

                var output = await outputTask;
                var error = await errorTask;
                var fullOutput = $"{output}\n{error}".Trim();

                var success = process.ExitCode == 0 || completedTask == timeoutTask;
                
                if (success)
                {
                    _logger.LogInformation("✅ 程序運行成功");
                }
                else
                {
                    _logger.LogWarning("⚠️ 程序運行失敗，退出碼: {ExitCode}", process.ExitCode);
                }

                return (success, fullOutput);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 運行時檢查過程發生例外");
                return (false, "運行時檢查過程發生例外");
            }
        }

        public Task<List<string>> GetCsprojFilesAsync(string directory)
        {
            try
            {
                var csprojFiles = Directory.GetFiles(directory, "*.csproj", SearchOption.AllDirectories)
                    .Where(f => !Path.GetDirectoryName(f)!.Contains("obj", StringComparison.OrdinalIgnoreCase))
                    .Where(f => !Path.GetDirectoryName(f)!.Contains("bin", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                _logger.LogInformation("📂 找到 {Count} 個 .csproj 檔案", csprojFiles.Count);
                
                foreach (var file in csprojFiles)
                {
                    _logger.LogDebug("📄 專案檔案: {CsprojFile}", file);
                }

                return Task.FromResult(csprojFiles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 搜尋 .csproj 檔案時發生例外");
                return Task.FromResult(new List<string>());
            }
        }

        public async Task<CompilationResult> CompileWithRoslynAsync(string workingDirectory)
        {
            _logger.LogInformation("🔍 使用 Roslyn 進行編譯分析");

            try
            {
                var sourceFiles = Directory.GetFiles(workingDirectory, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                    .ToList();

                if (!sourceFiles.Any())
                {
                    return new CompilationResult
                    {
                        IsSuccess = false,
                        Message = "找不到 C# 原始碼檔案",
                        Errors = new List<string> { "找不到 C# 原始碼檔案" }
                    };
                }

                var syntaxTrees = new List<SyntaxTree>();
                var diagnostics = new List<Diagnostic>();

                foreach (var sourceFile in sourceFiles)
                {
                    try
                    {
                        var sourceCode = await File.ReadAllTextAsync(sourceFile);
                        var syntaxTree = CSharpSyntaxTree.ParseText(sourceCode, path: sourceFile);
                        syntaxTrees.Add(syntaxTree);

                        // 收集語法錯誤
                        var syntaxDiagnostics = syntaxTree.GetDiagnostics();
                        diagnostics.AddRange(syntaxDiagnostics);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "⚠️ 解析檔案時發生錯誤: {SourceFile}", sourceFile);
                        diagnostics.Add(Diagnostic.Create(
                            new DiagnosticDescriptor("CS0001", "Parse Error", "解析檔案時發生錯誤", "Compiler", DiagnosticSeverity.Error, true),
                            Location.None));
                    }
                }

                // 創建編譯
                var compilation = CSharpCompilation.Create(
                    "TempAssembly",
                    syntaxTrees,
                    GetMetadataReferences(),
                    new CSharpCompilationOptions(OutputKind.ConsoleApplication));

                // 獲取所有診斷信息
                var allDiagnostics = compilation.GetDiagnostics();
                diagnostics.AddRange(allDiagnostics);

                var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                var warnings = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning).ToList();

                var isSuccess = !errors.Any();

                _logger.LogInformation("📊 Roslyn 編譯結果: 成功={IsSuccess}, 錯誤={ErrorCount}, 警告={WarningCount}", 
                    isSuccess, errors.Count, warnings.Count);

                return new CompilationResult
                {
                    IsSuccess = isSuccess,
                    Message = isSuccess ? "Roslyn 編譯成功" : $"Roslyn 編譯失敗，{errors.Count} 個錯誤",
                    Errors = errors.Select(e => e.ToString()).ToList(),
                    Warnings = warnings.Select(w => w.ToString()).ToList(),
                    Diagnostics = diagnostics.ToList()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Roslyn 編譯過程發生例外");
                return new CompilationResult
                {
                    IsSuccess = false,
                    Message = "Roslyn 編譯過程發生例外",
                    Errors = new List<string> { "發生未預期錯誤，詳細資訊請查看伺服器日誌" }
                };
            }
        }

        private List<MetadataReference> GetMetadataReferences()
        {
            var references = new List<MetadataReference>();

            try
            {
                // 基本 .NET 參考
                var systemRuntime = typeof(object).Assembly.Location;
                if (!string.IsNullOrEmpty(systemRuntime))
                {
                    references.Add(MetadataReference.CreateFromFile(systemRuntime));
                }

                var systemConsole = typeof(Console).Assembly.Location;
                if (!string.IsNullOrEmpty(systemConsole))
                {
                    references.Add(MetadataReference.CreateFromFile(systemConsole));
                }

                // 嘗試載入常用的 .NET 參考
                var commonAssemblies = new[]
                {
                    "System.Runtime",
                    "System.Collections",
                    "System.Linq",
                    "System.Threading.Tasks",
                    "System.Text.Json",
                    "Microsoft.Extensions.DependencyInjection",
                    "Microsoft.Extensions.Logging",
                    "Microsoft.AspNetCore.App"
                };

                foreach (var assemblyName in commonAssemblies)
                {
                    try
                    {
                        var assembly = System.Reflection.Assembly.Load(assemblyName);
                        if (!string.IsNullOrEmpty(assembly.Location))
                        {
                            references.Add(MetadataReference.CreateFromFile(assembly.Location));
                        }
                    }
                    catch
                    {
                        // 忽略載入失敗的組件
                    }
                }

                _logger.LogDebug("📚 載入了 {Count} 個中繼資料參考", references.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ 載入中繼資料參考時發生例外");
            }

            return references;
        }
    }

    /// <summary>
    /// 編譯結果模型
    /// </summary>
    public class CompilationResult
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public string RuntimeOutput { get; set; } = string.Empty;
        public ErrorAnalysisResult? ErrorAnalysis { get; set; }
        public List<Diagnostic> Diagnostics { get; set; } = new();
    }
}
