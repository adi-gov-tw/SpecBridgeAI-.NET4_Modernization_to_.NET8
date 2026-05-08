using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📄 檔案節點模型
    /// 
    /// 功能概述：
    /// - 定義檔案的基本信息
    /// - 包含檔案名稱、路徑、大小
    /// - 支援檔案信息管理
    /// 
    /// 使用場景：
    /// - 檔案列表展示
    /// - 檔案信息查詢
    /// - 檔案管理
    /// 
    /// 特色功能：
    /// - 檔案基本信息
    /// - 路徑管理
    /// - 大小信息
    /// </summary>
    public class FileNode
    {
        public string Name { get; set; } = "";
        
        /// <summary>
        /// 🔐 安全性：完整路徑僅供後端內部使用，不序列化到前端以防止系統資訊洩漏
        /// </summary>
        [JsonIgnore]
        public string FullPath { get; set; } = "";
    }
}
