using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// 階段 3: UI/UX 設計師 Agent (優化版 - 減少 80% token 消耗)
    /// 負責設計現代化的使用者介面
    /// </summary>
    public class UIDesignerAgent
    {
        private readonly ILogger<UIDesignerAgent> _logger;
        private readonly ILLMProviderService _llmService;

        public UIDesignerAgent(
            ILogger<UIDesignerAgent> logger,
            ILLMProviderService llmService)
        {
            _logger = logger;
            _llmService = llmService;
        }

        public async Task<UIDesign> DesignUI(
            AnalysisResult analysisResult,
            BusinessLogicAnalysis businessLogic)
        {
            _logger.LogInformation("🎨 階段 3: UI/UX 設計師開始設計...");

            var prompt = BuildUIDesignPrompt(analysisResult, businessLogic);
            
            _logger.LogInformation("📝 發送 UI 設計請求到 LLM (優化版 prompt)...");
            var llmResponse = await _llmService.SendRequestAsync(prompt);

            _logger.LogInformation("📊 解析 UI 設計 JSON...");
            var design = ParseUIDesign(llmResponse);

            _logger.LogInformation($"✅ UI 設計完成: {design.Pages.Count} 個頁面");
            
            return design;
        }

        private string BuildUIDesignPrompt(
            AnalysisResult analysisResult, 
            BusinessLogicAnalysis businessLogic)
        {
            // ✨ 優化版: 大幅精簡 prompt,減少 80% token 消耗
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("== 功能清單 ==");

            int functionCount = 0;
            foreach (var file in analysisResult.AnalyzedFiles)
            {
                if (file.SystemFunctions != null && file.SystemFunctions.Any())
                {
                    foreach (var func in file.SystemFunctions)
                    {
                        functionCount++;
                        sb.AppendLine($"{functionCount}. {func.FunctionName}");
                        if (!string.IsNullOrEmpty(func.Description))
                            sb.AppendLine($"   {func.Description}");
                        if (func.RelatedPages != null && func.RelatedPages.Any())
                            sb.AppendLine($"   頁面: {string.Join(", ", func.RelatedPages)}");
                    }
                }
            }

            // ✨ 精簡 UI 檔案資訊
            var uiFiles = analysisResult.AnalyzedFiles
                .Where(f => f.FileName.EndsWith(".aspx") || 
                           f.ArchitecturalRole?.Contains("UI") == true ||
                           f.ArchitecturalRole?.Contains("視圖") == true)
                .Take(10)
                .Select(f => new
                {
                    FileName = System.IO.Path.GetFileName(f.FileName),
                    Summary = !string.IsNullOrEmpty(f.ClassSummary) && f.ClassSummary.Length > 150 
                        ? f.ClassSummary.Substring(0, 150) + "..." 
                        : f.ClassSummary,
                    UIElements = f.PageFunctions?.SelectMany(pf => pf.UIElements ?? new List<UIElement>())
                        .Take(20)
                        .Select(ui => $"{ui.ElementType}:{ui.ElementName}")
                        .ToList()
                });

            var uiFilesJson = JsonSerializer.Serialize(uiFiles, 
                new JsonSerializerOptions { WriteIndented = false });

            // ✨ 精簡商業邏輯
            var businessSummary = new
            {
                Dependencies = businessLogic.Dependencies?.Keys.Take(5).ToList(),
                DataFlows = businessLogic.DataFlows?.Keys.Take(3).ToList(),
                BusinessRules = businessLogic.BusinessRules?.Take(5).ToList()
            };
            var businessLogicJson = JsonSerializer.Serialize(businessSummary, 
                new JsonSerializerOptions { WriteIndented = false });

            // ✨ 大幅精簡的 prompt
            var prompt = $@"你是 UI 設計師,請為 ASP.NET Core Razor Pages 設計介面。

{sb}

== UI 參考 ==
{uiFilesJson}

== 商業邏輯 ==
{businessLogicJson}

== 設計要求 ==
- Bootstrap 5 響應式設計
- 配色: primary #0d6efd, success #28a745, danger #dc3545
- Font Awesome 圖示
- 圓角 (rounded-3)、陰影 (shadow-sm)

== 輸出 JSON ==
```json
{{
  ""designSystem"": {{
    ""colors"": {{""primary"":""#0d6efd"",""secondary"":""#6c757d"",""success"":""#28a745"",""danger"":""#dc3545""}},
    ""typography"": {{""fontFamily"":""'Segoe UI',sans-serif"",""baseSize"":""16px""}},
    ""spacing"": {{""small"":""0.5rem"",""medium"":""1rem"",""large"":""1.5rem""}},
    ""borderRadius"": {{""small"":""0.25rem"",""medium"":""0.375rem"",""large"":""0.5rem""}},
    ""shadows"": {{""small"":""0 0.125rem 0.25rem rgba(0,0,0,0.075)"",""medium"":""0 0.5rem 1rem rgba(0,0,0,0.15)""}}
  }},
  ""pages"": {{
    ""PageName"": {{
      ""layout"":""_Layout.cshtml"",
      ""pageTitle"":""頁面標題"",
      ""sections"":[""Header"",""Content""],
      ""components"":[
        {{
          ""type"":""form"",
          ""title"":""表單標題"",
          ""containerClass"":""card shadow rounded-3"",
          ""fields"":[
            {{""name"":""FieldName"",""label"":""標籤"",""type"":""text"",""placeholder"":""提示"",""validation"":""required"",""class"":""form-control"",""icon"":""fas fa-user""}}
          ],
          ""buttons"":[
            {{""text"":""送出"",""action"":""submit"",""class"":""btn btn-primary"",""icon"":""fas fa-check""}}
          ]
        }}
      ],
      ""styling"":{{""framework"":""Bootstrap 5"",""customClasses"":[""rounded-3""]}}
    }}
  }}
}}
```

重要: validation 必須是 string,例如 ""required,email"" 或空字串 """"。為每個功能設計對應頁面。";

            return prompt;
        }

        private UIDesign ParseUIDesign(string llmResponse)
        {
            try
            {
                var jsonContent = ExtractJsonFromResponse(llmResponse);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true,
                    ReadCommentHandling = JsonCommentHandling.Skip
                };

                var design = JsonSerializer.Deserialize<UIDesign>(jsonContent, options);
                
                if (design == null)
                {
                    throw new Exception("無法解析 UI 設計 JSON");
                }

                return design;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 解析 UI 設計 JSON 失敗");
                
                return new UIDesign
                {
                    Pages = new Dictionary<string, PageDesign>()
                };
            }
        }

        private string ExtractJsonFromResponse(string response)
        {
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            string jsonContent = response;

            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                jsonContent = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
            }
            else
            {
                var codeBlockPattern = @"```(?:json)?\s*(\{[\s\S]*?\})\s*```";
                var match = System.Text.RegularExpressions.Regex.Match(response, codeBlockPattern);
                if (match.Success)
                {
                    jsonContent = match.Groups[1].Value;
                }
            }

            jsonContent = RemoveJsonComments(jsonContent);

            return jsonContent;
        }

        private string RemoveJsonComments(string json)
        {
            var lines = json.Split('\n');
            var cleanedLines = new List<string>();

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                
                if (string.IsNullOrWhiteSpace(trimmedLine))
                {
                    cleanedLines.Add(line);
                    continue;
                }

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
