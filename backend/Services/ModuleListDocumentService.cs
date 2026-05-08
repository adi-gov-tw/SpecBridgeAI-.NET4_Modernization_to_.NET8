using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System.Text;
using WkHtmlToPdfDotNet;
using WkHtmlToPdfDotNet.Contracts;

namespace CodeUpdateAIBackEnd.Services
{
    public class ModuleListDocumentService(
        IOptions<FileStorageSettings> fileStorageSettings,
        ILogger<ModuleListDocumentService> logger,
        IConverter converter,
        IReportJobService reportJobService,
        IOpenAiService openAiService,
        PathSecurityService pathSecurityService,
#pragma warning disable CS9113 // Parameter is unread
        IWebHostEnvironment environment
#pragma warning restore CS9113
        ) : IModuleListDocumentService
    {
        private readonly string _basePath = fileStorageSettings.Value.BasePath;
        private readonly PathSecurityService _pathSecurityService = pathSecurityService;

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

        public async Task GenerateModuleListDocumentAsync(string fileId, ReportJob job)
        {
            try
            {
                logger.LogInformation("Starting module list document generation for fileId: {FileId}", fileId);
                reportJobService.UpdateJobStatus(job.JobId, JobStatus.Processing);

                // 1. 讀取分析結果
                var analysisResultsContent = await ReadAnalysisResultsAsync(fileId);
                
                if (string.IsNullOrWhiteSpace(analysisResultsContent))
                {
                    throw new InvalidOperationException("No analysis results found for module list generation");
                }

                // 2. 分段生成功能模組清單內容
                var moduleListContent = await GenerateModuleListContentInSegmentsAsync(fileId, job);

                // 3. 生成 HTML 內容
                var htmlContent = GenerateHtmlContentFromMarkdown(moduleListContent);

                // 4. 轉換為 PDF
                var pdfDoc = new HtmlToPdfDocument()
                {
                    GlobalSettings = {
                        ColorMode = ColorMode.Color,
                        Orientation = Orientation.Portrait,
                        PaperSize = PaperKind.A4,
                        Margins = new MarginSettings { Top = 20, Bottom = 20, Left = 20, Right = 20 }
                    },
                    Objects = {
                        new ObjectSettings() {
                            PagesCount = true,
                            HtmlContent = htmlContent,
                            WebSettings = { DefaultEncoding = "utf-8" }
                        }
                    }
                };

                byte[] pdf = converter.Convert(pdfDoc);

                // 5. 保存 PDF
                // 🔐 使用安全的路徑取得方法
                string outputFolder = GetSafeManifestPath(fileId);
                Directory.CreateDirectory(outputFolder);
                
                string pdfPath = Path.Combine(outputFolder, "module_list_document.pdf");
                await File.WriteAllBytesAsync(pdfPath, pdf);

                // 6. 也保存 Markdown 內容供參考
                string markdownPath = Path.Combine(outputFolder, "module_list_document.md");
                await File.WriteAllTextAsync(markdownPath, moduleListContent);

                // 7. 更新任務狀態
                reportJobService.UpdateJobStatus(job.JobId, JobStatus.Completed, pdfPath);
                
                logger.LogInformation("Module list document generation completed for fileId: {FileId}", fileId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error generating module list document for fileId: {FileId}", fileId);
                reportJobService.UpdateJobStatus(job.JobId, JobStatus.Failed, errorMessage: "模組清單文件生成失敗，請查看日誌");
                throw;
            }
        }
        
        private async Task<string> ReadAnalysisResultsAsync(string fileId)
        {
            // 🔐 使用安全的路徑取得方法
            var safeManifestPath = GetSafeManifestPath(fileId);
            
            // 讀取 system_design_document.md 而非 analysis_results.json
            var systemDesignPath = Path.Combine(safeManifestPath, "system_design_document.md");
            
            try
            {
                var content = await File.ReadAllTextAsync(systemDesignPath);
                logger.LogInformation("Successfully read system design document for fileId: {FileId}", fileId);
                
                return content;
            }
            catch (FileNotFoundException ex)
            {
                logger.LogError(ex, "system_design_document.md not found for fileId: {FileId}", fileId);
                
                // 後備方案：如果沒有系統設計文件，使用分析結果摘要
                var analysisFilePath = Path.Combine(safeManifestPath, "analysis_results.json");
                try
                {
                    var analysisContent = await File.ReadAllTextAsync(analysisFilePath);
                    var summarizedContent = SummarizeAnalysisResults(analysisContent);
                    logger.LogWarning("Using analysis results summary as fallback for fileId: {FileId}", fileId);
                    return summarizedContent;
                }
                catch (Exception fallbackEx)
                {
                    logger.LogError(fallbackEx, "Both system design document and analysis results not found for fileId: {FileId}", fileId);
                    throw new InvalidOperationException($"System design document and analysis results not found for fileId: {fileId}");
                }
            }
        }

        private string SummarizeAnalysisResults(string analysisResultsContent)
        {
            try
            {
                var analysisResults = JsonConvert.DeserializeObject<List<FileAnalysisResult>>(analysisResultsContent);
                if (analysisResults == null || !analysisResults.Any())
                {
                    return "No analysis results found.";
                }

                var summary = new StringBuilder();
                summary.AppendLine("# 程式碼分析結果摘要");
                summary.AppendLine();

                // 按檔案類型分組
                var groupedByType = analysisResults.GroupBy(r => GetFileType(r.FileName));

                foreach (var group in groupedByType)
                {
                    summary.AppendLine($"## {group.Key} 檔案 ({group.Count()} 個)");
                    summary.AppendLine();

                    foreach (var result in group.Take(10)) // 限制每組最多 10 個檔案
                    {
                        summary.AppendLine($"### {Path.GetFileName(result.FileName)}");
                        
                        if (!string.IsNullOrEmpty(result.ClassSummary))
                        {
                            summary.AppendLine($"**功能摘要**: {TruncateText(result.ClassSummary, 200)}");
                        }
                        
                        if (!string.IsNullOrEmpty(result.ArchitecturalRole))
                        {
                            summary.AppendLine($"**架構角色**: {TruncateText(result.ArchitecturalRole, 100)}");
                        }

                        // 只包含主要方法（限制數量）
                        if (result.Methods != null && result.Methods.Any())
                        {
                            summary.AppendLine($"**主要方法**: {string.Join(", ", result.Methods.Take(3).Select(m => m.MethodSignature))}");
                            if (result.Methods.Count > 3)
                            {
                                summary.AppendLine($"  （還有 {result.Methods.Count - 3} 個方法）");
                            }
                        }

                        summary.AppendLine();
                    }

                    if (group.Count() > 10)
                    {
                        summary.AppendLine($"... 還有 {group.Count() - 10} 個 {group.Key} 檔案");
                        summary.AppendLine();
                    }
                }

                // 添加統計資訊
                summary.AppendLine("## 統計資訊");
                summary.AppendLine($"- 總檔案數: {analysisResults.Count}");
                summary.AppendLine($"- Controller 檔案: {analysisResults.Count(r => r.FileName.EndsWith("Controller.cs"))}");
                summary.AppendLine($"- Service 檔案: {analysisResults.Count(r => r.FileName.EndsWith("Service.cs"))}");
                summary.AppendLine($"- Model 檔案: {analysisResults.Count(r => r.FileName.Contains("Models") || r.FileName.EndsWith("Model.cs"))}");

                return summary.ToString();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error summarizing analysis results");
                return "Error processing analysis results.";
            }
        }

        private string GetFileType(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return "未知";
            
            if (fileName.EndsWith("Controller.cs")) return "控制器";
            if (fileName.EndsWith("Service.cs")) return "服務";
            if (fileName.Contains("Models") || fileName.EndsWith("Model.cs")) return "資料模型";
            if (fileName.EndsWith(".cs")) return "C# 類別";
            if (fileName.EndsWith(".js") || fileName.EndsWith(".jsx")) return "JavaScript";
            if (fileName.EndsWith(".ts") || fileName.EndsWith(".tsx")) return "TypeScript";
            if (fileName.EndsWith(".html")) return "HTML";
            if (fileName.EndsWith(".css")) return "CSS";
            
            return "其他";
        }

        private string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text;
                
            return text.Substring(0, maxLength) + "...";
        }

        private async Task<string> GenerateModuleListContentInSegmentsAsync(string fileId, ReportJob job)
        {
            try
            {
                logger.LogInformation("Starting segmented module list generation for fileId: {FileId}", fileId);
                
                // 直接讀取原始 JSON 檔案，而不是使用已摘要的內容
                // 使用安全路徑方法防止 Path Manipulation 攻擊
                var safeManifestFolder = GetSafeManifestPath(fileId);
                var analysisFilePath = Path.Combine(safeManifestFolder, "analysis_results.json");
                string rawJsonContent;
                
                try
                {
                    rawJsonContent = await File.ReadAllTextAsync(analysisFilePath);
                    logger.LogInformation("Successfully read raw analysis results JSON for fileId: {FileId}", fileId);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to read raw analysis results for fileId: {FileId}", fileId);
                    throw new InvalidOperationException($"Could not read analysis results for fileId: {fileId}", ex);
                }
                
                // 解析分析結果
                var analysisResults = JsonConvert.DeserializeObject<List<FileAnalysisResult>>(rawJsonContent);
                if (analysisResults == null || analysisResults.Count == 0)
                {
                    throw new InvalidOperationException("No valid analysis results found");
                }

                // 按檔案類型分組
                var segments = GroupAnalysisResultsByType(analysisResults);
                
                // 建立最終文件的結構
                var finalDocument = new StringBuilder();
                finalDocument.AppendLine("# 系統功能模組清單");
                finalDocument.AppendLine();
                finalDocument.AppendLine("## 文件概述");
                finalDocument.AppendLine("> 本文件提供系統各功能模組的詳細清單，包含模組說明、功能描述及責任範圍。");
                finalDocument.AppendLine();

                // 添加統計資訊
                finalDocument.AppendLine("## 模組統計");
                finalDocument.AppendLine($"- **總分析檔案數**: {analysisResults.Count} 個");
                finalDocument.AppendLine($"- **已篩選頁面檔案數**: {segments.Values.Sum(list => list.Count)} 個");
                finalDocument.AppendLine($"- **模組數量**: {segments.Keys.Count} 個");
                finalDocument.AppendLine();

                // 顯示每個模組的頁面數量
                finalDocument.AppendLine("### 各模組頁面數");
                foreach (var module in segments.OrderByDescending(s => s.Value.Count))
                {
                    finalDocument.AppendLine($"- **{module.Key}**: {module.Value.Count} 個頁面");
                }
                finalDocument.AppendLine();

                finalDocument.AppendLine("## 功能模組清單");
                finalDocument.AppendLine();

                // 分段處理每個模組類型
                int segmentIndex = 1;
                foreach (var segment in segments)
                {
                    logger.LogInformation("Processing segment {SegmentIndex}: {SegmentType} ({Count} files)", 
                        segmentIndex, segment.Key, segment.Value.Count);
                    
                    reportJobService.UpdateJobStatus(job.JobId, JobStatus.Processing, 
                        $"分析 {segment.Key} 模組... ({segmentIndex}/{segments.Count})");

                    try
                    {
                        var segmentContent = await GenerateSegmentContentAsync(segment.Key, segment.Value);
                        finalDocument.AppendLine(segmentContent);
                        finalDocument.AppendLine();
                        
                        logger.LogInformation("Successfully processed segment: {SegmentType}", segment.Key);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to process segment {SegmentType}, using fallback", segment.Key);
                        
                        // 如果分段失敗，使用後備方案
                        var fallbackContent = GenerateFallbackSegmentContent(segment.Key, segment.Value);
                        finalDocument.AppendLine(fallbackContent);
                        finalDocument.AppendLine();
                    }

                    segmentIndex++;
                    
                    // 小延遲避免過快請求
                    await Task.Delay(1000);
                }

                logger.LogInformation("Completed segmented module list generation for fileId: {FileId}", fileId);
                return finalDocument.ToString();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in segmented module list generation");
                throw;
            }
        }

        private Dictionary<string, List<FileAnalysisResult>> GroupAnalysisResultsByType(List<FileAnalysisResult> analysisResults)
        {
            // 只篩選 .cshtml 檔案
            var filteredResults = analysisResults
                .Where(r => r.FileName.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var groups = new Dictionary<string, List<FileAnalysisResult>>();

            // 首先找出所有 Controller 檔案來建立模組定義
            var allFiles = analysisResults.Select(r => r.FileName).ToList();
            var controllerFiles = allFiles
                .Where(f => f.EndsWith("Controller.cs", StringComparison.OrdinalIgnoreCase))
                .ToList();

            logger.LogInformation("找到 {ControllerCount} 個 Controller 檔案，將用於動態模組識別", controllerFiles.Count);

            // 從 Controller 檔案中提取模組名稱
            var moduleDefinitions = new Dictionary<string, string>(); // controllerName -> moduleName
            
            foreach (var controllerFile in controllerFiles)
            {
                var fileName = Path.GetFileNameWithoutExtension(controllerFile);
                var controllerName = fileName.Replace("Controller", "", StringComparison.OrdinalIgnoreCase);
                var moduleName = GenerateModuleName(controllerName);
                
                moduleDefinitions[controllerName] = moduleName;
                logger.LogDebug("註冊模組定義: {ControllerName} -> {ModuleName}", controllerName, moduleName);
            }

            // 依照模組定義進行分組
            foreach (var result in filteredResults)
            {
                var normalizedPath = result.FileName.Replace('\\', '/');
                string? assignedModuleName = null;

                // 嘗試根據 Controller 檔案路徑匹配模組
                foreach (var (controllerName, moduleName) in moduleDefinitions)
                {
                    // 檢查檔案路徑是否包含對應的 Controller 名稱
                    if (normalizedPath.Contains($"/{controllerName}/", StringComparison.OrdinalIgnoreCase) ||
                        normalizedPath.Contains($"Views/{controllerName}/", StringComparison.OrdinalIgnoreCase) ||
                        normalizedPath.Contains($"M01/{controllerName}/", StringComparison.OrdinalIgnoreCase) ||
                        normalizedPath.Contains($"M02/{controllerName}/", StringComparison.OrdinalIgnoreCase) ||
                        normalizedPath.Contains($"M03/{controllerName}/", StringComparison.OrdinalIgnoreCase) ||
                        normalizedPath.Contains($"FEDS/{controllerName}/", StringComparison.OrdinalIgnoreCase) ||
                        normalizedPath.Contains($"FEPH/{controllerName}/", StringComparison.OrdinalIgnoreCase))
                    {
                        assignedModuleName = moduleName;
                        break;
                    }
                }

                // 如果沒有找到對應的 Controller，嘗試從路徑中提取模組名稱
                if (assignedModuleName == null)
                {
                    // 嘗試判斷模組名稱 (依據不同的資料夾結構)
                    var patterns = new[]
                    {
                        @"Views/([^/]+)/",
                        @"M01/Views/([^/]+)/",
                        @"M02/Views/([^/]+)/", 
                        @"M03/Views/([^/]+)/",
                        @"FEDS/Views/([^/]+)/",
                        @"FEPH/Views/([^/]+)/"
                    };

                    foreach (var pattern in patterns)
                    {
                        var moduleMatch = System.Text.RegularExpressions.Regex.Match(normalizedPath, pattern);
                        if (moduleMatch.Success)
                        {
                            var folderName = moduleMatch.Groups[1].Value;
                            assignedModuleName = GenerateModuleName(folderName);
                            break;
                        }
                    }
                }

                // 如果還是沒有找到，使用預設分組
                if (assignedModuleName == null)
                {
                    assignedModuleName = "其他模組";
                }

                if (!groups.TryGetValue(assignedModuleName, out List<FileAnalysisResult>? value))
                {
                    value = [];
                    groups[assignedModuleName] = value;
                }

                value.Add(result);
                logger.LogDebug("檔案 {FileName} 分配到模組: {ModuleName}", result.FileName, assignedModuleName);
            }

            logger.LogInformation("模組分組完成，共 {ModuleCount} 個模組: {ModuleNames}", 
                groups.Count, string.Join(", ", groups.Keys));

            return groups;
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
                "LeaveForm" => "請假管理模組",
                "OverTimeForm" => "加班申請模組",
                "PatchCardForm" => "補卡申請模組",
                "ElectronicSign" => "電子簽核模組",
                "LeaveCancelForm" => "請假取消模組",
                "OverTimeCancelForm" => "加班取消模組",
                "Attendance" => "出勤管理模組",
                "SalaryQuery" => "薪資查詢模組",
                "FormQuery" => "表單查詢模組",
                "DownloadFiles" => "檔案下載模組",
                "AnnouncementManager" => "公告管理模組",
                "DownloadFilesManager" => "下載檔案管理模組",
                _ => $"{controllerName}管理模組"
            };
        }

        private async Task<string> GenerateSegmentContentAsync(string segmentType, List<FileAnalysisResult> files)
        {
            try
            {
                // 建立精簡的分段提示
                var segmentPrompt = CreateSegmentPrompt(segmentType, files);
                
                logger.LogInformation("Generating content for segment: {SegmentType} with {FileCount} files", 
                    segmentType, files.Count);
                
                // 調用 AI 生成這個分段的內容
                var jsonResponse = await openAiService.GetAnalysisAsync([segmentPrompt]);
                
                // 解析 JSON 回應並提取 Markdown 內容
                try
                {
                    var jsonObject = JsonConvert.DeserializeObject<dynamic>(jsonResponse);
                    var markdownContent = jsonObject?.markdown_content?.ToString();
                    
                    if (!string.IsNullOrEmpty(markdownContent))
                    {
                        return markdownContent!;
                    }
                    else
                    {
                        logger.LogWarning("No markdown_content found in JSON response for segment: {SegmentType}", segmentType);
                        return GenerateFallbackSegmentContent(segmentType, files);
                    }
                }
                catch (Exception parseEx)
                {
                    logger.LogWarning(parseEx, "Failed to parse JSON response for segment: {SegmentType}, using fallback", segmentType);
                    return GenerateFallbackSegmentContent(segmentType, files);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error generating content for segment: {SegmentType}", segmentType);
                throw;
            }
        }

        private string CreateSegmentPrompt(string segmentType, List<FileAnalysisResult> files)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine($"你是專業的系統架構師。請針對 '{segmentType}' 進行業務邏輯分析並產生詳細的功能清單。");
            prompt.AppendLine("此分析應與系統架構 (SA) 文件中的模組分析保持一致，包含業務邏輯、功能特性、使用者互動和系統整合。");
            prompt.AppendLine("請以 JSON 格式回應，其中包含一個 'markdown_content' 欄位，該欄位包含 Markdown 格式的模組清單。");
            prompt.AppendLine();
            prompt.AppendLine("## 輸出 JSON 格式");
            prompt.AppendLine("```json");
            prompt.AppendLine("{");
            prompt.AppendLine("  \"markdown_content\": \"### " + segmentType + "\\n\\n#### 模組概述\\n- **業務邏輯**: [核心業務功能說明]\\n- **功能特性**: [主要功能特色]\\n- **使用者互動**: [與使用者的互動方式]\\n- **系統整合**: [與其他模組的整合關係]\\n\\n#### 功能清單\\n##### [頁面名稱]\\n- **功能描述**: [詳細功能說明]\\n- **業務流程**:\\n  1. [業務流程步驟1]\\n  2. [業務流程步驟2]\\n- **使用者操作**:\\n  1. [使用者操作步驟1]\\n  2. [使用者操作步驟2]\\n- **頁面元素**:\\n  - [元素名稱]: [元素功能說明]\\n- **檔案路徑**: [完整檔案路徑]\\n\\n#### 模組流程圖\\n```mermaid\\nflowchart TD\\n    A[進入模組] --> B[核心功能]\\n    B --> C[完成操作]\\n```\\n\"");
            prompt.AppendLine("}");
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            // 添加業務邏輯分析指導
            prompt.AppendLine("## 業務邏輯分析指南");
            prompt.AppendLine("分析時請特別關注以下面向，確保與 SA 文件中的模組分析一致：");
            prompt.AppendLine();
            prompt.AppendLine("### 1. 核心業務功能");
            prompt.AppendLine("- 識別模組的主要業務目的和價值");
            prompt.AppendLine("- 分析業務規則和邏輯流程");
            prompt.AppendLine("- 說明模組在整體系統中的角色定位");
            prompt.AppendLine();
            prompt.AppendLine("### 2. 功能特性分析");
            prompt.AppendLine("- 權限控制和安全性機制");
            prompt.AppendLine("- 資料驗證和處理邏輯");
            prompt.AppendLine("- 表單驗證和錯誤處理");
            prompt.AppendLine("- 業務規則的實現方式");
            prompt.AppendLine();
            prompt.AppendLine("### 3. 使用者互動模式");
            prompt.AppendLine("- 分析使用者與系統的互動流程");
            prompt.AppendLine("- 識別關鍵決策點和分支邏輯");
            prompt.AppendLine("- 說明異常狀況的處理方式");
            prompt.AppendLine();
            prompt.AppendLine("### 4. 系統整合關係");
            prompt.AppendLine("- 與其他模組的依賴關係");
            prompt.AppendLine("- 資料流向和共享機制");
            prompt.AppendLine("- API 整合和服務調用");
            prompt.AppendLine();
            
            // 提供具體範例
            prompt.AppendLine("## 使用者操作分析範例");
            prompt.AppendLine("以下是一個範例頁面的使用者操作分析：");
            prompt.AppendLine("```markdown");
            prompt.AppendLine("#### 請假申請頁面");
            prompt.AppendLine("- **功能**: 員工請假申請表單");
            prompt.AppendLine("- **使用者操作流程**:");
            prompt.AppendLine("  1. 使用者進入請假申請頁面");
            prompt.AppendLine("  2. 選擇請假類型（特休、事假、病假等）");
            prompt.AppendLine("  3. 填寫請假起訖日期和時間");
            prompt.AppendLine("  4. 輸入請假事由");
            prompt.AppendLine("  5. 上傳相關證明文件（如適用）");
            prompt.AppendLine("  6. 點擊「送出申請」按鈕");
            prompt.AppendLine("  7. 系統驗證輸入資料");
            prompt.AppendLine("  8. 若驗證失敗，顯示錯誤訊息；若成功，送出表單");
            prompt.AppendLine("  9. 顯示申請成功確認頁面");
            prompt.AppendLine("- **頁面元素**:");
            prompt.AppendLine("  - **請假類型下拉選單**: 提供可選的請假類型");
            prompt.AppendLine("  - **日期時間選擇器**: 設定請假起迄時間");
            prompt.AppendLine("  - **請假事由文字框**: 輸入請假理由");
            prompt.AppendLine("  - **檔案上傳控制項**: 上傳證明文件");
            prompt.AppendLine("  - **送出申請按鈕**: 提交表單資料");
            prompt.AppendLine("  - **取消按鈕**: 返回前一頁面");
            prompt.AppendLine("- **路徑**: Views/LeaveForm/Apply.cshtml");
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            // 🆕 添加功能需求定義 (從 SystemFunction 提取)
            prompt.AppendLine("## 📋 功能需求定義 (SystemFunction)");
            prompt.AppendLine();
            prompt.AppendLine("以下是從功能清單中提取的需求定義，請將這些資訊整合到 UI 分析中：");
            prompt.AppendLine();
            
            var hasSystemFunctions = false;
            foreach (var file in files)
            {
                if (file.SystemFunctions != null && file.SystemFunctions.Any())
                {
                    hasSystemFunctions = true;
                    foreach (var func in file.SystemFunctions)
                    {
                        prompt.AppendLine($"### 🎯 {func.FunctionName}");
                        prompt.AppendLine($"- **功能ID**: {func.FunctionId}");
                        prompt.AppendLine($"- **分類**: {func.Category}");
                        prompt.AppendLine($"- **描述**: {func.Description}");
                        
                        if (!string.IsNullOrEmpty(func.FrontendUI))
                        {
                            prompt.AppendLine($"- **🖥️ 前端UI元件**: {func.FrontendUI}");
                            prompt.AppendLine($"  ➜ 請根據此定義詳細說明前端畫面元件的類型、驗證規則和使用者操作");
                        }
                        
                        if (!string.IsNullOrEmpty(func.BackendLogic))
                        {
                            prompt.AppendLine($"- **⚙️ 後端系統功能**: {func.BackendLogic}");
                            prompt.AppendLine($"  ➜ 請根據此定義說明後端API端點、服務方法和資料處理邏輯");
                        }
                        
                        if (!string.IsNullOrEmpty(func.BusinessValue))
                        {
                            prompt.AppendLine($"- **業務價值**: {func.BusinessValue}");
                        }
                        
                        if (func.RelatedPages != null && func.RelatedPages.Any())
                        {
                            prompt.AppendLine($"- **相關頁面**: {string.Join(", ", func.RelatedPages.Select(Path.GetFileName))}");
                        }
                        
                        prompt.AppendLine();
                    }
                }
            }
            
            if (!hasSystemFunctions)
            {
                prompt.AppendLine("⚠️ 此模組暫無功能定義，請根據代碼內容進行分析。");
                prompt.AppendLine();
            }
            
            prompt.AppendLine("════════════════════════════════════════════════════════════");
            prompt.AppendLine();
            
            prompt.AppendLine("## 📄 頁面代碼分析");
            prompt.AppendLine();
            prompt.AppendLine("請根據下列每個 .cshtml 頁面的原始碼，結合上方的功能需求定義，產生完整的功能清單及使用者操作流程分析：");
            prompt.AppendLine();

            foreach (var file in files.Take(10)) // 避免 prompt 過大
            {
                prompt.AppendLine($"### {Path.GetFileName(file.FileName)}");
                if (!string.IsNullOrEmpty(file.ClassSummary))
                    prompt.AppendLine($"功能摘要: {file.ClassSummary}");
                if (!string.IsNullOrEmpty(file.ArchitecturalRole))
                    prompt.AppendLine($"架構角色: {file.ArchitecturalRole}");
                prompt.AppendLine($"路徑: {file.FileName}");

                // 讀取原始碼內容
                try
                {
                    var code = File.Exists(file.FileName)
                        ? File.ReadAllText(file.FileName)
                        : null;
                    if (!string.IsNullOrEmpty(code))
                    {
                        prompt.AppendLine("```cshtml");
                        prompt.AppendLine(code);
                        prompt.AppendLine("```");
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "讀取檔案失敗: {FileName}", file.FileName);
                }

                prompt.AppendLine();
            }

            prompt.AppendLine("請基於以上資料產生專業的模組功能清單，包含詳細的使用者操作流程和頁面元素分析。");
            prompt.AppendLine("請確保為每個頁面提供具體的使用者操作步驟，從進入頁面到完成操作的完整流程，以及頁面上所有重要互動元素。");

            return prompt.ToString();
        }

        private string GenerateFallbackSegmentContent(string segmentType, List<FileAnalysisResult> files)
        {
            var content = new StringBuilder();
            content.AppendLine($"### {segmentType}模組");
            content.AppendLine();
            
            foreach (var file in files)
            {
                content.AppendLine($"#### {Path.GetFileNameWithoutExtension(file.FileName)}");
                content.AppendLine($"- **功能**: {file.ClassSummary ?? "系統核心模組"}");
                content.AppendLine($"- **路徑**: `{file.FileName}`");
                content.AppendLine();
            }
            
            return content.ToString();
        }

        private string GenerateHtmlContentFromMarkdown(string markdownContent)
        {
            // 將 Markdown 轉換為 HTML
            // 這裡先用簡單的 HTML 包裝，您可以後續整合 Markdown 解析器
            var htmlContent = $@"
<!DOCTYPE html>
<html lang='zh-TW'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>系統功能模組清單</title>
    <style>
        body {{
            font-family: 'Microsoft JhengHei', 'Helvetica Neue', Arial, sans-serif;
            line-height: 1.6;
            margin: 40px;
            color: #333;
        }}
        h1 {{
            color: #2c3e50;
            border-bottom: 3px solid #3498db;
            padding-bottom: 10px;
        }}
        h2 {{
            color: #34495e;
            border-left: 4px solid #3498db;
            padding-left: 15px;
        }}
        h3 {{
            color: #2c3e50;
            margin-top: 25px;
        }}
        h4 {{
            color: #e74c3c;
            margin-top: 20px;
        }}
        ul, ol {{
            margin-left: 20px;
        }}
        li {{
            margin-bottom: 5px;
        }}
        code {{
            background-color: #f8f9fa;
            padding: 2px 6px;
            border-radius: 3px;
            font-family: 'Courier New', monospace;
        }}
        pre {{
            background-color: #f8f9fa;
            padding: 15px;
            border-radius: 5px;
            overflow-x: auto;
            border-left: 4px solid #3498db;
        }}
        blockquote {{
            border-left: 4px solid #bdc3c7;
            margin: 0;
            padding-left: 20px;
            color: #7f8c8d;
            font-style: italic;
        }}
        .generated-info {{
            text-align: center;
            color: #7f8c8d;
            font-size: 12px;
            margin-top: 40px;
            border-top: 1px solid #ecf0f1;
            padding-top: 20px;
        }}
    </style>
</head>
<body>
    {ConvertMarkdownToBasicHtml(markdownContent)}
    <div class='generated-info'>
        文件產生時間：{DateTime.Now:yyyy-MM-dd HH:mm:ss}
    </div>
</body>
</html>";

            return htmlContent;
        }

        private string ConvertMarkdownToBasicHtml(string markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown))
                return "";

            var html = markdown;
            
            // 基本的 Markdown 轉換（簡化版）
            // 標題
            html = System.Text.RegularExpressions.Regex.Replace(html, @"^### (.+)$", "<h3>$1</h3>", System.Text.RegularExpressions.RegexOptions.Multiline);
            html = System.Text.RegularExpressions.Regex.Replace(html, @"^## (.+)$", "<h2>$1</h2>", System.Text.RegularExpressions.RegexOptions.Multiline);
            html = System.Text.RegularExpressions.Regex.Replace(html, @"^# (.+)$", "<h1>$1</h1>", System.Text.RegularExpressions.RegexOptions.Multiline);
            html = System.Text.RegularExpressions.Regex.Replace(html, @"^#### (.+)$", "<h4>$1</h4>", System.Text.RegularExpressions.RegexOptions.Multiline);
            
            // 粗體
            html = System.Text.RegularExpressions.Regex.Replace(html, @"\*\*(.+?)\*\*", "<strong>$1</strong>");
            
            // 程式碼
            html = System.Text.RegularExpressions.Regex.Replace(html, @"`(.+?)`", "<code>$1</code>");
            
            // 引用
            html = System.Text.RegularExpressions.Regex.Replace(html, @"^> (.+)$", "<blockquote>$1</blockquote>", System.Text.RegularExpressions.RegexOptions.Multiline);
            
            // 列表項目
            html = System.Text.RegularExpressions.Regex.Replace(html, @"^- (.+)$", "<li>$1</li>", System.Text.RegularExpressions.RegexOptions.Multiline);
            
            // 包裝連續的 li 在 ul 中
            html = System.Text.RegularExpressions.Regex.Replace(html, @"(<li>.*?</li>\s*)+", "<ul>$0</ul>", System.Text.RegularExpressions.RegexOptions.Singleline);
            
            // 換行
            html = html.Replace("\n", "<br>\n");
            
            return html;
        }
    }
}
