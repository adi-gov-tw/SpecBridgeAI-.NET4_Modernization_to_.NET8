using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📋 專案元數據模型
    /// 
    /// 功能概述：
    /// - 定義專案的基本元數據信息
    /// - 包含專案名稱、版本、描述等
    /// - 支援專案信息管理
    /// 
    /// 使用場景：
    /// - 專案信息展示
    /// - 專案管理
    /// - 元數據查詢
    /// 
    /// 特色功能：
    /// - 完整的專案信息
    /// - 版本管理
    /// - 描述信息
    /// </summary>
    public class ProjectMetadata
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public string TargetFramework { get; set; } = "";
        public List<PackageReference> PackageReferences { get; set; } = new List<PackageReference>();
        public string ProjectType { get; set; } = "";
    }
}
