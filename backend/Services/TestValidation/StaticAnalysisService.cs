/**
 * 靜態分析服務
 * 
 * 功能概述：
 * - 檢查專案結構和檔案完整性
 * - 使用 Roslyn 進行語法分析
 * - 檢查 API 兼容性問題
 * - 識別潛在的遷移問題
 */

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Xml.Linq;
using CodeUpdateAI.Models;

namespace CodeUpdateAI.Services.TestValidation
{
    public class StaticAnalysisService
    {
        private readonly ILogger<StaticAnalysisService> _logger;
        private readonly Dictionary<string, string> _frameworkApiMappings;

        public StaticAnalysisService(ILogger<StaticAnalysisService> logger)
        {
            _logger = logger;
            _frameworkApiMappings = InitializeFrameworkApiMappings();
        }

        /// <summary>
        /// 執行靜態分析
        /// </summary>
        /// <param name="projectPath">專案路徑</param>
        /// <returns>靜態分析結果</returns>
        public async Task<StaticAnalysisResult> AnalyzeAsync(string projectPath)
        {
            _logger.LogInformation("開始靜態分析: {ProjectPath}", projectPath);

            var result = new StaticAnalysisResult
            {
                Success = true,
                Issues = new List<StaticAnalysisIssue>(),
                ProjectStructure = new ProjectStructureInfo(),
                ApiCompatibility = new List<ApiCompatibilityIssue>()
            };

            try
            {
                // 1. 檢查專案結構
                await AnalyzeProjectStructureAsync(projectPath, result);

                // 2. 解析專案檔案
                var projectFile = await FindProjectFileAsync(projectPath);
                if (projectFile != null)
                {
                    await AnalyzeProjectFileAsync(projectFile, result);
                }

                // 3. 語法分析
                await AnalyzeSyntaxAsync(projectPath, result);

                // 4. API 兼容性檢查
                await AnalyzeApiCompatibilityAsync(projectPath, result);

                _logger.LogInformation("靜態分析完成: {IssueCount} 個問題", result.Issues.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "靜態分析失敗");
                result.Success = false;
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = projectPath,
                    Line = 0,
                    Column = 0,
                    Severity = ErrorSeverity.Critical,
                    Code = "SA001",
                    Message = "靜態分析失敗",
                    Description = "內部錯誤，請查看日誌"
                });
            }

            return result;
        }

        /// <summary>
        /// 分析專案結構
        /// </summary>
        private Task AnalyzeProjectStructureAsync(string projectPath, StaticAnalysisResult result)
        {
            var structure = result.ProjectStructure;

            if (!Directory.Exists(projectPath))
            {
                _logger.LogWarning("靜態分析：專案目錄不存在 {ProjectPath}", projectPath);
                result.Success = false;
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = projectPath,
                    Line = 0,
                    Column = 0,
                    Severity = ErrorSeverity.Critical,
                    Code = "SA000",
                    Message = "專案根目錄不存在",
                    Description = $"找不到目錄: {projectPath}"
                });
                return Task.CompletedTask;
            }

            // 檢查基本目錄結構
            var directories = Directory.GetDirectories(projectPath, "*", SearchOption.TopDirectoryOnly)
                .Select(d => Path.GetFileName(d))
                .ToList();

            var expectedDirectories = new[] { "Controllers", "Models", "Views", "Services", "wwwroot" };
            var missingDirectories = expectedDirectories.Where(d => !directories.Contains(d)).ToList();

            foreach (var missing in missingDirectories)
            {
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = projectPath,
                    Line = 0,
                    Column = 0,
                    Severity = ErrorSeverity.Info,
                    Code = "SA002",
                    Message = $"缺少建議目錄: {missing}",
                    Description = $"建議創建 {missing} 目錄以符合 ASP.NET Core 專案結構"
                });
            }

            // 檢查基本檔案
            var files = Directory.GetFiles(projectPath, "*", SearchOption.TopDirectoryOnly)
                .Select(f => Path.GetFileName(f))
                .ToList();

            structure.HasCsprojFile = files.Any(f => f.EndsWith(".csproj"));
            if (!structure.HasCsprojFile)
            {
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = projectPath,
                    Line = 0,
                    Column = 0,
                    Severity = ErrorSeverity.Critical,
                    Code = "SA003",
                    Message = "找不到 .csproj 檔案",
                    Description = "專案必須包含 .csproj 檔案"
                });
            }

            // 檢查其他重要檔案
            // .NET 6+ 不再需要 Startup.cs，使用 Minimal Hosting Model
            var importantFiles = new[] { "Program.cs", "appsettings.json" };
            foreach (var file in importantFiles)
            {
                if (!files.Contains(file))
                {
                    structure.MissingFiles.Add(file);
                    result.Issues.Add(new StaticAnalysisIssue
                    {
                        File = projectPath,
                        Line = 0,
                        Column = 0,
                        Severity = file == "Program.cs" ? ErrorSeverity.Critical : ErrorSeverity.Info,
                        Code = "SA004",
                        Message = $"缺少重要檔案: {file}",
                        Description = $"建議添加 {file} 檔案"
                    });
                }
            }

            // 收集源檔案
            var sourceFiles = Directory.GetFiles(projectPath, "*.cs", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(projectPath, f))
                .ToList();
            structure.SourceFiles = sourceFiles;

            // 收集配置檔案
            var configFiles = Directory.GetFiles(projectPath, "*.json", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(projectPath, "*.xml", SearchOption.AllDirectories))
                .Select(f => Path.GetRelativePath(projectPath, f))
                .ToList();
            structure.ConfigurationFiles = configFiles;

            return Task.CompletedTask;
        }

        /// <summary>
        /// 尋找專案檔案
        /// </summary>
        private Task<string?> FindProjectFileAsync(string projectPath)
        {
            var projectFiles = Directory.GetFiles(projectPath, "*.csproj", SearchOption.TopDirectoryOnly);
            return Task.FromResult(projectFiles.FirstOrDefault());
        }

        /// <summary>
        /// 分析專案檔案
        /// </summary>
        private Task AnalyzeProjectFileAsync(string projectFilePath, StaticAnalysisResult result)
        {
            try
            {
                var projectXml = XDocument.Load(projectFilePath);
                var structure = result.ProjectStructure;

                // 檢查目標框架
                var targetFramework = projectXml.Descendants("TargetFramework").FirstOrDefault()?.Value;
                if (string.IsNullOrEmpty(targetFramework))
                {
                    result.Issues.Add(new StaticAnalysisIssue
                    {
                        File = projectFilePath,
                        Line = 0,
                        Column = 0,
                        Severity = ErrorSeverity.Critical,
                        Code = "SA005",
                        Message = "缺少目標框架設定",
                        Description = "專案檔案必須指定 TargetFramework"
                    });
                }
                else
                {
                    structure.TargetFramework = targetFramework;

                    // 檢查是否為 .NET 8
                    if (!targetFramework.StartsWith("net8"))
                    {
                        result.Issues.Add(new StaticAnalysisIssue
                        {
                            File = projectFilePath,
                            Line = 0,
                            Column = 0,
                            Severity = ErrorSeverity.High,
                            Code = "SA006",
                            Message = $"目標框架不是 .NET 8: {targetFramework}",
                            Description = "建議將目標框架設為 net8.0 或 net8.0-windows"
                        });
                    }
                }

                // 檢查必要的套件參考
                // SDK-style 專案 (Microsoft.NET.Sdk.Web) 會自動引用核心套件
                var sdkAttribute = projectXml.Root?.Attribute("Sdk")?.Value;
                
                if (sdkAttribute != "Microsoft.NET.Sdk.Web")
                {
                    // 僅對非 SDK-style Web 專案檢查套件引用
                    var packageReferences = projectXml.Descendants("PackageReference")
                        .Select(p => p.Attribute("Include")?.Value)
                        .Where(v => !string.IsNullOrEmpty(v))
                        .ToList();

                    var requiredPackages = new[] { "Microsoft.AspNetCore.App", "Microsoft.Extensions.Hosting", "Microsoft.Extensions.Logging" };
                    foreach (var required in requiredPackages)
                    {
                        if (!packageReferences.Any(p => p!.Contains(required)))
                        {
                            result.Issues.Add(new StaticAnalysisIssue
                            {
                                File = projectFilePath,
                                Line = 0,
                                Column = 0,
                                Severity = ErrorSeverity.Info,
                                Code = "SA007",
                                Message = $"缺少建議的套件參考: {required}",
                                Description = $"建議添加 {required} 套件參考"
                            });
                        }
                    }
                }
                else
                {
                    _logger.LogDebug("專案使用 SDK-style (Microsoft.NET.Sdk.Web)，跳過隱式套件引用檢查");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "分析專案檔案失敗: {FilePath}", projectFilePath);
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = projectFilePath,
                    Line = 0,
                    Column = 0,
                    Severity = ErrorSeverity.High,
                    Code = "SA008",
                    Message = "專案檔案解析失敗",
                    Description = "內部錯誤，請查看日誌"
                });
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// 語法分析
        /// </summary>
        private async Task AnalyzeSyntaxAsync(string projectPath, StaticAnalysisResult result)
        {
            var sourceFiles = Directory.GetFiles(projectPath, "*.cs", SearchOption.AllDirectories);

            foreach (var filePath in sourceFiles)
            {
                try
                {
                    var sourceCode = await File.ReadAllTextAsync(filePath);
                    var syntaxTree = CSharpSyntaxTree.ParseText(sourceCode);
                    var root = await syntaxTree.GetRootAsync();

                    // 檢查語法錯誤
                    var diagnostics = syntaxTree.GetDiagnostics();
                    foreach (var diagnostic in diagnostics)
                    {
                        if (diagnostic.Severity == DiagnosticSeverity.Error)
                        {
                            result.Issues.Add(new StaticAnalysisIssue
                            {
                                File = Path.GetRelativePath(projectPath, filePath),
                                Line = diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1,
                                Column = diagnostic.Location.GetLineSpan().StartLinePosition.Character + 1,
                                Severity = ErrorSeverity.Critical,
                                Code = diagnostic.Id,
                                Message = diagnostic.GetMessage(),
                                Description = "語法錯誤"
                            });
                        }
                    }

                    // 檢查常見的 .NET Framework 語法模式
                    CheckFrameworkSyntax(root, filePath, projectPath, result);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "語法分析失敗: {FilePath}", filePath);
                }
            }
        }

        /// <summary>
        /// 檢查 .NET Framework 語法模式
        /// </summary>
        private void CheckFrameworkSyntax(SyntaxNode root, string filePath, string projectPath, StaticAnalysisResult result)
        {
            var relativePath = Path.GetRelativePath(projectPath, filePath);

            // 檢查 HttpContext.Current
            var httpContextCurrent = root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .Where(m => m.ToString().Contains("HttpContext.Current"))
                .ToList();

            foreach (var usage in httpContextCurrent)
            {
                var lineSpan = usage.GetLocation().GetLineSpan();
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = relativePath,
                    Line = lineSpan.StartLinePosition.Line + 1,
                    Column = lineSpan.StartLinePosition.Character + 1,
                    Severity = ErrorSeverity.High,
                    Code = "SA009",
                    Message = "使用了 HttpContext.Current",
                    Description = ".NET Core 不支援 HttpContext.Current，需要使用依賴注入"
                });
            }

            // 檢查 System.Web 命名空間
            var systemWebUsings = root.DescendantNodes()
                .OfType<UsingDirectiveSyntax>()
                .Where(u => (u.Name?.ToString() ?? string.Empty).StartsWith("System.Web"))
                .ToList();

            foreach (var usingDirective in systemWebUsings)
            {
                var lineSpan = usingDirective.GetLocation().GetLineSpan();
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = relativePath,
                    Line = lineSpan.StartLinePosition.Line + 1,
                    Column = lineSpan.StartLinePosition.Character + 1,
                    Severity = ErrorSeverity.High,
                    Code = "SA010",
                    Message = $"使用了不兼容的命名空間: {usingDirective.Name?.ToString() ?? string.Empty}",
                    Description = "System.Web 命名空間在 .NET Core 中不可用"
                });
            }

            // 檢查 Web.config 相關程式碼
            var webConfigReferences = root.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Where(i => i.ToString().Contains("ConfigurationManager") || i.ToString().Contains("WebConfigurationManager"))
                .ToList();

            foreach (var reference in webConfigReferences)
            {
                var lineSpan = reference.GetLocation().GetLineSpan();
                result.Issues.Add(new StaticAnalysisIssue
                {
                    File = relativePath,
                    Line = lineSpan.StartLinePosition.Line + 1,
                    Column = lineSpan.StartLinePosition.Character + 1,
                    Severity = ErrorSeverity.Info,
                    Code = "SA011",
                    Message = "使用了 Web.config 相關 API",
                    Description = "在 .NET Core 中應該使用 IConfiguration 進行配置管理"
                });
            }
        }

        /// <summary>
        /// API 兼容性分析
        /// </summary>
        private async Task AnalyzeApiCompatibilityAsync(string projectPath, StaticAnalysisResult result)
        {
            var sourceFiles = Directory.GetFiles(projectPath, "*.cs", SearchOption.AllDirectories);

            foreach (var filePath in sourceFiles)
            {
                try
                {
                    var sourceCode = await File.ReadAllTextAsync(filePath);
                    var syntaxTree = CSharpSyntaxTree.ParseText(sourceCode);
                    var root = await syntaxTree.GetRootAsync();
                    var relativePath = Path.GetRelativePath(projectPath, filePath);

                    CheckApiCompatibility(root, relativePath, result);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "API 兼容性分析失敗: {FilePath}", filePath);
                }
            }
        }

        /// <summary>
        /// 檢查 API 兼容性
        /// </summary>
        private void CheckApiCompatibility(SyntaxNode root, string relativePath, StaticAnalysisResult result)
        {
            // 檢查所有成員訪問
            var memberAccesses = root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .ToList();

            foreach (var memberAccess in memberAccesses)
            {
                var memberName = memberAccess.Name.Identifier.ValueText;
                var fullExpression = memberAccess.ToString();

                // 檢查已知的不兼容 API
                if (_frameworkApiMappings.ContainsKey(fullExpression))
                {
                    var lineSpan = memberAccess.GetLocation().GetLineSpan();
                    result.ApiCompatibility.Add(new ApiCompatibilityIssue
                    {
                        File = relativePath,
                        Line = lineSpan.StartLinePosition.Line + 1,
                        ApiName = fullExpression,
                        OriginalNamespace = "System.Web",
                        NewNamespace = "Microsoft.AspNetCore",
                        Alternative = _frameworkApiMappings[fullExpression],
                        Description = "此 API 在 .NET Core 中不可用"
                    });
                }
            }
        }

        /// <summary>
        /// 初始化 Framework API 對應表
        /// </summary>
        private Dictionary<string, string> InitializeFrameworkApiMappings()
        {
            return new Dictionary<string, string>
            {
                ["HttpContext.Current"] = "IHttpContextAccessor.HttpContext",
                ["HttpContext.Current.Request"] = "HttpContext.Request",
                ["HttpContext.Current.Response"] = "HttpContext.Response",
                ["HttpContext.Current.Session"] = "ISession",
                ["HttpContext.Current.User"] = "ClaimsPrincipal",
                ["Request.Url"] = "HttpContext.Request.GetDisplayUrl()",
                ["Request.QueryString"] = "HttpContext.Request.Query",
                ["Request.Form"] = "HttpContext.Request.Form",
                ["Response.Write"] = "HttpContext.Response.WriteAsync()",
                ["Server.MapPath"] = "IWebHostEnvironment.ContentRootPath",
                ["ConfigurationManager.AppSettings"] = "IConfiguration.GetValue()",
                ["WebConfigurationManager.ConnectionStrings"] = "IConfiguration.GetConnectionString()"
            };
        }
    }
}
