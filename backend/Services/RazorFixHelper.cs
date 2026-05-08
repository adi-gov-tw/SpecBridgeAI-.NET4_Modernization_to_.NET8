using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Razor 語法修復輔助工具
    /// 提供統一的修復邏輯供所有轉換路徑使用
    /// </summary>
    public static class RazorFixHelper
    {
        /// <summary>
        /// 對 Razor 檔案應用語法修復
        /// </summary>
        /// <param name="content">檔案內容</param>
        /// <param name="filePath">檔案路徑</param>
        /// <param name="validator">語法驗證器</param>
        /// <param name="logger">日誌記錄器</param>
        /// <returns>修復後的內容</returns>
        public static string ApplyRazorFixes(
            string content,
            string filePath,
            CodeSyntaxValidatorService validator,
            ILogger logger)
        {
            if (string.IsNullOrEmpty(content) || 
                !filePath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                return content;
            }

            var (isValid, fixedContent, errors) = validator.ValidateAndFixCshtml(content, filePath);

            if (!string.Equals(content, fixedContent, StringComparison.Ordinal))
            {
                logger.LogInformation(
                    "Applied Razor fixes to {File}: {Count} issues resolved", 
                    filePath, 
                    errors.Count
                );
            }

            if (!isValid && errors.Count > 0)
            {
                logger.LogWarning(
                    "Razor validation found unresolvable issues in {File}: {Issues}", 
                    filePath, 
                    string.Join("; ", errors)
                );
            }

            return fixedContent;
        }

        /// <summary>
        /// 對 Razor 檔案應用語法修復並追蹤到 ConversionJob
        /// </summary>
        /// <param name="content">檔案內容</param>
        /// <param name="filePath">檔案路徑</param>
        /// <param name="validator">語法驗證器</param>
        /// <param name="logger">日誌記錄器</param>
        /// <param name="job">轉換任務（可選，用於追蹤）</param>
        /// <returns>修復後的內容</returns>
        public static string ApplyRazorFixesWithTracking(
            string content,
            string filePath,
            CodeSyntaxValidatorService validator,
            ILogger logger,
            ConversionJob? job = null)
        {
            if (string.IsNullOrEmpty(content) || 
                !filePath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                return content;
            }

            var (isValid, fixedContent, errors) = validator.ValidateAndFixCshtml(content, filePath);

            if (!string.Equals(content, fixedContent, StringComparison.Ordinal))
            {
                logger.LogInformation(
                    "Applied Razor fixes to {File}: {Count} issues resolved", 
                    filePath, 
                    errors.Count
                );

                // 追蹤到 job（如果提供）
                if (job != null)
                {
                    if (!job.AutoFixedFiles.Contains(filePath))
                    {
                        job.AutoFixedFiles.Add(filePath);
                    }

                    if (errors.Count > 0)
                    {
                        job.RazorSyntaxWarnings[filePath] = errors;
                    }
                }
            }

            if (!isValid && errors.Count > 0)
            {
                logger.LogWarning(
                    "Razor validation found unresolvable issues in {File}: {Issues}", 
                    filePath, 
                    string.Join("; ", errors)
                );
            }

            return fixedContent;
        }

        /// <summary>
        /// 批量修復多個檔案
        /// </summary>
        /// <param name="files">檔案字典（路徑 -> 內容）</param>
        /// <param name="validator">語法驗證器</param>
        /// <param name="logger">日誌記錄器</param>
        /// <param name="job">轉換任務（可選）</param>
        /// <returns>修復後的檔案字典</returns>
        public static Dictionary<string, string> ApplyRazorFixesBatch(
            Dictionary<string, string> files,
            CodeSyntaxValidatorService validator,
            ILogger logger,
            ConversionJob? job = null)
        {
            var fixedFiles = new Dictionary<string, string>();
            var fixedCount = 0;

            foreach (var kvp in files)
            {
                var originalContent = kvp.Value;
                var fixedContent = ApplyRazorFixesWithTracking(
                    originalContent, 
                    kvp.Key, 
                    validator, 
                    logger, 
                    job
                );

                fixedFiles[kvp.Key] = fixedContent;

                if (fixedContent != originalContent)
                {
                    fixedCount++;
                }
            }

            if (fixedCount > 0)
            {
                logger.LogInformation(
                    "Batch Razor fixes completed: {FixedCount} files processed", 
                    fixedCount
                );
            }

            return fixedFiles;
        }

        /// <summary>
        /// 檢查檔案是否需要 Razor 修復
        /// </summary>
        /// <param name="content">檔案內容</param>
        /// <param name="filePath">檔案路徑</param>
        /// <returns>是否需要修復</returns>
        public static bool NeedsRazorFixing(string content, string filePath)
        {
            if (string.IsNullOrEmpty(content) || 
                !filePath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // 檢查常見的錯誤模式
            return content.Contains("model ") && !content.Contains("@model") ||
                   content.Contains("using ") && !content.Contains("@using") ||
                   content.Contains("addTagHelper ") && !content.Contains("@addTagHelper") ||
                   content.Contains("removeTagHelper ") && !content.Contains("@removeTagHelper") ||
                   content.Contains("inject ") && !content.Contains("@inject") ||
                   content.Contains("inherits ") && !content.Contains("@inherits") ||
                   content.Contains("functions ") && !content.Contains("@functions") ||
                   content.Contains("section ") && !content.Contains("@section");
        }

        /// <summary>
        /// 記錄修復摘要
        /// </summary>
        /// <param name="job">轉換任務</param>
        /// <param name="logger">日誌記錄器</param>
        public static void LogAutoFixSummary(ConversionJob job, ILogger logger)
        {
            if (job.AutoFixedFiles.Count == 0)
            {
                return;
            }

            logger.LogInformation(
                "=== Razor Auto-Fix Summary ===\n" +
                "Total files auto-fixed: {FixedCount}\n" +
                "Files: {Files}\n" +
                "Total issues resolved: {IssueCount}",
                job.AutoFixedFiles.Count,
                string.Join(", ", job.AutoFixedFiles),
                job.RazorSyntaxWarnings.Values.Sum(v => v.Count)
            );

            if (job.RazorSyntaxWarnings.Any())
            {
                logger.LogInformation("Files with warnings requiring manual review:");
                foreach (var kvp in job.RazorSyntaxWarnings)
                {
                    logger.LogInformation("  - {File}: {WarningCount} warnings", kvp.Key, kvp.Value.Count);
                }
            }
        }
    }
}
