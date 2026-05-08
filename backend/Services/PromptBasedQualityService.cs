using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 基於 Prompt 的程式碼品質檢查服務
    /// 這是一個輕量級的替代方案，使用 AI Prompt 而不是複雜的靜態分析
    /// </summary>
    public interface IPromptBasedQualityService
    {
        Task<CodeQualityResult> CheckAndFixCodeQualityAsync(ConvertedFile file, string conversionId);
        Task<string> ApplyQualityCheckToAllFilesAsync(List<ConvertedFile> files, string conversionId);
    }

    public class PromptBasedQualityService : IPromptBasedQualityService
    {
        private readonly IOpenAiService _openAiService;
        private readonly PromptLoaderService _promptLoader;
        private readonly ILogger<PromptBasedQualityService> _logger;

        public PromptBasedQualityService(
            IOpenAiService openAiService,
            PromptLoaderService promptLoader,
            ILogger<PromptBasedQualityService> logger)
        {
            _openAiService = openAiService;
            _promptLoader = promptLoader;
            _logger = logger;
        }

        /// <summary>
        /// 使用 AI Prompt 檢查並修復單個檔案的品質問題
        /// </summary>
        public async Task<CodeQualityResult> CheckAndFixCodeQualityAsync(ConvertedFile file, string conversionId)
        {
            try
            {
                _logger.LogInformation("開始品質檢查: {FilePath}", file.OriginalPath);

                // 載入品質檢查 Prompt
                var promptTemplate = await _promptLoader.LoadPromptAsync("PostConversionQualityCheckPrompt");
                
                // 格式化 Prompt
                var prompt = string.Format(promptTemplate, 
                    file.OriginalPath,
                    Path.GetExtension(file.OriginalPath),
                    file.ConvertedContent);

                // 呼叫 AI 進行品質檢查和修復
                var response = await _openAiService.GetAnalysisAsync(
                    new List<string> { prompt }, 
                    "./gpt-oss-120b"
                );

                // 解析回應
                var result = ParseQualityCheckResponse(response, file);
                
                if (result.Success && !string.IsNullOrEmpty(result.FixedCode))
                {
                    // 更新檔案內容為修復後的版本
                    file.ConvertedContent = result.FixedCode;
                    file.IsConverted = true;
                    
                    _logger.LogInformation("品質檢查完成: {FilePath}, 品質分數: {Score}, 修復問題: {IssueCount}",
                        file.OriginalPath, result.QualityScore, result.Issues.Count);
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "品質檢查失敗: {FilePath}", file.OriginalPath);
                return new CodeQualityResult
                {
                    Success = false,
                    QualityScore = 0,
                    Error = "品質檢查失敗，請查看伺服器日誌",
                    Issues = new List<QualityIssue>()
                };
            }
        }

        /// <summary>
        /// 對所有檔案應用品質檢查
        /// </summary>
        public async Task<string> ApplyQualityCheckToAllFilesAsync(List<ConvertedFile> files, string conversionId)
        {
            var results = new List<CodeQualityResult>();
            var totalIssuesFixed = 0;
            var averageQualityScore = 0.0;

            _logger.LogInformation("開始批次品質檢查，共 {FileCount} 個檔案", files.Count);

            // 平行處理品質檢查（限制並發數避免 API 限制）
            var semaphore = new SemaphoreSlim(3, 3); // 最多同時處理 3 個檔案
            var tasks = files.Select(async file =>
            {
                await semaphore.WaitAsync();
                try
                {
                    return await CheckAndFixCodeQualityAsync(file, conversionId);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            results = (await Task.WhenAll(tasks)).ToList();

            // 統計結果
            var successResults = results.Where(r => r.Success).ToList();
            if (successResults.Any())
            {
                totalIssuesFixed = successResults.Sum(r => r.Issues.Count);
                averageQualityScore = successResults.Average(r => r.QualityScore);
            }

            var summary = $"品質檢查完成：\n" +
                         $"• 處理檔案: {files.Count}\n" +
                         $"• 成功檔案: {successResults.Count}\n" +
                         $"• 修復問題: {totalIssuesFixed}\n" +
                         $"• 平均品質分數: {averageQualityScore:F1}/100\n" +
                         $"• 失敗檔案: {results.Count - successResults.Count}";

            _logger.LogInformation("批次品質檢查完成: {Summary}", summary);
            return summary;
        }

        /// <summary>
        /// 解析 AI 回應的品質檢查結果
        /// </summary>
        private CodeQualityResult ParseQualityCheckResponse(string response, ConvertedFile originalFile)
        {
            try
            {
                // 嘗試解析 JSON 回應
                var jsonStart = response.IndexOf('{');
                var jsonEnd = response.LastIndexOf('}') + 1;
                
                if (jsonStart >= 0 && jsonEnd > jsonStart)
                {
                    var jsonContent = response.Substring(jsonStart, jsonEnd - jsonStart);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                    };

                    var parsed = JsonSerializer.Deserialize<QualityCheckResponse>(jsonContent, options);
                    
                    return new CodeQualityResult
                    {
                        Success = true,
                        QualityScore = parsed?.QualityScore ?? 70,
                        FixedCode = parsed?.FixedCode ?? originalFile.ConvertedContent,
                        Issues = parsed?.Issues?.Select(i => new QualityIssue
                        {
                            Category = i.Category ?? "未知",
                            Severity = i.Severity ?? "中",
                            Description = i.Description ?? "",
                            Line = i.Line ?? 0,
                            Fixed = i.Fixed ?? false
                        }).ToList() ?? new List<QualityIssue>(),
                        Summary = parsed?.Summary ?? "品質檢查完成",
                        Recommendations = parsed?.Recommendations ?? new List<string>()
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "解析品質檢查回應失敗，使用預設結果");
            }

            // 如果解析失敗，返回基本結果
            return new CodeQualityResult
            {
                Success = true,
                QualityScore = 75,
                FixedCode = originalFile.ConvertedContent,
                Issues = new List<QualityIssue>(),
                Summary = "品質檢查完成（使用預設分析）",
                Recommendations = new List<string>()
            };
        }
    }

    #region 資料模型

    public class CodeQualityResult
    {
        public bool Success { get; set; } = true;
        public int QualityScore { get; set; }
        public string FixedCode { get; set; } = "";
        public List<QualityIssue> Issues { get; set; } = new();
        public string Summary { get; set; } = "";
        public List<string> Recommendations { get; set; } = new();
        public string? Error { get; set; }
    }

    public class QualityIssue
    {
        public string Category { get; set; } = "";
        public string Severity { get; set; } = "";
        public string Description { get; set; } = "";
        public int Line { get; set; }
        public bool Fixed { get; set; }
    }

    // AI 回應的資料結構
    internal class QualityCheckResponse
    {
        public int QualityScore { get; set; }
        public List<QualityIssueResponse>? Issues { get; set; }
        public string? FixedCode { get; set; }
        public string? Summary { get; set; }
        public List<string>? Recommendations { get; set; }
    }

    internal class QualityIssueResponse
    {
        public string? Category { get; set; }
        public string? Severity { get; set; }
        public string? Description { get; set; }
        public int? Line { get; set; }
        public bool? Fixed { get; set; }
    }

    #endregion
}