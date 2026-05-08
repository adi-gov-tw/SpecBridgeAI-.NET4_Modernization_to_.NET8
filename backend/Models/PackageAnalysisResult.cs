using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📊 套件分析結果模型
    /// 
    /// 功能概述：
    /// - 定義套件分析的完整結果
    /// - 包含套件信息、風險評估、依賴關係
    /// - 支援套件安全性和相容性分析
    /// 
    /// 使用場景：
    /// - 套件安全性分析
    /// - 相容性檢查
    /// - 風險評估
    /// 
    /// 特色功能：
    /// - 套件信息分析
    /// - 風險評估
    /// - 依賴關係追蹤
    /// - 安全性檢查
    /// </summary>
    public class PackageAnalysisResult
    {
        [JsonPropertyName("packageName")]
        public string PackageName { get; set; } = "";

        [JsonPropertyName("analysis")]
        public string Analysis { get; set; } = "";

        [JsonPropertyName("compatibilityScore")]
        public int CompatibilityScore { get; set; }

        [JsonPropertyName("suggestedAction")]
        public string SuggestedAction { get; set; } = "";
    }
}