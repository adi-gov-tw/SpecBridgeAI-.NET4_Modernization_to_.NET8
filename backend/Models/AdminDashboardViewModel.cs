namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🛡️ 管理員儀表板視圖模型
    /// 
    /// 功能概述：
    /// - 定義管理員儀表板的資料結構
    /// - 包含系統統計和管理信息
    /// - 支援管理員功能展示
    /// 
    /// 使用場景：
    /// - 管理員儀表板資料綁定
    /// - 系統統計顯示
    /// - 管理功能入口
    /// 
    /// 特色功能：
    /// - 系統統計信息
    /// - 管理功能快速訪問
    /// - 管理員專用介面
    /// </summary>
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveSessions { get; set; }
        public string SystemStatus { get; set; } = string.Empty;
    }
}
