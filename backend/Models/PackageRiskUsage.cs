namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// ⚠️ 套件風險使用模型
    /// 
    /// 功能概述：
    /// - 定義套件的風險使用情況
    /// - 包含風險等級、使用方式等
    /// - 支援套件風險評估和管理
    /// 
    /// 使用場景：
    /// - 套件風險評估
    /// - 安全性分析
    /// - 風險管理
    /// 
    /// 特色功能：
    /// - 風險等級分類
    /// - 使用方式分析
    /// - 風險管理支援
    /// </summary>
    public class PackageRiskUsage
    {
        public string PackageName { get; set; } = "";
        public string CurrentVersion { get; set; } = "";
        public string LatestVersion { get; set; } = "";
        public string UpgradeRisk { get; set; } = ""; // Low/Medium/High
        public List<string> UsedInFiles { get; set; } = new();
    }

}
