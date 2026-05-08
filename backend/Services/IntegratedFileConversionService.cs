using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 整合型檔案轉換服務 - 結合所有優化的 prompt 和策略
    /// </summary>
    public class IntegratedFileConversionService
    {
        private readonly ILLMProviderService _llmProvider;
        private readonly PromptLoaderService _promptLoader;
        private readonly ILogger<IntegratedFileConversionService> _logger;

        public IntegratedFileConversionService(
            ILLMProviderService llmProvider,
            PromptLoaderService promptLoader,
            ILogger<IntegratedFileConversionService> logger)
        {
            _llmProvider = llmProvider;
            _promptLoader = promptLoader;
            _logger = logger;
        }

        /// <summary>
        /// 智能檔案轉換 - 根據檔案類型使用最適合的轉換策略
        /// </summary>
        public async Task<string> ConvertFileWithSmartStrategyAsync(string filePath, string content, string targetFramework = "net8.0")
        {
            try
            {
                _logger.LogInformation("🧠 開始智能檔案轉換: {FilePath}", filePath);

                // 第一階段：檔案類型識別和策略選擇
                var fileType = IdentifyFileType(filePath);
                var strategy = await GetConversionStrategyAsync(fileType, filePath);

                _logger.LogInformation("📂 檔案類型: {FileType}, 策略: {Strategy}", fileType, strategy.FileType);

                // 第二階段：預防性品質檢查
                var qualityChecks = PerformPreventiveQualityChecks(content, fileType);
                
                if (qualityChecks.HasCriticalIssues)
                {
                    _logger.LogWarning("⚠️ 發現嚴重品質問題，先進行修復");
                    content = await FixCriticalIssuesAsync(content, qualityChecks);
                }

                // 第三階段：選擇最適合的轉換 prompt
                var promptName = SelectConversionPrompt(fileType, strategy);
                var convertedContent = await ExecuteConversionAsync(promptName, filePath, content, targetFramework, strategy);

                // 第四階段：後轉換品質驗證
                var finalValidation = ValidateConvertedContent(convertedContent, fileType);
                
                if (!finalValidation.IsValid)
                {
                    _logger.LogWarning("❌ 轉換結果驗證失敗，進行修復");
                    convertedContent = await FixConversionIssuesAsync(convertedContent, finalValidation, fileType);
                }

                _logger.LogInformation("✅ 智能檔案轉換完成: {FilePath}", filePath);
                return convertedContent;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 智能檔案轉換失敗: {FilePath}", filePath);
                throw;
            }
        }

        /// <summary>
        /// 識別檔案類型
        /// </summary>
        private FileType IdentifyFileType(string filePath)
        {
            var fileName = Path.GetFileName(filePath).ToLower();
            var extension = Path.GetExtension(filePath).ToLower();

            // Layout 檔案 - 最高優先級
            if (fileName.Contains("_layout"))
                return FileType.Layout;

            // Razor 檔案
            if (extension == ".cshtml" || extension == ".razor")
            {
                if (fileName.Contains("_viewstart") || fileName.Contains("_viewimports"))
                    return FileType.RazorSpecial;
                return FileType.View;
            }

            // Controller 檔案
            if (fileName.Contains("controller") && extension == ".cs")
                return FileType.Controller;

            // Model 檔案
            if ((fileName.Contains("model") || fileName.Contains("viewmodel") || fileName.Contains("dto")) && extension == ".cs")
                return FileType.Model;

            // Service 檔案
            if ((fileName.Contains("service") || fileName.Contains("repository")) && extension == ".cs")
                return FileType.Service;

            // 配置檔案
            if (fileName == "program.cs" || fileName == "startup.cs" || extension == ".json")
                return FileType.Configuration;

            // 預設為 C# 檔案
            if (extension == ".cs")
                return FileType.CSharp;

            return FileType.Other;
        }

        /// <summary>
        /// 根據檔案類型獲取轉換策略
        /// </summary>
        private async Task<FileConversionStrategy> GetConversionStrategyAsync(FileType fileType, string filePath)
        {
            var strategyPrompt = await _promptLoader.LoadPromptAsync("SmartConversionStrategy");
            
            var strategyRequest = $@"
檔案路徑: {filePath}
檔案類型: {fileType}

請根據檔案類型選擇最適合的轉換策略，並返回 JSON 格式的策略資訊。
";

            var response = await _llmProvider.SendRequestAsync(strategyRequest + "\n\n" + strategyPrompt);
            
            try
            {
                return JsonSerializer.Deserialize<FileConversionStrategy>(response) ?? new FileConversionStrategy
                {
                    FileType = fileType.ToString(),
                    RiskLevel = "Medium",
                    Strategy = "標準轉換策略",
                    ChecksRequired = ["基本語法檢查"],
                    CommonPitfalls = ["常見轉換問題"],
                    QualityGates = ["編譯成功檢查"]
                };
            }
            catch (JsonException)
            {
                // 如果 JSON 解析失敗，使用預設策略
                return GetDefaultStrategy(fileType);
            }
        }

        /// <summary>
        /// 預防性品質檢查
        /// </summary>
        private QualityCheckResult PerformPreventiveQualityChecks(string content, FileType fileType)
        {
            var result = new QualityCheckResult();

            // 中文字符污染檢查 - 最高優先級
            if (HasChineseCharacterPollution(content))
            {
                result.HasCriticalIssues = true;
                result.Issues.Add(new ConversionQualityIssue 
                { 
                    Type = "ChineseCharacterPollution",
                    Severity = "Critical",
                    Description = "檢測到中文字符污染，將導致編譯失敗"
                });
            }

            // Layout 檔案特殊檢查
            if (fileType == FileType.Layout)
            {
                if (HasLayoutVariableScopeIssues(content))
                {
                    result.HasCriticalIssues = true;
                    result.Issues.Add(new ConversionQualityIssue
                    {
                        Type = "LayoutVariableScope",
                        Severity = "Critical",
                        Description = "Layout 檔案中存在變數作用域錯誤"
                    });
                }
            }

            // Razor 檔案檢查
            if (fileType == FileType.View || fileType == FileType.Layout)
            {
                if (HasRazorSyntaxIssues(content))
                {
                    result.Issues.Add(new ConversionQualityIssue
                    {
                        Type = "RazorSyntax",
                        Severity = "High",
                        Description = "檢測到 Razor 語法問題"
                    });
                }
            }

            return result;
        }

        /// <summary>
        /// 選擇轉換 prompt
        /// </summary>
        private string SelectConversionPrompt(FileType fileType, FileConversionStrategy strategy)
        {
            return fileType switch
            {
                FileType.Layout => "LayoutFileValidator",
                FileType.View => "RazorSyntaxValidator", 
                FileType.Controller => "DependencyInjectionValidator",
                FileType.Model => "EnhancedFileConversionPrompt",
                FileType.Service => "EnhancedFileConversionPrompt",
                FileType.Configuration => "EnhancedFileConversionPrompt",
                _ => "EnhancedFileConversionPrompt"
            };
        }

        /// <summary>
        /// 執行轉換
        /// </summary>
        private async Task<string> ExecuteConversionAsync(string promptName, string filePath, string content, 
            string targetFramework, FileConversionStrategy strategy)
        {
            var prompt = await _promptLoader.LoadPromptAsync(promptName);
            
            var conversionRequest = $@"
檔案路徑: {filePath}
目標框架: {targetFramework}
轉換策略: {strategy.Strategy}
品質要求: {string.Join(", ", strategy.QualityGates)}

原始程式碼:
```
{content}
```

請根據上述資訊進行轉換，確保：
1. 遵循指定的轉換策略
2. 通過所有品質檢查點
3. 避免常見的轉換陷阱
";

            var fullPrompt = $"轉換檔案: {Path.GetFileName(filePath)}\n\n{conversionRequest}\n\n{prompt}";
            return await _llmProvider.SendRequestAsync(fullPrompt);
        }

        /// <summary>
        /// 修復嚴重問題
        /// </summary>
        private async Task<string> FixCriticalIssuesAsync(string content, QualityCheckResult qualityChecks)
        {
            foreach (var issue in qualityChecks.Issues.Where(i => i.Severity == "Critical"))
            {
                switch (issue.Type)
                {
                    case "ChineseCharacterPollution":
                        var cleanerPrompt = await _promptLoader.LoadPromptAsync("ChineseCharacterCleaner");
                        var cleanPrompt = $"清理中文字符污染\n\n{content}\n\n{cleanerPrompt}";
                        content = await _llmProvider.SendRequestAsync(cleanPrompt);
                        break;
                    
                    case "LayoutVariableScope":
                        var layoutPrompt = await _promptLoader.LoadPromptAsync("LayoutFileValidator");
                        var layoutFixPrompt = $"修復 Layout 變數作用域\n\n{content}\n\n{layoutPrompt}";
                        content = await _llmProvider.SendRequestAsync(layoutFixPrompt);
                        break;
                }
            }

            return content;
        }

        /// <summary>
        /// 驗證轉換結果
        /// </summary>
        private ValidationResult ValidateConvertedContent(string convertedContent, FileType fileType)
        {
            var result = new ValidationResult { IsValid = true };

            // 基本語法檢查
            if (string.IsNullOrWhiteSpace(convertedContent))
            {
                result.IsValid = false;
                result.Issues.Add("轉換結果為空");
                return result;
            }

            // 檔案類型特定驗證
            switch (fileType)
            {
                case FileType.Layout:
                    if (HasLayoutVariableScopeIssues(convertedContent))
                    {
                        result.IsValid = false;
                        result.Issues.Add("Layout 檔案仍存在變數作用域問題");
                    }
                    break;

                case FileType.View:
                    if (HasRazorSyntaxIssues(convertedContent))
                    {
                        result.IsValid = false;
                        result.Issues.Add("Razor 檔案仍存在語法問題");
                    }
                    break;
            }

            return result;
        }

        /// <summary>
        /// 修復轉換問題
        /// </summary>
        private async Task<string> FixConversionIssuesAsync(string content, ValidationResult validation, FileType fileType)
        {
            var fixPrompt = fileType switch
            {
                FileType.Layout => "LayoutFileValidator",
                FileType.View => "RazorQualityValidator",
                _ => "RazorSyntaxValidator"
            };

            var prompt = await _promptLoader.LoadPromptAsync(fixPrompt);
            var issuesDescription = string.Join(", ", validation.Issues);
            
            var fixRequest = $@"
發現的問題: {issuesDescription}

需要修復的程式碼:
```
{content}
```

請修復上述問題，確保符合品質要求。
";

            var fullFixPrompt = $"修復轉換問題\n\n{fixRequest}\n\n{prompt}";
            return await _llmProvider.SendRequestAsync(fullFixPrompt);
        }

        #region 輔助方法

        private FileConversionStrategy GetDefaultStrategy(FileType fileType)
        {
            return new FileConversionStrategy
            {
                FileType = fileType.ToString(),
                RiskLevel = fileType == FileType.Layout ? "Critical" : "Medium",
                Strategy = "標準轉換流程",
                ChecksRequired = ["語法檢查", "編譯驗證"],
                CommonPitfalls = ["常見轉換錯誤"],
                QualityGates = ["編譯成功"]
            };
        }

        private bool HasChineseCharacterPollution(string content)
        {
            var chineseChars = new[] { "，", "。", "：", "；", "、", "「", "」", "『", "』", "（", "）", "【", "】" };
            return chineseChars.Any(content.Contains);
        }

        private bool HasLayoutVariableScopeIssues(string content)
        {
            // 檢查是否有在 @{} 區塊中定義變數後在 HTML 中使用的模式
            return content.Contains("@{") && content.Contains("var ") && 
                   (content.Contains("@title") || content.Contains("@description"));
        }

        private bool HasRazorSyntaxIssues(string content)
        {
            // 檢查常見的 Razor 語法問題
            return content.Contains("model ") && !content.Contains("@model") ||
                   content.Contains("using ") && !content.Contains("@using") ||
                   content.Contains("section ") && !content.Contains("@section");
        }

        #endregion
    }

    #region 支援模型

    public enum FileType
    {
        Layout,
        View,
        Controller,
        Model,
        Service,
        Configuration,
        RazorSpecial,
        CSharp,
        Other
    }

    public class FileConversionStrategy
    {
        public string FileType { get; set; } = "";
        public string RiskLevel { get; set; } = "";
        public string Strategy { get; set; } = "";
        public List<string> ChecksRequired { get; set; } = new();
        public List<string> CommonPitfalls { get; set; } = new();
        public List<string> QualityGates { get; set; } = new();
    }

    public class QualityCheckResult
    {
        public bool HasCriticalIssues { get; set; }
        public List<ConversionQualityIssue> Issues { get; set; } = new();
    }

    public class ConversionQualityIssue
    {
        public string Type { get; set; } = "";
        public string Severity { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class ValidationResult
    {
        public bool IsValid { get; set; }
        public List<string> Issues { get; set; } = new();
    }

    #endregion
}