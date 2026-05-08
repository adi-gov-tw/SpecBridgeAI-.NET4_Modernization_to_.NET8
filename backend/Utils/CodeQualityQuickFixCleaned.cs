using System.Text.Json;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAIBackEnd.Interfaces.Service;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Utils
{
    /// <summary>
    /// 程式碼品質快速修復工具 - 基於 Prompt 的輕量級解決方案
    /// 這個工具專門解決轉碼後的常見品質問題，比複雜的驗證系統更實用
    /// </summary>
    public static class CodeQualityQuickFix
    {
        /// <summary>
        /// 對轉換後的檔案進行快速品質檢查和修復
        /// </summary>
        public static async Task<ConvertedFile> ApplyQuickQualityFixAsync(
            this ConvertedFile file, 
            IOpenAiService openAiService,
            PromptLoaderService promptLoader,
            ILogger? logger = null)
        {
            try
            {
                logger?.LogInformation("🔍 開始品質檢查: {FilePath}", file.OriginalPath);

                // 載入快速修復 Prompt
                var promptTemplate = await promptLoader.LoadPromptAsync("QuickQualityFixPrompt");
                
                // 格式化 Prompt
                var prompt = string.Format(promptTemplate, 
                    file.OriginalPath,
                    Path.GetExtension(file.OriginalPath),
                    file.ConvertedContent);

                // 呼叫 AI 進行快速檢查和修復
                var response = await openAiService.GetAnalysisAsync(
                    new List<string> { prompt }, 
                    "./gpt-oss-120b"
                );

                // 解析回應並更新檔案
                var fixResult = ParseQuickFixResponse(response, file, logger);
                
                if (fixResult.Success && !string.IsNullOrEmpty(fixResult.FixedCode))
                {
                    file.ConvertedContent = fixResult.FixedCode;
                    logger?.LogInformation("✅ 品質檢查完成: {FilePath}, 修復問題: {Count}",
                        file.OriginalPath, fixResult.FixedIssues.Count);
                }

                return file;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "⚠️ 品質檢查失敗，使用原始內容: {FilePath}", file.OriginalPath);
                return file; // 失敗時返回原始檔案，不影響主流程
            }
        }

        /// <summary>
        /// 對所有檔案批次應用品質檢查（限制併發避免 API 限制）
        /// </summary>
        public static async Task<List<ConvertedFile>> ApplyBatchQualityFixAsync(
            this List<ConvertedFile> files,
            IOpenAiService openAiService,
            PromptLoaderService promptLoader,
            ILogger? logger = null,
            int maxConcurrency = 3)
        {
            logger?.LogInformation("🔄 開始批次品質檢查，共 {FileCount} 個檔案", files.Count);

            var semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);
            var tasks = files.Select(async file =>
            {
                await semaphore.WaitAsync();
                try
                {
                    return await file.ApplyQuickQualityFixAsync(openAiService, promptLoader, logger);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            var results = await Task.WhenAll(tasks);
            logger?.LogInformation("✅ 批次品質檢查完成");
            
            return results.ToList();
        }

        /// <summary>
        /// 解析 AI 回應的快速修復結果
        /// </summary>
        private static QuickFixResult ParseQuickFixResponse(string response, ConvertedFile originalFile, ILogger? logger)
        {
            try
            {
                // 尋找 JSON 回應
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

                    var parsed = JsonSerializer.Deserialize<QuickFixResponse>(jsonContent, options);
                    
                    if (parsed != null)
                    {
                        return new QuickFixResult
                        {
                            Success = true,
                            HasIssues = parsed.HasIssues,
                            FixedCode = parsed.FinalCode ?? originalFile.ConvertedContent,
                            FixedIssues = parsed.FixedIssues ?? new List<string>()
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "⚠️ 解析品質檢查回應失敗，使用原始內容");
            }

            // 解析失敗時返回原始內容
            return new QuickFixResult
            {
                Success = true,
                HasIssues = false,
                FixedCode = originalFile.ConvertedContent,
                FixedIssues = new List<string>()
            };
        }
    }

    #region 資料模型

    public class QuickFixResult
    {
        public bool Success { get; set; } = true;
        public bool HasIssues { get; set; } = false;
        public string FixedCode { get; set; } = "";
        public List<string> FixedIssues { get; set; } = new();
    }

    // AI 回應的資料結構
    internal class QuickFixResponse
    {
        public bool HasIssues { get; set; }
        public List<string>? FixedIssues { get; set; }
        public string? FinalCode { get; set; }
    }

    #endregion
}