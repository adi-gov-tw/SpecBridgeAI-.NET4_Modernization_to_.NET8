using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🤖 Gemini 分析信息模型
    /// 
    /// 功能概述：
    /// - 定義 Gemini AI 分析的信息
    /// - 包含分析參數、結果等
    /// - 支援 Gemini AI 整合
    /// 
    /// 使用場景：
    /// - Gemini AI 分析
    /// - AI 分析結果
    /// - 智能分析功能
    /// 
    /// 特色功能：
    /// - AI 分析參數
    /// - 分析結果存儲
    /// - Gemini 整合支援
    /// </summary>
    public class GeminiAnalysisInfo
    {
        [JsonPropertyName("穩定性")]
        public string Stability { get; set; } = "";

        [JsonPropertyName("安全性")]
        public string Security { get; set; } = "";

        [JsonPropertyName("相容性風險")]
        public string CompatibilityRisk { get; set; } = "";
    }
}