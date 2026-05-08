using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 迭代報告 - 整合所有驗證結果供 LLM 修正使用
    /// </summary>
    public class IterationReport
    {
        /// <summary>
        /// 報告生成時間
        /// </summary>
        [JsonPropertyName("generatedAt")]
        public DateTime GeneratedAt { get; set; } = DateTime.Now;

        /// <summary>
        /// 轉換 ID
        /// </summary>
        [JsonPropertyName("conversionId")]
        public string ConversionId { get; set; } = string.Empty;

        /// <summary>
        /// 🆕 當前迭代次數（1-based）
        /// </summary>
        [JsonPropertyName("iterationNumber")]
        public int IterationNumber { get; set; } = 1;

        /// <summary>
        /// 資安掃描結果
        /// </summary>
        [JsonPropertyName("securityScanResult")]
        public SecurityScanResult? SecurityScanResult { get; set; }

        /// <summary>
        /// 🆕 過濾後的資安弱點（根據迭代次數排除低風險問題）
        /// </summary>
        [JsonPropertyName("filteredVulnerabilities")]
        public List<SecurityVulnerability>? FilteredVulnerabilities { get; set; }

        /// <summary>
        /// 🆕 被排除的資安弱點數量
        /// </summary>
        [JsonPropertyName("excludedVulnerabilitiesCount")]
        public int ExcludedVulnerabilitiesCount { get; set; }

        /// <summary>
        /// 🆕 排除原因說明
        /// </summary>
        [JsonPropertyName("exclusionReason")]
        public string? ExclusionReason { get; set; }

        /// <summary>
        /// 功能驗證結果
        /// </summary>
        [JsonPropertyName("featureValidationResult")]
        public FeatureValidationResult? FeatureValidationResult { get; set; }

        /// <summary>
        /// 建置錯誤列表
        /// </summary>
        [JsonPropertyName("buildErrors")]
        public List<BuildError> BuildErrors { get; set; } = new();

        /// <summary>
        /// 整體摘要
        /// </summary>
        [JsonPropertyName("overallSummary")]
        public string OverallSummary { get; set; } = string.Empty;

        /// <summary>
        /// 是否需要迭代修正 - 可讀寫以支援 JSON 反序列化
        /// </summary>
        [JsonPropertyName("requiresIteration")]
        public bool RequiresIteration { get; set; }

        /// <summary>
        /// 迭代優先級 - 使用字串以支援 JSON 反序列化
        /// </summary>
        [JsonPropertyName("priority")]
        public string PriorityString { get; set; } = "None";

        /// <summary>
        /// 迭代優先級 (計算屬性)
        /// </summary>
        [JsonIgnore]
        public IterationPriority Priority
        {
            get
            {
                if (Enum.TryParse<IterationPriority>(PriorityString, true, out var priority))
                    return priority;
                if (BuildErrors.Count > 0) return IterationPriority.Critical;
                if (SecurityScanResult?.Vulnerabilities.Any(v => v.Severity >= SeverityLevel.High && !v.IsFixed) == true)
                    return IterationPriority.Critical;
                if (FeatureValidationResult?.MissingFeatures > 0) return IterationPriority.High;
                if (SecurityScanResult?.VulnerabilitiesRemaining > 0) return IterationPriority.Medium;
                if (FeatureValidationResult?.PartiallyImplementedFeatures > 0) return IterationPriority.Low;
                return IterationPriority.None;
            }
        }
    }

    /// <summary>
    /// 建置錯誤
    /// </summary>
    public class BuildError
    {
        /// <summary>
        /// 錯誤代碼
        /// </summary>
        public string ErrorCode { get; set; } = string.Empty;

        /// <summary>
        /// 錯誤訊息
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// 檔案路徑
        /// </summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>
        /// 行號
        /// </summary>
        public int LineNumber { get; set; }

        /// <summary>
        /// 列號
        /// </summary>
        public int ColumnNumber { get; set; }

        /// <summary>
        /// 嚴重程度
        /// </summary>
        public string Severity { get; set; } = "error";
    }

    /// <summary>
    /// 迭代優先級
    /// </summary>
    public enum IterationPriority
    {
        /// <summary>無需迭代</summary>
        None = 0,
        /// <summary>低優先級</summary>
        Low = 1,
        /// <summary>中優先級</summary>
        Medium = 2,
        /// <summary>高優先級</summary>
        High = 3,
        /// <summary>緊急</summary>
        Critical = 4
    }

    /// <summary>
    /// 迭代請求（擴展）
    /// </summary>
    public class IterationRequest
    {
        /// <summary>
        /// 轉換 ID
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("conversionId")]
        public string ConversionId { get; set; } = string.Empty;

        /// <summary>
        /// 整合報告
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("report")]
        public IterationReport? Report { get; set; }

        /// <summary>
        /// 使用者自訂訊息
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("userMessage")]
        public string? UserMessage { get; set; }

        /// <summary>
        /// 只修正資安問題
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("fixSecurityOnly")]
        public bool FixSecurityOnly { get; set; }

        /// <summary>
        /// 只修正功能缺失
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("fixFeaturesOnly")]
        public bool FixFeaturesOnly { get; set; }

        /// <summary>
        /// 只修正建置錯誤
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("fixBuildErrorsOnly")]
        public bool FixBuildErrorsOnly { get; set; }

        /// <summary>
        /// 🆕 當前迭代次數（1-based）
        /// 用於決定資安問題過濾策略：
        /// - 第 1 次迭代：排除極低風險（Info）
        /// - 第 2 次迭代：排除低風險（Low）
        /// - 第 3 次及之後：不排除任何風險
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("iterationNumber")]
        public int IterationNumber { get; set; } = 1;
    }
}
