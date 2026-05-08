using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
    /// 階段 1: 系統架構師 Agent
    /// 負責分析原始專案結構,設計 .NET 8 目標架構
    /// </summary>
    public class ArchitectAgent
    {
        private readonly ILogger<ArchitectAgent> _logger;
        private readonly ILLMProviderService _llmService;
        private readonly LLMPromptRulesService _rulesService;

        public ArchitectAgent(
            ILogger<ArchitectAgent> _logger,
            ILLMProviderService llmService,
            LLMPromptRulesService rulesService)
        {
            this._logger = _logger;
            _llmService = llmService;
            _rulesService = rulesService;
        }

        public async Task<ArchitectureDesign> DesignArchitecture(AnalysisResult analysisResult)
        {
            _logger.LogInformation("🏗️ 階段 1: 系統架構師開始分析...");

            var prompt = BuildArchitectPrompt(analysisResult);
            
            // 🆕 附加關鍵規則文檔
            prompt = _rulesService.AppendRulesToPrompt(prompt, "ArchitectAgent");
            
            _logger.LogInformation("📝 發送架構設計請求到 LLM...");
            var llmResponse = await _llmService.SendRequestAsync(prompt);

            _logger.LogInformation("📊 解析架構設計 JSON...");
            var architecture = ParseArchitectureDesign(llmResponse);

            _logger.LogInformation($"✅ 架構設計完成: {architecture.Modules.Count} 個模組");
            
            return architecture;
        }

        private string BuildArchitectPrompt(AnalysisResult analysisResult)
        {
            var sb = new StringBuilder();
            
            sb.AppendLine("你是 .NET 系統架構師。你的任務很簡單：根據功能需求，直接列出需要生成的檔案。");
            sb.AppendLine();
            sb.AppendLine("== 🎯 你的任務 ==");
            sb.AppendLine();
            sb.AppendLine("**非常簡單的規則**:");
            sb.AppendLine("- 1 個功能 = 1 個 Controller + 1 個 Service 介面 + 1 個 Service 實作 + 1 個 ViewModel + 1-3 個 View");
            sb.AppendLine("- 還要更新 Dashboard 首頁");
            sb.AppendLine("- 就這樣！");
            sb.AppendLine();
            sb.AppendLine("== 📋 功能需求 (SystemFunctions) ==");
            sb.AppendLine();

            int functionCount = 0;
            var functionInfos = new List<(string Id, string Name, List<string> Pages)>();
            
            // 🔴 預先建立 Controller 對應表（用於檔案命名）
            var controllerMapping = new Dictionary<string, (string ChineseName, string ControllerName)>();
            
            foreach (var file in analysisResult.AnalyzedFiles)
            {
                if (file.FileName.Contains("Controller.cs"))
                {
                    // 提取 Controller 名稱（例如：FormQueryController.cs → FormQuery）
                    var match = System.Text.RegularExpressions.Regex.Match(file.FileName, @"(\w+)Controller\.cs");
                    if (match.Success)
                    {
                        var controllerName = match.Groups[1].Value;
                        
                        // 從路徑推導中文功能名稱（例如：最後測試\\假單查詢\\FormQueryController.cs → 假單查詢）
                        var pathParts = file.FileName.Split('\\', '/');
                        var chineseName = "未知功能";
                        
                        // 找到倒數第二層目錄（通常是功能的中文名稱）
                        if (pathParts.Length >= 2)
                        {
                            chineseName = pathParts[pathParts.Length - 2];
                        }
                        
                        controllerMapping[controllerName] = (chineseName, controllerName);
                        
                        _logger.LogInformation($"🔍 發現 Controller: {controllerName} (功能: {chineseName})");
                    }
                }
            }

            // 🔴 優先使用 Controller 檔案作為主要功能單位
            // 不要從 SystemFunctions 逐個提取，那會導致子功能被當成獨立模組
            
            // 直接基於 Controller 建立功能清單
            foreach (var kvp in controllerMapping)
            {
                var controllerName = kvp.Key;
                var (chineseName, _) = kvp.Value;
                
                functionCount++;
                sb.AppendLine($"【功能 #{functionCount}】");
                sb.AppendLine($"  功能名稱: {chineseName}");
                sb.AppendLine($"  Controller: {controllerName}Controller.cs");
                
                // 收集該 Controller 相關的 View 頁面
                var pages = new List<string>();
                var systemFunctions = new List<string>();
                
                foreach (var file in analysisResult.AnalyzedFiles)
                {
                    // 方法1: 從檔案路徑找 View（匹配 controllerName 或 chineseName）
                    if (file.FileName.Contains(".cshtml"))
                    {
                        var pathParts = file.FileName.Split('\\', '/');
                        
                        // 檢查路徑中是否包含 controllerName 或 chineseName
                        // 例如：最後測試\假單查詢\FormQuery\Index.cshtml
                        bool isMatchingView = false;
                        
                        foreach (var part in pathParts)
                        {
                            if (part.Equals(controllerName, StringComparison.OrdinalIgnoreCase) ||
                                part.Equals(chineseName, StringComparison.OrdinalIgnoreCase))
                            {
                                isMatchingView = true;
                                break;
                            }
                        }
                        
                        if (isMatchingView)
                        {
                            // 提取 View 檔案名稱（包含前置 _ 的 partial view）
                            var viewFileName = pathParts[pathParts.Length - 1];
                            var viewName = viewFileName.Replace(".cshtml", "");
                            
                            // 不重複添加
                            var viewPath = $"{controllerName}/{viewName}";
                            if (!pages.Contains(viewPath))
                            {
                                pages.Add(viewPath);
                                _logger.LogInformation($"   📄 找到 View: {viewPath}");
                            }
                        }
                    }
                    
                    // 方法2: 從 SystemFunction 的 RelatedPages 提取
                    if (file.SystemFunctions != null && file.SystemFunctions.Any())
                    {
                        foreach (var sysFunc in file.SystemFunctions)
                        {
                            if (sysFunc.RelatedPages != null && sysFunc.RelatedPages.Any())
                            {
                                foreach (var relatedPage in sysFunc.RelatedPages)
                                {
                                    // RelatedPages 格式：FormQuery/Index
                                    if (relatedPage.StartsWith(controllerName + "/", StringComparison.OrdinalIgnoreCase))
                                    {
                                        if (!pages.Contains(relatedPage))
                                        {
                                            pages.Add(relatedPage);
                                            _logger.LogInformation($"   📄 從 SystemFunction 找到 View: {relatedPage}");
                                        }
                                    }
                                }
                            }
                            
                            // 收集 SystemFunctions 資訊（用於顯示功能說明）
                            systemFunctions.Add($"{sysFunc.FunctionName}: {sysFunc.Description}");
                        }
                    }
                }
                
                // 如果沒找到 View，至少加一個 Index
                if (!pages.Any())
                {
                    pages.Add($"{controllerName}/Index");
                    _logger.LogWarning($"   ⚠️ 未找到 {controllerName} 的 View，預設使用 Index");
                }
                
                sb.AppendLine($"  推測檔案:");
                sb.AppendLine($"    - Controllers/{controllerName}Controller.cs");
                sb.AppendLine($"    - Services/I{controllerName}Service.cs");
                sb.AppendLine($"    - Services/{controllerName}Service.cs");
                sb.AppendLine($"    - Models/{controllerName}ViewModel.cs");
                foreach (var page in pages)
                {
                    sb.AppendLine($"    - Views/{page}.cshtml");
                }
                
                if (systemFunctions.Any())
                {
                    sb.AppendLine($"  包含的子功能:");
                    foreach (var sf in systemFunctions.Take(5)) // 最多顯示 5 個
                    {
                        sb.AppendLine($"    • {sf}");
                    }
                }
                
                functionInfos.Add((
                    $"FUNC_{functionCount:D3}", 
                    chineseName, 
                    pages
                ));
                sb.AppendLine();
            }

            // 🟡 如果沒有找到 Controller，才從 PageFunctions 提取（極端備選方案）
            if (functionCount == 0)
            {
                sb.AppendLine("⚠️ 未找到 Controller 檔案，嘗試從 PageFunctions 提取功能...");
                sb.AppendLine();
                
                // 從 PageFunctions 補充功能描述
                foreach (var file in analysisResult.AnalyzedFiles)
                {
                    if (file.PageFunctions != null && file.PageFunctions.Any())
                    {
                        sb.AppendLine($"   📄 從 View 發現功能: {file.FileName}");
                        foreach (var pageFunc in file.PageFunctions.Take(3))
                        {
                            sb.AppendLine($"      - {pageFunc.FunctionName}: {pageFunc.Description ?? "無描述"}");
                        }
                        sb.AppendLine();
                    }
                }
            }

            if (functionCount == 0)
            {
                sb.AppendLine("❌ 未找到 SystemFunctions 或 PageFunctions！無法繼續。");
                return sb.ToString();
            }

            sb.AppendLine("════════════════════════════════════════════════════════════");
            sb.AppendLine($"✅ **總計: {functionCount} 個功能**");
            sb.AppendLine("════════════════════════════════════════════════════════════");
            sb.AppendLine();
            
            // 🆕 加入使用者定義的錯誤代碼
            if (analysisResult.ErrorCodes != null && analysisResult.ErrorCodes.Any())
            {
                sb.AppendLine("== 🚨 錯誤代碼規範 (ErrorCodes) ==");
                sb.AppendLine();
                sb.AppendLine("系統需要使用以下標準化的錯誤代碼，請在架構設計中規劃 ErrorCodes 常數類別：");
                sb.AppendLine();
                
                for (int i = 0; i < analysisResult.ErrorCodes.Count; i++)
                {
                    sb.AppendLine($"  {i + 1}. {analysisResult.ErrorCodes[i]}");
                }
                
                sb.AppendLine();
                sb.AppendLine("**架構規劃要求**:");
                sb.AppendLine("  - 在 Models/ 目錄下建立 ErrorCodes.cs 常數類別");
                sb.AppendLine("  - 所有 API 回應統一使用 ApiResponse<T> 包裝");
                sb.AppendLine("  - 錯誤時返回對應的 ErrorCode 和訊息");
                sb.AppendLine();
                
                _logger.LogInformation("📋 ArchitectAgent: 提供了 {ErrorCodeCount} 個錯誤代碼", analysisResult.ErrorCodes.Count);
            }

            // 自動推導需要的檔案
            sb.AppendLine("== 🏗️ 需要生成的檔案預覽 ==");
            sb.AppendLine();
            sb.AppendLine("**基於上述功能，需要新增以下檔案到 MyDashboardApp**:");
            sb.AppendLine();
            sb.AppendLine("```");
            
            foreach (var (id, name, pages) in functionInfos)
            {
                // 優先使用 controllerMapping 中的英文名稱
                var originalControllerName = pages.FirstOrDefault()?.Split('/')[0] ?? "Unknown";
                var controllerName = originalControllerName;
                
                // 從 controllerMapping 查找對應的英文名稱
                if (controllerMapping.ContainsKey(originalControllerName))
                {
                    controllerName = controllerMapping[originalControllerName].ControllerName;
                }
                else
                {
                    // 如果找不到完全匹配，嘗試通過中文名稱反向查找
                    var match = controllerMapping.Values.FirstOrDefault(v => v.ChineseName == originalControllerName);
                    if (!string.IsNullOrEmpty(match.ControllerName))
                    {
                        controllerName = match.ControllerName;
                    }
                }
                
                sb.AppendLine($"# 功能: {name}");
                sb.AppendLine($"Controllers/{controllerName}Controller.cs");
                sb.AppendLine($"Services/I{controllerName}Service.cs");
                sb.AppendLine($"Services/{controllerName}Service.cs");
                sb.AppendLine($"Models/{controllerName}ViewModel.cs");
                
                foreach (var page in pages)
                {
                    var parts = page.Split('/');
                    if (parts.Length >= 2)
                    {
                        sb.AppendLine($"Views/{parts[0]}/{parts[1]}.cshtml");
                    }
                }
                sb.AppendLine();
            }
            
            sb.AppendLine("# 整合");
            sb.AppendLine("Views/Dashboard/Index.cshtml  (更新功能卡片)");
            sb.AppendLine("```");
            sb.AppendLine();
            
            int estimatedFiles = functionCount * 6 + 1; // 每個功能約6個檔案 + Dashboard
            sb.AppendLine($"📊 預估: {functionCount} 個功能 × 6 個檔案/功能 + 1 個 Dashboard = 約 {estimatedFiles} 個檔案");
            sb.AppendLine();
            
            sb.AppendLine("== 📤 輸出格式 ==");
            sb.AppendLine();
            sb.AppendLine("請以 JSON 格式輸出，只需要 2 個欄位:");
            sb.AppendLine();
            sb.AppendLine("```json");
            sb.AppendLine("{");
            sb.AppendLine("  \"projectName\": \"MyDashboardApp\",");
            sb.AppendLine("  \"features\": [");
            
            for (int i = 0; i < functionInfos.Count; i++)
            {
                var (id, name, pages) = functionInfos[i];
                
                // 優先使用 controllerMapping 中的英文名稱
                var originalControllerName = pages.FirstOrDefault()?.Split('/')[0] ?? "Unknown";
                var controllerName = originalControllerName;
                
                // 從 controllerMapping 查找對應的英文名稱
                if (controllerMapping.ContainsKey(originalControllerName))
                {
                    controllerName = controllerMapping[originalControllerName].ControllerName;
                }
                else
                {
                    // 如果找不到完全匹配，嘗試通過中文名稱反向查找
                    var match = controllerMapping.Values.FirstOrDefault(v => v.ChineseName == originalControllerName);
                    if (!string.IsNullOrEmpty(match.ControllerName))
                    {
                        controllerName = match.ControllerName;
                    }
                }
                
                sb.AppendLine("    {");
                sb.AppendLine($"      \"name\": \"{name}\",");
                sb.AppendLine($"      \"controllerId\": \"{controllerName}Controller\",");
                sb.AppendLine($"      \"description\": \"{name}功能\"");
                sb.AppendLine(i < functionInfos.Count - 1 ? "    }," : "    }");
            }
            
            sb.AppendLine("  ],");
            sb.AppendLine("  \"fileManifest\": [");
            
            // 自動生成檔案清單
            bool firstFile = true;
            foreach (var (id, name, pages) in functionInfos)
            {
                // 優先使用 controllerMapping 中的英文名稱
                var originalControllerName = pages.FirstOrDefault()?.Split('/')[0] ?? "Unknown";
                var controllerName = originalControllerName;
                
                // 從 controllerMapping 查找對應的英文名稱
                if (controllerMapping.ContainsKey(originalControllerName))
                {
                    controllerName = controllerMapping[originalControllerName].ControllerName;
                }
                else
                {
                    // 如果找不到完全匹配，嘗試通過中文名稱反向查找
                    var match = controllerMapping.Values.FirstOrDefault(v => v.ChineseName == originalControllerName);
                    if (!string.IsNullOrEmpty(match.ControllerName))
                    {
                        controllerName = match.ControllerName;
                    }
                }
                
                // Controller
                if (!firstFile) sb.AppendLine(",");
                sb.AppendLine("    {");
                sb.AppendLine($"      \"path\": \"Controllers/{controllerName}Controller.cs\",");
                sb.AppendLine("      \"type\": \"Controller\",");
                sb.AppendLine($"      \"featureName\": \"{name}\",");
                sb.AppendLine($"      \"purpose\": \"處理{name}的 HTTP 請求\",");
                sb.AppendLine("      \"required\": true");
                sb.Append("    }");
                firstFile = false;
                
                // Service Interface
                sb.AppendLine(",");
                sb.AppendLine("    {");
                sb.AppendLine($"      \"path\": \"Services/I{controllerName}Service.cs\",");
                sb.AppendLine("      \"type\": \"ServiceInterface\",");
                sb.AppendLine($"      \"featureName\": \"{name}\",");
                sb.AppendLine($"      \"purpose\": \"定義{name}服務介面\",");
                sb.AppendLine("      \"required\": true");
                sb.Append("    }");
                
                // Service Implementation
                sb.AppendLine(",");
                sb.AppendLine("    {");
                sb.AppendLine($"      \"path\": \"Services/{controllerName}Service.cs\",");
                sb.AppendLine("      \"type\": \"Service\",");
                sb.AppendLine($"      \"featureName\": \"{name}\",");
                sb.AppendLine($"      \"purpose\": \"實作{name}業務邏輯\",");
                sb.AppendLine("      \"required\": true");
                sb.Append("    }");
                
                // ViewModel
                sb.AppendLine(",");
                sb.AppendLine("    {");
                sb.AppendLine($"      \"path\": \"Models/{controllerName}ViewModel.cs\",");
                sb.AppendLine("      \"type\": \"ViewModel\",");
                sb.AppendLine($"      \"featureName\": \"{name}\",");
                sb.AppendLine($"      \"purpose\": \"{name}的視圖模型\",");
                sb.AppendLine("      \"required\": true");
                sb.Append("    }");
                
                // Views
                foreach (var page in pages)
                {
                    var parts = page.Split('/');
                    if (parts.Length >= 2)
                    {
                        sb.AppendLine(",");
                        sb.AppendLine("    {");
                        sb.AppendLine($"      \"path\": \"Views/{parts[0]}/{parts[1]}.cshtml\",");
                        sb.AppendLine("      \"type\": \"View\",");
                        sb.AppendLine($"      \"featureName\": \"{name}\",");
                        sb.AppendLine($"      \"purpose\": \"{name} - {parts[1]}頁面\",");
                        sb.AppendLine("      \"required\": true");
                        sb.Append("    }");
                    }
                }
            }
            
            // 🆕 NavigationService - 側邊欄導航系統 (CRITICAL)
            sb.AppendLine(",");
            sb.AppendLine("    {");
            sb.AppendLine("      \"path\": \"Services/INavigationService.cs\",");
            sb.AppendLine("      \"type\": \"ServiceInterface\",");
            sb.AppendLine("      \"featureName\": \"側邊欄導航\",");
            sb.AppendLine("      \"purpose\": \"定義側邊欄選單項目介面 (讓所有功能顯示在左側選單)\",");
            sb.AppendLine("      \"required\": true");
            sb.Append("    }");
            
            sb.AppendLine(",");
            sb.AppendLine("    {");
            sb.AppendLine("      \"path\": \"Services/NavigationService.cs\",");
            sb.AppendLine("      \"type\": \"Service\",");
            sb.AppendLine("      \"featureName\": \"側邊欄導航\",");
            sb.AppendLine("      \"purpose\": \"提供所有功能模組的側邊欄選單項目 (必須包含所有Controller)\",");
            sb.AppendLine("      \"required\": true");
            sb.Append("    }");
            
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("✅ 照這個格式輸出就對了！");
            
            return sb.ToString();
        }

        private ArchitectureDesign ParseArchitectureDesign(string llmResponse)
        {
            try
            {
                // 提取 JSON (可能被包在 ```json ``` 中)
                var jsonContent = ExtractJsonFromResponse(llmResponse);

                // 🆕 檢查是否成功提取 JSON
                if (string.IsNullOrWhiteSpace(jsonContent))
                {
                    _logger.LogWarning("⚠️ 無法從 LLM 回應中提取 JSON 內容");
                    _logger.LogWarning($"LLM 回應前 500 字元: {llmResponse?.Substring(0, Math.Min(500, llmResponse?.Length ?? 0))}");
                    throw new Exception("LLM 回應中未包含有效的 JSON 內容");
                }

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true,
                    ReadCommentHandling = JsonCommentHandling.Skip
                };

                var design = JsonSerializer.Deserialize<ArchitectureDesign>(jsonContent, options);
                
                if (design == null)
                {
                    throw new Exception("無法解析架構設計 JSON");
                }

                return design;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 解析架構設計 JSON 失敗");
                
                // 返回預設架構
                return new ArchitectureDesign
                {
                    ProjectName = "ConvertedProject",
                    Architecture = new ArchitecturePattern
                    {
                        Pattern = "MVC",
                        Layers = new List<string> { "Controllers", "Models", "Services", "Views" },
                        Dependencies = new List<string> { "Microsoft.AspNetCore.Mvc" }
                    },
                    Modules = new List<ModuleDesign>(),
                    Routing = new RoutingConfiguration { Convention = "default" },
                    Configuration = new ConfigurationDesign
                    {
                        AppSettings = new List<string> { "Logging" },
                        Environments = new List<string> { "Development", "Production" }
                    }
                };
            }
        }

        private string ExtractJsonFromResponse(string response)
        {
            if (string.IsNullOrWhiteSpace(response))
                return string.Empty;

            // 移除 markdown 程式碼區塊標記
            var lines = response.Split('\n');
            var jsonLines = new List<string>();
            bool inJsonBlock = false;

            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                
                // 檢測程式碼區塊開始/結束
                if (trimmed.StartsWith("```json") || trimmed.StartsWith("```"))
                {
                    inJsonBlock = !inJsonBlock;
                    continue;
                }

                // 在程式碼區塊內,或者偵測到 JSON 開始
                if (inJsonBlock || (!trimmed.StartsWith("```") && (trimmed.StartsWith("{") || jsonLines.Any())))
                {
                    jsonLines.Add(line);
                    
                    // 檢查是否達到 JSON 結束 (左右大括號數量相等)
                    var openBraces = jsonLines.Sum(l => l.Count(c => c == '{'));
                    var closeBraces = jsonLines.Sum(l => l.Count(c => c == '}'));
                    
                    if (openBraces > 0 && openBraces == closeBraces)
                    {
                        break;
                    }
                }
            }

            var result = string.Join("\n", jsonLines);
            
            // 🆕 如果沒有找到 JSON,嘗試直接尋找完整的 JSON 物件
            if (string.IsNullOrWhiteSpace(result))
            {
                var firstBrace = response.IndexOf('{');
                if (firstBrace >= 0)
                {
                    // 從第一個 { 開始,找到配對的 }
                    int braceCount = 0;
                    for (int i = firstBrace; i < response.Length; i++)
                    {
                        if (response[i] == '{') braceCount++;
                        if (response[i] == '}') braceCount--;
                        
                        if (braceCount == 0)
                        {
                            result = response.Substring(firstBrace, i - firstBrace + 1);
                            break;
                        }
                    }
                }
            }

            return result;
        }
    }
}
