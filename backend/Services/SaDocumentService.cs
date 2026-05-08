using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using Markdig;
using Microsoft.AspNetCore.SignalR;
using CodeUpdateAIBackEnd.Hubs;

namespace CodeUpdateAIBackEnd.Services
{
    public class SaDocumentService(IReportJobService reportJobService, IOptions<FileStorageSettings> fileStorageSettings, IOpenAiService openAiService, ISystemArchitectureService systemArchitectureService, ILogger<SaDocumentService> logger, IHubContext<ReportHub> hubContext, PromptLoaderService promptLoader, PathSecurityService pathSecurityService) : ISaDocumentService
    {
        private readonly IReportJobService _reportJobService = reportJobService;
        private readonly string _basePath = fileStorageSettings.Value.BasePath;
        private readonly IOpenAiService _openAiService = openAiService;
        private readonly ISystemArchitectureService _systemArchitectureService = systemArchitectureService;
        private readonly ILogger<SaDocumentService> _logger = logger;
        private readonly IHubContext<ReportHub> _hubContext = hubContext;
        private readonly PromptLoaderService _promptLoader = promptLoader;
        private readonly PathSecurityService _pathSecurityService = pathSecurityService;

        public async Task GenerateSaDocumentAsync(string fileId, ReportJob job)
        {
            try
            {
                var document = await GenerateSystemArchitectureDocumentAsync(fileId, job.JobId);
                _reportJobService.UpdateJobStatus(job.JobId, JobStatus.Completed, document);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate SA document for job {JobId}", job.JobId);
                _reportJobService.UpdateJobStatus(job.JobId, JobStatus.Failed, errorMessage: "SA 文件生成失敗，請查看日誌");
            }
        }

        private async Task<string> GenerateSystemArchitectureDocumentAsync(string fileId, string jobId)
        {
            var startTime = DateTime.UtcNow;
            var totalInputTokens = 0;
            var totalOutputTokens = 0;
            var totalApiCalls = 0;
            
            _logger.LogInformation("開始生成 SA 文件 - fileId: {FileId}, jobId: {JobId}", fileId, jobId);

            Dictionary<string, FileAnalysisResult> analysisResultsDict;
            List<FileAnalysisResult> analysisResultsList;
            try
            {
                // 🔐 安全性驗證：防止 Path Manipulation 攻擊
                var safeManifestPath = GetSafeManifestPath(fileId);
                var path = Path.Combine(safeManifestPath, "analysis_results.json");
                var analysisResultsContent = await File.ReadAllTextAsync(path);

                // 反序列化後若為 null，改成空序列
                analysisResultsList =
                    JsonConvert.DeserializeObject<List<FileAnalysisResult>>(analysisResultsContent)
                    ?? [];

                // 過濾掉 FileName 為 null/空字串的項目，並統一路徑分隔符
                // 若有重複鍵，這裡保留第一個（或你可改成最後一個）
                analysisResultsDict = analysisResultsList
                    .Where(r => !string.IsNullOrWhiteSpace(r.FileName))
                    .GroupBy(r => r.FileName!)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read or parse analysis_results.json for fileId: {FileId}", fileId);
                throw;
            }

            // 直接從 analysis_results.json 生成大綱，不再讀取 manifest.json
            var sectionDefinitions = GenerateOutline( analysisResultsList);
            var finalSaDocumentContent = new StringBuilder();
            
            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            // 嘗試獲取專案目錄名稱（可選，用於日誌記錄）
            var safeExtractedPath = GetSafeExtractedPath(fileId);
            string? projectFolderName = null;
            if (safeExtractedPath != null && Directory.Exists(safeExtractedPath))
            {
                var projectBasePath = Directory.GetDirectories(safeExtractedPath).FirstOrDefault();
                if (projectBasePath != null)
                {
                    projectFolderName = Path.GetFileName(projectBasePath);
                    _logger.LogInformation("Found project folder: {FolderName}", projectFolderName);
                }
            }
            
            // 如果找不到 extracted 目錄，嘗試從 CodeUpdateAIManifests 目錄工作
            if (projectFolderName == null)
            {
                _logger.LogInformation("Extracted directory not found, proceeding with analysis_results.json only for fileId: {FileId}", fileId);
            }

            var totalSections = sectionDefinitions.Count;
            var completedSections = 0;

            foreach (var section in sectionDefinitions)
            {
                // 發送當前章節開始的進度更新
                var currentProgress = (double)completedSections / totalSections * 100;
                await SendProgressUpdate(jobId, currentProgress, $"正在生成: {section.Section}", totalSections, completedSections);

                var relevantAnalysisResults = new List<FileAnalysisResult>();
                foreach (var pattern in section.RequiredFiles)
                {

                    if (analysisResultsDict.TryGetValue(pattern, out var analysisResult))
                    {
                        relevantAnalysisResults.Add(analysisResult);
                    }
                    else
                    {
                        _logger.LogWarning($"Can not find pattern :  {pattern}");

                    }

                }

                var prompt = BuildPrompt(section.Section, fileId, section.Description, relevantAnalysisResults, finalSaDocumentContent.ToString());

                // 📊 記錄 prompt 大小以便診斷
                var promptLength = prompt.Length;
                var estimatedTokens = promptLength / 4; // 粗略估計：1 token ≈ 4 字元
                _logger.LogInformation("📝 SA 文件生成 - 章節: '{SectionTitle}', Prompt 長度: {Length} 字元, 估計 tokens: ~{Tokens}, 相關檔案數: {FileCount}", 
                    section.Section, promptLength, estimatedTokens, relevantAnalysisResults.Count);
                
                if (promptLength > 200000) // 約 50000 tokens
                {
                    _logger.LogWarning("⚠️ Prompt 過長! 長度: {Length} 字元 (約 {Tokens} tokens)。可能導致 LLM API 錯誤。", promptLength, estimatedTokens);
                }

                string generatedJson;
                try
                {
                    // 使用動態配置的模型 (不指定 modelId 參數，讓 OpenAiService 自動使用動態配置)
                    generatedJson = await _openAiService.GetAnalysisAsync([prompt]);
                    totalApiCalls++;
                    
                    // 取得並累計 token 使用量
                    var lastTokenUsage = GptOssLLMClient.LastTokenUsage;
                    if (lastTokenUsage != null)
                    {
                        totalInputTokens += lastTokenUsage.PromptTokens;
                        totalOutputTokens += lastTokenUsage.CompletionTokens;
                        _logger.LogDebug("章節 '{SectionTitle}' API 調用 - 輸入 tokens: {InputTokens}, 輸出 tokens: {OutputTokens}", 
                            section.Section, lastTokenUsage.PromptTokens, lastTokenUsage.CompletionTokens);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "LLM API call failed for section '{SectionTitle}'.", section.Section);
                    // 記錄失敗的章節，但繼續處理其他章節
                    finalSaDocumentContent.AppendLine($"## {section.Section}\n");
                    finalSaDocumentContent.AppendLine("*此章節生成失敗，請查看日誌*\n\n");
                    completedSections++;
                    continue;
                }

                // 🔧 改進的回應處理：支援多種格式 (JSON 和純文字)
                try
                {
                    string sectionContent;
                    
                    // 首先嘗試解析為 JSON
                    var cleanJson = CleanJsonResponse(generatedJson);
                    try
                    {
                        var jsonResponse = JObject.Parse(cleanJson);
                        if (jsonResponse.TryGetValue("content", StringComparison.OrdinalIgnoreCase, out var contentToken))
                        {
                            sectionContent = contentToken.ToString();
                        }
                        else
                        {
                            // JSON 但沒有 content 欄位，使用整個 JSON 字串
                            _logger.LogWarning("JSON 回應缺少 'content' 欄位，使用原始回應");
                            sectionContent = generatedJson;
                        }
                    }
                    catch (JsonReaderException)
                    {
                        // 不是 JSON，直接使用純文字回應
                        _logger.LogDebug("回應不是 JSON 格式，使用純文字回應");
                        sectionContent = generatedJson;
                    }
                    
                    // 清理回應內容 (移除可能的開頭/結尾標記)
                    sectionContent = sectionContent.Trim();
                    if (sectionContent.StartsWith("```markdown"))
                    {
                        sectionContent = sectionContent.Substring(11);
                    }
                    if (sectionContent.StartsWith("```"))
                    {
                        sectionContent = sectionContent.Substring(3);
                    }
                    if (sectionContent.EndsWith("```"))
                    {
                        sectionContent = sectionContent.Substring(0, sectionContent.Length - 3);
                    }
                    sectionContent = sectionContent.Trim();
                    
                    // 🔧 移除 LLM 回應中可能包含的重複章節標題
                    // 這是為了避免標題重複（系統會自動加入標題）
                    sectionContent = RemoveDuplicateSectionTitle(sectionContent, section.Section);
                    
                    if (!string.IsNullOrWhiteSpace(sectionContent))
                    {
                        finalSaDocumentContent.AppendLine($"## {section.Section}\n");
                        finalSaDocumentContent.AppendLine(sectionContent);
                        finalSaDocumentContent.AppendLine("\n\n");
                        
                        // 章節完成，更新進度
                        completedSections++;
                        var progressAfterSection = (double)completedSections / totalSections * 100;
                        await SendProgressUpdate(jobId, progressAfterSection, $"已完成: {section.Section}", totalSections, completedSections);
                    }
                    else
                    {
                        _logger.LogWarning("LLM 回應為空白，章節 '{SectionTitle}'", section.Section);
                        completedSections++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "處理 LLM 回應時發生錯誤，章節 '{SectionTitle}'. 回應: {Response}", section.Section, generatedJson?.Substring(0, Math.Min(500, generatedJson?.Length ?? 0)));
                    completedSections++;
                }
            }

            // 獲取最終的 Markdown 內容
            var markdownContent = finalSaDocumentContent.ToString();
            _logger.LogInformation("SA 文件內容生成完成，開始轉換為 PDF...");

            // 將 Markdown 轉換為 HTML (PuppeteerSharp 將原生處理 Mermaid)
            var pipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
            var htmlContent = Markdown.ToHtml(markdownContent, pipeline);

            // 生成 PDF
            var pdfBytes = await _systemArchitectureService.GeneratePdfFromHtmlAsync(htmlContent);

            var tempPdfDir = Path.Combine(_basePath, "CodeUpdateAIPdfs");
            if (!Directory.Exists(tempPdfDir))
            {
                Directory.CreateDirectory(tempPdfDir);
            }

            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var pdfFileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!pdfFileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId (PDF): {pdfFileIdValidation.ErrorMessage}");
            }
            
            var pdfFileName = $"SystemArchitectureDocument_{pdfFileIdValidation.SanitizedValue}.pdf";
            var safePdfPathResult = _pathSecurityService.ValidateAndGetSafePath(tempPdfDir, pdfFileName);
            if (!safePdfPathResult.IsValid)
            {
                throw new ArgumentException($"無效的 PDF 路徑: {safePdfPathResult.ErrorMessage}");
            }
            
            var pdfFilePath = safePdfPathResult.SafePath!;

            await System.IO.File.WriteAllBytesAsync(pdfFilePath, pdfBytes);

            // 發送最終完成進度更新
            await SendProgressUpdate(jobId, 100.0, "文件生成完成", totalSections, totalSections);

            // 計算總用時並記錄完整統計
            var endTime = DateTime.UtcNow;
            var totalDuration = endTime - startTime;
            var totalTokens = totalInputTokens + totalOutputTokens;

            _logger.LogInformation("SA 文件生成完成 - fileId: {FileId}, jobId: {JobId}", fileId, jobId);
            _logger.LogInformation("=== SA 文件生成完整統計 ===");
            _logger.LogInformation("總用時: {TotalMinutes:F2} 分鐘 ({TotalSeconds:F2} 秒)", totalDuration.TotalMinutes, totalDuration.TotalSeconds);
            _logger.LogInformation("API 調用次數: {ApiCalls}", totalApiCalls);
            _logger.LogInformation("總輸入 Tokens: {InputTokens:N0}", totalInputTokens);
            _logger.LogInformation("總輸出 Tokens: {OutputTokens:N0}", totalOutputTokens);
            _logger.LogInformation("總 Token 消耗: {TotalTokens:N0}", totalTokens);
            _logger.LogInformation("平均每次 API 調用 Tokens: {AvgTokens:F1}", totalApiCalls > 0 ? (double)totalTokens / totalApiCalls : 0);
            _logger.LogInformation("總章節數: {TotalSections}", totalSections);
            _logger.LogInformation("平均每章節用時: {AvgTimePerSection:F2} 秒", totalSections > 0 ? totalDuration.TotalSeconds / totalSections : 0);
            _logger.LogInformation("=== SA 文件生成統計結束 ===");

            return pdfFilePath;
        }

        private string BuildPrompt(string sectionTitle, string fileId, string promptTemplate, List<FileAnalysisResult> analysisResults, string existingSaDocumentContent)
        {
            var analysisDetails = new StringBuilder();
            AppendAnalysisDetails(analysisDetails, analysisResults);

            // 檢查是否有足夠的分析資料
            var hasAnalysisData = analysisResults.Any();
            var dataWarning = !hasAnalysisData 
                ? "\n\n⚠️ **警告**: 此章節無直接相關的程式碼分析資料。請基於系統整體架構進行合理推導,避免編造具體實作細節。\n" 
                : "";

            // 針對使用者操作流程圖章節以及各業務邏輯模組章節，添加實際的檔案內容
            var fileContents = new StringBuilder();
            if (sectionTitle.Contains("使用者操作流程圖") ||
                sectionTitle.Contains("操作流程") ||
                sectionTitle.Contains("流程圖") ||
                sectionTitle.Contains("3.2.")) // 簡化條件判斷，任何 3.2 開頭的章節都包含檔案內容
            {
                AppendFileContents(fileContents, analysisResults, fileId);
            }

            // 📊 限制已生成內容的長度，避免 prompt 過大
            // 最多保留最後 50000 字元 (約 12500 tokens)
            const int maxExistingContentLength = 50000;
            var truncatedExistingContent = existingSaDocumentContent;
            var contentTruncated = false;
            if (existingSaDocumentContent.Length > maxExistingContentLength)
            {
                truncatedExistingContent = "... (前面內容已省略，僅顯示最近生成的部分) ...\n\n" + 
                    existingSaDocumentContent.Substring(existingSaDocumentContent.Length - maxExistingContentLength);
                contentTruncated = true;
            }

            // 載入增強的 Prompt 範本
            var enhancedPromptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Prompts", "SaDocumentSectionPromptEnhanced.txt");
            var enhancedPrompt = File.Exists(enhancedPromptPath) 
                ? File.ReadAllText(enhancedPromptPath) 
                : "";

            // 📊 添加內容截斷提示
            var truncationNote = contentTruncated 
                ? $"\n**注意**: 已生成內容過長，僅顯示最近 {maxExistingContentLength} 字元作為上下文參考。\n" 
                : "";

            return $@"{enhancedPrompt}

---

## 📊 當前任務資料

**章節標題**: {sectionTitle}

**章節描述**: {promptTemplate}

{dataWarning}

**相關檔案數量**: {analysisResults.Count}

**已生成內容長度**: {existingSaDocumentContent.Length} 字元{(contentTruncated ? " (已截斷)" : "")}
{truncationNote}

---

## 📁 相關檔案分析資料
{analysisDetails}

{(fileContents.Length > 0 ? $"## 💻 相關檔案實際內容\n{fileContents}\n" : "")}

## 📄 已生成的文件內容 (上下文參考)
{(string.IsNullOrWhiteSpace(truncatedExistingContent) ? "(尚無已生成的內容)" : truncatedExistingContent)}

---

現在請開始撰寫「{sectionTitle}」章節。";
        }

        private void AppendFileContents(StringBuilder sb, List<FileAnalysisResult> analysisResults, string fileId)
        {
            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var safeExtractedPath = GetSafeExtractedPath(fileId);
            if (safeExtractedPath == null)
            {
                _logger.LogWarning("🔐 無法取得安全的 extracted 路徑，跳過檔案內容附加");
                return;
            }

            foreach (var result in analysisResults.Where(r => r.FileName.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    // 🔐 驗證檔案名稱
                    var fileNameValidation = _pathSecurityService.ValidateFileName(result.FileName);
                    if (!fileNameValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 跳過可疑檔案名稱: {FileName}", result.FileName);
                        continue;
                    }
                    
                    var safePathResult = _pathSecurityService.ValidateAndGetSafePath(safeExtractedPath, fileNameValidation.SanitizedValue!);
                    if (!safePathResult.IsValid)
                    {
                        _logger.LogWarning("🔐 跳過可疑檔案路徑: {FileName}", result.FileName);
                        continue;
                    }
                    
                    string fullPath = safePathResult.SafePath!;
                    if (File.Exists(fullPath))
                    {
                        var content = File.ReadAllText(fullPath);
                        sb.AppendLine($"### {result.FileName} 文件內容:");
                        sb.AppendLine("```html");
                        sb.AppendLine(content);
                        sb.AppendLine("```");
                        sb.AppendLine();
                    }
                    else
                    {
                        _logger.LogWarning("無法找到檔案: {FilePath}", fullPath);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "讀取檔案時發生錯誤: {FileName}", result.FileName);
                }
            }

            // 添加關聯的控制器檔案內容
            foreach (var result in analysisResults.Where(r => r.FileName.EndsWith("Controller.cs", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    // 🔐 驗證檔案名稱
                    var fileNameValidation = _pathSecurityService.ValidateFileName(result.FileName);
                    if (!fileNameValidation.IsValid)
                    {
                        _logger.LogWarning("🔐 跳過可疑檔案名稱: {FileName}", result.FileName);
                        continue;
                    }
                    
                    var safePathResult = _pathSecurityService.ValidateAndGetSafePath(safeExtractedPath, fileNameValidation.SanitizedValue!);
                    if (!safePathResult.IsValid)
                    {
                        _logger.LogWarning("🔐 跳過可疑檔案路徑: {FileName}", result.FileName);
                        continue;
                    }
                    
                    string fullPath = safePathResult.SafePath!;
                    if (File.Exists(fullPath))
                    {
                        var content = File.ReadAllText(fullPath);
                        sb.AppendLine($"### {result.FileName} 文件內容:");
                        sb.AppendLine("```csharp");
                        sb.AppendLine(content);
                        sb.AppendLine("```");
                        sb.AppendLine();
                    }
                    else
                    {
                        _logger.LogWarning("無法找到檔案: {FilePath}", fullPath);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "讀取檔案時發生錯誤: {FileName}", result.FileName);
                }
            }
        }

        /// <summary>
        /// 移除 LLM 回應中可能包含的重複章節標題
        /// 這是為了避免標題重複（系統會自動加入標題）
        /// </summary>
        private static string RemoveDuplicateSectionTitle(string content, string sectionTitle)
        {
            if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(sectionTitle))
                return content;

            var lines = content.Split('\n').ToList();
            
            // 檢查前幾行是否包含重複的標題
            for (int i = 0; i < Math.Min(5, lines.Count); i++)
            {
                var line = lines[i].Trim();
                
                // 跳過空行
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                
                // 檢查是否為 Markdown 標題 (## 或 ###)
                if (line.StartsWith("##"))
                {
                    // 提取標題文字（移除 # 符號和空格）
                    var titleText = line.TrimStart('#').Trim();
                    
                    // 檢查是否與章節標題相似（包含相同的數字編號或關鍵字）
                    // 例如: "2.1 核心業務流程總覽" vs "2.1 核心業務流程總覽"
                    var sectionTitleNormalized = sectionTitle.Trim();
                    
                    // 完全匹配或標題包含章節編號
                    if (titleText.Equals(sectionTitleNormalized, StringComparison.OrdinalIgnoreCase) ||
                        (ExtractSectionNumber(titleText) == ExtractSectionNumber(sectionTitleNormalized) && 
                         !string.IsNullOrEmpty(ExtractSectionNumber(titleText))))
                    {
                        // 移除重複的標題行
                        lines.RemoveAt(i);
                        // 移除標題後可能的空行
                        while (i < lines.Count && string.IsNullOrWhiteSpace(lines[i]))
                        {
                            lines.RemoveAt(i);
                        }
                        break;
                    }
                }
                else if (!line.StartsWith("#"))
                {
                    // 如果遇到非標題的內容行，停止檢查
                    break;
                }
            }
            
            return string.Join('\n', lines).TrimStart();
        }

        /// <summary>
        /// 提取章節編號 (例如: "2.1" 從 "2.1 核心業務流程總覽")
        /// </summary>
        private static string ExtractSectionNumber(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                return string.Empty;
                
            var match = System.Text.RegularExpressions.Regex.Match(title, @"^(\d+(?:\.\d+)*)");
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private static void AppendAnalysisDetails(StringBuilder sb, List<FileAnalysisResult> analysisResults)
        {
            if (analysisResults.Count != 0)
            {
                foreach (var result in analysisResults)
                {
                    sb.AppendLine($"#### {result.FileName}");
                    if (!string.IsNullOrEmpty(result.ArchitecturalRole))
                    {
                        sb.AppendLine($"- 建築角色: {result.ArchitecturalRole}");
                    }
                    if (!string.IsNullOrEmpty(result.ClassSummary))
                    {
                        sb.AppendLine($"- 類別摘要: {result.ClassSummary}");
                    }
                    if (result.ClassDependencies != null && result.ClassDependencies.Any())
                    {
                        sb.AppendLine($"- 類別依賴:");
                        foreach (var dep in result.ClassDependencies)
                        {
                            sb.AppendLine($"  - {dep.DependencyName} (用途: {dep.Usage})");
                        }
                    }
                    if (result.Methods != null && result.Methods.Any())
                    {
                        sb.AppendLine($"- 主要方法:");
                        foreach (var method in result.Methods)
                        {
                            sb.AppendLine($"  - `{method.MethodSignature}`: {method.Summary}");
                        }
                    }
                    if (result.QualityAnalysis != null)
                    {
                        sb.AppendLine($"- 品質分析:");
                        sb.AppendLine($"  - 可讀性: {result.QualityAnalysis.Readability}");
                        sb.AppendLine($"  - 可維護性: {result.QualityAnalysis.Maintainability}");
                        sb.AppendLine($"  - 安全性: {result.QualityAnalysis.Security}");
                        sb.AppendLine($"  - 最佳實踐: {result.QualityAnalysis.BestPractices}");
                    }
                    if (!string.IsNullOrEmpty(result.ErrorMessage))
                    {
                        sb.AppendLine($"- 錯誤訊息: {result.ErrorMessage}");
                    }
                    sb.AppendLine();
                }
            }
            else
            {
                sb.AppendLine("此章節沒有找到相關的檔案分析結果。");
            }
        }

        private List<OutlineSection> GenerateOutline(List<FileAnalysisResult> analysisResultsList)
        {
            try
            {
                // 獲取所有檔案名稱
                var allFiles = analysisResultsList
                    .Where(r => !string.IsNullOrWhiteSpace(r.FileName))
                    .Select(r => r.FileName)
                    .ToList();

                // 分類檔案
                var controllerFiles = allFiles
                    .Where(f => f.EndsWith("Controller.cs", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var serviceFiles = allFiles
                    .Where(f => f.Contains("Service", StringComparison.OrdinalIgnoreCase) && 
                               f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var modelFiles = allFiles
                    .Where(f => (f.Contains("Model", StringComparison.OrdinalIgnoreCase) || 
                                f.Contains("ViewModel", StringComparison.OrdinalIgnoreCase)) && 
                               f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var viewFiles = allFiles
                    .Where(f => f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var configFiles = allFiles
                    .Where(f => f.Contains("appsettings", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith("Program.cs", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith("Startup.cs", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var outline = new List<OutlineSection>();
                int sectionNumber = 1;

                // 📌 章節 1: 系統概覽 (必要章節 - 使用所有主要檔案)
                var overviewFiles = configFiles.Take(3).ToList();
                if (controllerFiles.Any()) overviewFiles.AddRange(controllerFiles.Take(2));
                
                outline.Add(new OutlineSection
                {
                    Section = $"{sectionNumber}. 系統概覽",
                    Description = "描述系統的整體功能、目標使用者和技術架構概述。",
                    RequiredFiles = overviewFiles.Distinct().ToList()
                });
                sectionNumber++;

                // 📌 章節 2: 元件架構 (只有當有 Service/Interface 時才生成)
                if (serviceFiles.Any() || modelFiles.Count > 2)
                {
                    var architectureFiles = new List<string>();
                    architectureFiles.AddRange(serviceFiles.Take(5));
                    architectureFiles.AddRange(modelFiles.Take(5));
                    
                    outline.Add(new OutlineSection
                    {
                        Section = $"{sectionNumber}. 元件架構",
                        Description = "說明系統的元件架構、各元件之間的關係和依賴。",
                        RequiredFiles = architectureFiles.Distinct().ToList()
                    });
                    sectionNumber++;
                }

                // 📌 章節 3: 業務模組 (根據 Controller 數量動態生成)
                if (controllerFiles.Any())
                {
                    // 如果只有一個 Controller，直接用一個章節描述
                    if (controllerFiles.Count == 1)
                    {
                        var controllerFile = controllerFiles[0];
                        var controllerName = Path.GetFileNameWithoutExtension(controllerFile).Replace("Controller", "");
                        var moduleName = GenerateModuleName(controllerName);
                        var relatedFiles = GetRelatedFilesForController(controllerFile, controllerName, allFiles);
                        
                        outline.Add(new OutlineSection
                        {
                            Section = $"{sectionNumber}. {moduleName}",
                            Description = $"分析{moduleName}的業務邏輯，包括核心功能、資料處理流程、業務規則和使用者操作流程。",
                            RequiredFiles = relatedFiles
                        });
                        sectionNumber++;
                    }
                    else
                    {
                        // 多個 Controller：生成總覽 + 各模組子章節
                        int businessSectionNumber = sectionNumber;
                        
                        // 3.1 核心業務流程總覽
                        outline.Add(new OutlineSection
                        {
                            Section = $"{businessSectionNumber}.1 核心業務流程總覽",
                            Description = "描述系統的核心業務流程和主要功能模組關係。",
                            RequiredFiles = controllerFiles.Take(3).ToList()
                        });

                        // 3.2.X 各業務模組
                        for (int i = 0; i < controllerFiles.Count; i++)
                        {
                            var controllerFile = controllerFiles[i];
                            var controllerName = Path.GetFileNameWithoutExtension(controllerFile).Replace("Controller", "");
                            var moduleName = GenerateModuleName(controllerName);
                            var relatedFiles = GetRelatedFilesForController(controllerFile, controllerName, allFiles);

                            outline.Add(new OutlineSection
                            {
                                Section = $"{businessSectionNumber}.{i + 2} {moduleName}",
                                Description = $"分析{moduleName}的業務邏輯，包括核心功能、資料處理流程和使用者操作流程。",
                                RequiredFiles = relatedFiles
                            });
                        }
                        sectionNumber++;
                    }
                }

                // 📌 附錄：技術規格 (可選 - 當有足夠的技術細節時)
                if (allFiles.Count > 10)
                {
                    outline.Add(new OutlineSection
                    {
                        Section = $"{sectionNumber}. 附錄：技術規格摘要",
                        Description = "彙整系統使用的技術棧、框架版本和重要的技術決策。",
                        RequiredFiles = configFiles.Take(2).ToList()
                    });
                }

                _logger.LogInformation("成功生成大綱，包含 {SectionCount} 個章節 (Controllers: {ControllerCount}, Services: {ServiceCount}, Views: {ViewCount})",
                    outline.Count, controllerFiles.Count, serviceFiles.Count, viewFiles.Count);

                return outline;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "生成大綱時發生錯誤");
                throw new Exception("Failed to generate document outline. See logs for details.", ex);
            }
        }

        /// <summary>
        /// 獲取與 Controller 相關的所有檔案
        /// </summary>
        private static List<string> GetRelatedFilesForController(string controllerFile, string controllerName, List<string> allFiles)
        {
            var relatedFiles = new List<string> { controllerFile };

            // 尋找對應的 Views 檔案
            var viewFiles = allFiles.Where(f =>
                f.Contains($"Views\\{controllerName}\\", StringComparison.OrdinalIgnoreCase) &&
                f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
                .ToList();
            relatedFiles.AddRange(viewFiles);

            // 尋找相關的 Service 檔案
            var serviceFiles = allFiles.Where(f =>
                f.Contains(controllerName, StringComparison.OrdinalIgnoreCase) &&
                f.Contains("Service", StringComparison.OrdinalIgnoreCase) &&
                f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .ToList();
            relatedFiles.AddRange(serviceFiles);

            // 尋找相關的 Model/ViewModel 檔案
            var modelFiles = allFiles.Where(f =>
                f.Contains(controllerName, StringComparison.OrdinalIgnoreCase) &&
                (f.Contains("Model", StringComparison.OrdinalIgnoreCase) || 
                 f.Contains("ViewModel", StringComparison.OrdinalIgnoreCase)) &&
                f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .ToList();
            relatedFiles.AddRange(modelFiles);

            return relatedFiles.Distinct().ToList();
        }

        private static string GenerateModuleName(string controllerName)
        {
            return controllerName switch
            {
                "Home" => "首頁管理模組",
                "Document" => "文件管理模組",
                "ProjectAnalysis" => "專案分析模組",
                "Manifests" => "清單管理模組",
                "Token" => "令牌管理模組",
                "User" => "使用者管理模組",
                "Auth" => "認證管理模組",
                "Report" => "報告管理模組",
                "File" => "檔案管理模組",
                "Config" => "配置管理模組",
                "Log" => "日誌管理模組",
                "Api" => "API管理模組",
                "Admin" => "系統管理模組",
                "Dashboard" => "儀表板模組",
                "Settings" => "設定管理模組",
                _ => $"{controllerName}管理模組"
            };
        }

        /// <summary>
        /// 清理 JSON 回應，移除 markdown 代碼塊標記和其他可能的格式問題
        /// </summary>
        private static string CleanJsonResponse(string jsonResponse)
        {
            if (string.IsNullOrWhiteSpace(jsonResponse))
                return "{}";

            // 移除開頭和結尾的 markdown 代碼塊標記
            var cleaned = jsonResponse.Trim();
            
            // 更複雜的 markdown 代碼塊移除邏輯
            if (cleaned.StartsWith("```"))
            {
                var lines = cleaned.Split('\n');
                var jsonStartIndex = -1;
                var jsonEndIndex = -1;
                
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Trim().StartsWith("```") && jsonStartIndex == -1)
                    {
                        jsonStartIndex = i + 1;
                    }
                    else if (lines[i].Trim() == "```" && jsonStartIndex != -1)
                    {
                        jsonEndIndex = i;
                        break;
                    }
                }
                
                if (jsonStartIndex != -1 && jsonEndIndex != -1)
                {
                    cleaned = string.Join("\n", lines[jsonStartIndex..jsonEndIndex]);
                }
                else if (jsonStartIndex != -1)
                {
                    cleaned = string.Join("\n", lines[jsonStartIndex..]);
                }
            }
            
            cleaned = cleaned.Trim();
            
            // 檢查 JSON 結構的完整性
            var openBraces = cleaned.Count(c => c == '{');
            var closeBraces = cleaned.Count(c => c == '}');
            
            // 如果大括號不匹配，嘗試修復
            if (openBraces > closeBraces)
            {
                cleaned += new string('}', openBraces - closeBraces);
            }
            else if (closeBraces > openBraces && !cleaned.StartsWith("{"))
            {
                var firstBrace = cleaned.IndexOf('{');
                if (firstBrace >= 0)
                {
                    cleaned = cleaned[firstBrace..];
                }
            }
            
            try
            {
                // 先嘗試直接解析
                var testObj = JObject.Parse(cleaned);
                return testObj.ToString(Formatting.None);
            }
            catch (JsonException)
            {
                // 更強健的內容提取
                return ExtractAndRebuildJson(cleaned);
            }
        }

        /// <summary>
        /// 提取 content 字段並重新構建有效的 JSON
        /// </summary>
        private static string ExtractAndRebuildJson(string jsonString)
        {
            try
            {
                // 多種模式嘗試提取 content
                var patterns = new[]
                {
                    @"""content"":\s*""([\s\S]*?)""(?:\s*[,}])",  // 標準格式
                    @"""content"":\s*""([\s\S]*?)$",              // 到字符串結尾
                    @"""content""[^""]*""([\s\S]*?)""",          // 更寬鬆的匹配
                };
                
                foreach (var pattern in patterns)
                {
                    var match = System.Text.RegularExpressions.Regex.Match(
                        jsonString,
                        pattern,
                        System.Text.RegularExpressions.RegexOptions.Multiline | 
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    
                    if (match.Success)
                    {
                        var contentValue = match.Groups[1].Value;
                        
                        // 清理內容中的轉義字符
                        var cleanedContent = UnescapeJsonString(contentValue);
                        
                        // 重新構建 JSON
                        var result = new JObject
                        {
                            ["content"] = cleanedContent
                        };
                        
                        return result.ToString(Formatting.None);
                    }
                }
                
                // 如果沒有找到 content，嘗試將整個字符串作為 content
                var fallbackResult = new JObject
                {
                    ["content"] = UnescapeJsonString(jsonString)
                };
                
                return fallbackResult.ToString(Formatting.None);
            }
            catch (Exception)
            {
                // 最後的備用方案 - 返回空的有效 JSON
                return @"{""content"":""""}";
            }
        }

        /// <summary>
        /// 清理 JSON 字符串中的轉義字符
        /// </summary>
        private static string UnescapeJsonString(string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;
            
            return input
                .Replace(@"\n", "\n")
                .Replace(@"\r", "\r")
                .Replace(@"\t", "\t")
                .Replace(@"\\", @"\")
                .Replace(@"\""", @"""")
                .TrimEnd('"', '}', ' ', '\n', '\r');
        }

        /// <summary>
        /// 修復常見的 JSON 格式問題
        /// </summary>
        private static string FixJsonFormatIssues(string jsonContent)
        {
            // 如果內容不是以 { 開頭，嘗試包裝
            jsonContent = jsonContent.Trim();
            if (!jsonContent.StartsWith("{"))
            {
                jsonContent = $"{{\"content\": {JsonConvert.SerializeObject(jsonContent)}}}";
            }
            
            return jsonContent;
        }

        /// <summary>
        /// 發送進度更新到 SignalR 客戶端
        /// </summary>
        private async Task SendProgressUpdate(string jobId, double progress, string currentSection, int totalSections, int completedSections)
        {
            try
            {
                await _hubContext.Clients.Group(jobId).SendAsync("ProgressUpdate", new
                {
                    jobId,
                    progress,
                    currentSection,
                    totalSections,
                    completedSections
                });
                
                _logger.LogDebug("發送進度更新: {JobId}, {Progress}%, {CurrentSection}", jobId, progress.ToString("F1"), currentSection);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "無法發送進度更新: {JobId}", jobId);
            }
        }

        #region 🔐 安全路徑輔助方法

        /// <summary>
        /// 🔐 取得安全的 Manifest 目錄路徑
        /// </summary>
        private string GetSafeManifestPath(string fileId)
        {
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                throw new ArgumentException($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            return safePathResult.SafePath!;
        }

        /// <summary>
        /// 🔐 取得安全的 Extracted 目錄路徑
        /// </summary>
        private string? GetSafeExtractedPath(string fileId)
        {
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 無效的 FileId: {Error}", fileIdValidation.ErrorMessage);
                return null;
            }

            var fileBasePath = Path.Combine(_basePath, fileIdValidation.SanitizedValue!);
            var safeFilePathResult = _pathSecurityService.ValidatePath(fileBasePath);
            if (!safeFilePathResult.IsValid)
            {
                _logger.LogWarning("🔐 無效的檔案路徑: {Error}", safeFilePathResult.ErrorMessage);
                return null;
            }

            var extractedPath = Path.Combine(safeFilePathResult.NormalizedPath!, "extracted");
            var safeExtractedResult = _pathSecurityService.ValidatePath(extractedPath);
            if (!safeExtractedResult.IsValid)
            {
                _logger.LogWarning("🔐 無效的 extracted 路徑: {Error}", safeExtractedResult.ErrorMessage);
                return null;
            }

            return safeExtractedResult.NormalizedPath;
        }

        #endregion
    }

    public class OutlineSection
    {
        [JsonProperty("section")]
        public string Section { get; set; } = string.Empty;

        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("requiredFiles")]
        public List<string> RequiredFiles { get; set; } = new();
    }
}