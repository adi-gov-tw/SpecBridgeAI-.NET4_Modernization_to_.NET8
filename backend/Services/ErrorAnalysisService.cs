using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 錯誤分析服務 - 負責智能錯誤分析和修正策略生成
    /// </summary>
    public interface IErrorAnalysisService
    {
        ErrorAnalysisResult AnalyzeErrorPatterns(List<string> errors, string filePath);
        string GenerateSpecificErrorGuidance(ErrorAnalysisResult analysis, ConvertedFile file);
        Task<ErrorAnalysisResult> CheckCompilationErrorsAsync(string workingDirectory);
        Task<ErrorAnalysisResult> CheckRuntimeErrorsAsync(string workingDirectory, string runtimeOutput);
        Task<List<string>?> CheckCompilationErrorsAsync(string code, string filePath);
        Task<List<string>?> CheckRuntimeErrorsAsync(ConversionJob job);
        Task<(int ExitCode, string Output)> RunDotnetCommandAsync(string workingDir, string arguments, int timeoutSeconds = 30);
        string GetSolutionsForErrorCodes(string[] errorCodes);  // 🆕 2025-11-27
    }

    public class ErrorAnalysisService : IErrorAnalysisService
    {
        private readonly ILogger<ErrorAnalysisService> _logger;
        private readonly LLMPromptRulesService _rulesService;  // 🆕 2025-11-27

        public ErrorAnalysisService(
            ILogger<ErrorAnalysisService> logger,
            LLMPromptRulesService rulesService)  // 🆕 2025-11-27
        {
            _logger = logger;
            _rulesService = rulesService;  // 🆕 2025-11-27
        }

        /// <summary>
        /// 🆕 根據錯誤代碼獲取相關解決方案 (2025-11-27 新增)
        /// </summary>
        public string GetSolutionsForErrorCodes(string[] errorCodes)
        {
            return _rulesService.GetSolutionsForErrors(errorCodes);
        }

        /// <summary>
        /// 智能錯誤分析 - 分析錯誤模式並分類
        /// </summary>
        public ErrorAnalysisResult AnalyzeErrorPatterns(List<string> errors, string filePath)
        {
            var result = new ErrorAnalysisResult();
            var fileName = Path.GetFileName(filePath);
            var isProgramFile = fileName.Equals("Program.cs", StringComparison.OrdinalIgnoreCase);
            
            // 語法錯誤檢測
            var syntaxErrors = errors.Where(e => 
                e.Contains("CS1519") ||  // Invalid token
                e.Contains("CS1513") ||  // 必須是 }
                e.Contains("CS1022") ||  // 必須是類型或命名空間定義
                e.Contains("CS0116") ||  // 命名空間不能直接包含成員
                e.Contains("CS8124") ||  // 元組必須包含至少兩個項目
                e.Contains("CS1026") ||  // 必須是 )
                e.Contains("CS1031")     // 必須是類型
            ).ToList();

            // Assembly 屬性錯誤檢測
            var assemblyErrors = errors.Where(e => 
                e.Contains("System.Reflection.Assembly") ||
                e.Contains("AssemblyTitle") ||
                e.Contains("AssemblyCompany") ||
                e.Contains("AssemblyProduct") ||
                e.Contains("AssemblyVersion")
            ).ToList();

            // 命名空間和 using 錯誤
            var namespaceErrors = errors.Where(e => 
                e.Contains("CS0246") ||  // 找不到類型或命名空間
                e.Contains("CS0234") ||  // 命名空間中不存在類型或命名空間
                e.Contains("CS0106")     // 修飾詞對此項目無效
            ).ToList();

            // 類型定義錯誤
            var typeErrors = errors.Where(e => 
                e.Contains("CS0101") ||  // 命名空間已包含定義
                e.Contains("CS0102") ||  // 類型已包含定義
                e.Contains("CS0103") ||  // 名稱不存在於目前內容中
                e.Contains("CS0117")     // 不包含的定義
            ).ToList();

            // 建構錯誤分析結果
            result.HasSyntaxErrors = syntaxErrors.Any();
            result.HasAssemblyErrors = assemblyErrors.Any();
            result.HasNamespaceErrors = namespaceErrors.Any();
            result.HasTypeErrors = typeErrors.Any();
            result.IsProgramFile = isProgramFile;
            result.SyntaxErrorCount = syntaxErrors.Count;
            result.AssemblyErrorCount = assemblyErrors.Count;
            result.NamespaceErrorCount = namespaceErrors.Count;
            result.TypeErrorCount = typeErrors.Count;

            // 生成錯誤摘要
            var summaryParts = new List<string>();
            if (result.HasSyntaxErrors)
                summaryParts.Add($"語法錯誤 ({result.SyntaxErrorCount}個)");
            if (result.HasAssemblyErrors)
                summaryParts.Add($"Assembly屬性錯誤 ({result.AssemblyErrorCount}個)");
            if (result.HasNamespaceErrors)
                summaryParts.Add($"命名空間錯誤 ({result.NamespaceErrorCount}個)");
            if (result.HasTypeErrors)
                summaryParts.Add($"類型定義錯誤 ({result.TypeErrorCount}個)");

            result.Summary = summaryParts.Any() ? 
                $"檢測到以下錯誤類型: {string.Join(", ", summaryParts)}" : 
                "未檢測到特定錯誤模式";

            return result;
        }

        /// <summary>
        /// 根據錯誤分析結果生成專門的修正指引
        /// </summary>
        public string GenerateSpecificErrorGuidance(ErrorAnalysisResult analysis, ConvertedFile file)
        {
            var guidance = new System.Text.StringBuilder();
            var fileName = Path.GetFileName(file.OriginalPath);

            if (analysis.HasSyntaxErrors)
            {
                guidance.AppendLine("### 🚨 語法錯誤修正策略:");
                guidance.AppendLine("**主要問題**: 程式碼包含基本語法錯誤，通常是大括號不匹配或語句結構錯誤");
                guidance.AppendLine("**修正方法**:");
                guidance.AppendLine("1. **檢查大括號配對** - 確保每個 { 都有對應的 }");
                guidance.AppendLine("2. **檢查小括號配對** - 確保方法調用和條件語句的括號正確");
                guidance.AppendLine("3. **檢查語句結束** - 確保語句以分號結束");
                guidance.AppendLine("4. **避免混合內容** - 不要在 C# 檔案中包含 HTML 或 XML 標記");
                guidance.AppendLine("5. **使用正確的 C# 語法** - 遵循 C# 語言規範");
                guidance.AppendLine();
            }

            if (analysis.HasAssemblyErrors)
            {
                guidance.AppendLine("### 🏷️ Assembly 屬性錯誤修正策略:");
                guidance.AppendLine("**主要問題**: 使用了過時的 Assembly 屬性宣告方式");
                guidance.AppendLine("**修正方法**:");
                guidance.AppendLine("1. **移除 Assembly 屬性** - 從 C# 檔案中完全移除所有 [assembly: ...] 宣告");
                guidance.AppendLine("2. **使用 .csproj 屬性** - 將這些資訊移至專案檔案中");
                guidance.AppendLine("3. **如果是 AssemblyInfo.cs** - 可以完全清空或只保留必要的屬性");
                guidance.AppendLine();
            }

            if (analysis.HasNamespaceErrors)
            {
                guidance.AppendLine("### 📦 命名空間錯誤修正策略:");
                guidance.AppendLine("**主要問題**: 命名空間宣告或 using 語句有問題");
                guidance.AppendLine("**修正方法**:");
                guidance.AppendLine("1. **檢查 using 語句** - 確保在檔案頂部並且語法正確");
                guidance.AppendLine("2. **確認命名空間** - 使用符合專案結構的命名空間");
                guidance.AppendLine("3. **移除重複宣告** - 避免重複的 using 或命名空間宣告");
                guidance.AppendLine("4. **使用 .NET 8 命名空間** - 更新至新的命名空間名稱");
                guidance.AppendLine();
                
                // 🆕 2025-11-27: 從問題解決方案文件獲取相關指引
                var namespaceErrorCodes = new[] { "CS0246", "CS0234", "CS0106" };
                var documentedSolutions = GetSolutionsForErrorCodes(namespaceErrorCodes);
                if (!string.IsNullOrEmpty(documentedSolutions))
                {
                    guidance.AppendLine("### 📚 已記錄的解決方案:");
                    guidance.AppendLine(documentedSolutions);
                    guidance.AppendLine();
                }
            }

            if (analysis.HasTypeErrors)
            {
                guidance.AppendLine("### 🏗️ 類型定義錯誤修正策略:");
                guidance.AppendLine("**主要問題**: 類型定義、方法或屬性宣告有問題");
                guidance.AppendLine("**修正方法**:");
                guidance.AppendLine("1. **檢查類別定義** - 確保 class、interface、enum 等宣告正確");
                guidance.AppendLine("2. **檢查方法簽章** - 確保方法參數和返回類型正確");
                guidance.AppendLine("3. **檢查屬性宣告** - 使用正確的屬性語法");
                guidance.AppendLine("4. **避免重複定義** - 確保不會重複定義相同的類型或成員");
                guidance.AppendLine();
                
                // 🆕 2025-11-27: 從問題解決方案文件獲取相關指引
                var typeErrorCodes = new[] { "CS0101", "CS0102", "CS0103", "CS0117", "CS0246", "CS0266", "CS1061", "CS8766" };
                var documentedSolutions = GetSolutionsForErrorCodes(typeErrorCodes);
                if (!string.IsNullOrEmpty(documentedSolutions))
                {
                    guidance.AppendLine("### 📚 已記錄的解決方案 (CODE_GENERATION_ISSUES_AND_SOLUTIONS.md):");
                    guidance.AppendLine(documentedSolutions);
                    guidance.AppendLine();
                }
            }

            if (analysis.IsProgramFile)
            {
                guidance.AppendLine("### 🚀 Program.cs 專門修正策略:");
                guidance.AppendLine("**特殊要求**: 這是 .NET 8 應用程式的進入點");
                guidance.AppendLine("**修正方法**:");
                guidance.AppendLine("1. **使用 Minimal API 語法** - 採用 .NET 8 的簡化語法");
                guidance.AppendLine("2. **正確的 WebApplication 建構** - 使用 WebApplication.CreateBuilder()");
                guidance.AppendLine("3. **中介軟體配置** - 正確配置必要的中介軟體");
                guidance.AppendLine("4. **服務註冊** - 使用 builder.Services 註冊服務");
                guidance.AppendLine("5. **標準結構** - 遵循 .NET 8 Program.cs 標準結構");
                guidance.AppendLine();
            }

            // 根據檔案名稱提供額外指引
            if (fileName.Contains("Global", StringComparison.OrdinalIgnoreCase))
            {
                guidance.AppendLine("### 🌐 Global 檔案轉換策略:");
                guidance.AppendLine("**轉換目標**: 將 Global.asax 功能遷移到 Program.cs");
                guidance.AppendLine("**修正方法**:");
                guidance.AppendLine("1. **應用程式啟動邏輯** - 移至 Program.cs 的啟動配置");
                guidance.AppendLine("2. **全域錯誤處理** - 使用中介軟體實現");
                guidance.AppendLine("3. **路由配置** - 移至 Program.cs 的路由設定");
                guidance.AppendLine();
            }

            if (guidance.Length == 0)
            {
                guidance.AppendLine("### ✅ 一般修正策略:");
                guidance.AppendLine("1. **檢查整體語法** - 確保程式碼符合 C# 語法規範");
                guidance.AppendLine("2. **使用 .NET 8 最佳實踐** - 採用現代 C# 語法和模式");
                guidance.AppendLine("3. **確保檔案類型一致** - 內容應符合檔案副檔名的預期");
                guidance.AppendLine();
            }

            return guidance.ToString();
        }

        public async Task<List<string>?> CheckCompilationErrorsAsync(string code, string filePath)
        {
            await Task.CompletedTask;
            try
            {
                _logger.LogDebug("🔍 檢查編譯錯誤: {FilePath}", filePath);

                // 檢查檔案類型，只對 C# 程式碼檔案進行編譯檢查
                var extension = Path.GetExtension(filePath).ToLower();
                if (extension is not (".cs" or ".csproj"))
                {
                    _logger.LogDebug("⏭️ 跳過非 C# 檔案的編譯檢查: {FilePath}", filePath);
                    return null;
                }

                // 特殊檢查：避免對包含 ASP.NET 指令的內容進行 C# 編譯
                if (code.Contains("<%@") || code.Contains("<%") || code.Contains("%>"))
                {
                    _logger.LogDebug("⏭️ 跳過包含 ASP.NET 指令的檔案編譯檢查: {FilePath}", filePath);
                    return null;
                }

                var compilation = CreateCompilation(code, filePath);
                var diagnostics = compilation.GetDiagnostics();

                var errors = diagnostics
                    .Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                    .Select(d => $"{d.Id}: {d.GetMessage()}")
                    .ToList();

                if (errors.Any())
                {
                    _logger.LogWarning("❌ 檢測到 {Count} 個編譯錯誤: {FilePath}", errors.Count, filePath);
                    return errors;
                }

                _logger.LogDebug("✅ 編譯檢查通過: {FilePath}", filePath);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "💥 編譯檢查失敗: {FilePath}", filePath);
                return new List<string> { "編譯檢查失敗: 內部錯誤" };
            }
        }

        public async Task<List<string>?> CheckRuntimeErrorsAsync(ConversionJob job)
        {
            try
            {
                _logger.LogInformation("🔍 開始運行時錯誤檢測...");

                var workingDir = job.WorkingDirectory;
                var errors = new List<string>();

                // 檢查工作目錄是否包含可建置的專案
                var hasCsprojFile = Directory.GetFiles(workingDir, "*.csproj", SearchOption.AllDirectories).Any();
                if (!hasCsprojFile)
                {
                    _logger.LogWarning("⚠️ 工作目錄中沒有找到 .csproj 檔案，跳過運行時檢測");
                    return null;
                }

                // 檢查是否包含 ASP.NET WebForms 檔案 (不適合直接 dotnet run)
                var hasWebFormsFiles = Directory.GetFiles(workingDir, "*.aspx", SearchOption.AllDirectories).Any() ||
                                      Directory.GetFiles(workingDir, "*.ascx", SearchOption.AllDirectories).Any();
                
                if (hasWebFormsFiles)
                {
                    _logger.LogInformation("🌐 檢測到 WebForms 檔案，使用編譯檢查代替運行時檢查");
                    // 對於 WebForms 專案，只進行編譯檢查
                    var (buildExitCode, buildOutput) = await RunDotnetCommandAsync(workingDir, "build", 30);
                    if (buildExitCode != 0)
                    {
                        _logger.LogWarning("❌ dotnet build 失敗");
                        errors.Add($"Build Error: {buildOutput}");
                    }
                    return errors.Any() ? errors : null;
                }

                // 對於現代 .NET 專案，進行完整的運行時檢查
                var (buildExitCode2, buildOutput2) = await RunDotnetCommandAsync(workingDir, "build", 30);
                if (buildExitCode2 != 0)
                {
                    _logger.LogWarning("❌ dotnet build 失敗");
                    errors.Add($"Build Error: {buildOutput2}");
                    return errors;
                }

                // 檢查 dotnet run (短時間執行) - 只對現代 .NET 專案
                var (runExitCode, runOutput) = await RunDotnetCommandAsync(workingDir, "run", 10);
                
                // 分析輸出中的錯誤
                if (runOutput.Contains("error", StringComparison.OrdinalIgnoreCase) ||
                    runOutput.Contains("exception", StringComparison.OrdinalIgnoreCase) ||
                    runOutput.Contains("fail", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Runtime Error: {runOutput}");
                }

                if (errors.Any())
                {
                    _logger.LogWarning("❌ 檢測到 {Count} 個運行時錯誤", errors.Count);
                    return errors;
                }

                _logger.LogInformation("✅ 運行時檢查通過");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "💥 運行時錯誤檢測失敗");
                return new List<string> { "運行時檢查失敗: 內部錯誤" };
            }
        }

        public async Task<(int ExitCode, string Output)> RunDotnetCommandAsync(string workingDir, string arguments, int timeoutSeconds = 30)
        {
            try
            {
                _logger.LogDebug("🏃 執行 dotnet 命令: {Arguments} (工作目錄: {WorkingDir})", arguments, workingDir);

                using var process = new System.Diagnostics.Process();
                process.StartInfo.FileName = "dotnet";
                process.StartInfo.Arguments = arguments;
                process.StartInfo.WorkingDirectory = workingDir;
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.StartInfo.CreateNoWindow = true;

                var output = new System.Text.StringBuilder();
                var error = new System.Text.StringBuilder();

                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                        output.AppendLine(e.Data);
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                        error.AppendLine(e.Data);
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var completed = await process.WaitForExitAsync(TimeSpan.FromSeconds(timeoutSeconds));
                
                if (!completed)
                {
                    _logger.LogWarning("⏰ dotnet 命令超時，強制終止");
                    process.Kill();
                    return (-1, "命令執行超時");
                }

                var combinedOutput = output.ToString() + error.ToString();
                var exitCode = process.ExitCode;

                _logger.LogDebug("✅ dotnet 命令完成，退出碼: {ExitCode}", exitCode);
                return (exitCode, combinedOutput);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "💥 執行 dotnet 命令失敗: {Arguments}", arguments);
                return (-1, "執行失敗: 內部錯誤");
            }
        }

        private Microsoft.CodeAnalysis.Compilation CreateCompilation(string code, string filePath)
        {
            var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code);
            var references = GetBasicReferences();

            var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
                "TempAssembly",
                new[] { syntaxTree },
                references,
                new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(
                    Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary));

            return compilation;
        }

        private List<Microsoft.CodeAnalysis.MetadataReference> GetBasicReferences()
        {
            var references = new List<Microsoft.CodeAnalysis.MetadataReference>();
            
            try
            {
                // 添加基本的 .NET 參考
                var runtimePath = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
                
                references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
                references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(System.Console).Assembly.Location));
                references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(Path.Combine(runtimePath, "System.Runtime.dll")));
                references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(Path.Combine(runtimePath, "System.Collections.dll")));
                references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(Path.Combine(runtimePath, "System.Linq.dll")));
                
                // 添加 ASP.NET Core 相關參考
                try
                {
                    references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(Microsoft.AspNetCore.Mvc.Controller).Assembly.Location));
                    references.Add(Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(Microsoft.AspNetCore.Mvc.ControllerBase).Assembly.Location));
                }
                catch
                {
                    // 如果無法載入 ASP.NET Core 參考，繼續使用基本參考
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "載入編譯參考時發生錯誤，使用最小參考集");
            }

            return references;
        }

        /// <summary>
        /// 檢查編譯錯誤 - 新方法簽名
        /// </summary>
        public async Task<ErrorAnalysisResult> CheckCompilationErrorsAsync(string workingDirectory)
        {
            _logger.LogInformation("🔍 檢查工作目錄的編譯錯誤: {WorkingDirectory}", workingDirectory);

            try
            {
                // 找到 .csproj 檔案
                var csprojFiles = Directory.GetFiles(workingDirectory, "*.csproj", SearchOption.TopDirectoryOnly);
                
                if (!csprojFiles.Any())
                {
                    _logger.LogWarning("⚠️ 找不到 .csproj 檔案在目錄: {WorkingDirectory}", workingDirectory);
                    return new ErrorAnalysisResult
                    {
                        CompilationErrors = new List<string> { "找不到 .csproj 檔案" },
                        HasSyntaxErrors = true,
                        Summary = "找不到專案檔案"
                    };
                }

                var csprojFile = csprojFiles.First();
                _logger.LogDebug("🏃 執行 dotnet 命令: build --no-restore (專案檔: {CsprojFile})", Path.GetFileName(csprojFile));
                
                var (exitCode, output) = await RunDotnetCommandAsync(workingDirectory, $"build \"{csprojFile}\" --no-restore", 60);
                
                var errors = ExtractErrorsFromOutput(output);
                
                return new ErrorAnalysisResult
                {
                    CompilationErrors = errors,
                    HasSyntaxErrors = errors.Any(e => e.Contains("CS")),
                    Summary = exitCode == 0 ? "編譯成功" : $"編譯失敗，{errors.Count} 個錯誤"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查編譯錯誤時發生例外");
                return new ErrorAnalysisResult
                {
                    CompilationErrors = new List<string> { "檢查編譯錯誤時發生內部錯誤" },
                    HasSyntaxErrors = true,
                    Summary = "檢查編譯錯誤時發生例外"
                };
            }
        }

        /// <summary>
        /// 檢查運行時錯誤 - 新方法簽名
        /// </summary>
        public async Task<ErrorAnalysisResult> CheckRuntimeErrorsAsync(string workingDirectory, string runtimeOutput)
        {
            await Task.CompletedTask;
            _logger.LogInformation("🏃‍♂️ 分析運行時錯誤");

            try
            {
                var runtimeErrors = ExtractRuntimeErrorsFromOutput(runtimeOutput);
                
                return new ErrorAnalysisResult
                {
                    RuntimeErrors = runtimeErrors,
                    Summary = runtimeErrors.Any() ? $"發現 {runtimeErrors.Count} 個運行時錯誤" : "無運行時錯誤",
                    SpecificErrors = runtimeErrors
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "分析運行時錯誤時發生例外");
                return new ErrorAnalysisResult
                {
                    RuntimeErrors = new List<string> { "分析運行時錯誤時發生內部錯誤" },
                    Summary = "分析運行時錯誤時發生例外"
                };
            }
        }

        private List<string> ExtractErrorsFromOutput(string output)
        {
            var errors = new List<string>();
            
            if (string.IsNullOrEmpty(output))
                return errors;

            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var line in lines)
            {
                if (line.Contains("error") || line.Contains("Error") || line.Contains("CS"))
                {
                    errors.Add(line.Trim());
                }
            }

            return errors;
        }

        private List<string> ExtractRuntimeErrorsFromOutput(string output)
        {
            var errors = new List<string>();
            
            if (string.IsNullOrEmpty(output))
                return errors;

            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var line in lines)
            {
                if (line.Contains("Exception") || 
                    line.Contains("Error") || 
                    line.Contains("Failed") ||
                    line.Contains("at ") && line.Contains(".cs:"))
                {
                    errors.Add(line.Trim());
                }
            }

            return errors;
        }
    }

    /// <summary>
    /// Process 擴展方法，支援異步等待退出
    /// </summary>
    public static class ProcessExtensions
    {
        public static async Task<bool> WaitForExitAsync(this System.Diagnostics.Process process, TimeSpan timeout)
        {
            using var cts = new CancellationTokenSource(timeout);
            var tcs = new TaskCompletionSource<bool>();

            void ProcessExited(object? sender, EventArgs e) => tcs.TrySetResult(true);
            void CancellationRequested() => tcs.TrySetResult(false);

            try
            {
                process.Exited += ProcessExited;
                process.EnableRaisingEvents = true;

                if (process.HasExited)
                    return true;

                using (cts.Token.Register(CancellationRequested))
                {
                    return await tcs.Task;
                }
            }
            finally
            {
                process.Exited -= ProcessExited;
            }
        }
    }
}
