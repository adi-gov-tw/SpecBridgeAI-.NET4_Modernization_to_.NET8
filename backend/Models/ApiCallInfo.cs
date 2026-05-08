namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🌐 API 呼叫信息模型
    /// 
    /// 功能概述：
    /// - 定義 API 呼叫的基本信息
    /// - 包含端點、方法、參數等
    /// - 支援 API 呼叫追蹤和監控
    /// 
    /// 使用場景：
    /// - API 呼叫記錄
    /// - API 監控和分析
    /// - 除錯和問題追蹤
    /// 
    /// 特色功能：
    /// - API 端點信息
    /// - 呼叫參數記錄
    /// - 監控和追蹤支援
    /// </summary>
    public class ApiCallInfo
    {
        public string Type { get; set; } = string.Empty; // e.g., "Form", "Fetch", "Ajax", "TagHelper", "Button"
        public string Method { get; set; } = string.Empty; // e.g., "GET", "POST"
        public string Url { get; set; } = string.Empty;
        public int Line { get; set; }
        public string Source { get; set; } = string.Empty; // The code snippet that triggered the API call
    }
}
