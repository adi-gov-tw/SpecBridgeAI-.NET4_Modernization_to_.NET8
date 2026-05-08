namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📋 轉換計劃模型
    /// 
    /// 功能概述：
    /// - 定義代碼轉換的完整計劃
    /// - 包含功能模組、依賴項、轉換策略
    /// - 支援複雜度評估和策略選擇
    /// 
    /// 使用場景：
    /// - 轉換前的計劃制定
    /// - 功能模組分析
    /// - 轉換策略選擇
    /// 
    /// 特色功能：
    /// - 支援多種轉換策略
    /// - 功能複雜度評估
    /// - 依賴項管理
    /// - 模組化轉換支援
    /// </summary>
    public class ConversionPlan
    {
        public string JobId { get; set; } = "";
        public string ProjectName { get; set; } = "";
        public string TargetFramework { get; set; } = "net8.0";
        public string OutputPath { get; set; } = "";
        public List<FunctionalModule> FunctionalModules { get; set; } = new();
        public List<string> RequiredDependencies { get; set; } = new();
        public ConversionStrategy ConversionStrategy { get; set; } = ConversionStrategy.Standard;
        public FunctionalComplexity EstimatedComplexity { get; set; } = FunctionalComplexity.Medium;
    }

    /// <summary>
    /// 🎯 轉換策略枚舉
    /// 
    /// 功能概述：
    /// - 定義可用的轉換策略類型
    /// - 支援不同的轉換方法選擇
    /// 
    /// 策略類型：
    /// - Standard: 標準轉換
    /// - FunctionalIncremental: 功能導向漸進式轉換
    /// </summary>
    public enum ConversionStrategy
    {
        Standard,                // 標準轉換
        FunctionalIncremental    // 功能導向漸進式
    }

    /// <summary>
    /// 📊 功能複雜度枚舉
    /// 
    /// 功能概述：
    /// - 定義功能模組的複雜度等級
    /// - 用於轉換優先級和資源分配
    /// 
    /// 複雜度等級：
    /// - Low: 低複雜度
    /// - Medium: 中等複雜度
    /// - High: 高複雜度
    /// </summary>
    public enum FunctionalComplexity
    {
        Low = 1,      // 低
        Medium = 2,   // 中
        High = 3      // 高
    }
}

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// ConversionJob 的擴充屬性 - 使用擴充方法方式
    /// </summary>
    public static class ConversionJobExtensions
    {
        /// <summary>
        /// 獲取中介分析資料
        /// </summary>
        public static string GetIntermediateAnalysisData(this ConversionJob job)
        {
            return job.IntermediateJsonContent ?? "{}";
        }

        /// <summary>
        /// 獲取輸出路徑
        /// </summary>
        public static string GetOutputPath(this ConversionJob job)
        {
            return job.WorkingDirectory ?? "";
        }

        /// <summary>
        /// 獲取專案名稱
        /// </summary>
        public static string GetProjectName(this ConversionJob job)
        {
            if (!string.IsNullOrWhiteSpace(job.WorkingDirectory))
            {
                return Path.GetFileNameWithoutExtension(job.WorkingDirectory);
            }
            return $"ConvertedProject_{DateTime.Now:yyyyMMdd}";
        }
    }
}
