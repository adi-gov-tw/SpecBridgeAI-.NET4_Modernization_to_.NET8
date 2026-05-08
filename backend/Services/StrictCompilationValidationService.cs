using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 強制編譯驗證服務 - 確保編譯成功才允許下載
    /// </summary>
    public interface IStrictCompilationValidationService
    {
        Task<CompilationValidationResult> ValidateAndFixCompilationAsync(List<ConvertedFile> files, string workingDirectory);
        Task<bool> ForceCompilationSuccessAsync(string projectDirectory, List<ConvertedFile> files, int maxRetries = 3);
    }

    public class StrictCompilationValidationService : IStrictCompilationValidationService
    {
        private readonly ILLMProviderService _llmProvider;
        private readonly PromptLoaderService _promptLoader;
        private readonly ILogger<StrictCompilationValidationService> _logger;

        public StrictCompilationValidationService(
            ILLMProviderService llmProvider,
            PromptLoaderService promptLoader,
            ILogger<StrictCompilationValidationService> logger)
        {
            _llmProvider = llmProvider;
            _promptLoader = promptLoader;
            _logger = logger;
        }

        /// <summary>
        /// 強制編譯驗證 - 失敗時自動修復，直到編譯成功
        /// </summary>
        public async Task<CompilationValidationResult> ValidateAndFixCompilationAsync(List<ConvertedFile> files, string workingDirectory)
        {
            _logger.LogInformation("🔨 開始強制編譯驗證...");

            var outputDir = Path.Combine(workingDirectory, "output");
            
            // 寫入檔案到磁碟
            await WriteFilesToDiskAsync(files, outputDir);

            // 執行編譯
            var buildResult = await ExecuteBuildAsync(outputDir);

            if (buildResult.IsSuccess)
            {
                _logger.LogInformation("✅ 編譯成功");
                return new CompilationValidationResult { IsSuccess = true, Message = "編譯成功" };
            }

            _logger.LogWarning("❌ 編譯失敗，開始自動修復...");
            
            // 自動修復編譯錯誤
            var fixResult = await AutoFixCompilationErrorsAsync(files, buildResult.Errors);

            if (fixResult.IsFixed)
            {
                // 重新寫入修復後的檔案
                await WriteFilesToDiskAsync(files, outputDir);
                
                // 再次編譯驗證
                var retryResult = await ExecuteBuildAsync(outputDir);
                
                return new CompilationValidationResult 
                { 
                    IsSuccess = retryResult.IsSuccess,
                    Message = retryResult.IsSuccess ? "修復後編譯成功" : "修復後仍有編譯錯誤",
                    FixedFiles = fixResult.FixedFiles
                };
            }

            return new CompilationValidationResult 
            { 
                IsSuccess = false, 
                Message = "自動修復失敗", 
                Errors = buildResult.Errors 
            };
        }

        /// <summary>
        /// 強制編譯成功 - 多次重試直到成功
        /// </summary>
        public async Task<bool> ForceCompilationSuccessAsync(string projectDirectory, List<ConvertedFile> files, int maxRetries = 3)
        {
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                _logger.LogInformation("🔄 編譯嘗試 {Attempt}/{MaxRetries}", attempt, maxRetries);

                var buildResult = await ExecuteBuildAsync(projectDirectory);
                
                if (buildResult.IsSuccess)
                {
                    _logger.LogInformation("✅ 第 {Attempt} 次嘗試編譯成功", attempt);
                    return true;
                }

                if (attempt < maxRetries)
                {
                    _logger.LogInformation("🔧 第 {Attempt} 次編譯失敗，執行自動修復...", attempt);
                    
                    // 嘗試修復錯誤
                    await AutoFixCompilationErrorsAsync(files, buildResult.Errors);
                    
                    // 重新寫入檔案
                    await WriteFilesToDiskAsync(files, projectDirectory);
                }
            }

            _logger.LogError("❌ {MaxRetries} 次嘗試後編譯仍然失敗", maxRetries);
            return false;
        }

        private async Task<BuildResult> ExecuteBuildAsync(string projectDirectory)
        {
            try
            {
                var csprojFiles = Directory.GetFiles(projectDirectory, "*.csproj", SearchOption.AllDirectories);
                
                if (!csprojFiles.Any())
                {
                    return new BuildResult { IsSuccess = false, Errors = new[] { "找不到 .csproj 檔案" } };
                }

                var csprojFile = csprojFiles.First();

                var processInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = $"build \"{csprojFile}\" --verbosity quiet",
                    WorkingDirectory = Path.GetDirectoryName(csprojFile),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = System.Diagnostics.Process.Start(processInfo);
                if (process != null)
                {
                    var output = await process.StandardOutput.ReadToEndAsync();
                    var error = await process.StandardError.ReadToEndAsync();
                    
                    await process.WaitForExitAsync();

                    return new BuildResult
                    {
                        IsSuccess = process.ExitCode == 0,
                        Output = output,
                        Errors = process.ExitCode != 0 ? new[] { error } : Array.Empty<string>()
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "編譯執行失敗");
            }

            return new BuildResult { IsSuccess = false, Errors = new[] { "編譯執行失敗" } };
        }

        private async Task<FixResult> AutoFixCompilationErrorsAsync(List<ConvertedFile> files, string[] errors)
        {
            _logger.LogInformation("🔧 自動修復 {Count} 個編譯錯誤", errors.Length);

            var fixResult = new FixResult();

            foreach (var file in files.Where(f => f.IsConverted))
            {
                // 檢查錯誤中是否提到此檔案
                var fileErrors = errors.Where(e => e.Contains(file.OriginalPath) || e.Contains(Path.GetFileName(file.OriginalPath))).ToArray();
                
                if (fileErrors.Any())
                {
                    _logger.LogInformation("🔧 修復檔案: {File}", file.OriginalPath);
                    
                    // 使用 AI 修復檔案
                    var fixedContent = await FixFileWithAIAsync(file, fileErrors);
                    
                    if (!string.IsNullOrEmpty(fixedContent) && fixedContent != file.ConvertedContent)
                    {
                        file.ConvertedContent = fixedContent;
                        fixResult.FixedFiles.Add(file.OriginalPath);
                        fixResult.IsFixed = true;
                    }
                }
            }

            return fixResult;
        }

        private async Task<string> FixFileWithAIAsync(ConvertedFile file, string[] errors)
        {
            try
            {
                string promptTemplate;
                
                // 根據檔案類型和錯誤內容選擇適當的修復 Prompt
                // 🚨 中文字符污染檢查 - 最高優先級
                if (HasChineseCharacterErrors(errors))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("ChineseCharacterCleaner");
                }
                // 🚨 Layout 檔案變數作用域錯誤 - 第二優先級
                else if (HasLayoutVariableScopeErrors(errors, file.OriginalPath))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("LayoutFileValidator");
                }
                else if (HasDependencyInjectionErrors(errors))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("DependencyInjectionValidator");
                }
                else if (HasRazorSyntaxErrors(errors))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("RazorSyntaxValidator");
                }
                else if (HasNullSafetyErrors(errors))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("NullSafetyValidator");
                }
                else if (HasNamespaceTypeErrors(errors))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("NamespaceTypeValidator");
                }
                else if (IsRazorFile(file.OriginalPath) && (HasButtonOrHtmlErrors(errors) || HasRazorTagHelperErrors(errors)))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("RazorButtonFixPrompt");
                }
                else if (IsRazorFile(file.OriginalPath))
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("RazorSyntaxValidator");
                }
                else
                {
                    promptTemplate = await _promptLoader.LoadPromptAsync("RazorSyntaxValidator");
                }
                
                var prompt = $@"
{promptTemplate}

修復以下檔案的編譯錯誤：

檔案: {file.OriginalPath}
編譯錯誤:
{string.Join("\n", errors)}

目前程式碼:
```
{file.ConvertedContent}
```

請提供修復後的完整程式碼，特別注意：
- Razor 語法中的變數作用域問題
- HTML 標籤完整性和 Bootstrap 按鈕樣式
- 表單元素的正確設定
- ASP.NET Core Tag Helper 的正確使用
";

                var response = await _llmProvider.SendRequestAsync(prompt);
                
                if (!string.IsNullOrEmpty(response))
                {
                    // 提取修復後的程式碼
                    var codeStart = response.IndexOf("```");
                    var codeEnd = response.LastIndexOf("```");
                    
                    if (codeStart >= 0 && codeEnd > codeStart)
                    {
                        var fixedCode = response.Substring(codeStart + 3, codeEnd - codeStart - 3);
                        
                        // 移除語言標識符
                        if (fixedCode.StartsWith("razor") || fixedCode.StartsWith("html") || fixedCode.StartsWith("csharp"))
                        {
                            fixedCode = fixedCode.Substring(fixedCode.IndexOf('\n') + 1);
                        }
                        
                        return fixedCode.Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI 修復失敗: {File}", file.OriginalPath);
            }

            return string.Empty;
        }

        private bool IsRazorFile(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            return extension == ".cshtml" || extension == ".razor";
        }

        private bool HasButtonOrHtmlErrors(string[] errors)
        {
            var buttonOrHtmlKeywords = new[]
            {
                "button", "btn", "form", "input", "submit",
                "html", "tag", "element", "attribute", "class",
                "bootstrap", "ui", "render", "display"
            };

            return errors.Any(error =>
                buttonOrHtmlKeywords.Any(keyword =>
                    error.ToLower().Contains(keyword)));
        }

        private bool HasNullSafetyErrors(string[] errors)
        {
            var nullSafetyErrorCodes = new[]
            {
                "CS8604", "CS8618", "CS8625", "CS8602", "CS8603", "CS8601"
            };

            var nullSafetyKeywords = new[]
            {
                "null reference", "nullable", "可能有 null", "null 參考引數",
                "未初始化", "無法轉換 null", "可能為 null"
            };

            return errors.Any(error =>
                nullSafetyErrorCodes.Any(code => error.Contains(code)) ||
                nullSafetyKeywords.Any(keyword => error.ToLower().Contains(keyword.ToLower())));
        }

        private bool HasNamespaceTypeErrors(string[] errors)
        {
            var namespaceErrorCodes = new[] { "CS0103", "CS0246", "CS0234" };
            
            var commonMissingTypes = new[]
            {
                "JsonNode", "JsonObject", "JsonArray", "JsonDocument", "JsonSerializer",
                "HttpClient", "HttpResponseMessage", "IConfiguration", "ILogger",
                "ClaimsPrincipal", "IdentityUser", "DbContext", "DbSet"
            };

            return errors.Any(error =>
                namespaceErrorCodes.Any(code => error.Contains(code)) &&
                (error.Contains("不存在於目前的內容中") || error.Contains("could not be found") ||
                 commonMissingTypes.Any(type => error.Contains(type))));
        }

        private bool HasRazorTagHelperErrors(string[] errors)
        {
            var razorTagHelperErrorCodes = new[] { "RZ1034", "RZ1016", "RZ1003" };
            
            var tagHelperKeywords = new[]
            {
                "tag helper", "malformed", "start and end tag", "well-formed",
                "標籤格式", "開始標籤", "結束標籤"
            };

            return errors.Any(error =>
                razorTagHelperErrorCodes.Any(code => error.Contains(code)) ||
                tagHelperKeywords.Any(keyword => error.ToLower().Contains(keyword.ToLower())));
        }

        private bool HasDependencyInjectionErrors(string[] errors)
        {
            var diErrorKeywords = new[]
            {
                "Unable to resolve service for type",
                "InvalidOperationException", 
                "while attempting to activate",
                "ActivatorUtilities.ThrowHelperUnableToResolveService",
                "ServiceProvider",
                "dependency injection", "DI container", 
                "service registration", "服務註冊",
                "無法解析服務", "依賴注入"
            };

            var diErrorPatterns = new[]
            {
                "Microsoft.Extensions.DependencyInjection.ActivatorUtilities",
                "Microsoft.AspNetCore.Mvc.Controllers.ControllerFactoryProvider",
                "Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker"
            };

            return errors.Any(error =>
                diErrorKeywords.Any(keyword => error.ToLower().Contains(keyword.ToLower())) ||
                diErrorPatterns.Any(pattern => error.Contains(pattern)));
        }

        private bool HasChineseCharacterErrors(string[] errors)
        {
            // 檢測中文字符相關的編譯錯誤
            var chineseCharacterErrorCodes = new[]
            {
                "CS1056", "CS1002", "CS1003", "CS1001", "CS1022", "CS1031", "CS1026", "CS8124", "CS0116"
            };

            var chineseCharacterKeywords = new[]
            {
                "未預期的字元", "unexpected character",
                "必須是 ;", "必須是 ,", "語法錯誤",
                "必須是識別項", "必須是類型",
                "，", "。", "：", "；", "、", "「", "」", "『", "』", "（", "）", "【", "】"
            };

            // 檢查是否有中文標點符號錯誤
            return errors.Any(error =>
                chineseCharacterErrorCodes.Any(code => error.Contains(code)) &&
                (error.Contains("未預期的字元") || 
                 chineseCharacterKeywords.Any(keyword => error.Contains(keyword))));
        }

        /// <summary>
        /// 檢測 Layout 檔案中的變數作用域錯誤
        /// </summary>
        private bool HasLayoutVariableScopeErrors(string[] errors, string filePath)
        {
            // 檢查是否為 Layout 檔案
            if (!IsLayoutFile(filePath))
                return false;

            // Layout 檔案變數作用域錯誤的特徵
            var layoutScopeErrorCodes = new[] { "CS0103" }; // 名稱不存在於目前的內容中

            var layoutScopeKeywords = new[]
            {
                "名稱", "不存在於目前的內容中",
                "does not exist in the current context",
                "The name", "title", "description", "pageTitle"
            };

            return errors.Any(error =>
                layoutScopeErrorCodes.Any(code => error.Contains(code)) &&
                layoutScopeKeywords.Any(keyword => error.ToLower().Contains(keyword.ToLower())));
        }

        /// <summary>
        /// 檢測一般 Razor 語法錯誤
        /// </summary>
        private bool HasRazorSyntaxErrors(string[] errors)
        {
            var razorSyntaxErrorCodes = new[]
            {
                "RZ1034", "RZ1016", "RZ1003", "CS0103", "CS1056"
            };

            var razorSyntaxKeywords = new[]
            {
                "@model", "model", "@using", "using", "@section", "section",
                "Tag helpers must have a start and end tag",
                "Attributes must be well-formed",
                "The directive 'using' expects a namespace",
                "missing", "readonly"
            };

            return errors.Any(error =>
                razorSyntaxErrorCodes.Any(code => error.Contains(code)) ||
                razorSyntaxKeywords.Any(keyword => error.ToLower().Contains(keyword.ToLower())));
        }

        /// <summary>
        /// 檢查是否為 Layout 檔案
        /// </summary>
        private bool IsLayoutFile(string filePath)
        {
            return !string.IsNullOrEmpty(filePath) && 
                   (filePath.EndsWith("_Layout.cshtml", StringComparison.OrdinalIgnoreCase) ||
                    filePath.Contains("_Layout", StringComparison.OrdinalIgnoreCase));
        }

        private async Task WriteFilesToDiskAsync(List<ConvertedFile> files, string outputDirectory)
        {
            foreach (var file in files.Where(f => f.IsConverted && !string.IsNullOrEmpty(f.ConvertedContent)))
            {
                var outputPath = Path.Combine(outputDirectory, file.ConvertedPath ?? file.OriginalPath);
                var outputDir = Path.GetDirectoryName(outputPath);
                
                if (!string.IsNullOrEmpty(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                await File.WriteAllTextAsync(outputPath, file.ConvertedContent);
            }
        }
    }

    public class BuildResult
    {
        public bool IsSuccess { get; set; }
        public string Output { get; set; } = string.Empty;
        public string[] Errors { get; set; } = Array.Empty<string>();
    }

    public class FixResult
    {
        public bool IsFixed { get; set; }
        public List<string> FixedFiles { get; set; } = new();
    }

    public class CompilationValidationResult
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
        public string[] Errors { get; set; } = Array.Empty<string>();
        public List<string> FixedFiles { get; set; } = new();
    }
}