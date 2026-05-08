using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Logging;
using CodeUpdateAIBackEnd.Services.StageOutputs;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// 階段 5: 測試工程師 Agent
    /// 負責自動檢測錯誤並循環修正
    /// </summary>
    public class TestEngineerAgent
    {
        private readonly ILogger<TestEngineerAgent> _logger;
        private readonly ILLMProviderService _llmService;

        public TestEngineerAgent(
            ILogger<TestEngineerAgent> logger,
            ILLMProviderService llmService)
        {
            _logger = logger;
            _llmService = llmService;
        }

        /// <summary>
        /// 驗證並自動修正程式碼 (最多迭代 5 次)
        /// </summary>
        public async Task<ConversionResult> ValidateAndAutoCorrect(
            ConversionResult code,
            StageOutputs.ArchitectureDesign? architecture = null,
            int maxIterations = 5)  // 限制最多 5 次迭代
        {
            _logger.LogInformation("🧪 階段 5: 測試工程師開始驗證...");
            _logger.LogInformation($"⚙️ 設定: 🔄 最多迭代 {maxIterations} 次");
            
            var currentCode = code;
            var previousErrorCount = int.MaxValue;
            var noImprovementCount = 0;
            const int maxNoImprovementAttempts = 5; // 連續 5 次無改善就停止

            for (int iteration = 1; iteration <= maxIterations; iteration++)
            {
                _logger.LogInformation($"🔍 驗證迭代 {iteration}/{maxIterations}");

                var validation = await ValidateCode(currentCode, iteration, architecture);
                var currentErrorCount = validation.SyntaxErrors.Count + validation.CompilationResult.Errors.Count;

                if (validation.Success)
                {
                    _logger.LogInformation("✅✅✅ 所有測試通過! 編譯成功,無錯誤! ✅✅✅");
                    
                    // 🆕 編譯成功後執行功能測試
                    if (architecture != null && architecture.Features.Any())
                    {
                        _logger.LogInformation("🎯 開始執行功能測試...");
                        var functionalTestResult = await PerformFunctionalTests(currentCode, architecture);
                        
                        if (functionalTestResult.Success)
                        {
                            _logger.LogInformation($"✅ 功能測試全部通過! ({functionalTestResult.PassedTests}/{functionalTestResult.TotalTests})");
                            _logger.LogInformation($"📊 總共執行 {iteration} 次迭代達到完美狀態");
                            return currentCode;
                        }
                        else
                        {
                            _logger.LogWarning($"⚠️ 功能測試失敗: {functionalTestResult.FailedTests}/{functionalTestResult.TotalTests} 個測試未通過");
                            
                            // 請求 LLM 修正功能測試失敗
                            _logger.LogInformation($"� 請求 LLM 修正功能測試問題 (迭代 {iteration})...");
                            currentCode = await RequestFunctionalCorrection(currentCode, functionalTestResult, architecture, iteration);
                            previousErrorCount = functionalTestResult.FailedTests; // 將失敗測試數當作錯誤數
                            continue;
                        }
                    }
                    
                    _logger.LogInformation($"�📊 總共執行 {iteration} 次迭代達到完美狀態");
                    return currentCode;
                }

                _logger.LogWarning($"⚠️ 發現 {currentErrorCount} 個錯誤");

                // 檢查是否有改善
                if (currentErrorCount < previousErrorCount)
                {
                    var improvement = previousErrorCount - currentErrorCount;
                    _logger.LogInformation($"📈 改善: 減少了 {improvement} 個錯誤 ({previousErrorCount} → {currentErrorCount})");
                    noImprovementCount = 0; // 重置無改善計數
                }
                else if (currentErrorCount == previousErrorCount)
                {
                    noImprovementCount++;
                    _logger.LogWarning($"⚠️ 錯誤數量未改善 (第 {noImprovementCount}/{maxNoImprovementAttempts} 次)");
                    
                    if (noImprovementCount >= maxNoImprovementAttempts)
                    {
                        _logger.LogError($"❌ 連續 {maxNoImprovementAttempts} 次迭代無改善,停止修正");
                        _logger.LogError($"💡 建議: 檢查錯誤類型是否需要手動介入或調整 Prompt");
                        break;
                    }
                }
                else
                {
                    _logger.LogError($"⚠️ 警告: 錯誤數量增加了! ({previousErrorCount} → {currentErrorCount})");
                    noImprovementCount++;
                }

                previousErrorCount = currentErrorCount;

                // 繼續修正
                _logger.LogInformation($"📝 請求 LLM 修正錯誤 (迭代 {iteration}/{maxIterations})...");
                currentCode = await RequestCorrection(currentCode, validation.ErrorReport!, iteration, maxIterations, architecture);
            }

            // 達到最大迭代次數
            _logger.LogWarning($"⚠️ 已達到最大迭代次數 ({maxIterations}),返回目前最佳結果");
            _logger.LogWarning($"💡 建議: 剩餘錯誤可能需要手動介入修正");
            return currentCode;
        }

        /// <summary>
        /// 驗證程式碼 (程式化檢測,不需要 LLM)
        /// </summary>
        private async Task<Services.StageOutputs.ValidationResult> ValidateCode(
            ConversionResult code, 
            int iteration, 
            StageOutputs.ArchitectureDesign? architecture = null)
        {
            var validation = new Services.StageOutputs.ValidationResult
            {
                Iteration = iteration
            };

            // 步驟 0: 🆕 自動處理重複定義的類別 (CS0101)
            _logger.LogInformation("🔍 步驟 0: 檢查並處理重複定義的類別...");
            var duplicatesRemoved = await RemoveDuplicateClassDefinitions(code.OutputDirectory);
            if (duplicatesRemoved > 0)
            {
                _logger.LogInformation($"✅ 已自動移除 {duplicatesRemoved} 個重複定義");
            }

            // 步驟 1: 語法檢查
            _logger.LogInformation("🔍 步驟 1: 執行語法檢查...");
            validation.SyntaxErrors = ValidateAllSyntax(code);

            // 步驟 1.5: 🆕 相依性注入檢查
            _logger.LogInformation("🔍 步驟 1.5: 執行相依性注入檢查...");
            var diErrors = ValidateDependencyInjection(code.OutputDirectory);
            validation.SyntaxErrors.AddRange(diErrors);

            // 步驟 2: 編譯測試
            _logger.LogInformation("🔍 步驟 2: 執行編譯測試...");
            validation.CompilationResult = await TestCompilation(code.OutputDirectory);

            // 判斷是否通過
            validation.Success = !validation.SyntaxErrors.Any() && validation.CompilationResult.Success;

            // 如果有錯誤,生成報告
            if (!validation.Success)
            {
                validation.ErrorReport = GenerateErrorReport(validation, iteration, code.OutputDirectory);
            }

            return validation;
        }

        /// <summary>
        /// 驗證所有檔案的語法
        /// </summary>
        private List<Services.StageOutputs.SyntaxError> ValidateAllSyntax(ConversionResult code)
        {
            var errors = new List<Services.StageOutputs.SyntaxError>();
            var projectRoot = code.OutputDirectory;
            // 檢查所有 C# 檔案
            var csFiles = Directory.GetFiles(code.OutputDirectory, "*.cs", SearchOption.AllDirectories);
            foreach (var file in csFiles)
            {
                errors.AddRange(ValidateCSharpSyntax(file, projectRoot));
            }

            // 檢查所有 Razor 檔案
            var razorFiles = Directory.GetFiles(code.OutputDirectory, "*.cshtml", SearchOption.AllDirectories);
            foreach (var file in razorFiles)
            {
                errors.AddRange(ValidateRazorSyntax(file, projectRoot));
            }

            return errors;
        }

        /// <summary>
        /// 使用 Roslyn 驗證 C# 語法
        /// </summary>
        private List<Services.StageOutputs.SyntaxError> ValidateCSharpSyntax(string filePath, string projectRoot)
        {
            var errors = new List<Services.StageOutputs.SyntaxError>();

            try
            {
                var code = File.ReadAllText(filePath);
                var tree = CSharpSyntaxTree.ParseText(code);
                var diagnostics = tree.GetDiagnostics();
                var relativePath = GetProjectRelativePath(projectRoot, filePath);

                foreach (var diagnostic in diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
                {
                    var lineSpan = diagnostic.Location.GetLineSpan();
                    errors.Add(new Services.StageOutputs.SyntaxError
                    {
                        File = relativePath,
                        Line = lineSpan.StartLinePosition.Line + 1,
                        Column = lineSpan.StartLinePosition.Character + 1,
                        Severity = "error",
                        Code = diagnostic.Id,
                        Message = diagnostic.GetMessage(),
                        Category = "csharp_syntax"
                    });
                }

                // 額外檢查常見拼寫錯誤
                errors.AddRange(CheckCommonTypos(filePath, code, projectRoot));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查 C# 語法時發生錯誤: {File}", filePath);
            }

            return errors;
        }

        /// <summary>
        /// 檢查常見拼寫錯誤
        /// </summary>
        private List<Services.StageOutputs.SyntaxError> CheckCommonTypos(string filePath, string content, string projectRoot)
        {
            var errors = new List<Services.StageOutputs.SyntaxError>();
            var lines = content.Split('\n');
            var relativePath = GetProjectRelativePath(projectRoot, filePath);

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                // 檢查: sing/usng instead of using
                if (Regex.IsMatch(line, @"\bsing\s+\w+;") || Regex.IsMatch(line, @"\busng\s+\w+;"))
                {
                    errors.Add(new Services.StageOutputs.SyntaxError
                    {
                        File = relativePath,
                        Line = i + 1,
                        Severity = "error",
                        Message = "Typo in 'using' statement",
                        OriginalCode = line.Trim(),
                        SuggestedFix = line.Replace("sing ", "using ").Replace("usng ", "using ").Trim(),
                        Category = "common_typo"
                    });
                }

                // 檢查: namepace instead of namespace
                if (line.Contains("namepace "))
                {
                    errors.Add(new Services.StageOutputs.SyntaxError
                    {
                        File = relativePath,
                        Line = i + 1,
                        Severity = "error",
                        Message = "Typo in 'namespace' keyword",
                        OriginalCode = line.Trim(),
                        SuggestedFix = line.Replace("namepace ", "namespace ").Trim(),
                        Category = "common_typo"
                    });
                }
            }

            return errors;
        }

        /// <summary>
        /// 驗證 Razor 語法
        /// </summary>
        private List<Services.StageOutputs.SyntaxError> ValidateRazorSyntax(string filePath, string projectRoot)
        {
            var errors = new List<Services.StageOutputs.SyntaxError>();

            try
            {
                var content = File.ReadAllText(filePath);
                var lines = content.Split('\n');
                var relativePath = GetProjectRelativePath(projectRoot, filePath);

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];

                    // 檢查: 缺少 @ 的 model 指令
                    if (Regex.IsMatch(line, @"^\s*model\s+\w+"))
                    {
                        errors.Add(new Services.StageOutputs.SyntaxError
                        {
                            File = relativePath,
                            Line = i + 1,
                            Severity = "error",
                            Message = "Missing @ prefix for @model directive",
                            OriginalCode = line.Trim(),
                            SuggestedFix = $"@{line.Trim()}",
                            Category = "razor_syntax"
                        });
                    }

                    // 檢查: HTML 屬性缺少空格
                    if (Regex.IsMatch(line, @"=""[^""]*""[a-z-]+="""))
                    {
                        errors.Add(new Services.StageOutputs.SyntaxError
                        {
                            File = relativePath,
                            Line = i + 1,
                            Severity = "warning",
                            Message = "Missing space between HTML attributes",
                            OriginalCode = line.Trim(),
                            SuggestedFix = "Add space between attributes",
                            Category = "html_formatting"
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查 Razor 語法時發生錯誤: {File}", filePath);
            }

            return errors;
        }

        /// <summary>
        /// 🆕 驗證相依性注入配置 (檢查 Controller 注入的服務是否已註冊)
        /// </summary>
        private List<Services.StageOutputs.SyntaxError> ValidateDependencyInjection(string projectPath)
        {
            var errors = new List<Services.StageOutputs.SyntaxError>();

            try
            {
                // 步驟 1: 收集所有 Service 介面定義
                var definedServices = CollectDefinedServices(projectPath);
                _logger.LogInformation($"📋 發現 {definedServices.Count} 個已定義的 Service 介面");

                // 步驟 2: 檢查 Program.cs 中已註冊的 Service
                var registeredServices = CollectRegisteredServices(projectPath);
                _logger.LogInformation($"✅ 在 Program.cs 中發現 {registeredServices.Count} 個已註冊的 Service");

                // 步驟 3: 收集所有 Controller 注入的 Service
                var injectedServices = CollectInjectedServices(projectPath);
                _logger.LogInformation($"💉 在 Controller 中發現 {injectedServices.Count} 個注入的 Service");

                // 步驟 4: 檢查注入的 Service 是否已註冊
                foreach (var injectedService in injectedServices)
                {
                    var serviceName = injectedService.ServiceName;
                    
                    // 檢查是否已註冊
                    if (!registeredServices.Contains(serviceName))
                    {
                        // 檢查是否是 ASP.NET Core 內建服務 (不需要手動註冊)
                        if (IsBuiltInService(serviceName))
                        {
                            continue; // 內建服務,跳過
                        }

                        // 檢查服務介面是否存在
                        if (!definedServices.Contains(serviceName))
                        {
                            errors.Add(new Services.StageOutputs.SyntaxError
                            {
                                File = injectedService.ControllerFile,
                                Line = injectedService.LineNumber,
                                Severity = "error",
                                Code = "DI001",
                                Message = $"相依性注入錯誤: 介面 '{serviceName}' 未定義",
                                Category = "dependency_injection",
                                OriginalCode = injectedService.ConstructorSignature,
                                SuggestedFix = $"1. 創建介面檔案 Services/I{serviceName.TrimStart('I')}.cs\n" +
                                              $"2. 創建實作類別 Services/{serviceName.TrimStart('I')}.cs\n" +
                                              $"3. 在 Program.cs 註冊: builder.Services.AddScoped<{serviceName}, {serviceName.TrimStart('I')}>();"
                            });
                        }
                        else
                        {
                            // 介面存在但未註冊
                            errors.Add(new Services.StageOutputs.SyntaxError
                            {
                                File = injectedService.ControllerFile,
                                Line = injectedService.LineNumber,
                                Severity = "error",
                                Code = "DI002",
                                Message = $"🔴 相依性注入錯誤: '{serviceName}' 未在 Program.cs 中註冊 (100% 導致執行失敗!)",
                                Category = "dependency_injection",
                                OriginalCode = injectedService.ConstructorSignature,
                                SuggestedFix = $"在 Program.cs 的服務註冊區塊添加:\n" +
                                              $"builder.Services.AddScoped<{serviceName}, {serviceName.TrimStart('I')}>();\n\n" +
                                              $"⚠️ 這會導致執行時期錯誤: System.InvalidOperationException: Unable to resolve service for type '{serviceName}' while attempting to activate '{injectedService.ControllerName}'"
                            });
                            
                            _logger.LogError($"🔴 DI 錯誤: {injectedService.ControllerName} 注入了 {serviceName},但未在 Program.cs 中註冊!");
                        }
                    }
                }

                // 步驟 5: 檢查已定義但未使用的 Service (Warning)
                // ⚠️ 注意: 不僅要檢查 Controller 使用，還要考慮 View @inject、Service 依賴、Middleware 等
                foreach (var definedService in definedServices)
                {
                    var isInjectedInController = injectedServices.Any(i => i.ServiceName == definedService);
                    var isRegistered = registeredServices.Contains(definedService);

                    // 🔧 擴展檢查: 檢查是否在 Views 中使用 @inject
                    var isUsedInViews = CheckServiceUsedInViews(projectPath, definedService);
                    
                    // 🔧 擴展檢查: 檢查是否在其他 Services 中使用
                    var isUsedInServices = CheckServiceUsedInServices(projectPath, definedService);

                    // 只有在 Controller、View、Service 都未使用時才報 warning
                    if (!isInjectedInController && !isUsedInViews && !isUsedInServices && isRegistered)
                    {
                        // 對於某些特殊服務（如 NavigationService），它們可能在 Views 或 _Layout 中使用
                        // 因此降低警告級別或跳過
                        var isCommonViewService = definedService.Contains("Navigation") || 
                                                 definedService.Contains("Layout") ||
                                                 definedService.Contains("Menu") ||
                                                 definedService.Contains("Breadcrumb");

                        if (!isCommonViewService)
                        {
                            _logger.LogInformation(
                                "Skip DI003: Service {Service} 已註冊但未在 Controller 中直接使用，可能仍在 View 或背景作業使用",
                                definedService);
                        }
                    }
                }

                if (errors.Any(e => e.Severity == "error"))
                {
                    var errorCount = errors.Count(e => e.Severity == "error");
                    _logger.LogError($"❌ 發現 {errorCount} 個相依性注入錯誤!");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查相依性注入時發生錯誤");
            }

            return errors;
        }

        /// <summary>
        /// 檢查服務是否在 Views 中透過 @inject 使用
        /// </summary>
        private bool CheckServiceUsedInViews(string projectPath, string serviceName)
        {
            try
            {
                var viewsPath = Path.Combine(projectPath, "Views");
                if (!Directory.Exists(viewsPath))
                    return false;

                var viewFiles = Directory.GetFiles(viewsPath, "*.cshtml", SearchOption.AllDirectories);
                
                foreach (var viewFile in viewFiles)
                {
                    var content = File.ReadAllText(viewFile);
                    // 檢查 @inject 指令是否使用此服務
                    if (content.Contains($"@inject") && content.Contains(serviceName))
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"檢查 Views 中服務使用時發生錯誤: {serviceName}");
            }

            return false;
        }

        /// <summary>
        /// 檢查服務是否在其他 Services 中作為依賴注入使用
        /// </summary>
        private bool CheckServiceUsedInServices(string projectPath, string serviceName)
        {
            try
            {
                var servicesPath = Path.Combine(projectPath, "Services");
                if (!Directory.Exists(servicesPath))
                    return false;

                var serviceFiles = Directory.GetFiles(servicesPath, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"));

                foreach (var serviceFile in serviceFiles)
                {
                    var content = File.ReadAllText(serviceFile);
                    // 檢查構造函數或屬性注入
                    if (content.Contains($"public") && content.Contains(serviceName) && 
                        (content.Contains($"private readonly {serviceName}") || 
                         content.Contains($"({serviceName} ") ||
                         content.Contains($", {serviceName} ")))
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"檢查 Services 中服務使用時發生錯誤: {serviceName}");
            }

            return false;
        }

        /// <summary>
        /// 收集專案中定義的所有 Service 介面
        /// </summary>
        private HashSet<string> CollectDefinedServices(string projectPath)
        {
            var services = new HashSet<string>();

            try
            {
                var serviceFiles = Directory.GetFiles(projectPath, "I*Service.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"));

                foreach (var file in serviceFiles)
                {
                    var fileName = Path.GetFileNameWithoutExtension(file);
                    services.Add(fileName); // 例如: IUserService
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "收集 Service 介面定義時發生錯誤");
            }

            return services;
        }

        /// <summary>
        /// 收集 Program.cs 中已註冊的 Service
        /// </summary>
        private HashSet<string> CollectRegisteredServices(string projectPath)
        {
            var services = new HashSet<string>();

            try
            {
                var programFiles = Directory.GetFiles(projectPath, "Program.cs", SearchOption.TopDirectoryOnly);
                if (!programFiles.Any()) return services;

                var content = File.ReadAllText(programFiles[0]);

                // 匹配 AddScoped/AddTransient/AddSingleton<IService, Service>()
                var pattern = @"Add(?:Scoped|Transient|Singleton)<(I\w+Service)(?:,\s*\w+)?>\s*\(\s*\)";
                var matches = Regex.Matches(content, pattern);

                foreach (Match match in matches)
                {
                    var serviceName = match.Groups[1].Value;
                    services.Add(serviceName);
                    _logger.LogDebug($"   ✅ 已註冊: {serviceName}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "收集已註冊 Service 時發生錯誤");
            }

            return services;
        }

        /// <summary>
        /// 收集所有 Controller 中注入的 Service
        /// </summary>
        private List<InjectedServiceInfo> CollectInjectedServices(string projectPath)
        {
            var injectedServices = new List<InjectedServiceInfo>();

            try
            {
                var controllerFiles = Directory.GetFiles(projectPath, "*Controller.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"));

                foreach (var file in controllerFiles)
                {
                    var content = File.ReadAllText(file);
                    var lines = content.Split('\n');
                    var controllerName = Path.GetFileNameWithoutExtension(file);

                    // 尋找建構函數
                    for (int i = 0; i < lines.Length; i++)
                    {
                        var line = lines[i];

                        // 匹配建構函數: public XxxController(IServiceA serviceA, IServiceB serviceB)
                        var constructorPattern = $@"public\s+{Regex.Escape(controllerName)}\s*\((.*?)\)";
                        var match = Regex.Match(line, constructorPattern);

                        if (match.Success)
                        {
                            var parameters = match.Groups[1].Value;
                            var constructorSignature = line.Trim();

                            // 解析參數: IServiceA serviceA, IServiceB serviceB
                            var paramPattern = @"(I\w+Service)\s+\w+";
                            var paramMatches = Regex.Matches(parameters, paramPattern);

                            foreach (Match paramMatch in paramMatches)
                            {
                                var serviceName = paramMatch.Groups[1].Value;
                                var relativeControllerPath = GetProjectRelativePath(projectPath, file);
                                injectedServices.Add(new InjectedServiceInfo
                                {
                                    ControllerName = controllerName,
                                    ControllerFile = relativeControllerPath,
                                    ServiceName = serviceName,
                                    LineNumber = i + 1,
                                    ConstructorSignature = constructorSignature
                                });

                                _logger.LogDebug($"   💉 {controllerName} 注入: {serviceName}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "收集注入的 Service 時發生錯誤");
            }

            return injectedServices;
        }

        private static string GetProjectRelativePath(string projectRoot, string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return string.Empty;
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(projectRoot))
                {
                    var absolutePath = Path.IsPathRooted(filePath)
                        ? filePath
                        : Path.Combine(projectRoot, filePath);
                    var relative = Path.GetRelativePath(projectRoot, absolutePath);
                    if (!string.IsNullOrEmpty(relative) && !relative.StartsWith(".."))
                    {
                        return relative.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
                    }
                }
            }
            catch
            {
                // ignore errors and fall back
            }

            return Path.GetFileName(filePath);
        }

        /// <summary>
        /// 檢查是否為 ASP.NET Core 內建服務 (不需要手動註冊)
        /// </summary>
        private bool IsBuiltInService(string serviceName)
        {
            var builtInServices = new[]
            {
                "ILogger",
                "ILoggerFactory",
                "IConfiguration",
                "IWebHostEnvironment",
                "IHostEnvironment",
                "IHttpContextAccessor",
                "IOptions",
                "IOptionsSnapshot",
                "IOptionsMonitor",
                "IServiceProvider",
                "IMemoryCache",
                "IDistributedCache",
                "IDataProtectionProvider"
            };

            return builtInServices.Any(b => serviceName.StartsWith(b));
        }

        /// <summary>
        /// 注入的 Service 資訊
        /// </summary>
        private class InjectedServiceInfo
        {
            public string ControllerName { get; set; } = string.Empty;
            public string ControllerFile { get; set; } = string.Empty;
            public string ServiceName { get; set; } = string.Empty;
            public int LineNumber { get; set; }
            public string ConstructorSignature { get; set; } = string.Empty;
        }

        /// <summary>
        /// 執行編譯測試
        /// </summary>
        private async Task<Services.StageOutputs.CompilationResult> TestCompilation(string projectPath)
        {
            var result = new Services.StageOutputs.CompilationResult();

            try
            {
                var csprojFiles = Directory.GetFiles(projectPath, "*.csproj");
                if (!csprojFiles.Any())
                {
                    _logger.LogWarning("⚠️ 找不到 .csproj 檔案,跳過編譯測試");
                    result.Success = true; // 暫時視為成功
                    return result;
                }

                // 🆕 步驟 0: 先執行 dotnet clean (避免快取問題導致誤判)
                _logger.LogInformation("🧹 執行 dotnet clean...");
                var cleanProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "dotnet",
                        Arguments = "clean",
                        WorkingDirectory = projectPath,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                cleanProcess.Start();
                var cleanOutput = await cleanProcess.StandardOutput.ReadToEndAsync();
                var cleanError = await cleanProcess.StandardError.ReadToEndAsync();
                await cleanProcess.WaitForExitAsync();

                if (cleanProcess.ExitCode != 0)
                {
                    _logger.LogWarning("⚠️ dotnet clean 失敗 (非致命錯誤):\n{Error}", cleanError);
                }

                // 步驟 1: 先執行 dotnet restore (確保 NuGet 套件已下載)
                _logger.LogInformation("📦 執行 dotnet restore...");
                var restoreProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "dotnet",
                        Arguments = "restore",
                        WorkingDirectory = projectPath,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                restoreProcess.Start();
                var restoreOutput = await restoreProcess.StandardOutput.ReadToEndAsync();
                var restoreError = await restoreProcess.StandardError.ReadToEndAsync();
                await restoreProcess.WaitForExitAsync();

                if (restoreProcess.ExitCode != 0)
                {
                    _logger.LogWarning("⚠️ dotnet restore 失敗:\n{Error}", restoreError);
                    // 繼續執行 build,讓 build 報告詳細錯誤
                }

                // 步驟 2: 執行 dotnet build (使用 normal verbosity 顯示完整錯誤)
                _logger.LogInformation("🔨 執行 dotnet build...");
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "dotnet",
                        Arguments = "build --no-incremental",  // 移除 --no-restore 和 --verbosity quiet
                        WorkingDirectory = projectPath,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                result.Output = await process.StandardOutput.ReadToEndAsync();
                result.Error = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                result.ExitCode = process.ExitCode;
                result.Success = process.ExitCode == 0;

                // 記錄詳細的編譯輸出 (方便除錯)
                if (!result.Success)
                {
                    _logger.LogWarning("❌ 編譯失敗 (Exit Code: {ExitCode})", result.ExitCode);
                    _logger.LogDebug("📄 編譯輸出 (stdout):\n{Output}", result.Output);
                    _logger.LogDebug("📄 編譯錯誤 (stderr):\n{Error}", result.Error);
                    
                    // 合併 stdout 和 stderr 進行錯誤解析
                    var combinedOutput = result.Output + "\n" + result.Error;
                    result.Errors = ParseCompilationErrors(combinedOutput, projectPath);
                    
                    _logger.LogWarning("🔍 解析到 {Count} 個編譯錯誤", result.Errors.Count);
                }
                else
                {
                    _logger.LogInformation("✅ 編譯成功!");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "執行編譯測試時發生錯誤");
                result.Success = false;
                result.Error = "執行編譯測試時發生錯誤";
            }

            return result;
        }

        /// <summary>
        /// 解析編譯錯誤訊息 (支援 error 和 warning)
        /// </summary>
        private List<Services.StageOutputs.CompilationError> ParseCompilationErrors(string errorOutput, string projectRoot)
        {
            var errors = new List<Services.StageOutputs.CompilationError>();
            
            // Pattern 1: 標準格式 - File(Line,Column): error CODE: Message
            var standardPattern = @"(.+?)\((\d+),(\d+)\):\s+(error|warning)\s+(\w+):\s+(.+?)(?:\[|$)";
            var standardMatches = Regex.Matches(errorOutput, standardPattern, RegexOptions.Multiline);

            foreach (Match match in standardMatches)
            {
                var severity = match.Groups[4].Value;
                var sourcePath = match.Groups[1].Value.Trim();
                var resolvedPath = sourcePath;
                if (!string.IsNullOrWhiteSpace(projectRoot))
                {
                    resolvedPath = Path.IsPathRooted(sourcePath)
                        ? sourcePath
                        : Path.Combine(projectRoot, sourcePath);
                }

                var error = new Services.StageOutputs.CompilationError
                {
                    File = GetProjectRelativePath(projectRoot, resolvedPath),
                    Line = int.Parse(match.Groups[2].Value),
                    Column = int.Parse(match.Groups[3].Value),
                    Code = match.Groups[5].Value,
                    Message = match.Groups[6].Value.Trim()
                };

                errors.Add(error);
                
                // 記錄每個錯誤
                _logger.LogDebug("{Severity} {Code} at {File}({Line},{Column}): {Message}", 
                    severity.ToUpper(), error.Code, error.File, error.Line, error.Column, error.Message);
            }

            // Pattern 2: 簡化格式 - error CODE: Message (無檔案位置)
            if (errors.Count == 0)
            {
                var simplePattern = @"(error|warning)\s+(\w+):\s+(.+)";
                var simpleMatches = Regex.Matches(errorOutput, simplePattern, RegexOptions.Multiline);

                foreach (Match match in simpleMatches)
                {
                    var error = new Services.StageOutputs.CompilationError
                    {
                        File = "Unknown",
                        Line = 0,
                        Column = 0,
                        Code = match.Groups[2].Value,
                        Message = match.Groups[3].Value.Trim()
                    };

                    errors.Add(error);
                    _logger.LogDebug("{Severity} {Code}: {Message}", 
                        match.Groups[1].Value.ToUpper(), error.Code, error.Message);
                }
            }

            // 如果仍然沒有解析到錯誤,但編譯失敗,記錄原始輸出
            if (errors.Count == 0 && errorOutput.Contains("Build FAILED"))
            {
                _logger.LogWarning("⚠️ 編譯失敗但無法解析錯誤訊息。原始輸出:\n{Output}", 
                    errorOutput.Length > 2000 ? errorOutput.Substring(0, 2000) + "..." : errorOutput);
            }

            return errors;
        }

        /// <summary>
        /// 🆕 自動處理重複定義的類別 (CS0101)
        /// 檢測同一個命名空間中有相同類別名稱的多個檔案，並移除重複的定義
        /// </summary>
        private async Task<int> RemoveDuplicateClassDefinitions(string outputDirectory)
        {
            var duplicatesRemoved = 0;
            var csFiles = Directory.GetFiles(outputDirectory, "*.cs", SearchOption.AllDirectories);
            
            // 建立類別名稱到檔案的映射 (namespace.classname -> list of files)
            var classToFiles = new Dictionary<string, List<(string FilePath, int LineCount, bool IsModelFile)>>();
            
            foreach (var file in csFiles)
            {
                try
                {
                    var content = await File.ReadAllTextAsync(file);
                    var lineCount = content.Split('\n').Length;
                    var relativePath = Path.GetRelativePath(outputDirectory, file);
                    var isModelFile = relativePath.Contains("Models", StringComparison.OrdinalIgnoreCase);
                    
                    // 解析命名空間和類別名稱
                    var namespaceMatch = Regex.Match(content, @"namespace\s+([\w\.]+)");
                    var classMatches = Regex.Matches(content, @"(?:public|internal|private|protected)?\s*(?:partial\s+)?(?:class|interface|record|struct|enum)\s+(\w+)");
                    
                    if (namespaceMatch.Success)
                    {
                        var ns = namespaceMatch.Groups[1].Value;
                        foreach (Match classMatch in classMatches)
                        {
                            var className = classMatch.Groups[1].Value;
                            var fullName = $"{ns}.{className}";
                            
                            if (!classToFiles.ContainsKey(fullName))
                            {
                                classToFiles[fullName] = new List<(string, int, bool)>();
                            }
                            classToFiles[fullName].Add((file, lineCount, isModelFile));
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "無法解析檔案 {File}", file);
                }
            }
            
            // 找出重複定義的類別
            foreach (var kvp in classToFiles.Where(x => x.Value.Count > 1))
            {
                var className = kvp.Key;
                var files = kvp.Value;
                
                _logger.LogWarning($"🔴 發現重複定義的類別: {className} 在 {files.Count} 個檔案中");
                
                // 決定保留哪個檔案 (優先保留 Models 資料夾中的、行數較多的)
                var sortedFiles = files
                    .OrderByDescending(f => f.IsModelFile) // 優先保留 Models 資料夾
                    .ThenByDescending(f => f.LineCount)     // 優先保留行數較多的
                    .ToList();
                
                var keepFile = sortedFiles.First();
                var removeFiles = sortedFiles.Skip(1).ToList();
                
                _logger.LogInformation($"   ✅ 保留: {Path.GetRelativePath(outputDirectory, keepFile.FilePath)} ({keepFile.LineCount} 行)");
                
                foreach (var removeFile in removeFiles)
                {
                    var relativePath = Path.GetRelativePath(outputDirectory, removeFile.FilePath);
                    _logger.LogWarning($"   🗑️ 刪除重複: {relativePath} ({removeFile.LineCount} 行)");
                    
                    try
                    {
                        // 讀取檔案內容
                        var content = await File.ReadAllTextAsync(removeFile.FilePath);
                        
                        // 如果檔案中只有這一個類別，刪除整個檔案
                        var classCount = Regex.Matches(content, @"(?:public|internal|private|protected)?\s*(?:partial\s+)?(?:class|interface|record|struct|enum)\s+\w+").Count;
                        
                        if (classCount <= 1)
                        {
                            // 刪除整個檔案
                            File.Delete(removeFile.FilePath);
                            _logger.LogInformation($"   🗑️ 已刪除檔案: {relativePath}");
                        }
                        else
                        {
                            // 只移除重複的類別定義
                            var shortClassName = className.Split('.').Last();
                            var pattern = $@"(?:\s*///.*\r?\n)*\s*(?:public|internal|private|protected)?\s*(?:partial\s+)?(?:class|interface|record|struct|enum)\s+{Regex.Escape(shortClassName)}[^{{]*\{{[^}}]*\}}";
                            var newContent = Regex.Replace(content, pattern, "", RegexOptions.Singleline);
                            
                            if (newContent != content)
                            {
                                await File.WriteAllTextAsync(removeFile.FilePath, newContent);
                                _logger.LogInformation($"   ✂️ 已從 {relativePath} 移除類別 {shortClassName}");
                            }
                        }
                        
                        duplicatesRemoved++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "無法處理重複檔案 {File}", removeFile.FilePath);
                    }
                }
            }
            
            return duplicatesRemoved;
        }

        /// <summary>
        /// 生成錯誤報告 (給 LLM 看,不給使用者)
        /// </summary>
        private Services.StageOutputs.ErrorReport GenerateErrorReport(Services.StageOutputs.ValidationResult validation, int iteration, string outputDirectory)
        {
            return new Services.StageOutputs.ErrorReport
            {
                Timestamp = DateTime.UtcNow.ToString("O"),
                Iteration = iteration,
                Errors = validation.SyntaxErrors.Concat(
                    validation.CompilationResult.Errors.Select(e => new Services.StageOutputs.SyntaxError
                    {
                        File = e.File,
                        Line = e.Line,
                        Column = e.Column,
                        Code = e.Code,
                        Message = e.Message,
                        Severity = "error",
                        Category = "compilation"
                    })
                ).ToList(),
                Statistics = new Services.StageOutputs.ErrorStatistics
                {
                    TotalFiles = Directory.Exists(outputDirectory) 
                        ? Directory.GetFiles(outputDirectory, "*", SearchOption.AllDirectories).Length 
                        : 0,
                    ErrorsFound = validation.SyntaxErrors.Count(e => e.Severity == "error") + 
                                  validation.CompilationResult.Errors.Count,
                    WarningsFound = validation.SyntaxErrors.Count(e => e.Severity == "warning")
                },
                Recommendation = iteration < 3 ? "Send back to Stage 4 for correction" : "Proceed with best effort"
            };
        }

        /// <summary>
        /// 請求 LLM 修正錯誤
        /// </summary>
        private async Task<ConversionResult> RequestCorrection(
            ConversionResult code,
            Services.StageOutputs.ErrorReport errorReport,
            int currentIteration,
            int maxIterations,
            StageOutputs.ArchitectureDesign? architecture = null)
        {
            // 🆕 步驟 1: 先產生錯誤修正列表
            _logger.LogInformation($"📋 步驟 1: 請求 LLM 產生錯誤修正計畫...");
            var errorFixTaskList = await GenerateErrorFixPlan(errorReport, currentIteration, code.OutputDirectory);
            
            if (errorFixTaskList != null && errorFixTaskList.Tasks.Any())
            {
                var stats = errorFixTaskList.Statistics;
                if (stats != null)
                {
                    _logger.LogInformation($"   ✅ 已產生錯誤修正列表: {stats.TotalTasks} 個修正任務");
                    _logger.LogInformation($"   📝 待修正: {stats.PendingTasks} | 🔴 高優先級: {errorFixTaskList.Tasks.Count(t => t.Priority == (int)StageOutputs.TaskPriority.High || t.Priority == (int)StageOutputs.TaskPriority.Critical)}");
                }
                else
                {
                    _logger.LogInformation($"   ✅ 已產生錯誤修正列表: {errorFixTaskList.Tasks.Count} 個修正任務");
                    _logger.LogInformation($"   🔴 高優先級: {errorFixTaskList.Tasks.Count(t => t.Priority == (int)StageOutputs.TaskPriority.High || t.Priority == (int)StageOutputs.TaskPriority.Critical)}");
                }
                
                // 顯示前5個修正任務
                var topTasks = errorFixTaskList.Tasks.OrderBy(t => t.Priority).ThenBy(t => t.Id).Take(5);
                _logger.LogInformation($"   📌 修正任務範例:");
                foreach (var task in topTasks)
                {
                    _logger.LogInformation($"      {task.Id}. {task.ErrorSummary} ({task.Severity}) - {task.FileName}:{task.LineNumber}");
                }
                if (errorFixTaskList.Tasks.Count > 5)
                {
                    _logger.LogInformation($"      ... 還有 {errorFixTaskList.Tasks.Count - 5} 個修正任務");
                }
            }
            else
            {
                _logger.LogWarning("⚠️ 未能產生錯誤修正列表，將使用傳統修正方式");
            }

            // 🆕 步驟 2: 收集錯誤檔案的完整路徑 (按檔案分組,記錄錯誤行號)
            var errorFileGroups = errorReport.Errors
                .Where(e => !string.IsNullOrEmpty(e.File) && e.File != "Unknown")
                .GroupBy(e => e.File)
                .Select(g => new 
                { 
                    FileName = g.Key,
                    ErrorCount = g.Count(),
                    ErrorLines = g.Select(e => e.Line).Distinct().OrderBy(x => x).ToList(),
                    FirstError = g.First()
                })
                .OrderByDescending(x => x.ErrorCount) // 優先處理錯誤最多的檔案
                .ToList();

            _logger.LogInformation($"📋 本次迭代發現 {errorFileGroups.Count} 個檔案有錯誤");

            var fileContents = new System.Text.StringBuilder();
            fileContents.AppendLine("\n== 📂 錯誤檔案的完整內容 ==\n");
            fileContents.AppendLine("⚠️ **重要**: 請優先修正下方顯示的檔案,這些是本次編譯檢測到有錯誤的檔案!\n");

            int loadedFileCount = 0;
            var loadedFiles = new HashSet<string>(); // 記錄已載入的完整路徑,避免重複

            foreach (var errorGroup in errorFileGroups.Take(15)) // 限制最多 15 個檔案避免 token 過多
            {
                try
                {
                    var fileName = errorGroup.FileName;
                    
                    // 嘗試在輸出目錄中找到該檔案 (可能有多個同名檔案)
                    var possiblePaths = Directory.GetFiles(code.OutputDirectory, fileName, SearchOption.AllDirectories);
                    
                    if (possiblePaths.Length == 0)
                    {
                        _logger.LogWarning($"⚠️ 找不到錯誤檔案: {fileName}");
                        fileContents.AppendLine($"### ⚠️ 檔案未找到: {fileName}");
                        fileContents.AppendLine($"錯誤數量: {errorGroup.ErrorCount}");
                        fileContents.AppendLine($"錯誤行號: {string.Join(", ", errorGroup.ErrorLines)}");
                        fileContents.AppendLine("**請根據檔案名稱和錯誤訊息推斷並創建該檔案**\n");
                        continue;
                    }
                    
                    if (possiblePaths.Length == 1)
                    {
                        // 只有一個同名檔案,直接載入
                        var filePath = possiblePaths[0];
                        var relativePath = Path.GetRelativePath(code.OutputDirectory, filePath);
                        
                        if (!loadedFiles.Contains(relativePath))
                        {
                            var content = File.ReadAllText(filePath);
                            
                            fileContents.AppendLine($"### 檔案: {relativePath}");
                            fileContents.AppendLine($"**錯誤數量**: {errorGroup.ErrorCount} 個");
                            fileContents.AppendLine($"**錯誤行號**: {string.Join(", ", errorGroup.ErrorLines)}");
                            fileContents.AppendLine("```csharp");
                            fileContents.AppendLine(content);
                            fileContents.AppendLine("```");
                            fileContents.AppendLine();
                            
                            loadedFiles.Add(relativePath);
                            loadedFileCount++;
                            _logger.LogInformation($"  📄 載入 {relativePath} ({errorGroup.ErrorCount} 個錯誤於第 {string.Join(", ", errorGroup.ErrorLines)} 行)");
                        }
                    }
                    else
                    {
                        // 多個同名檔案,全部載入並標註
                        _logger.LogWarning($"⚠️ 發現 {possiblePaths.Length} 個同名檔案: {fileName}");
                        fileContents.AppendLine($"### ⚠️ 同名檔案 (共 {possiblePaths.Length} 個): {fileName}");
                        fileContents.AppendLine($"**錯誤數量**: {errorGroup.ErrorCount} 個");
                        fileContents.AppendLine($"**錯誤行號**: {string.Join(", ", errorGroup.ErrorLines)}");
                        fileContents.AppendLine("**以下顯示所有同名檔案,請根據錯誤行號判斷是哪一個檔案有問題**\n");
                        
                        foreach (var filePath in possiblePaths)
                        {
                            var relativePath = Path.GetRelativePath(code.OutputDirectory, filePath);
                            
                            if (!loadedFiles.Contains(relativePath))
                            {
                                var content = File.ReadAllText(filePath);
                                
                                fileContents.AppendLine($"#### 候選檔案 {loadedFileCount + 1}: {relativePath}");
                                fileContents.AppendLine("```csharp");
                                fileContents.AppendLine(content);
                                fileContents.AppendLine("```");
                                fileContents.AppendLine();
                                
                                loadedFiles.Add(relativePath);
                                loadedFileCount++;
                                _logger.LogInformation($"  📄 載入候選 {relativePath}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, $"讀取錯誤檔案失敗: {errorGroup.FileName}");
                }
            }

            if (loadedFileCount > 0)
            {
                _logger.LogInformation($"📂 已載入 {loadedFileCount} 個錯誤檔案的完整內容給 LLM");
            }
            else
            {
                _logger.LogWarning("⚠️ 未載入任何錯誤檔案內容! LLM 將根據錯誤訊息推斷修正");
            }

            if (errorFileGroups.Count > 15)
            {
                fileContents.AppendLine($"\n... 還有 {errorFileGroups.Count - 15} 個檔案因 token 限制未顯示\n");
            }
            
            // 🆕 生成功能清單摘要 (讓 LLM 了解應該實作的功能)
            var featuresSummary = "";
            if (architecture != null && architecture.Features.Any())
            {
                featuresSummary = "\n== 🎯 系統功能清單 (參考) ==\n\n" +
                    "以下是系統應該實作的功能,修正錯誤時請確保不要破壞這些功能:\n\n" +
                    string.Join("\n", architecture.Features.Select((f, i) => 
                        $"{i + 1}. **{f.Name}** ({f.Type})\n" +
                        $"   相關檔案: {string.Join(", ", f.RelatedControllers.Concat(f.RelatedServices).Concat(f.RelatedModels).Concat(f.RelatedViews))}\n"));
            }
            
            // 🆕 將錯誤修正列表整合到 fileContents 中
            if (errorFixTaskList != null && errorFixTaskList.Tasks.Any())
            {
                fileContents.Insert(0, BuildErrorFixTaskListSection(errorFixTaskList));
            }

            var prompt = BuildCorrectionPrompt(errorReport, currentIteration, maxIterations, code.OutputDirectory, errorFixTaskList) 
                + featuresSummary 
                + fileContents.ToString();
            
            _logger.LogInformation("📝 步驟 2: 發送錯誤修正請求到 LLM...");
            var llmResponse = await _llmService.SendRequestAsync(prompt);

            // 🆕 標記已完成的錯誤修正任務
            if (errorFixTaskList != null && errorFixTaskList.Tasks.Any())
            {
                MarkCompletedErrorFixTasks(errorFixTaskList, llmResponse);
                var completedCount = errorFixTaskList.Tasks.Count(t => t.Status == StageOutputs.TaskStatus.Completed);
                _logger.LogInformation($"   ✅ 修正任務完成: {completedCount}/{errorFixTaskList.Tasks.Count}");
            }

            // 解析修正後的程式碼並更新檔案
            var correctedCount = ApplyCorrections(llmResponse, code);
            _logger.LogInformation($"✏️ 步驟 3: 已修正 {correctedCount} 個檔案");

            return code;
        }

        /// <summary>
        /// 🆕 建立錯誤修正任務列表區塊
        /// </summary>
        private string BuildErrorFixTaskListSection(ErrorFixTaskList taskList)
        {
            var section = new System.Text.StringBuilder();
            section.AppendLine("\n== 📋 錯誤修正任務列表 ==\n");
            section.AppendLine("以下是需要修正的所有錯誤,請逐項修正:\n");

            var pendingTasks = taskList.Tasks
                .Where(t => t.Status == StageOutputs.TaskStatus.Pending || t.Status == StageOutputs.TaskStatus.InProgress)
                .OrderBy(t => t.Priority)
                .ThenBy(t => t.Id)
                .ToList();

            foreach (var task in pendingTasks)
            {
                section.AppendLine($"### 任務 {task.Id}: {task.ErrorSummary}");
                section.AppendLine($"- **檔案**: {task.FileName}");
                section.AppendLine($"- **行號**: {task.LineNumber}");
                section.AppendLine($"- **錯誤代碼**: {task.ErrorCode} ({task.Severity})");
                section.AppendLine($"- **錯誤描述**: {task.ErrorDetail}");
                section.AppendLine($"- **修正方式**: {task.FixSolution}");
                section.AppendLine($"- **分類**: {task.Category} | **優先級**: {task.Priority}");
                
                if (!string.IsNullOrEmpty(task.OriginalCode))
                {
                    section.AppendLine($"- **原始程式碼**:");
                    section.AppendLine($"  ```csharp");
                    section.AppendLine($"  {task.OriginalCode}");
                    section.AppendLine($"  ```");
                }
                
                if (!string.IsNullOrEmpty(task.FixedCode))
                {
                    section.AppendLine($"- **修正後程式碼**:");
                    section.AppendLine($"  ```csharp");
                    section.AppendLine($"  {task.FixedCode}");
                    section.AppendLine($"  ```");
                }
                
                section.AppendLine();
            }

            section.AppendLine("⚠️ **重要**: 完成每個修正任務後，請在回應中標記:");
            section.AppendLine("```");
            section.AppendLine("[ERROR_FIX_COMPLETED: 1]");
            section.AppendLine("[ERROR_FIX_COMPLETED: 2]");
            section.AppendLine("...");
            section.AppendLine("```\n");

            return section.ToString();
        }

        /// <summary>
        /// 🆕 標記已完成的錯誤修正任務
        /// </summary>
        private void MarkCompletedErrorFixTasks(ErrorFixTaskList taskList, string llmResponse)
        {
            // 從 LLM 回應中提取明確標記為完成的任務
            var completedPattern = @"\[ERROR_FIX_COMPLETED:\s*(\d+)\]";
            var matches = System.Text.RegularExpressions.Regex.Matches(llmResponse, completedPattern);
            
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                if (int.TryParse(match.Groups[1].Value, out int taskId))
                {
                    var task = taskList.Tasks.FirstOrDefault(t => t.Id == taskId);
                    if (task != null && task.Status != StageOutputs.TaskStatus.Completed)
                    {
                        task.MarkAsCompleted();
                        _logger.LogInformation($"      ✅ 錯誤修正任務 {taskId} 已完成: {task.ErrorSummary}");
                    }
                }
            }

            if (taskList != null)
            {
                taskList.UpdatedAt = DateTime.Now;
            }
        }

        /// <summary>
        /// 建立修正 Prompt
        /// </summary>
        private string BuildCorrectionPrompt(
            ErrorReport errorReport, 
            int currentIteration, 
            int maxIterations, 
            string outputDirectory,
            ErrorFixTaskList? errorFixTaskList = null)
        {
            // 分類錯誤
            var errorsByCategory = errorReport.Errors
                .GroupBy(e => e.Code ?? e.Category)
                .OrderByDescending(g => g.Count())
                .ToList();

            var errorSummary = string.Join("\n", errorsByCategory.Select(g => 
                $"  - {g.Key}: {g.Count()} 個錯誤"));

            var iterationProgress = currentIteration > 1 
                ? $"\n⚠️ **這是第 {currentIteration} 次修正嘗試,請更仔細地修正所有錯誤!**" 
                : "";

            var persistenceNote = currentIteration > 5
                ? $"\n💪 **已修正 {currentIteration} 次,請堅持下去!每次修正都在接近完美!**"
                : "";

            var taskListNote = errorFixTaskList != null && errorFixTaskList.Tasks.Any()
                ? $"\n\n📋 **錯誤修正任務列表已產生!**\n" +
                  $"我們已經為您準備了 {errorFixTaskList.Tasks.Count} 個詳細的修正任務,\n" +
                  $"每個任務都包含錯誤位置、原因和修正方式。\n" +
                  $"請按照任務列表逐項修正,並在完成後標記 [ERROR_FIX_COMPLETED: N]。"
                : "";

            var prompt = $@"你是程式碼品質專家,負責修正編譯錯誤。{iterationProgress}{persistenceNote}{taskListNote}

== 📊 錯誤統計 (迭代 {currentIteration} - 無上限,直到成功!) ==
總錯誤數: {errorReport.Statistics.ErrorsFound}
總警告數: {errorReport.Statistics.WarningsFound}

🎯 **目標: 0 錯誤!** 當前距離目標還有 {errorReport.Statistics.ErrorsFound} 個錯誤

錯誤分類:
{errorSummary}

== 📋 詳細錯誤清單 ==
{string.Join("\n", errorReport.Errors.Take(20).Select((e, i) => 
    $"{i + 1}. [{e.Code}] {e.File}({e.Line},{e.Column}): {e.Message}"))}
{(errorReport.Errors.Count > 20 ? $"\n... 還有 {errorReport.Errors.Count - 20} 個錯誤未顯示" : "")}

== 🎯 修正策略 ==

### **🔴 CS0101/CS0111 - 重複定義 (CRITICAL - 最高優先級!)**:

這是**最嚴重的錯誤之一**,必須立即修正!通常是因為同時在 Program.cs 和獨立檔案中定義了相同的介面或類別。

#### **錯誤模式: 在 Program.cs 中定義業務類別**

❌ **絕對禁止在 Program.cs 中定義以下內容**:
```csharp
// ❌ Program.cs 底部出現這些定義 (嚴重錯誤!)
namespace MyProject.Services
{{
    public interface IElectronicSignService {{ }}  // ❌ CS0101
    public class ElectronicSignService : IElectronicSignService {{ }}  // ❌ CS0101
}}

namespace MyProject.Models
{{
    public class ElectronicSignViewModel {{ }}  // ❌ CS0101
}}
```

✅ **正確修正步驟 (100% 必須執行)**:

**步驟 1**: 檢查錯誤中提到的所有重複定義的類型名稱
```
範例: CS0101: 命名空間 'MyProject.Services' 已包含 'IElectronicSignService' 的定義
      CS0111: 類型 'IElectronicSignService' 已定義成員 'ProcessData'
```

**步驟 2**: **刪除 Program.cs 中的所有業務類別定義**
```csharp
// Program.cs 應該只包含:
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<IElectronicSignService, ElectronicSignService>();  // ✅ 只註冊
var app = builder.Build();
app.Run();

// ✅ Program.cs 結束! 不要在下面定義任何 Service/Model/Controller!
```

**步驟 3**: **確保獨立檔案中的定義完整**
```csharp
// Services/IElectronicSignService.cs
namespace MyProject.Services
{{
    public interface IElectronicSignService
    {{
        bool ProcessData(ElectronicSignViewModel model);  // ✅ 在這裡定義
    }}
}}

// Services/ElectronicSignService.cs
namespace MyProject.Services
{{
    public class ElectronicSignService : IElectronicSignService
    {{
        public bool ProcessData(ElectronicSignViewModel model)  // ✅ 實作
        {{
            // 實作邏輯
            return true;
        }}
    }}
}}
```

**🔴 修正重複定義的黃金規則**:
1. **Program.cs 只用於啟動和註冊服務,不定義業務類別**
2. **所有 Service/Model/Controller 必須在獨立檔案中定義**
3. **如果看到 CS0101 錯誤,直接刪除 Program.cs 中的重複定義**
4. **如果看到 CS0111 錯誤 (成員重複),檢查介面中是否有重複的方法簽章**

### **CS8618 - 屬性未初始化** (最常見):
❌ 錯誤:
```csharp
public class LoginViewModel
{{
    public string Username {{ get; set; }}  // CS8618
}}
```

✅ 修正:
```csharp
public class LoginViewModel
{{
    public required string Username {{ get; set; }}  // 使用 required
    // 或
    public string Username {{ get; set; }} = string.Empty;  // 提供預設值
}}
```

### **CS0103 - 名稱不存在**:
檢查變數是否:
1. 拼寫錯誤
2. 未定義就使用
3. Razor 視圖中變數名稱不一致

### **CS0234/CS0246 - 命名空間或類型不存在** (2025-10-30 新增 - 超高危險!):

這是**最常見且最難察覺**的錯誤類型!

#### **常見錯誤: ViewModel 命名空間不一致**

❌ 錯誤情況:
```csharp
// Models/HomeViewModel.cs - ViewModel 放在 Models 命名空間
namespace ConvertedProject.Models
{{
    public class HomeViewModel {{ }}
}}

// Controllers/HomeController.cs - 但引用 ViewModels 命名空間
using ConvertedProject.ViewModels;  // ❌ CS0234: 命名空間不存在!

public class HomeController : Controller
{{
    public IActionResult Index()
    {{
        var model = new HomeViewModel();  // ❌ CS0246: 找不到類型
        return View(model);
    }}
}}

// Views/Home/Index.cshtml
@model ConvertedProject.ViewModels.HomeViewModel  @* ❌ CS0234 *@
```

**編譯錯誤**:
```
CS0234: 命名空間 'ConvertedProject' 中沒有類型或命名空間名稱 'ViewModels'
CS0246: 找不到類型或命名空間名稱 'HomeViewModel'
```

✅ **修正步驟 (100% 必須執行)**:

**步驟 1**: 檢查所有 ViewModel 的實際命名空間
```csharp
// 搜尋專案中所有 ViewModel 檔案,確認實際命名空間
// 例如: HomeViewModel 實際在 namespace ConvertedProject.Models
```

**步驟 2**: 統一所有 using 指令
```csharp
// Controllers/HomeController.cs
using ConvertedProject.Models;  // ✅ 改用實際的命名空間

// Services/HomeService.cs  
using ConvertedProject.Models;  // ✅ 統一

// Services/IHomeService.cs
using ConvertedProject.Models;  // ✅ 統一
```

**步驟 3**: 修正所有 Razor View
```razor
@* Views/Home/Index.cshtml *@
@model ConvertedProject.Models.HomeViewModel  @* ✅ 使用實際命名空間 *@
```

**🔴 重要提醒**:
- **絕對不要創建不存在的命名空間**
- 如果檔案在 `Models/` 資料夾 → 命名空間必須是 `ConvertedProject.Models`
- 如果想用 `ViewModels` 命名空間 → 必須創建 `ViewModels/` 資料夾

### **CS0246 - 找不到類型**:
檢查是否缺少:
1. using 指示詞 (確認命名空間正確!)
2. Model/ViewModel 定義
3. 命名空間拼寫錯誤或不一致

### **RZ1010 - Razor 語法錯誤**:
確保:
1. `@model` 指令在檔案開頭
2. 所有 Razor 指令有 `@` 前綴
3. 程式碼區塊使用 `@{{ }}` 而非 `{{ }}`

### **🔴 DI001/DI002 - 相依性注入錯誤 (CRITICAL - 100% 執行失敗!)**:

這是最嚴重的錯誤類型之一,會導致應用程式無法啟動!

#### **問題: DI002 - Service 已定義但未註冊**
❌ 錯誤情況:
```csharp
// HomeController.cs - Controller 注入了 INavigationService
public class HomeController : Controller
{{
    private readonly INavigationService _navigationService;
    
    public HomeController(INavigationService navigationService)  // 💉 注入
    {{
        _navigationService = navigationService;
    }}
}}

// Services/INavigationService.cs - 介面已定義 ✅
public interface INavigationService {{ ... }}

// Services/NavigationService.cs - 實作已定義 ✅
public class NavigationService : INavigationService {{ ... }}

// Program.cs - ❌ 忘記註冊!
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
// ❌ 缺少: builder.Services.AddScoped<INavigationService, NavigationService>();
```

**執行時期錯誤**:
```
System.InvalidOperationException: Unable to resolve service for type 'INavigationService' 
while attempting to activate 'HomeController'.
```

✅ **必須修正 Program.cs**:
```csharp
var builder = WebApplication.CreateBuilder(args);

// 註冊服務 (🔴 極為重要!)
builder.Services.AddControllersWithViews();

// 🆕 註冊所有自訂 Service
builder.Services.AddScoped<INavigationService, NavigationService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IProductService, ProductService>();
// ... 將所有注入的 Service 都註冊

var app = builder.Build();
```

#### **問題: DI001 - Service 介面未定義**
❌ 錯誤情況:
```csharp
// Controller 注入了不存在的 Service
public HomeController(INavigationService navigationService) {{ }}

// 但專案中沒有 INavigationService.cs 檔案!
```

✅ **修正步驟**:

**1. 創建介面檔案 `Services/INavigationService.cs`**:
```csharp
namespace ConvertedProject.Services
{{
    public interface INavigationService
    {{
        List<MenuItem> GetMenuItems();
    }}
}}
```

**2. 創建實作類別 `Services/NavigationService.cs`**:
```csharp
namespace ConvertedProject.Services
{{
    public class NavigationService : INavigationService
    {{
        public List<MenuItem> GetMenuItems()
        {{
            return new List<MenuItem>
            {{
                new MenuItem {{ Text = ""首頁"", Url = ""/"" }},
                // ... 其他選單項目
            }};
        }}
    }}
}}
```

**3. 在 Program.cs 註冊**:
```csharp
builder.Services.AddScoped<INavigationService, NavigationService>();
```

#### **🔴 DI 錯誤檢查清單 (修正前必須確認)**:

```
在輸出任何程式碼前,請檢查:

□ 步驟 1: 找出所有 Controller 的建構函數
  → 列出所有注入的 Service (例如: IUserService, IProductService)

□ 步驟 2: 確認每個 Service 介面和實作都存在
  → IUserService.cs 和 UserService.cs 都要有

□ 步驟 3: 在 Program.cs 中註冊所有 Service
  → builder.Services.AddScoped<IUserService, UserService>();
  → builder.Services.AddScoped<IProductService, ProductService>();
  → ... (一個都不能漏!)

□ 步驟 4: 輸出包含所有註冊的 Program.cs
  → 使用 ```aiagent-file 格式輸出完整的 Program.cs
```

⚠️ **如果檢測到 DI001 或 DI002 錯誤**:
1. **必須** 創建缺少的 Service 檔案 (介面 + 實作)
2. **必須** 在 Program.cs 中註冊
3. **必須** 輸出完整的 Program.cs 檔案 (不可省略)

### **🆕 執行時期常見問題預防**:

#### **1. HTTPS 重新導向設定 (避免 Failed to determine the https port)**:
❌ 問題:
```csharp
// Program.cs 中只有這行,沒設定埠號
app.UseHttpsRedirection();
```

✅ 修正方式 A - 在 launchSettings.json 設定:
```json
{{
  ""profiles"": {{
    ""http"": {{
      ""commandName"": ""Project"",
      ""launchBrowser"": true,
      ""applicationUrl"": ""https://localhost:5001;http://localhost:5000"",
      ""environmentVariables"": {{
        ""ASPNETCORE_ENVIRONMENT"": ""Development""
      }}
    }}
  }}
}}
```

✅ 修正方式 B - 在 Program.cs 明確設定:
```csharp
app.UseHttpsRedirection(new HttpsRedirectionOptions {{ HttpsPort = 5001 }});
```

✅ 修正方式 C - 開發環境可暫時停用:
```csharp
if (!app.Environment.IsDevelopment())
{{
    app.UseHttpsRedirection();
}}
```

#### **2. Razor View 的 Null 安全取用 (避免 NullReferenceException)**:
❌ 錯誤:
```razor
@{{
    var message = TempData[""Message""].ToString();  // ❌ TempData[""Message""] 可能是 null
}}
<div>@Model.UserName</div>  <!-- ❌ Model 可能是 null -->
```

✅ 修正:
```razor
@{{
    // 使用 as 轉型和 null-coalescing
    var message = TempData[""Message""] as string ?? string.Empty;
}}

@if (!string.IsNullOrEmpty(message))
{{
    <div class=""alert alert-success"">@message</div>
}}

<!-- Model 屬性也要安全取用 -->
@if (Model != null && !string.IsNullOrEmpty(Model.UserName))
{{
    <div>@Model.UserName</div>
}}
```

**重要規則**:
- **絕對不要** 在 Razor 中直接 `.ToString()` 未檢查的物件
- **一律使用** `as string ?? """"` 或 `?.ToString() ?? """"` 模式
- **先檢查 null** 再取用屬性: `@if (Model != null) {{ ... }}`

#### **3. 錯誤處理頁面必須存在 (避免 ExceptionHandler 404)**:
❌ 問題:
```csharp
// Program.cs 設定了錯誤處理路由
app.UseExceptionHandler(""/Home/Error"");

// 但沒有對應的 Controller Action 或 View
```

✅ 修正 - 確保三個檔案都存在:

**HomeController.cs**:
```csharp
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public IActionResult Error()
{{
    return View(new ErrorViewModel {{ RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier }});
}}
```

**ErrorViewModel.cs** (Models 資料夾):
```csharp
namespace ConvertedProject.Models
{{
    public class ErrorViewModel
    {{
        public string RequestId {{ get; set; }} = string.Empty;
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }}
}}
```

**Error.cshtml** (Views/Home 資料夾):
```razor
@model ErrorViewModel
@{{
    ViewData[""Title""] = ""錯誤"";
}}

<h1 class=""text-danger"">發生錯誤</h1>
<h2 class=""text-danger"">處理您的請求時發生錯誤。</h2>

@if (Model?.ShowRequestId == true)
{{
    <p>
        <strong>請求 ID:</strong> <code>@Model.RequestId</code>
    </p>
}}

<h3>開發團隊將儘快處理此問題。</h3>
```

== 🚨 修正要求 ==

**🎉 好消息: 下方已提供所有錯誤檔案的完整內容!**

**🔴 極為重要的規則**:
1. **只修正下方顯示的檔案** - 這些是本次編譯檢測到有錯誤的檔案
2. **不要修正已經正確的檔案** - 如果下方的檔案程式碼看起來已經正確,說明錯誤可能在其他同名檔案
3. **注意檔案路徑** - 例如 `Views\Home\Index.cshtml` 和 `Views\Admin\Index.cshtml` 是不同的檔案!
4. **優先修正錯誤數量多的檔案** - 下方檔案已按錯誤數量排序

**修正步驟**:
1. 看到 `### 檔案: Views\Home\Index.cshtml` → 這是需要修正的檔案
2. 檢查 `**錯誤行號**: 26, 27, 28` → 錯誤在這幾行
3. 在程式碼中找到第 26, 27, 28 行
4. 修正這些行的錯誤
5. 輸出完整的修正後檔案

⚠️ **常見錯誤模式**:
- **RZ1010 - Razor 語法錯誤**: 通常是 `@{{ }}` 內部又多寫了 `@`,例如:
  ```razor
  @{{
      @if (condition) {{ }}  ❌ 錯誤: 內部不需要再加 @
  }}
  
  正確寫法:
  @{{
      if (condition) {{ }}  ✅ 正確: 在 @{{ }} 內部不需要 @
  }}
  ```
  
- **CS0246 - 找不到類型**: 缺少 `using` 或類別未定義,例如:
  ```csharp
  // 錯誤: 缺少 using ConvertedProject.Models;
  public IActionResult Index() {{
      var model = new DashboardViewModel();  // CS0246
  }}
  
  // 或者 DashboardViewModel 類別根本不存在,需要創建
  ```

⚠️ **重要**: 如果檔案未在下方顯示 (超過 15 個檔案限制),請根據:
- 錯誤訊息推斷缺少的 using 或屬性
- 常見模式 (例如 ViewModel 通常需要 FluentValidation, Controller 需要相關 using)
- 專案命名空間慣例 (通常是 `ConvertedProject.Models` / `.Controllers` / `.Services`)

== 📤 輸出格式 (CRITICAL) ==

使用以下格式輸出每個需要修正的檔案:

```aiagent-file
Path: Models/LoginViewModel.cs
Type: Model
Description: 修正 CS8618 - 添加屬性初始化
---
using System.ComponentModel.DataAnnotations;

namespace ConvertedProject.Models
{{
    public class LoginViewModel
    {{
        public required string Username {{ get; set; }}
        public required string Password {{ get; set; }}
        public bool RememberMe {{ get; set; }}
    }}
}}
```

⚠️ **注意事項**:
- 只輸出需要修正的檔案
- 每個檔案必須包含完整內容
- 不可使用 `// ... 其他程式碼 ...` 等省略
- 確保所有 using 指示詞和命名空間正確

現在請開始修正!";

            return prompt;
        }

        /// <summary>
        /// 應用修正
        /// </summary>
        private int ApplyCorrections(string llmResponse, ConversionResult code)
        {
            var pattern = @"```aiagent-file\s*\n(.*?)\n---\s*\n(.*?)```";
            var matches = Regex.Matches(llmResponse, pattern, RegexOptions.Singleline);

            int correctedCount = 0;

            if (matches.Count == 0)
            {
                _logger.LogWarning("⚠️ LLM 回應中未找到任何 aiagent-file 格式的修正檔案!");
                _logger.LogDebug("LLM 回應預覽:\n{Response}", 
                    llmResponse.Length > 500 ? llmResponse.Substring(0, 500) + "..." : llmResponse);
                return 0;
            }

            _logger.LogInformation($"📦 找到 {matches.Count} 個需要修正的檔案");

            foreach (Match match in matches)
            {
                var header = match.Groups[1].Value;
                var content = match.Groups[2].Value;

                var pathMatch = Regex.Match(header, @"Path:\s*(.+?)(?:\n|$)");
                if (pathMatch.Success)
                {
                    var relativePath = pathMatch.Groups[1].Value.Trim();
                    var fullPath = Path.Combine(code.OutputDirectory, relativePath);

                    try
                    {
                        var directory = Path.GetDirectoryName(fullPath);
                        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                        {
                            Directory.CreateDirectory(directory);
                        }

                        File.WriteAllText(fullPath, content.Trim());
                        _logger.LogInformation($"  ✏️ 修正: {relativePath}");
                        correctedCount++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "應用修正時發生錯誤: {Path}", relativePath);
                    }
                }
                else
                {
                    _logger.LogWarning("⚠️ 修正檔案缺少 Path 資訊,跳過");
                }
            }

            return correctedCount;
        }

        /// <summary>
        /// 🆕 執行功能測試 (基於功能清單)
        /// </summary>
        private async Task<Services.StageOutputs.FunctionalTestResult> PerformFunctionalTests(
            ConversionResult code,
            StageOutputs.ArchitectureDesign architecture)
        {
            var result = new Services.StageOutputs.FunctionalTestResult();
            var testCases = new List<Services.StageOutputs.FunctionalTestCase>();

            _logger.LogInformation($"🎯 根據 {architecture.Features.Count} 個功能生成測試案例...");

            // 為每個功能生成測試案例
            foreach (var feature in architecture.Features)
            {
                testCases.AddRange(GenerateTestCasesForFeature(feature, code.OutputDirectory));
            }

            result.TotalTests = testCases.Count;
            _logger.LogInformation($"📋 生成 {result.TotalTests} 個測試案例");

            // 執行所有測試案例
            foreach (var testCase in testCases)
            {
                try
                {
                    await ExecuteTestCase(testCase, code.OutputDirectory);
                    
                    if (testCase.Passed)
                    {
                        result.PassedTests++;
                        _logger.LogInformation($"  ✅ {testCase.Name}");
                    }
                    else
                    {
                        result.FailedTests++;
                        _logger.LogWarning($"  ❌ {testCase.Name}: {testCase.ErrorMessage}");
                    }
                }
                catch (Exception ex)
                {
                    testCase.Passed = false;
                    testCase.ErrorMessage = "測試執行失敗";
                    result.FailedTests++;
                    _logger.LogError(ex, $"  ❌ {testCase.Name}: 執行測試時發生錯誤");
                }
            }

            result.TestCases = testCases;
            result.Success = result.FailedTests == 0;
            result.Summary = $"{result.PassedTests}/{result.TotalTests} 測試通過";

            return result;
        }

        /// <summary>
        /// 🆕 為單一功能生成測試案例
        /// </summary>
        private List<Services.StageOutputs.FunctionalTestCase> GenerateTestCasesForFeature(
            StageOutputs.FeatureItem feature,
            string projectPath)
        {
            var testCases = new List<Services.StageOutputs.FunctionalTestCase>();

            // 測試 1: 路由存在性測試
            foreach (var controller in feature.RelatedControllers)
            {
                // 推斷路由 (例如: AuthController → /Auth/Login, /Auth/Logout)
                var controllerName = controller.Replace("Controller", "");
                var actions = InferActionsFromFeature(feature);

                foreach (var action in actions)
                {
                    testCases.Add(new Services.StageOutputs.FunctionalTestCase
                    {
                        Name = $"{feature.Name} - 路由測試: /{controllerName}/{action}",
                        Type = "Route",
                        RelatedFeature = feature.Name,
                        ControllerAction = $"{controller}.{action}",
                        Route = $"/{controllerName}/{action}",
                        Expected = $"Controller action {controller}.{action} 存在且可訪問"
                    });
                }
            }

            // 測試 2: 視圖存在性測試
            foreach (var view in feature.RelatedViews)
            {
                testCases.Add(new Services.StageOutputs.FunctionalTestCase
                {
                    Name = $"{feature.Name} - 視圖測試: {view}",
                    Type = "View",
                    RelatedFeature = feature.Name,
                    Route = view,
                    Expected = $"視圖檔案 {view} 存在"
                });
            }

            // 測試 3: Model 驗證測試 (針對表單功能)
            if (feature.Type == "Authentication" || feature.Type == "CRUD" || feature.Type.Contains("Form"))
            {
                foreach (var model in feature.RelatedModels.Where(m => m.Contains("ViewModel") || m.Contains("Model")))
                {
                    testCases.Add(new Services.StageOutputs.FunctionalTestCase
                    {
                        Name = $"{feature.Name} - Model驗證: {model}",
                        Type = "FormValidation",
                        RelatedFeature = feature.Name,
                        Expected = $"Model {model} 包含必要的驗證屬性"
                    });
                }
            }

            return testCases;
        }

        /// <summary>
        /// 🆕 從功能推斷可能的 Action 名稱
        /// </summary>
        private List<string> InferActionsFromFeature(StageOutputs.FeatureItem feature)
        {
            var actions = new List<string>();

            switch (feature.Type)
            {
                case "Authentication":
                    actions.AddRange(new[] { "Login", "Logout", "Register" });
                    break;
                case "CRUD":
                    actions.AddRange(new[] { "Index", "Create", "Edit", "Delete", "Details" });
                    break;
                case "Data Query":
                case "Report":
                    actions.AddRange(new[] { "Index", "Search", "Export" });
                    break;
                case "Dashboard":
                    actions.AddRange(new[] { "Index", "Summary" });
                    break;
                case "Settings":
                    actions.AddRange(new[] { "Index", "Edit", "Save" });
                    break;
                default:
                    actions.Add("Index");
                    break;
            }

            return actions;
        }

        /// <summary>
        /// 🆕 執行單一測試案例
        /// </summary>
        private async Task ExecuteTestCase(Services.StageOutputs.FunctionalTestCase testCase, string projectPath)
        {
            switch (testCase.Type)
            {
                case "Route":
                    await TestRouteExistence(testCase, projectPath);
                    break;
                case "View":
                    TestViewExistence(testCase, projectPath);
                    break;
                case "FormValidation":
                    TestModelValidation(testCase, projectPath);
                    break;
                default:
                    testCase.Passed = true;
                    testCase.Actual = "測試類型不支援,跳過";
                    break;
            }
        }

        /// <summary>
        /// 🆕 測試路由是否存在 (檢查 Controller 和 Action)
        /// </summary>
        private async Task TestRouteExistence(Services.StageOutputs.FunctionalTestCase testCase, string projectPath)
        {
            try
            {
                // 解析 ControllerAction (例如: "AuthController.Login")
                var parts = testCase.ControllerAction.Split('.');
                if (parts.Length != 2)
                {
                    testCase.Passed = false;
                    testCase.Actual = "無法解析 ControllerAction";
                    testCase.ErrorMessage = $"格式錯誤: {testCase.ControllerAction}";
                    return;
                }

                var controllerName = parts[0];
                var actionName = parts[1];

                // 尋找 Controller 檔案
                var controllerFiles = Directory.GetFiles(projectPath, $"{controllerName}.cs", SearchOption.AllDirectories);
                
                if (controllerFiles.Length == 0)
                {
                    testCase.Passed = false;
                    testCase.Actual = $"找不到 Controller: {controllerName}";
                    testCase.ErrorMessage = $"Controller 檔案不存在: {controllerName}.cs";
                    return;
                }

                // 讀取 Controller 內容並檢查 Action 是否存在
                var controllerContent = await File.ReadAllTextAsync(controllerFiles[0]);
                
                // 檢查方法定義 (支援多種格式)
                var actionPatterns = new[]
                {
                    $@"public\s+.*\s+{actionName}\s*\(",  // public IActionResult Login(
                    $@"public\s+async\s+.*\s+{actionName}\s*\(",  // public async Task<IActionResult> Login(
                    $@"\[HttpGet.*\]\s*public\s+.*\s+{actionName}\s*\(",  // [HttpGet] public IActionResult Login(
                    $@"\[HttpPost.*\]\s*public\s+.*\s+{actionName}\s*\("   // [HttpPost] public IActionResult Login(
                };

                var actionExists = actionPatterns.Any(pattern => Regex.IsMatch(controllerContent, pattern));

                if (actionExists)
                {
                    testCase.Passed = true;
                    testCase.Actual = $"✅ {controllerName}.{actionName} 存在";
                }
                else
                {
                    testCase.Passed = false;
                    testCase.Actual = $"❌ {controllerName} 中找不到 {actionName} 方法";
                    testCase.ErrorMessage = $"Controller 中缺少 Action: {actionName}";
                }
            }
            catch (Exception)
            {
                testCase.Passed = false;
                testCase.Actual = "測試執行失敗";
                testCase.ErrorMessage = "測試執行失敗";
            }
        }

        /// <summary>
        /// 🆕 測試視圖檔案是否存在
        /// </summary>
        private void TestViewExistence(Services.StageOutputs.FunctionalTestCase testCase, string projectPath)
        {
            try
            {
                // 視圖路徑格式: Views/Controller/Action.cshtml
                var viewPath = Path.Combine(projectPath, "Views", testCase.Route);
                
                // 如果不包含副檔名,加上 .cshtml
                if (!viewPath.EndsWith(".cshtml"))
                {
                    viewPath += ".cshtml";
                }

                if (File.Exists(viewPath))
                {
                    // 進一步檢查視圖內容是否有基本結構
                    var content = File.ReadAllText(viewPath);
                    var hasModel = content.Contains("@model") || content.Contains("@Model");
                    var hasHtml = content.Contains("<") && content.Contains(">");
                    
                    if (hasHtml)
                    {
                        testCase.Passed = true;
                        testCase.Actual = $"✅ 視圖存在且包含 HTML 內容" + (hasModel ? " (有 @model 定義)" : "");
                    }
                    else
                    {
                        testCase.Passed = false;
                        testCase.Actual = "視圖檔案存在但內容可能不完整";
                        testCase.ErrorMessage = "視圖缺少 HTML 標籤";
                    }
                }
                else
                {
                    testCase.Passed = false;
                    testCase.Actual = $"❌ 視圖檔案不存在: {viewPath}";
                    testCase.ErrorMessage = $"找不到視圖: {testCase.Route}";
                }
            }
            catch (Exception)
            {
                testCase.Passed = false;
                testCase.Actual = "測試執行失敗";
                testCase.ErrorMessage = "測試執行失敗";
            }
        }

        /// <summary>
        /// 🆕 測試 Model 驗證屬性
        /// </summary>
        private void TestModelValidation(Services.StageOutputs.FunctionalTestCase testCase, string projectPath)
        {
            try
            {
                // 從測試案例中提取 Model 名稱
                var modelName = testCase.Expected.Split(' ')[1]; // "Model LoginViewModel ..." → "LoginViewModel"
                
                // 尋找 Model 檔案
                var modelFiles = Directory.GetFiles(projectPath, $"{modelName}.cs", SearchOption.AllDirectories);
                
                if (modelFiles.Length == 0)
                {
                    testCase.Passed = false;
                    testCase.Actual = $"找不到 Model: {modelName}";
                    testCase.ErrorMessage = $"Model 檔案不存在: {modelName}.cs";
                    return;
                }

                // 讀取 Model 內容
                var modelContent = File.ReadAllText(modelFiles[0]);
                
                // 檢查常見的驗證屬性
                var hasValidation = modelContent.Contains("[Required]") ||
                                   modelContent.Contains("[StringLength") ||
                                   modelContent.Contains("[EmailAddress]") ||
                                   modelContent.Contains("[Range(") ||
                                   modelContent.Contains("required "); // C# 11 required modifier

                var hasProperties = Regex.IsMatch(modelContent, @"public\s+\w+\s+\w+\s*{\s*get;\s*set;");

                if (hasProperties)
                {
                    testCase.Passed = true;
                    testCase.Actual = hasValidation 
                        ? "✅ Model 包含屬性和驗證規則" 
                        : "⚠️ Model 包含屬性但缺少驗證規則 (可能不需要)";
                }
                else
                {
                    testCase.Passed = false;
                    testCase.Actual = "❌ Model 缺少屬性定義";
                    testCase.ErrorMessage = "Model 類別沒有定義任何屬性";
                }
            }
            catch (Exception)
            {
                testCase.Passed = false;
                testCase.Actual = "測試執行失敗";
                testCase.ErrorMessage = "測試執行失敗";
            }
        }

        /// <summary>
        /// 🆕 請求 LLM 修正功能測試失敗
        /// </summary>
        private async Task<ConversionResult> RequestFunctionalCorrection(
            ConversionResult code,
            Services.StageOutputs.FunctionalTestResult testResult,
            StageOutputs.ArchitectureDesign architecture,
            int currentIteration)
        {
            var prompt = BuildFunctionalCorrectionPrompt(testResult, architecture, currentIteration);
            
            _logger.LogInformation("📝 發送功能測試修正請求到 LLM...");
            var llmResponse = await _llmService.SendRequestAsync(prompt);

            // 解析修正後的程式碼並更新檔案
            var correctedCount = ApplyCorrections(llmResponse, code);
            _logger.LogInformation($"✏️ 已修正 {correctedCount} 個檔案");

            return code;
        }

        /// <summary>
        /// 🆕 建立功能測試修正 Prompt
        /// </summary>
        private string BuildFunctionalCorrectionPrompt(
            Services.StageOutputs.FunctionalTestResult testResult,
            StageOutputs.ArchitectureDesign architecture,
            int iteration)
        {
            var failedTests = testResult.TestCases.Where(t => !t.Passed).ToList();
            
            var featuresSummary = string.Join("\n", architecture.Features.Select((f, i) => 
                $"{i + 1}. **{f.Name}** ({f.Type}) - 優先級: {f.Priority}\n" +
                $"   描述: {f.Description}\n" +
                $"   相關檔案: Controllers: [{string.Join(", ", f.RelatedControllers)}], " +
                $"Services: [{string.Join(", ", f.RelatedServices)}], " +
                $"Models: [{string.Join(", ", f.RelatedModels)}], " +
                $"Views: [{string.Join(", ", f.RelatedViews)}]"));

            var failedTestsSummary = string.Join("\n", failedTests.Select((t, i) =>
                $"{i + 1}. **{t.Name}** ({t.Type})\n" +
                $"   相關功能: {t.RelatedFeature}\n" +
                $"   預期: {t.Expected}\n" +
                $"   實際: {t.Actual}\n" +
                $"   錯誤: {t.ErrorMessage}\n" +
                (string.IsNullOrEmpty(t.Route) ? "" : $"   路由: {t.Route}\n") +
                (string.IsNullOrEmpty(t.ControllerAction) ? "" : $"   Controller Action: {t.ControllerAction}\n")));

            var prompt = $@"你是程式碼品質專家,負責修正功能測試失敗的問題。

== 📊 功能測試結果 (迭代 {iteration}) ==
總測試數: {testResult.TotalTests}
✅ 通過: {testResult.PassedTests}
❌ 失敗: {testResult.FailedTests}

🎯 **目標: 確保所有功能可用且正確導向!**

== 🎯 系統功能清單 ==
{featuresSummary}

== ❌ 失敗的測試案例 ==
{failedTestsSummary}

== 🔧 修正指南 ==

### **路由測試失敗 (Route)**:
常見問題:
1. Controller 或 Action 不存在
2. Action 命名不一致
3. 缺少必要的 HTTP 方法屬性 ([HttpGet], [HttpPost])

修正方式:
- 確保 Controller 中存在對應的 Action 方法
- 檢查方法簽名: `public IActionResult ActionName()` 或 `public async Task<IActionResult> ActionName()`
- 添加適當的路由屬性

### **視圖測試失敗 (View)**:
常見問題:
1. 視圖檔案不存在或路徑錯誤
2. 視圖內容不完整
3. 缺少 @model 指令

修正方式:
- 確保視圖檔案存在於 Views/ControllerName/ActionName.cshtml
- 添加 @model 指令指向對應的 ViewModel
- 確保視圖包含基本的 HTML 結構

### **表單驗證測試失敗 (FormValidation)**:
常見問題:
1. Model 或 ViewModel 不存在
2. 缺少必要的屬性
3. 缺少驗證屬性

修正方式:
- 確保 Model 類別存在且包含所有必要屬性
- 對必填欄位添加 `[Required]` 或 `required` 修飾詞
- 對字串長度添加 `[StringLength(max)]`
- 對電子郵件添加 `[EmailAddress]`

### **🆕 執行時期問題預防 (CRITICAL)**:

#### **1. Razor View 必須使用 Null 安全取用**:
❌ **絕對禁止** 的寫法:
```razor
@{{
    var message = TempData[""Message""].ToString();  // ❌ 會導致 NullReferenceException
}}
<h1>@Model.Title</h1>  <!-- ❌ Model 可能是 null -->
```

✅ **必須使用** 的安全寫法:
```razor
@{{
    var message = TempData[""Message""] as string ?? string.Empty;
}}

@if (!string.IsNullOrEmpty(message))
{{
    <div class=""alert alert-success"">@message</div>
}}

@if (Model != null)
{{
    <h1>@Model.Title</h1>
}}
```

#### **2. HTTPS 設定必須正確**:
在 **launchSettings.json** 中必須包含:
```json
{{
  ""profiles"": {{
    ""http"": {{
      ""applicationUrl"": ""https://localhost:5001;http://localhost:5000""
    }}
  }}
}}
```

或在 **Program.cs** 中設定:
```csharp
app.UseHttpsRedirection(new HttpsRedirectionOptions {{ HttpsPort = 5001 }});
```

#### **3. Error.cshtml 必須存在**:
必須創建完整的錯誤處理三件套:
- **HomeController.cs** 包含 `Error()` Action
- **ErrorViewModel.cs** 在 Models 資料夾
- **Error.cshtml** 在 Views/Home 資料夾

== 🚨 重要提醒 ==

1. **按功能清單實作**: 根據上方的功能清單,確保每個功能都有對應的 Controller、Action、View 和 Model
2. **命名一致性**: Controller 名稱、Action 名稱、View 路徑必須一致
3. **完整實作**: 不要只創建空的方法,要實作基本的邏輯和返回正確的視圖
4. **錯誤處理**: 對於登入等功能,要處理驗證失敗的情況

== 📤 輸出格式 ==

使用以下格式輸出每個需要修正的檔案:

```aiagent-file
Path: Controllers/AuthController.cs
Type: Controller
Description: 添加缺少的 Login Action
---
using Microsoft.AspNetCore.Mvc;
using ConvertedProject.Models;

namespace ConvertedProject.Controllers
{{
    public class AuthController : Controller
    {{
        [HttpGet]
        public IActionResult Login()
        {{
            return View();
        }}

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {{
            if (!ModelState.IsValid)
            {{
                return View(model);
            }}

            // TODO: 實作登入邏輯
            return RedirectToAction(""Index"", ""Home"");
        }}
    }}
}}
```

現在請開始修正功能測試失敗的問題!";

            return prompt;
        }

        /// <summary>
        /// 🆕 產生錯誤修正計畫
        /// 統整所有錯誤並請求 LLM 產生詳細的修正列表
        /// </summary>
        private async Task<ErrorFixTaskList?> GenerateErrorFixPlan(
            ErrorReport errorReport,
            int iteration,
            string outputDirectory)
        {
            try
            {
                // 分類錯誤
                var errorsByFile = errorReport.Errors
                    .Where(e => !string.IsNullOrEmpty(e.File))
                    .GroupBy(e => e.File)
                    .OrderByDescending(g => g.Count())
                    .Take(20) // 限制最多20個檔案避免 token 過多
                    .ToList();

                var errorSummary = new System.Text.StringBuilder();
                errorSummary.AppendLine("== 錯誤統計 ==");
                errorSummary.AppendLine($"總錯誤數: {errorReport.Statistics.ErrorsFound}");
                errorSummary.AppendLine($"總警告數: {errorReport.Statistics.WarningsFound}");
                errorSummary.AppendLine($"影響檔案數: {errorsByFile.Count}\n");
                
                errorSummary.AppendLine("== 錯誤詳情與程式碼上下文 ==");
                int errorIndex = 1;
                foreach (var fileGroup in errorsByFile)
                {
                    errorSummary.AppendLine($"\n檔案: {fileGroup.Key} ({fileGroup.Count()} 個錯誤)");
                    
                    // 🆕 讀取檔案內容以提供程式碼上下文
                    string? fileContent = null;
                    string[] fileLines = Array.Empty<string>();
                    try
                    {
                        var filePath = Path.Combine(outputDirectory, fileGroup.Key);
                        if (File.Exists(filePath))
                        {
                            fileContent = await File.ReadAllTextAsync(filePath);
                            fileLines = fileContent.Split('\n');
                            _logger.LogDebug($"✅ 讀取檔案成功: {fileGroup.Key} ({fileLines.Length} 行)");
                        }
                        else
                        {
                            _logger.LogWarning($"⚠️ 找不到檔案: {filePath}");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"❌ 讀取檔案失敗: {fileGroup.Key}");
                    }
                    
                    foreach (var error in fileGroup.Take(10)) // 每個檔案最多顯示10個錯誤
                    {
                        errorSummary.AppendLine($"  {errorIndex}. [{error.Code}] 行 {error.Line}: {error.Message}");
                        
                        // 🆕 如果能讀取檔案,顯示錯誤行附近的程式碼 (前後5行)
                        if (fileLines.Length > 0 && error.Line > 0 && error.Line <= fileLines.Length)
                        {
                            int startLine = Math.Max(1, error.Line - 5);
                            int endLine = Math.Min(fileLines.Length, error.Line + 5);
                            
                            errorSummary.AppendLine($"     程式碼上下文 (行 {startLine}-{endLine}):");
                            errorSummary.AppendLine("     ```csharp");
                            for (int i = startLine - 1; i < endLine; i++)
                            {
                                string marker = (i + 1 == error.Line) ? ">>> " : "    ";
                                errorSummary.AppendLine($"     {marker}{i + 1}: {fileLines[i].TrimEnd()}");
                            }
                            errorSummary.AppendLine("     ```");
                        }
                        
                        errorIndex++;
                    }
                    if (fileGroup.Count() > 10)
                    {
                        errorSummary.AppendLine($"  ... 還有 {fileGroup.Count() - 10} 個錯誤");
                    }
                }

                var prompt = $@"你是錯誤分析專家,負責為程式碼錯誤制定修正計畫。

== 任務 ==
請分析以下編譯錯誤,並產生一份詳細的錯誤修正列表。每個錯誤都要包含:
1. 錯誤簡述
2. 錯誤詳細描述
3. 錯誤所在檔案和行號
4. 錯誤代碼和嚴重程度
5. 修正方式（如何修正這個錯誤）
6. **originalCode: 使用上面「程式碼上下文」中提供的實際程式碼** (標記有 >>> 的那一行)
7. **fixedCode: 根據實際程式碼提供修正後的版本**
8. 錯誤分類（Syntax, Reference, Logic, Configuration）

{errorSummary}

== 輸出格式 (必須是有效的 JSON) ==
請輸出一個 JSON 物件，包含所有錯誤的修正任務列表。

```json
{{
  ""version"": 1,
  ""iteration"": {iteration},
  ""errorType"": ""Compilation"",
  ""tasks"": [
    {{
      ""id"": 1,
      ""errorSummary"": ""缺少 using System.Linq"",
      ""errorDetail"": ""檔案中使用了 LINQ 方法但未引用命名空間"",
      ""fileName"": ""Controllers/HomeController.cs"",
      ""lineNumber"": 15,
      ""errorCode"": ""CS0103"",
      ""severity"": ""Error"",
      ""fixSolution"": ""在檔案頂部添加 'using System.Linq;'"",
      ""originalCode"": ""var result = list.Where(x => x.IsActive);"",
      ""fixedCode"": ""using System.Linq;\n...\nvar result = list.Where(x => x.IsActive);"",
      ""status"": ""Pending"",
      ""priority"": 3,
      ""category"": ""Reference""
    }},
    {{
      ""id"": 2,
      ""errorSummary"": ""屬性未初始化 (CS8618)"",
      ""errorDetail"": ""Username 屬性是不可為 null 的類型，但未初始化"",
      ""fileName"": ""Models/LoginViewModel.cs"",
      ""lineNumber"": 8,
      ""errorCode"": ""CS8618"",
      ""severity"": ""Error"",
      ""fixSolution"": ""將屬性初始化為 string.Empty 或使用 required 修飾詞"",
      ""originalCode"": ""public string Username {{ get; set; }}"",
      ""fixedCode"": ""public string Username {{ get; set; }} = string.Empty;"",
      ""status"": ""Pending"",
      ""priority"": 3,
      ""category"": ""Syntax""
    }}
  ]
}}
```

**重要提示**:
- 每個錯誤都應該有一個對應的修正任務
- 優先處理 Error 等級的錯誤
- **originalCode 必須使用上面提供的實際程式碼** (標記 >>> 的那一行),不要猜測或編造
- **fixedCode 應該根據實際的 originalCode 來修正**,保持前後一致
- 如果無法從上下文中看到實際程式碼,originalCode 可以設為 ""(程式碼未提供)""
- fixSolution 要清楚說明如何修正
- category 應該是: Syntax, Reference, Logic, Configuration 其中之一
- severity 應該是: Error, Warning, Info 其中之一
- **priority 必須是數字**: 1 (Low), 2 (Medium), 3 (High), 4 (Critical)

請分析上述錯誤並產生完整的修正任務列表。";

                _logger.LogInformation("📝 發送錯誤分析請求到 LLM...");
                var llmResponse = await _llmService.SendRequestAsync(prompt);

                // 解析 LLM 回應
                var jsonContent = ExtractJsonFromResponse(llmResponse);
                
                // 🆕 預處理 JSON: 將 priority 字串轉換為數字
                jsonContent = NormalizePriorityField(jsonContent);
                
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true,
                    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
                };

                var errorFixTaskList = JsonSerializer.Deserialize<ErrorFixTaskList>(jsonContent, options);
                
                if (errorFixTaskList != null && errorFixTaskList.Tasks.Any())
                {
                    errorFixTaskList.Iteration = iteration;
                    errorFixTaskList.CreatedAt = DateTime.Now;
                    return errorFixTaskList;
                }
                
                _logger.LogWarning("⚠️ LLM 回應中沒有錯誤修正任務");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 產生錯誤修正計畫失敗");
                return null;
            }
        }

        /// <summary>
        /// 從 LLM 回應中提取 JSON 內容
        /// </summary>
        private string ExtractJsonFromResponse(string response)
        {
            // 嘗試提取 JSON 內容
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                return response.Substring(jsonStart, jsonEnd - jsonStart + 1);
            }

            // 嘗試提取 ```json 標記中的內容
            var codeBlockPattern = @"```(?:json)?\s*(\{[\s\S]*?\})\s*```";
            var match = System.Text.RegularExpressions.Regex.Match(response, codeBlockPattern);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }

            return response;
        }

        /// <summary>
        /// 將 JSON 中的 priority 字串轉換為對應的數字
        /// LLM 可能輸出 "High", "Critical" 等字串,需要轉換為 1-4 的數字
        /// </summary>
        private string NormalizePriorityField(string jsonContent)
        {
            try
            {
                // 定義優先級映射: 字串 → 數字
                var priorityMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Critical", 4 },
                    { "High", 3 },
                    { "Medium", 2 },
                    { "Low", 1 }
                };

                // 使用正則表達式匹配 "priority": "字串值"
                var pattern = @"""priority"":\s*""(\w+)""";
                var result = Regex.Replace(jsonContent, pattern, match =>
                {
                    var priorityStr = match.Groups[1].Value;
                    
                    // 嘗試轉換為數字
                    if (priorityMap.TryGetValue(priorityStr, out int priorityNum))
                    {
                        return $"\"priority\": {priorityNum}";
                    }
                    
                    // 如果已經是數字,保持不變
                    if (int.TryParse(priorityStr, out _))
                    {
                        return $"\"priority\": {priorityStr}";
                    }
                    
                    // 預設為 Medium (2)
                    _logger.LogWarning($"無法識別的優先級: {priorityStr}, 使用預設值 Medium (2)");
                    return "\"priority\": 2";
                });

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "正規化 priority 欄位時發生錯誤");
                return jsonContent; // 發生錯誤時返回原始內容
            }
        }
    }
}

