using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using CodeUpdateAIBackEnd.Services.Agents;
using CodeUpdateAIBackEnd.Interfaces.Service;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 迭代報告服務介面
    /// </summary>
    public interface IIterationReportService
    {
        /// <summary>
        /// 產生整合報告（舊方法，基於 TaskPlan）
        /// </summary>
        Task<IterationReport> GenerateReportAsync(
            string conversionId,
            string projectDirectory,
            TaskPlan? taskPlan,
            List<string>? buildErrors = null);

        /// <summary>
        /// 🆕 產生整合報告（基於功能清單頁面的聚合功能）
        /// </summary>
        Task<IterationReport> GenerateReportFromSystemFunctionsAsync(
            string conversionId,
            string projectDirectory,
            string fileId,
            List<string>? buildErrors = null,
            int iterationNumber = 1);

        /// <summary>
        /// 將報告匯出為 TXT 檔案
        /// </summary>
        Task<string> ExportToTextFileAsync(IterationReport report, string outputDirectory);

        /// <summary>
        /// 將報告轉換為 LLM 友善的格式
        /// </summary>
        string GenerateLLMPrompt(IterationReport report);
        
        /// <summary>
        /// 🆕 使用 LLM 過濾資安弱點（根據迭代次數決定過濾策略）
        /// </summary>
        Task<(List<SecurityVulnerability> filtered, int excludedCount, string reason)> FilterSecurityVulnerabilitiesAsync(
            List<SecurityVulnerability> vulnerabilities,
            int iterationNumber);
    }

    /// <summary>
    /// 迭代報告服務 - 整合資安掃描、功能驗證、建置錯誤
    /// </summary>
    public class IterationReportService : IIterationReportService
    {
        private readonly ILogger<IterationReportService> _logger;
        private readonly ISecurityScanService _securityScanService;
        private readonly IFeatureValidationService _featureValidationService;
        private readonly PathSecurityService _pathSecurityService;
        private readonly SecurityAgent _securityAgent;
        private readonly ILLMProviderService _llmService;

        public IterationReportService(
            ILogger<IterationReportService> logger,
            ISecurityScanService securityScanService,
            IFeatureValidationService featureValidationService,
            PathSecurityService pathSecurityService,
            SecurityAgent securityAgent,
            ILLMProviderService llmService)
        {
            _logger = logger;
            _securityScanService = securityScanService;
            _featureValidationService = featureValidationService;
            _pathSecurityService = pathSecurityService;
            _securityAgent = securityAgent;
            _llmService = llmService;
        }

        /// <summary>
        /// 產生整合報告
        /// </summary>
        public async Task<IterationReport> GenerateReportAsync(
            string conversionId,
            string projectDirectory,
            TaskPlan? taskPlan,
            List<string>? buildErrors = null)
        {
            var report = new IterationReport
            {
                ConversionId = conversionId,
                GeneratedAt = DateTime.Now
            };

            try
            {
                _logger.LogInformation("📊 開始產生整合報告: {ConversionId}", conversionId);

                // 驗證路徑
                var pathValidation = _pathSecurityService.ValidatePath(projectDirectory);
                if (!pathValidation.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", pathValidation.ErrorMessage);
                    report.OverallSummary = $"路徑驗證失敗: {pathValidation.ErrorMessage}";
                    return report;
                }

                var safeDirectory = pathValidation.NormalizedPath!;

                // 1. 執行資安掃描 (使用 SecurityAgent 進行 LLM 分析，與原始轉換一致)
                _logger.LogInformation("🔒 執行資安掃描 (使用 SecurityAgent)...");
                report.SecurityScanResult = await _securityAgent.ExecuteSecurityScanAsync(safeDirectory, autoFix: true);

                // 2. 執行功能驗證 (如果有 TaskPlan)
                if (taskPlan != null)
                {
                    _logger.LogInformation("📋 執行功能驗證...");
                    report.FeatureValidationResult = await _featureValidationService.ValidateAsync(safeDirectory, taskPlan);
                }

                // 3. 解析建置錯誤
                if (buildErrors != null && buildErrors.Count > 0)
                {
                    _logger.LogInformation("🔧 解析 {Count} 個建置錯誤...", buildErrors.Count);
                    report.BuildErrors = ParseBuildErrors(buildErrors);
                }

                // 4. 計算並設置 RequiresIteration 和 PriorityString (需要在生成摘要之前)
                report.RequiresIteration = CalculateRequiresIteration(report);
                report.PriorityString = CalculatePriority(report).ToString();

                // 5. 產生整體摘要 (會使用 RequiresIteration 和 Priority)
                report.OverallSummary = GenerateOverallSummary(report);

                _logger.LogInformation("✅ 整合報告產生完成, 需要迭代: {NeedsIteration}, 優先級: {Priority}",
                    report.RequiresIteration, report.PriorityString);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 產生整合報告發生錯誤");
                report.OverallSummary = $"報告產生發生錯誤: {ex.Message}";
            }

            return report;
        }

        /// <summary>
        /// 🆕 產生整合報告（基於功能清單頁面的聚合功能）
        /// </summary>
        public async Task<IterationReport> GenerateReportFromSystemFunctionsAsync(
            string conversionId,
            string projectDirectory,
            string fileId,
            List<string>? buildErrors = null,
            int iterationNumber = 1)
        {
            var report = new IterationReport
            {
                ConversionId = conversionId,
                GeneratedAt = DateTime.Now,
                IterationNumber = iterationNumber
            };

            try
            {
                _logger.LogInformation("📊 開始產生整合報告 (基於功能清單): {ConversionId}, FileId: {FileId}, 迭代次數: {Iteration}", 
                    conversionId, fileId, iterationNumber);

                // 驗證路徑
                var pathValidation = _pathSecurityService.ValidatePath(projectDirectory);
                if (!pathValidation.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", pathValidation.ErrorMessage);
                    report.OverallSummary = $"路徑驗證失敗: {pathValidation.ErrorMessage}";
                    return report;
                }

                var safeDirectory = pathValidation.NormalizedPath!;

                // 1. 執行資安掃描 (使用 SecurityAgent 進行 LLM 分析，與原始轉換一致)
                _logger.LogInformation("🔒 執行資安掃描 (使用 SecurityAgent)...");
                report.SecurityScanResult = await _securityAgent.ExecuteSecurityScanAsync(safeDirectory, autoFix: true);

                // 1.5 🆕 根據迭代次數過濾資安問題（使用 LLM 判斷風險）
                if (report.SecurityScanResult?.Vulnerabilities?.Count > 0)
                {
                    var (filtered, excludedCount, reason) = await FilterSecurityVulnerabilitiesAsync(
                        report.SecurityScanResult.Vulnerabilities.Where(v => !v.IsFixed).ToList(),
                        iterationNumber);
                    
                    report.FilteredVulnerabilities = filtered;
                    report.ExcludedVulnerabilitiesCount = excludedCount;
                    report.ExclusionReason = reason;
                    
                    _logger.LogInformation("🔍 資安過濾完成: 原始 {Original} 個 → 過濾後 {Filtered} 個, 排除 {Excluded} 個 ({Reason})",
                        report.SecurityScanResult.Vulnerabilities.Count(v => !v.IsFixed),
                        filtered.Count, excludedCount, reason);
                }

                // 2. 🆕 執行功能驗證（基於功能清單頁面的聚合功能，引入 LLM 檢查）
                _logger.LogInformation("📋 執行功能驗證 (基於功能清單，含 LLM 驗證)...");
                report.FeatureValidationResult = await _featureValidationService.ValidateFromSystemFunctionsAsync(safeDirectory, fileId);
                
                // 2.5 🆕 使用 LLM 進一步驗證功能實作
                if (report.FeatureValidationResult != null && 
                    report.FeatureValidationResult.Features.Any(f => f.Status != ImplementationStatus.Implemented))
                {
                    await EnhanceFeatureValidationWithLLMAsync(report.FeatureValidationResult, safeDirectory);
                }

                // 3. 解析建置錯誤
                if (buildErrors != null && buildErrors.Count > 0)
                {
                    _logger.LogInformation("🔧 解析 {Count} 個建置錯誤...", buildErrors.Count);
                    report.BuildErrors = ParseBuildErrors(buildErrors);
                }

                // 4. 計算並設置 RequiresIteration 和 PriorityString (需要在生成摘要之前)
                report.RequiresIteration = CalculateRequiresIteration(report);
                report.PriorityString = CalculatePriority(report).ToString();

                // 5. 產生整體摘要 (會使用 RequiresIteration 和 Priority)
                report.OverallSummary = GenerateOverallSummary(report);

                _logger.LogInformation("✅ 整合報告產生完成 (基於功能清單), 需要迭代: {NeedsIteration}, 優先級: {Priority}",
                    report.RequiresIteration, report.PriorityString);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 產生整合報告發生錯誤");
                report.OverallSummary = $"報告產生發生錯誤: {ex.Message}";
            }

            return report;
        }

        /// <summary>
        /// 解析建置錯誤
        /// </summary>
        private List<BuildError> ParseBuildErrors(List<string> buildErrors)
        {
            var errors = new List<BuildError>();

            foreach (var errorLine in buildErrors)
            {
                // 嘗試解析 MSBuild 格式的錯誤
                // 格式: FilePath(Line,Column): error CODE: Message
                var match = System.Text.RegularExpressions.Regex.Match(
                    errorLine,
                    @"([^(]+)\((\d+),(\d+)\):\s*(error|warning)\s+(\w+):\s*(.+)");

                if (match.Success)
                {
                    errors.Add(new BuildError
                    {
                        FilePath = match.Groups[1].Value.Trim(),
                        LineNumber = int.Parse(match.Groups[2].Value),
                        ColumnNumber = int.Parse(match.Groups[3].Value),
                        Severity = match.Groups[4].Value,
                        ErrorCode = match.Groups[5].Value,
                        Message = match.Groups[6].Value.Trim()
                    });
                }
                else
                {
                    // 無法解析的錯誤，保留原始訊息
                    errors.Add(new BuildError
                    {
                        Message = errorLine,
                        Severity = errorLine.Contains("warning") ? "warning" : "error"
                    });
                }
            }

            return errors;
        }

        /// <summary>
        /// 產生整體摘要
        /// </summary>
        private string GenerateOverallSummary(IterationReport report)
        {
            var sb = new StringBuilder();

            sb.Append("整合報告摘要: ");

            // 資安摘要
            if (report.SecurityScanResult != null)
            {
                if (report.SecurityScanResult.VulnerabilitiesRemaining > 0)
                {
                    sb.Append($"資安問題 {report.SecurityScanResult.VulnerabilitiesRemaining} 項待修正; ");
                }
                else
                {
                    sb.Append("資安檢查通過; ");
                }
            }

            // 功能驗證摘要
            if (report.FeatureValidationResult != null)
            {
                if (report.FeatureValidationResult.MissingFeatures > 0)
                {
                    sb.Append($"功能缺失 {report.FeatureValidationResult.MissingFeatures} 項; ");
                }
                else if (report.FeatureValidationResult.PartiallyImplementedFeatures > 0)
                {
                    sb.Append($"功能部分實作 {report.FeatureValidationResult.PartiallyImplementedFeatures} 項; ");
                }
                else
                {
                    sb.Append("功能驗證通過; ");
                }
            }

            // 建置錯誤摘要
            if (report.BuildErrors.Count > 0)
            {
                var errorCount = report.BuildErrors.Count(e => e.Severity == "error");
                var warningCount = report.BuildErrors.Count(e => e.Severity == "warning");
                
                if (errorCount > 0)
                {
                    sb.Append($"建置錯誤 {errorCount} 項; ");
                }
                if (warningCount > 0)
                {
                    sb.Append($"建置警告 {warningCount} 項; ");
                }
            }
            else
            {
                sb.Append("建置成功; ");
            }

            // 結論
            if (report.RequiresIteration)
            {
                sb.Append($"【需要迭代修正，優先級: {report.Priority}】");
            }
            else
            {
                sb.Append("【所有檢查通過，無需迭代】");
            }

            return sb.ToString();
        }

        /// <summary>
        /// 計算是否需要迭代修正
        /// </summary>
        private bool CalculateRequiresIteration(IterationReport report)
        {
            // 有建置錯誤
            if (report.BuildErrors.Count > 0)
                return true;

            // 有未修復的資安弱點
            if (report.SecurityScanResult?.VulnerabilitiesRemaining > 0)
                return true;

            // 有缺失的功能
            if (report.FeatureValidationResult?.MissingFeatures > 0)
                return true;

            // 有部分實作的功能
            if (report.FeatureValidationResult?.PartiallyImplementedFeatures > 0)
                return true;

            return false;
        }

        /// <summary>
        /// 計算迭代優先級
        /// </summary>
        private IterationPriority CalculatePriority(IterationReport report)
        {
            // 有建置錯誤 - Critical
            if (report.BuildErrors.Count > 0)
                return IterationPriority.Critical;

            // 有高嚴重度的資安弱點 - Critical
            if (report.SecurityScanResult?.Vulnerabilities.Any(v => v.Severity >= SeverityLevel.High && !v.IsFixed) == true)
                return IterationPriority.Critical;

            // 有缺失的功能 - High
            if (report.FeatureValidationResult?.MissingFeatures > 0)
                return IterationPriority.High;

            // 有中等嚴重度的資安弱點 - Medium
            if (report.SecurityScanResult?.VulnerabilitiesRemaining > 0)
                return IterationPriority.Medium;

            // 有部分實作的功能 - Low
            if (report.FeatureValidationResult?.PartiallyImplementedFeatures > 0)
                return IterationPriority.Low;

            return IterationPriority.None;
        }

        /// <summary>
        /// 將報告匯出為 TXT 檔案
        /// </summary>
        public async Task<string> ExportToTextFileAsync(IterationReport report, string outputDirectory)
        {
            try
            {
                var pathValidation = _pathSecurityService.ValidatePath(outputDirectory);
                if (!pathValidation.IsValid)
                {
                    throw new InvalidOperationException($"無效的輸出目錄: {pathValidation.ErrorMessage}");
                }

                var safeDirectory = pathValidation.NormalizedPath!;
                if (!Directory.Exists(safeDirectory))
                {
                    Directory.CreateDirectory(safeDirectory);
                }

                var fileName = $"IterationReport_{report.ConversionId}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                var filePath = Path.Combine(safeDirectory, fileName);

                var content = GenerateFullReportText(report);
                await File.WriteAllTextAsync(filePath, content, Encoding.UTF8);

                _logger.LogInformation("📄 報告已匯出: {FilePath}", filePath);
                return filePath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "匯出報告失敗");
                throw;
            }
        }

        /// <summary>
        /// 產生完整報告文字
        /// </summary>
        private string GenerateFullReportText(IterationReport report)
        {
            var sb = new StringBuilder();

            sb.AppendLine("################################################################################");
            sb.AppendLine("                         程式碼轉換整合報告");
            sb.AppendLine("################################################################################");
            sb.AppendLine();
            sb.AppendLine($"轉換 ID: {report.ConversionId}");
            sb.AppendLine($"報告生成時間: {report.GeneratedAt:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"迭代優先級: {report.Priority}");
            sb.AppendLine($"需要迭代修正: {(report.RequiresIteration ? "是" : "否")}");
            sb.AppendLine();
            sb.AppendLine(report.OverallSummary);
            sb.AppendLine();

            // 資安掃描報告
            if (report.SecurityScanResult != null)
            {
                sb.AppendLine(_securityScanService.GenerateReportText(report.SecurityScanResult));
                sb.AppendLine();
            }

            // 功能驗證報告
            if (report.FeatureValidationResult != null)
            {
                sb.AppendLine(_featureValidationService.GenerateReportText(report.FeatureValidationResult));
                sb.AppendLine();
            }

            // 建置錯誤報告
            if (report.BuildErrors.Count > 0)
            {
                sb.AppendLine("================================================================================");
                sb.AppendLine("                          建置錯誤報告");
                sb.AppendLine("================================================================================");
                sb.AppendLine($"總錯誤數: {report.BuildErrors.Count(e => e.Severity == "error")}");
                sb.AppendLine($"總警告數: {report.BuildErrors.Count(e => e.Severity == "warning")}");
                sb.AppendLine();

                foreach (var error in report.BuildErrors.OrderByDescending(e => e.Severity == "error"))
                {
                    sb.AppendLine($"[{error.Severity.ToUpper()}] {error.ErrorCode}");
                    sb.AppendLine($"檔案: {error.FilePath}:{error.LineNumber}:{error.ColumnNumber}");
                    sb.AppendLine($"訊息: {error.Message}");
                    sb.AppendLine("--------------------------------------------------------------------------------");
                }
            }

            sb.AppendLine();
            sb.AppendLine("################################################################################");
            sb.AppendLine("                              報告結束");
            sb.AppendLine("################################################################################");

            return sb.ToString();
        }

        /// <summary>
        /// 將報告轉換為 LLM 友善的格式
        /// </summary>
        public string GenerateLLMPrompt(IterationReport report)
        {
            var sb = new StringBuilder();

            sb.AppendLine("# 程式碼修正任務");
            sb.AppendLine();
            sb.AppendLine("請根據以下問題清單修正程式碼：");
            sb.AppendLine();

            // 建置錯誤（最高優先）
            if (report.BuildErrors.Count > 0)
            {
                sb.AppendLine("## 🚨 建置錯誤（必須優先修正）");
                sb.AppendLine();
                foreach (var error in report.BuildErrors.Where(e => e.Severity == "error"))
                {
                    sb.AppendLine($"- **{error.ErrorCode}** 在 `{error.FilePath}` 第 {error.LineNumber} 行");
                    sb.AppendLine($"  錯誤訊息: {error.Message}");
                }
                sb.AppendLine();
            }

            // 資安問題
            if (report.SecurityScanResult?.VulnerabilitiesRemaining > 0)
            {
                sb.AppendLine("## 🔒 資安弱點");
                sb.AppendLine();
                foreach (var vuln in report.SecurityScanResult.Vulnerabilities.Where(v => !v.IsFixed))
                {
                    sb.AppendLine($"- **[{vuln.Severity}] {vuln.Name}** ({vuln.CweId ?? "N/A"})");
                    sb.AppendLine($"  檔案: `{vuln.FilePath}` 第 {vuln.LineNumber} 行");
                    sb.AppendLine($"  問題: {vuln.Description}");
                    sb.AppendLine($"  建議修正: {vuln.Recommendation}");
                    sb.AppendLine($"  問題程式碼:");
                    sb.AppendLine($"  ```");
                    sb.AppendLine($"  {vuln.CodeSnippet}");
                    sb.AppendLine($"  ```");
                    sb.AppendLine();
                }
            }

            // 功能缺失
            if (report.FeatureValidationResult != null)
            {
                var missingOrPartial = report.FeatureValidationResult.Features
                    .Where(f => f.Status != ImplementationStatus.Implemented)
                    .ToList();

                if (missingOrPartial.Count > 0)
                {
                    sb.AppendLine("## 📋 功能缺失");
                    sb.AppendLine();
                    foreach (var feature in missingOrPartial)
                    {
                        sb.AppendLine($"- **{feature.ModuleName}** - 狀態: {feature.Status}");
                        sb.AppendLine($"  描述: {feature.Description}");
                        if (feature.MissingFeaturePoints.Count > 0)
                        {
                            sb.AppendLine($"  缺失功能點:");
                            foreach (var missing in feature.MissingFeaturePoints)
                            {
                                sb.AppendLine($"    - {missing}");
                            }
                        }
                        sb.AppendLine();
                    }
                }
            }

            sb.AppendLine("## 修正要求");
            sb.AppendLine();
            sb.AppendLine("1. 優先修正建置錯誤，確保程式可以編譯");
            sb.AppendLine("2. 修正資安弱點，使用建議的安全程式碼");
            sb.AppendLine("3. 補齊缺失的功能實作");
            sb.AppendLine("4. 確保修正後的程式碼符合 .NET 8 最佳實踐");
            sb.AppendLine();
            sb.AppendLine("請輸出完整的修正後程式碼，保持檔案結構不變。");

            return sb.ToString();
        }

        /// <summary>
        /// 🆕 使用 LLM 過濾資安弱點（根據迭代次數決定過濾策略）
        /// - 第 1 次迭代：排除極低風險（Info）和經 LLM 判斷為低優先級的問題
        /// - 第 2 次迭代：排除低風險（Low）
        /// - 第 3 次及之後：不排除任何風險
        /// </summary>
        public async Task<(List<SecurityVulnerability> filtered, int excludedCount, string reason)> FilterSecurityVulnerabilitiesAsync(
            List<SecurityVulnerability> vulnerabilities,
            int iterationNumber)
        {
            _logger.LogInformation("🔍 開始資安過濾 - 迭代次數: {IterationNumber}, 弱點數量: {Count}", 
                iterationNumber, vulnerabilities?.Count ?? 0);
            
            if (vulnerabilities == null || vulnerabilities.Count == 0)
            {
                return (new List<SecurityVulnerability>(), 0, "無弱點需要過濾");
            }

            // 第 3 次及之後不排除
            if (iterationNumber >= 3)
            {
                _logger.LogInformation("🔒 第 {Iteration} 次迭代，不排除任何資安問題", iterationNumber);
                return (vulnerabilities.ToList(), 0, "第 3 次迭代後不排除任何資安問題");
            }
            
            _logger.LogInformation("📊 迭代 {Iteration} 過濾策略: {Strategy}", 
                iterationNumber, 
                iterationNumber == 1 ? "排除極低風險" : "排除低風險以下");

            try
            {
                // 建立 LLM Prompt 讓其判斷每個弱點的實際風險等級
                var prompt = BuildSecurityRiskAssessmentPrompt(vulnerabilities, iterationNumber);
                
                var response = await _llmService.SendRequestAsync(prompt, null);
                
                if (string.IsNullOrEmpty(response))
                {
                    _logger.LogWarning("⚠️ LLM 回應為空，使用預設過濾規則");
                    return ApplyDefaultFiltering(vulnerabilities, iterationNumber);
                }

                // 解析 LLM 回應
                var assessedVulns = ParseSecurityAssessmentResponse(response, vulnerabilities);
                
                // 根據迭代次數決定過濾策略
                List<SecurityVulnerability> filtered;
                int excludedCount;
                string reason;
                
                if (iterationNumber == 1)
                {
                    // 第 1 次迭代：排除 LLM 判斷為「極低風險」或「可忽略」的問題
                    filtered = assessedVulns
                        .Where(v => !v.shouldExclude && v.llmRiskLevel != "極低" && v.llmRiskLevel != "可忽略")
                        .Select(v => v.vulnerability)
                        .ToList();
                    excludedCount = vulnerabilities.Count - filtered.Count;
                    reason = $"第 1 次迭代：排除極低風險問題（由 LLM 判斷）";
                }
                else // iterationNumber == 2
                {
                    // 第 2 次迭代：排除低風險
                    filtered = assessedVulns
                        .Where(v => !v.shouldExclude && v.llmRiskLevel != "極低" && v.llmRiskLevel != "可忽略" && v.llmRiskLevel != "低")
                        .Select(v => v.vulnerability)
                        .ToList();
                    excludedCount = vulnerabilities.Count - filtered.Count;
                    reason = $"第 2 次迭代：排除低風險以下問題（由 LLM 判斷）";
                }
                
                _logger.LogInformation("🤖 LLM 資安風險評估完成: 保留 {Kept}/{Total} 個弱點", 
                    filtered.Count, vulnerabilities.Count);
                
                return (filtered, excludedCount, reason);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ LLM 資安評估失敗，使用預設過濾規則");
                return ApplyDefaultFiltering(vulnerabilities, iterationNumber);
            }
        }

        /// <summary>
        /// 建立資安風險評估 Prompt
        /// </summary>
        private string BuildSecurityRiskAssessmentPrompt(List<SecurityVulnerability> vulnerabilities, int iterationNumber)
        {
            var sb = new StringBuilder();
            
            sb.AppendLine("# 資安弱點風險評估任務");
            sb.AppendLine();
            sb.AppendLine($"這是第 {iterationNumber} 次迭代。請評估以下資安弱點的實際風險等級。");
            sb.AppendLine();
            sb.AppendLine("## 評估標準");
            sb.AppendLine("- **極低/可忽略**: 純理論風險、需要特殊條件才能利用、對系統影響微乎其微、**第三方庫（如 jQuery、Bootstrap）中的弱點**");
            sb.AppendLine("- **低**: 需要其他漏洞配合、僅影響日誌/監控、無法直接取得敏感資料、**來自 CDN 或 lib 目錄的外部庫**");
            sb.AppendLine("- **中**: 可能洩漏部分資訊、可能影響可用性、需要認證才能利用");
            sb.AppendLine("- **高**: 可直接存取敏感資料、可繞過認證、可能導致資料外洩");
            sb.AppendLine("- **嚴重**: 可遠端執行程式碼、可完全控制系統、可存取所有資料");
            sb.AppendLine();
            sb.AppendLine("## 重要說明");
            sb.AppendLine("- 位於 `wwwroot/lib/`、`node_modules/`、`vendor/` 或類似目錄的檔案是**第三方庫**，通常標記為**極低或低風險**");
            sb.AppendLine("- 第三方庫（如 jquery.js, bootstrap.js 等）中的 XSS 弱點應標記為**極低風險**並設定 `shouldExclude: true`");
            sb.AppendLine("- 只有應用程式自己編寫的程式碼中的高風險弱點才需要立即修正");
            sb.AppendLine();
            sb.AppendLine("## 弱點清單");
            
            for (int i = 0; i < vulnerabilities.Count; i++)
            {
                var v = vulnerabilities[i];
                sb.AppendLine($"### 弱點 {i + 1}");
                sb.AppendLine($"- 類型: {v.Type}");
                sb.AppendLine($"- 原始嚴重程度: {v.Severity}");
                sb.AppendLine($"- 檔案: {v.FilePath}:{v.LineNumber}");
                sb.AppendLine($"- 描述: {v.Description}");
                sb.AppendLine($"- 程式碼: `{v.CodeSnippet?.Substring(0, Math.Min(v.CodeSnippet?.Length ?? 0, 100))}...`");
                sb.AppendLine();
            }
            
            sb.AppendLine("## 回應格式 (JSON)");
            sb.AppendLine("請用 JSON 格式回應，每個弱點包含:");
            sb.AppendLine("```json");
            sb.AppendLine("[");
            sb.AppendLine("  {");
            sb.AppendLine("    \"index\": 0,");
            sb.AppendLine("    \"riskLevel\": \"極低|低|中|高|嚴重\",");
            sb.AppendLine("    \"shouldExclude\": true/false,");
            sb.AppendLine("    \"reason\": \"判斷原因\"");
            sb.AppendLine("  }");
            sb.AppendLine("]");
            sb.AppendLine("```");
            
            return sb.ToString();
        }

        /// <summary>
        /// 解析 LLM 資安評估回應
        /// </summary>
        private List<(SecurityVulnerability vulnerability, string llmRiskLevel, bool shouldExclude)> ParseSecurityAssessmentResponse(
            string response, List<SecurityVulnerability> vulnerabilities)
        {
            var result = new List<(SecurityVulnerability vulnerability, string llmRiskLevel, bool shouldExclude)>();
            
            try
            {
                // 嘗試從回應中提取 JSON（使用貪婪匹配以獲取完整陣列）
                var jsonMatch = System.Text.RegularExpressions.Regex.Match(response, @"\[(?:[^\[\]]|\[[^\[\]]*\])*\]", System.Text.RegularExpressions.RegexOptions.Singleline);
                if (!jsonMatch.Success)
                {
                    // 回退到不同的匹配方式
                    jsonMatch = System.Text.RegularExpressions.Regex.Match(response, @"\[[\s\S]*\]");
                }
                
                if (jsonMatch.Success)
                {
                    _logger.LogDebug("📝 資安評估 JSON 提取成功，長度: {Length} 字元", jsonMatch.Value.Length);
                    var assessments = System.Text.Json.JsonSerializer.Deserialize<List<SecurityAssessmentItem>>(jsonMatch.Value);
                    
                    if (assessments != null)
                    {
                        foreach (var assessment in assessments)
                        {
                            if (assessment.Index >= 0 && assessment.Index < vulnerabilities.Count)
                            {
                                result.Add((vulnerabilities[assessment.Index], 
                                    assessment.RiskLevel ?? "中", 
                                    assessment.ShouldExclude));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "解析 LLM 資安評估回應失敗");
            }
            
            // 補充未被 LLM 評估的弱點
            for (int i = 0; i < vulnerabilities.Count; i++)
            {
                if (!result.Any(r => r.vulnerability == vulnerabilities[i]))
                {
                    // 使用原始嚴重程度作為預設
                    var defaultLevel = vulnerabilities[i].Severity switch
                    {
                        SeverityLevel.Info => "極低",
                        SeverityLevel.Low => "低",
                        SeverityLevel.Medium => "中",
                        SeverityLevel.High => "高",
                        SeverityLevel.Critical => "嚴重",
                        _ => "中"
                    };
                    result.Add((vulnerabilities[i], defaultLevel, false));
                }
            }
            
            return result;
        }

        /// <summary>
        /// 預設過濾規則（當 LLM 無法回應時使用）
        /// </summary>
        private (List<SecurityVulnerability> filtered, int excludedCount, string reason) ApplyDefaultFiltering(
            List<SecurityVulnerability> vulnerabilities, int iterationNumber)
        {
            List<SecurityVulnerability> filtered;
            
            if (iterationNumber == 1)
            {
                // 第 1 次：排除 Info 等級
                filtered = vulnerabilities.Where(v => v.Severity > SeverityLevel.Info).ToList();
                return (filtered, vulnerabilities.Count - filtered.Count, "第 1 次迭代：排除 Info 等級（預設規則）");
            }
            else // iterationNumber == 2
            {
                // 第 2 次：排除 Info 和 Low 等級
                filtered = vulnerabilities.Where(v => v.Severity > SeverityLevel.Low).ToList();
                return (filtered, vulnerabilities.Count - filtered.Count, "第 2 次迭代：排除 Low 以下等級（預設規則）");
            }
        }

        /// <summary>
        /// 🆕 使用 LLM 增強功能驗證結果
        /// </summary>
        private async Task EnhanceFeatureValidationWithLLMAsync(FeatureValidationResult validationResult, string projectDirectory)
        {
            try
            {
                _logger.LogInformation("🤖 開始使用 LLM 增強功能驗證...");
                
                // 取得部分實作或缺失的功能
                var incompleteFeatures = validationResult.Features
                    .Where(f => f.Status != ImplementationStatus.Implemented)
                    .Take(5) // 限制數量避免 Token 過多
                    .ToList();
                
                if (incompleteFeatures.Count == 0)
                {
                    return;
                }
                
                // 讀取相關 View 檔案內容
                var viewContents = new Dictionary<string, string>();
                foreach (var feature in incompleteFeatures)
                {
                    if (feature.Views != null)
                    {
                        foreach (var view in feature.Views.Take(2))
                        {
                            var viewPath = Path.Combine(projectDirectory, view);
                            if (File.Exists(viewPath) && !viewContents.ContainsKey(view))
                            {
                                var content = await File.ReadAllTextAsync(viewPath);
                                if (content.Length > 3000)
                                {
                                    content = content.Substring(0, 3000) + "...（已截斷）";
                                }
                                viewContents[view] = content;
                            }
                        }
                    }
                }
                
                // 建立 LLM Prompt
                var prompt = BuildFeatureValidationPrompt(incompleteFeatures, viewContents);
                
                var response = await _llmService.SendRequestAsync(prompt, null);
                
                if (!string.IsNullOrEmpty(response))
                {
                    // 解析 LLM 回應並更新功能驗證結果
                    UpdateFeatureValidationFromLLM(validationResult, response, incompleteFeatures);
                    _logger.LogInformation("✅ LLM 功能驗證增強完成");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ LLM 功能驗證增強失敗，使用原始結果");
            }
        }

        /// <summary>
        /// 建立功能驗證 Prompt
        /// </summary>
        private string BuildFeatureValidationPrompt(List<FeatureValidationItem> features, Dictionary<string, string> viewContents)
        {
            var sb = new StringBuilder();
            
            sb.AppendLine("# 功能實作驗證任務");
            sb.AppendLine();
            sb.AppendLine("請根據以下 View 檔案內容，驗證功能是否真正實作。");
            sb.AppendLine("有些功能可能因為 DB 連線、權限等原因而無法顯示，這類情況應標記為「已實作但需要資料」。");
            sb.AppendLine();
            sb.AppendLine("## View 檔案內容");
            
            foreach (var (path, content) in viewContents)
            {
                sb.AppendLine($"### {path}");
                sb.AppendLine("```html");
                sb.AppendLine(content);
                sb.AppendLine("```");
                sb.AppendLine();
            }
            
            sb.AppendLine("## 待驗證功能");
            
            foreach (var feature in features)
            {
                sb.AppendLine($"### {feature.ModuleName}");
                sb.AppendLine($"- 描述: {feature.Description}");
                sb.AppendLine($"- 目前狀態: {feature.Status}");
                sb.AppendLine($"- 預期 UI 元素: {string.Join(", ", feature.ExpectedUIElements?.Select(e => e.Name).Take(10) ?? Array.Empty<string>())}");
                sb.AppendLine();
            }
            
            sb.AppendLine("## 回應格式 (JSON)");
            sb.AppendLine("```json");
            sb.AppendLine("[");
            sb.AppendLine("  {");
            sb.AppendLine("    \"moduleName\": \"模組名稱\",");
            sb.AppendLine("    \"actualStatus\": \"已實作|部分實作|未實作|已實作但需要資料\",");
            sb.AppendLine("    \"missingElements\": [\"真正缺失的元素\"],");
            sb.AppendLine("    \"excludedElements\": [\"因DB/權限而無法顯示的元素\"],");
            sb.AppendLine("    \"reason\": \"判斷理由\"");
            sb.AppendLine("  }");
            sb.AppendLine("]");
            sb.AppendLine("```");
            
            return sb.ToString();
        }

        /// <summary>
        /// 根據 LLM 回應更新功能驗證結果
        /// </summary>
        private void UpdateFeatureValidationFromLLM(FeatureValidationResult validationResult, string response, List<FeatureValidationItem> features)
        {
            try
            {
                _logger.LogDebug("📝 LLM 功能驗證回應長度: {Length} 字元", response?.Length ?? 0);
                
                if (string.IsNullOrWhiteSpace(response))
                {
                    _logger.LogWarning("⚠️ LLM 功能驗證回應為空");
                    return;
                }
                
                // 嘗試多種方式提取 JSON
                string? jsonStr = null;
                
                // 方法 1：尋找 JSON 代碼塊
                var codeBlockMatch = System.Text.RegularExpressions.Regex.Match(response, @"```(?:json)?\s*([\s\S]*?)```");
                if (codeBlockMatch.Success)
                {
                    jsonStr = codeBlockMatch.Groups[1].Value.Trim();
                    _logger.LogDebug("📝 從代碼塊提取 JSON，長度: {Length}", jsonStr.Length);
                }
                
                // 方法 2：直接尋找 JSON 陣列（尋找完整的 [ ... ]）
                if (string.IsNullOrWhiteSpace(jsonStr))
                {
                    // 找到第一個 [ 的位置
                    var startIdx = response.IndexOf('[');
                    if (startIdx >= 0)
                    {
                        // 計算括號平衡來找到結束位置
                        var depth = 0;
                        var endIdx = -1;
                        for (int i = startIdx; i < response.Length; i++)
                        {
                            if (response[i] == '[') depth++;
                            else if (response[i] == ']') depth--;
                            
                            if (depth == 0)
                            {
                                endIdx = i;
                                break;
                            }
                        }
                        
                        if (endIdx > startIdx)
                        {
                            jsonStr = response.Substring(startIdx, endIdx - startIdx + 1);
                            _logger.LogDebug("📝 使用括號平衡提取 JSON，長度: {Length}", jsonStr.Length);
                        }
                    }
                }
                
                if (string.IsNullOrWhiteSpace(jsonStr))
                {
                    _logger.LogWarning("⚠️ 無法從 LLM 回應中提取 JSON");
                    return;
                }
                
                var assessments = System.Text.Json.JsonSerializer.Deserialize<List<FeatureAssessmentItem>>(jsonStr);
                
                if (assessments != null)
                {
                    foreach (var assessment in assessments)
                    {
                        var feature = validationResult.Features.FirstOrDefault(f => 
                            f.ModuleName.Equals(assessment.ModuleName, StringComparison.OrdinalIgnoreCase));
                        
                        if (feature != null)
                        {
                            // 更新狀態
                            if (assessment.ActualStatus == "已實作" || assessment.ActualStatus == "已實作但需要資料")
                            {
                                feature.Status = ImplementationStatus.Implemented;
                                // 更新計數
                                validationResult.ImplementedFeatures++;
                                if (feature.Status == ImplementationStatus.PartiallyImplemented)
                                    validationResult.PartiallyImplementedFeatures--;
                                else if (feature.Status == ImplementationStatus.NotImplemented)
                                    validationResult.MissingFeatures--;
                            }
                            
                            // 更新 UI 元素狀態（排除因 DB/權限無法顯示的）
                            if (assessment.ExcludedElements != null && feature.ExpectedUIElements != null)
                            {
                                foreach (var excludedName in assessment.ExcludedElements)
                                {
                                    var elem = feature.ExpectedUIElements.FirstOrDefault(e => 
                                        e.Name.Equals(excludedName, StringComparison.OrdinalIgnoreCase));
                                    if (elem != null)
                                    {
                                        elem.IsImplemented = true; // 標記為已實作（只是無法顯示）
                                    }
                                }
                            }
                            
                            // 更新缺失功能點
                            if (assessment.MissingElements != null)
                            {
                                feature.MissingFeaturePoints = assessment.MissingElements.ToList();
                            }
                            
                            _logger.LogInformation("🔄 LLM 更新功能 {Module}: {OldStatus} → {NewStatus} (原因: {Reason})",
                                feature.ModuleName, feature.Status, assessment.ActualStatus, assessment.Reason);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "解析 LLM 功能驗證回應失敗");
            }
        }
    }

    /// <summary>
    /// LLM 資安評估項目
    /// </summary>
    internal class SecurityAssessmentItem
    {
        [System.Text.Json.Serialization.JsonPropertyName("index")]
        public int Index { get; set; }
        
        [System.Text.Json.Serialization.JsonPropertyName("riskLevel")]
        public string? RiskLevel { get; set; }
        
        [System.Text.Json.Serialization.JsonPropertyName("shouldExclude")]
        public bool ShouldExclude { get; set; }
        
        [System.Text.Json.Serialization.JsonPropertyName("reason")]
        public string? Reason { get; set; }
    }

    /// <summary>
    /// LLM 功能評估項目
    /// </summary>
    internal class FeatureAssessmentItem
    {
        [System.Text.Json.Serialization.JsonPropertyName("moduleName")]
        public string ModuleName { get; set; } = string.Empty;
        
        [System.Text.Json.Serialization.JsonPropertyName("actualStatus")]
        public string ActualStatus { get; set; } = string.Empty;
        
        [System.Text.Json.Serialization.JsonPropertyName("missingElements")]
        public List<string>? MissingElements { get; set; }
        
        [System.Text.Json.Serialization.JsonPropertyName("excludedElements")]
        public List<string>? ExcludedElements { get; set; }
        
        [System.Text.Json.Serialization.JsonPropertyName("reason")]
        public string? Reason { get; set; }
    }
}
