namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📊 任務狀態枚舉
    /// 
    /// 功能概述：
    /// - 定義報告任務的狀態類型
    /// - 支援任務生命週期管理
    /// 
    /// 狀態類型：
    /// - Pending: 等待中
    /// - Processing: 處理中
    /// - Completed: 已完成
    /// - Failed: 失敗
    /// </summary>
    public enum JobStatus
    {
        Pending,
        Processing,
        Completed,
        Failed
    }

    /// <summary>
    /// 📄 文件類型枚舉
    /// 
    /// 功能概述：
    /// - 定義可生成的文件類型
    /// - 支援多種報告格式
    /// 
    /// 文件類型：
    /// - SystemArchitecture: 系統架構文件
    /// - ModuleList: 模組清單
    /// </summary>
    public enum DocumentType
    {
        SystemArchitecture,
        ModuleList
    }

    /// <summary>
    /// 📋 報告任務模型
    /// 
    /// 功能概述：
    /// - 定義報告生成任務的資料結構
    /// - 包含任務狀態、進度和結果
    /// - 支援背景任務管理
    /// 
    /// 使用場景：
    /// - 文件生成任務管理
    /// - 背景任務追蹤
    /// - 報告狀態查詢
    /// 
    /// 特色功能：
    /// - 任務狀態管理
    /// - 進度追蹤
    /// - 錯誤處理
    /// - 結果存儲
    /// </summary>
    public class ReportJob
    {
        public string JobId { get; set; } = Guid.NewGuid().ToString();
        public string? FileId { get; set; }  // 關聯的檔案 ID
        public JobStatus Status { get; set; } = JobStatus.Pending;
        public DocumentType DocumentType { get; set; } = DocumentType.SystemArchitecture;
        public string? ResultFilePath { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public string? ErrorMessage { get; set; }
    }
}
