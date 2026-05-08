using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// 階段 2: 商業邏輯分析師 Agent
    /// 負責分析檔案間的依賴關係和資料流
    /// </summary>
    public class BusinessAnalystAgent
    {
        private readonly ILogger<BusinessAnalystAgent> _logger;
        private readonly ILLMProviderService _llmService;

        public BusinessAnalystAgent(
            ILogger<BusinessAnalystAgent> logger,
            ILLMProviderService llmService)
        {
            _logger = logger;
            _llmService = llmService;
        }

        public async Task<BusinessLogicAnalysis> AnalyzeBusinessLogic(
            AnalysisResult analysisResult,
            ArchitectureDesign architecture)
        {
            _logger.LogInformation("📊 階段 2: 商業邏輯分析師開始分析...");

            var prompt = BuildBusinessAnalysisPrompt(analysisResult, architecture);
            
            _logger.LogInformation("📝 發送商業邏輯分析請求到 LLM...");
            var llmResponse = await _llmService.SendRequestAsync(prompt);

            _logger.LogInformation("📊 解析商業邏輯分析 JSON...");
            var analysis = ParseBusinessLogicAnalysis(llmResponse);

            _logger.LogInformation($"✅ 商業邏輯分析完成: {analysis.Dependencies.Count} 個組件依賴");
            
            return analysis;
        }

        private string BuildBusinessAnalysisPrompt(
            AnalysisResult analysisResult, 
            ArchitectureDesign architecture)
        {
            // 🔴 Step 1: Build SystemFunctions section (PRIMARY source)
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("== 🔴 第一步: 分析 SystemFunctions (業務邏輯需求) 🔴 ==");
            sb.AppendLine();
            sb.AppendLine("**這是商業邏輯分析的主要依據！你需要為以下每個功能分析資料流、驗證規則和業務邏輯。**");
            sb.AppendLine();

            bool hasSystemFunctions = false;
            int functionCount = 0;
            var functionList = new List<string>();

            foreach (var file in analysisResult.AnalyzedFiles)
            {
                if (file.SystemFunctions != null && file.SystemFunctions.Any())
                {
                    hasSystemFunctions = true;
                    sb.AppendLine($"📄 來源檔案: {System.IO.Path.GetFileName(file.FilePath)}");
                    sb.AppendLine();
                    
                    foreach (var func in file.SystemFunctions)
                    {
                        functionCount++;
                        sb.AppendLine($"【功能 #{functionCount}】");
                        sb.AppendLine($"  🆔 功能編號: {func.FunctionId}");
                        sb.AppendLine($"  📌 功能名稱: {func.FunctionName}");
                        sb.AppendLine($"  📝 說明: {func.Description ?? "無"}");
                        sb.AppendLine($"  💎 業務價值: {func.BusinessValue ?? "無"}");
                        sb.AppendLine($"  🎯 複雜度: {func.ComplexityLevel ?? "Medium"}");
                        
                        if (func.RelatedPages != null && func.RelatedPages.Any())
                        {
                            sb.AppendLine($"  🔗 相關頁面: {string.Join(", ", func.RelatedPages)}");
                        }
                        
                        sb.AppendLine();
                        functionList.Add($"{func.FunctionName} (ID: {func.FunctionId})");
                    }
                }
            }

            if (hasSystemFunctions)
            {
                sb.AppendLine("════════════════════════════════════════════════════════════");
                sb.AppendLine($"✅ **總計需要分析 {functionCount} 個功能的業務邏輯**:");
                for (int i = 0; i < functionList.Count; i++)
                {
                    sb.AppendLine($"   {i + 1}. {functionList[i]}");
                }
                sb.AppendLine();
                sb.AppendLine("📋 **你的業務邏輯分析任務**:");
                sb.AppendLine($"   1. 為上述 {functionCount} 個功能分別分析資料流向");
                sb.AppendLine($"   2. 識別各功能的驗證規則和業務規則");
                sb.AppendLine($"   3. 定義成功/失敗的處理邏輯");
                sb.AppendLine($"   4. ❌ 絕對不要分析這 {functionCount} 個功能以外的任何邏輯");
                sb.AppendLine("════════════════════════════════════════════════════════════");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("⚠️ 未找到 SystemFunctions 資訊，將使用檔案分析作為備選方案。");
                sb.AppendLine();
            }

            var systemFunctionsSection = sb.ToString();

            // Step 2: Build detailed file analysis (secondary reference)
            var filesDetailJson = JsonSerializer.Serialize(
                analysisResult.AnalyzedFiles.Select(f => new
                {
                    FileName = System.IO.Path.GetFileName(f.FileName),
                    Role = f.ArchitecturalRole,
                    Summary = f.ClassSummary,
                    Dependencies = f.ClassDependencies?.Select(d => new
                    {
                        d.DependencyName,
                        d.Usage
                    }),
                    Methods = f.Methods?.Select(m => new
                    {
                        m.MethodSignature,
                        m.Summary,
                        LogicSteps = m.LogicSteps
                    }),
                    QualityAnalysis = f.QualityAnalysis
                }),
                new JsonSerializerOptions { WriteIndented = true }
            );

            var architectureJson = JsonSerializer.Serialize(architecture, 
                new JsonSerializerOptions { WriteIndented = true });

            var prompt = $@"你是商業邏輯分析專家,負責理解應用程式的業務流程與資料流。

== 任務 ==
請分析 ASP.NET Web Forms 專案的商業邏輯,理解每個功能的資料流向、驗證規則、成功/失敗處理邏輯。

{systemFunctionsSection}

== 已設計的架構 ==
{architectureJson}

== 原始專案檔案詳細分析 (輔助參考) ==
{filesDetailJson}

== 分析要求 ==
1. **依賴關係**: 分析每個 Controller 需要哪些 Service、Model、View
2. **資料流**: 追蹤每個功能的輸入、處理、輸出流程
3. **驗證規則**: 識別所有的輸入驗證需求
4. **業務規則**: 提取隱含的業務邏輯規則
5. **錯誤處理**: 識別成功和失敗的處理路徑

== 特別注意 ==
- 保留原始驗證邏輯 (例如: Login.aspx.cs 的帳號密碼驗證)
- 識別所有頁面導向邏輯 (Response.Redirect)
- 提取資料驗證規則 (必填、長度限制等)
- 分析錯誤訊息顯示邏輯

== 輸出格式要求 ==

**重要格式規則**:
1. ""success"" 和 ""failure"" 欄位必須是 **string 類型** (不能是 array 或 object)
2. ""validation"" 欄位必須是 **string array** (字串陣列)
3. 如果沒有失敗處理,""failure"" 請填 ""No failure handling"" 或 ""N/A"" (不要留空)

範例格式:
```json
{{
  ""dependencies"": {{
    ""HomeController"": {{
      ""services"": [""INavigationService""],
      ""models"": [],
      ""views"": [""Index.cshtml""]
    }},
    ""AuthController"": {{
      ""services"": [""IAuthService""],
      ""models"": [""LoginViewModel""],
      ""views"": [""Login.cshtml""]
    }}
  }},
  ""dataFlows"": {{
    ""Login"": {{
      ""input"": ""LoginViewModel (Username, Password)"",
      ""validation"": [
        ""Username required"",
        ""Password required"",
        ""Username validation via database"",
        ""Password validation via secure hash comparison""
      ],
      ""success"": ""Redirect to Home/Index with success message"",
      ""failure"": ""Display error message '帳號或密碼錯誤！' in red""
    }},
    ""GoToLogin"": {{
      ""input"": ""Button click event"",
      ""validation"": [],
      ""success"": ""Redirect to Login.aspx"",
      ""failure"": ""No failure handling""
    }}
  }},
  ""businessRules"": [
    ""🔐 使用資料庫驗證帳號密碼（不使用硬編碼）"",
    ""登入成功顯示綠色訊息,失敗顯示紅色訊息"",
    ""Default.aspx 有按鈕導向 Login.aspx"",
    ""所有頁面使用 Web Forms 的 CodeBehind 模式""
  ]
}}
```

請分析所有檔案的商業邏輯,以 JSON 格式輸出完整的依賴關係和資料流。";

            return prompt;
        }

        private BusinessLogicAnalysis ParseBusinessLogicAnalysis(string llmResponse)
        {
            try
            {
                var jsonContent = ExtractJsonFromResponse(llmResponse);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true,
                    ReadCommentHandling = JsonCommentHandling.Skip  // 🆕 跳過 JSON 註解
                };

                var analysis = JsonSerializer.Deserialize<BusinessLogicAnalysis>(jsonContent, options);
                
                if (analysis == null)
                {
                    throw new Exception("無法解析商業邏輯分析 JSON");
                }

                return analysis;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 解析商業邏輯分析 JSON 失敗");
                
                // 返回空的分析結果
                return new BusinessLogicAnalysis
                {
                    Dependencies = new Dictionary<string, ComponentDependencies>(),
                    DataFlows = new Dictionary<string, DataFlowDefinition>(),
                    BusinessRules = new List<string>()
                };
            }
        }

        private string ExtractJsonFromResponse(string response)
        {
            // 嘗試提取 JSON 內容
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            string jsonContent = response;

            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                jsonContent = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
            }
            else
            {
                // 嘗試提取 ```json 標記中的內容
                var codeBlockPattern = @"```(?:json)?\s*(\{[\s\S]*?\})\s*```";
                var match = System.Text.RegularExpressions.Regex.Match(response, codeBlockPattern);
                if (match.Success)
                {
                    jsonContent = match.Groups[1].Value;
                }
            }

            // 🆕 清理 JSON 註解（備用方案，如果 JsonCommentHandling.Skip 不夠用）
            jsonContent = RemoveJsonComments(jsonContent);

            return jsonContent;
        }

        private string RemoveJsonComments(string json)
        {
            // 移除單行註解 // ...
            var lines = json.Split('\n');
            var cleanedLines = new List<string>();

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                
                // 跳過空行
                if (string.IsNullOrWhiteSpace(trimmedLine))
                {
                    cleanedLines.Add(line);
                    continue;
                }

                // 查找 // 註解的位置（但要注意不是在字符串內）
                var commentIndex = -1;
                var inString = false;
                var escapeNext = false;

                for (int i = 0; i < line.Length; i++)
                {
                    if (escapeNext)
                    {
                        escapeNext = false;
                        continue;
                    }

                    if (line[i] == '\\')
                    {
                        escapeNext = true;
                        continue;
                    }

                    if (line[i] == '"')
                    {
                        inString = !inString;
                    }

                    if (!inString && i < line.Length - 1 && line[i] == '/' && line[i + 1] == '/')
                    {
                        commentIndex = i;
                        break;
                    }
                }

                if (commentIndex >= 0)
                {
                    var cleanedLine = line.Substring(0, commentIndex).TrimEnd();
                    if (!string.IsNullOrWhiteSpace(cleanedLine))
                    {
                        cleanedLines.Add(cleanedLine);
                    }
                }
                else
                {
                    cleanedLines.Add(line);
                }
            }

            return string.Join("\n", cleanedLines);
        }
    }
}
