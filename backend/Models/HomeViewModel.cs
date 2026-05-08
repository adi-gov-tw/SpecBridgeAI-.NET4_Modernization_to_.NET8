namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🏠 首頁視圖模型
    /// 
    /// 功能概述：
    /// - 定義首頁顯示的資料結構
    /// - 包含系統基本信息和狀態
    /// - 支援首頁功能展示
    /// 
    /// 使用場景：
    /// - 首頁資料綁定
    /// - 系統狀態顯示
    /// - 用戶歡迎信息
    /// 
    /// 特色功能：
    /// - 簡潔的首頁資料結構
    /// - 系統信息展示
    /// - 用戶體驗優化
    /// </summary>
    public class HomeViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string WelcomeMessage { get; set; } = string.Empty;
    }
}
