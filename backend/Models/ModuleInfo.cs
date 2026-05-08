namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📦 模組信息模型
    /// 
    /// 功能概述：
    /// - 定義系統模組的基本信息
    /// - 包含模組名稱、描述、功能
    /// - 支援模組化架構管理
    /// 
    /// 使用場景：
    /// - 模組信息展示
    /// - 模組管理
    /// - 架構分析
    /// 
    /// 特色功能：
    /// - 模組基本信息
    /// - 功能描述
    /// - 模組化支援
    /// </summary>
    public class ModuleInfo
    {
        public string Name { get; set; } = default!;
        public string? ClassSummary { get; set; }
        public string? ArchitecturalRole { get; set; }
        public string Type { get; set; } = default!;
        public string? FilePath { get; set; }
    }
}
