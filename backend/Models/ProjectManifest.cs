using System;
using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📋 專案清單模型
    /// 
    /// 功能概述：
    /// - 定義專案的基本清單信息
    /// - 包含專案名稱、版本、描述等
    /// - 支援專案信息管理
    /// 
    /// 使用場景：
    /// - 專案信息展示
    /// - 專案管理
    /// - 專案清單生成
    /// 
    /// 特色功能：
    /// - 專案基本信息
    /// - 版本管理
    /// - 描述信息
    /// </summary>
    public class ProjectManifest
    {
        public DateTime GeneratedAt { get; set; }
        public DirectoryNode DirectoryTree { get; set; } = new DirectoryNode();
        public List<ProjectMetadata> Projects { get; set; } = new List<ProjectMetadata>();
    }
}
