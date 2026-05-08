using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;

namespace CodeUpdateAI.Tests
{
    /// <summary>
    /// 整合系統品質改善測試類別
    /// </summary>
    public class QualityImprovementIntegrationTests
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<QualityImprovementIntegrationTests> _logger;

        public QualityImprovementIntegrationTests()
        {
            // 建立測試用的服務容器
            var services = new ServiceCollection();
            ConfigureServices(services);
            _serviceProvider = services.BuildServiceProvider();
            _logger = _serviceProvider.GetRequiredService<ILogger<QualityImprovementIntegrationTests>>();
        }

        /// <summary>
        /// 測試 Layout 檔案變數範圍錯誤的修復能力
        /// </summary>
        public async Task TestLayoutVariableScopeErrorFix()
        {
            _logger.LogInformation("🧪 測試 Layout 檔案變數範圍錯誤修復");

            var conversionService = _serviceProvider.GetRequiredService<IntegratedFileConversionService>();

            // 準備有問題的 Layout 檔案內容
            var problematicLayoutContent = @"@{
    var title = ViewData[""Title""];
}
<!DOCTYPE html>
<html>
<head>
    <title>@title</title>
    <meta charset=""utf-8"" />
</head>
<body>
    <h1>@title</h1>
    @RenderBody()
</body>
</html>";

            try
            {
                // 執行智能轉換
                var result = await conversionService.ConvertFileWithSmartStrategyAsync(
                    "_Layout.cshtml",
                    problematicLayoutContent,
                    "net8.0"
                );

                // 驗證結果
                if (result.Contains("@ViewData[\"Title\"]") || result.Contains("@(ViewData[\"Title\"] ?? \"Default Title\")"))
                {
                    _logger.LogInformation("✅ Layout 變數範圍錯誤修復成功");
                    _logger.LogDebug("修復後的內容:\n{Content}", result);
                }
                else
                {
                    _logger.LogError("❌ Layout 變數範圍錯誤修復失敗");
                    _logger.LogDebug("轉換結果:\n{Content}", result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Layout 變數範圍錯誤測試失敗");
            }
        }

        /// <summary>
        /// 測試中文字符污染檢測
        /// </summary>
        public async Task TestChineseCharacterPollutionDetection()
        {
            _logger.LogInformation("🧪 測試中文字符污染檢測");

            var conversionService = _serviceProvider.GetRequiredService<IntegratedFileConversionService>();

            // 準備有中文污染的程式碼
            var pollutedContent = @"public class Test中文Controller : Controller
{
    public IActionResult Index()
    {
        var message = ""Hello World測試"";
        return View();
    }
}";

            try
            {
                var result = await conversionService.ConvertFileWithSmartStrategyAsync(
                    "TestController.cs",
                    pollutedContent,
                    "net8.0"
                );

                // 驗證是否已清理中文污染
                if (!ContainsChineseCharacters(result))
                {
                    _logger.LogInformation("✅ 中文字符污染清理成功");
                }
                else
                {
                    _logger.LogWarning("⚠️ 中文字符污染仍然存在");
                    _logger.LogDebug("轉換結果:\n{Content}", result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 中文字符污染測試失敗");
            }
        }

        /// <summary>
        /// 測試完整轉換協調器流程
        /// </summary>
        public async Task TestEnhancedConversionOrchestrator()
        {
            _logger.LogInformation("🧪 測試增強版轉換協調器完整流程");

            var orchestrator = _serviceProvider.GetRequiredService<EnhancedConversionOrchestrator>();

            // 準備測試請求
            var request = new ConversionUploadRequest
            {
                ConversionId = Guid.NewGuid().ToString(),
                TargetFramework = "net8.0",
                TempDirectory = Path.Combine(Path.GetTempPath(), "QualityTest", Guid.NewGuid().ToString())
            };

            // 準備測試檔案
            await PrepareTestFiles(request.TempDirectory);

            try
            {
                var progressReports = new List<ConversionProgress>();
                
                // 執行轉換
                var result = await orchestrator.ConvertFilesWithFunctionalRedesignAsync(
                    request,
                    progress =>
                    {
                        progressReports.Add(progress);
                        _logger.LogInformation("📊 轉換進度: {Progress}% - {Step}", progress.Progress, progress.CurrentStep);
                        return Task.CompletedTask;
                    }
                );

                // 驗證結果
                if (result.Success)
                {
                    _logger.LogInformation("✅ 增強版轉換協調器測試成功");
                    _logger.LogInformation("📝 處理檔案數: {Count}", result.ProcessedFiles?.Count ?? 0);
                    _logger.LogInformation("📈 進度報告數: {Count}", progressReports.Count);
                }
                else
                {
                    _logger.LogError("❌ 增強版轉換協調器測試失敗: {Error}", result.Error);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 增強版轉換協調器測試異常");
            }
            finally
            {
                // 清理測試檔案
                if (Directory.Exists(request.TempDirectory))
                {
                    Directory.Delete(request.TempDirectory, true);
                }
            }
        }

        /// <summary>
        /// 執行所有品質改善測試
        /// </summary>
        public async Task RunAllQualityImprovementTests()
        {
            _logger.LogInformation("🚀 開始執行品質改善整合測試");

            await TestLayoutVariableScopeErrorFix();
            await TestChineseCharacterPollutionDetection();
            await TestEnhancedConversionOrchestrator();

            _logger.LogInformation("✅ 品質改善整合測試完成");
        }

        #region 私有方法

        private void ConfigureServices(IServiceCollection services)
        {
            // 添加日誌服務
            services.AddLogging(builder => builder.AddConsole().SetMinimumLevel(LogLevel.Debug));

            // 添加必要的服務
            services.AddScoped<PromptLoaderService>();
            services.AddScoped<IntegratedFileConversionService>();
            services.AddScoped<EnhancedConversionOrchestrator>();

            // 模擬 LLM 服務
            services.AddScoped<ILLMProviderService, MockLLMProviderService>();
            services.AddScoped<IStrictCompilationValidationService, MockStrictCompilationValidationService>();
        }

        private async Task PrepareTestFiles(string testDirectory)
        {
            Directory.CreateDirectory(testDirectory);

            // 準備問題 Layout 檔案
            var layoutContent = @"@{
    var title = ViewData[""Title""];
}
<!DOCTYPE html>
<html>
<head><title>@title</title></head>
<body>@RenderBody()</body>
</html>";
            await File.WriteAllTextAsync(Path.Combine(testDirectory, "_Layout.cshtml"), layoutContent);

            // 準備中文污染的 Controller
            var controllerContent = @"public class Home中文Controller : Controller
{
    public IActionResult Index()
    {
        ViewData[""Title""] = ""首頁"";
        return View();
    }
}";
            await File.WriteAllTextAsync(Path.Combine(testDirectory, "HomeController.cs"), controllerContent);
        }

        private bool ContainsChineseCharacters(string text)
        {
            return text.Any(c => c >= 0x4e00 && c <= 0x9fff);
        }

        #endregion

        #region 模擬服務

        private class MockLLMProviderService : ILLMProviderService
        {
            public async Task<string> GetResponseAsync(string prompt)
            {
                await Task.Delay(100); // 模擬 API 延遲
                
                // 簡化的修復邏輯
                if (prompt.Contains("_Layout.cshtml"))
                {
                    return @"<!DOCTYPE html>
<html>
<head>
    <title>@(ViewData[""Title""] ?? ""Default Title"")</title>
    <meta charset=""utf-8"" />
</head>
<body>
    <h1>@(ViewData[""Title""] ?? ""Welcome"")</h1>
    @RenderBody()
</body>
</html>";
                }

                if (prompt.Contains("中文") || prompt.Contains("污染"))
                {
                    return @"public class HomeController : Controller
{
    public IActionResult Index()
    {
        ViewData[""Title""] = ""Home Page"";
        return View();
    }
}";
                }

                return "// Mock conversion result";
            }
        }

        private class MockStrictCompilationValidationService : IStrictCompilationValidationService
        {
            public async Task<CompilationValidationResult> ValidateAndFixCompilationAsync(List<ConvertedFile> files, string workingDirectory)
            {
                await Task.Delay(50);
                return new CompilationValidationResult { IsSuccess = true, Message = "Mock validation passed" };
            }

            public bool HasLayoutVariableScopeErrors(string content)
            {
                return content.Contains("@title") && content.Contains("var title");
            }

            public bool HasChineseCharacterPollution(string content)
            {
                return content.Any(c => c >= 0x4e00 && c <= 0x9fff);
            }

            public bool HasRazorSyntaxErrors(string content)
            {
                return false; // 簡化實作
            }

            public bool IsLayoutFile(string filePath)
            {
                return filePath.Contains("_Layout");
            }
        }

        #endregion
    }

    /// <summary>
    /// 測試程式入口點
    /// </summary>
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var tester = new QualityImprovementIntegrationTests();
            await tester.RunAllQualityImprovementTests();
        }
    }
}