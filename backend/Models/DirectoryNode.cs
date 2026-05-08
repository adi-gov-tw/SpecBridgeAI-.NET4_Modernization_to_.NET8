using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📁 目錄節點模型
    /// 
    /// 功能概述：
    /// - 定義目錄樹結構的節點
    /// - 包含目錄名稱、子目錄和檔案
    /// - 支援檔案系統結構表示
    /// 
    /// 使用場景：
    /// - 檔案系統結構展示
    /// - 目錄樹生成
    /// - 檔案導航
    /// 
    /// 特色功能：
    /// - 階層式結構
    /// - 子目錄和檔案管理
    /// - 檔案系統抽象
    /// </summary>
    public class DirectoryNode
    {
        public string Name { get; set; } = "";
        
        /// <summary>
        /// 🔐 安全性：完整路徑僅供後端內部使用，不序列化到前端以防止系統資訊洩漏
        /// </summary>
        [JsonIgnore]
        public string FullPath { get; set; } = "";
        
        public List<DirectoryNode> SubDirectories { get; set; } = new();
        public List<FileNode> Files { get; set; } = new();
    }
}
