namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📁 檔案儲存設定模型
    /// 
    /// 功能概述：
    /// - 定義檔案儲存的基本配置
    /// - 包含基礎路徑設定
    /// - 支援檔案管理功能
    /// 
    /// 使用場景：
    /// - 檔案上傳和下載
    /// - 臨時檔案管理
    /// - 檔案路徑配置
    /// 
    /// 特色功能：
    /// - 配置化的檔案路徑
    /// - 支援相對和絕對路徑
    /// - 檔案管理標準化
    /// </summary>
    public class FileStorageSettings
    {
        public string BasePath { get; set; } = string.Empty;
    }
}
