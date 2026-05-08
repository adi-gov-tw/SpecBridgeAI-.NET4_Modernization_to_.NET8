using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🌐 前端檔案節點模型
    /// 
    /// 功能概述：
    /// - 定義前端檔案的特殊信息
    /// - 包含檔案類型、用途、前端特定屬性
    /// - 支援前端檔案管理
    /// 
    /// 使用場景：
    /// - 前端檔案展示
    /// - 前端檔案管理
    /// - 前端開發支援
    /// 
    /// 特色功能：
    /// - 前端檔案類型識別
    /// - 檔案用途標記
    /// - 前端特定屬性
    /// </summary>
    public class FrontendFileNode
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = ""; // "file" or "directory"
        public List<FrontendFileNode> Children { get; set; } = new List<FrontendFileNode>();
    }
}
