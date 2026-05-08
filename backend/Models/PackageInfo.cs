
using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📦 套件信息模型
    /// 
    /// 功能概述：
    /// - 定義 NuGet 套件的基本信息
    /// - 包含版本、描述、依賴關係
    /// - 支援套件管理和分析
    /// 
    /// 使用場景：
    /// - 套件依賴分析
    /// - 版本兼容性檢查
    /// - 套件風險評估
    /// 
    /// 特色功能：
    /// - 完整的套件元數據
    /// - 版本信息管理
    /// - 依賴關係追蹤
    /// - 風險評估支援
    /// </summary>
    public class PackageInfo
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("installedVersion")]
        public string InstalledVersion { get; set; } = "";

        [JsonPropertyName("latestVersion")]
        public string LatestVersion { get; set; } = "";

        [JsonPropertyName("compatibility")]
        public string Compatibility { get; set; } = "unknown";

        [JsonPropertyName("usage")]
        public string Usage { get; set; } = "";

        [JsonPropertyName("action")]
        public string Action { get; set; } = "";

        [JsonPropertyName("source")]
        public string Source { get; set; } = "";

        
    }
}
