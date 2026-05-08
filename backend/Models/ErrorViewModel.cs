namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// ❌ 錯誤視圖模型
    /// 
    /// 功能概述：
    /// - 定義錯誤頁面的資料結構
    /// - 包含錯誤信息和請求 ID
    /// - 支援錯誤追蹤和除錯
    /// 
    /// 使用場景：
    /// - 錯誤頁面顯示
    /// - 錯誤日誌記錄
    /// - 除錯和問題追蹤
    /// 
    /// 特色功能：
    /// - 請求 ID 追蹤
    /// - 錯誤信息顯示
    /// - 開發環境除錯支援
    /// </summary>
    public class ErrorViewModel
    {
        public int StatusCode { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
