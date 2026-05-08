namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🔍 C# 分析結果模型
    /// 
    /// 功能概述：
    /// - 定義 C# 代碼分析的結果
    /// - 包含類別、方法、依賴關係等分析
    /// - 支援 C# 代碼品質評估
    /// 
    /// 使用場景：
    /// - C# 代碼分析
    /// - 代碼品質評估
    /// - 轉換前分析
    /// 
    /// 特色功能：
    /// - 類別結構分析
    /// - 方法分析
    /// - 依賴關係追蹤
    /// - 代碼品質指標
    /// </summary>
    public class CSharpAnalysisResult
    {
        public int LineCount { get; set; }
        public List<string> Classes { get; set; } = new List<string>();
        public double CommentRatio { get; set; }
        public string CodeSnippet { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
    }
}
