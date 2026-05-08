namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🎫 令牌計算請求模型
    /// 
    /// 功能概述：
    /// - 定義令牌計算請求的資料結構
    /// - 包含檔案 ID 和計算參數
    /// - 支援 LLM 令牌數量計算
    /// 
    /// 使用場景：
    /// - 檔案內容令牌計算
    /// - LLM 成本估算
    /// - 檔案分塊處理
    /// 
    /// 特色功能：
    /// - 檔案 ID 識別
    /// - 令牌計算參數
    /// - 成本控制支援
    /// </summary>
    public class TokenCountRequest
    {
        public string Text { get; set; } = string.Empty;
    }
}