using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🔄 從臨時目錄轉換請求模型
    /// 
    /// 功能概述：
    /// - 定義從臨時目錄進行轉換的請求
    /// - 包含臨時目錄路徑和轉換參數
    /// - 支援臨時檔案轉換
    /// 
    /// 使用場景：
    /// - 臨時檔案轉換
    /// - 批次轉換處理
    /// - 檔案清理和轉換
    /// 
    /// 特色功能：
    /// - 臨時目錄支援
    /// - 轉換參數配置
    /// - 檔案清理功能
    /// </summary>
    public class ConversionFromTempRequest
    {
        public string TempDirectory { get; set; } = string.Empty;
        public string TempFolderPath { get; set; } = string.Empty; // 新增
        public string UserMessage { get; set; } = string.Empty; // 新增
        public string OutputFormat { get; set; } = "Razor Pages";
        public bool IncludeTests { get; set; } = true;
        public bool PreserveComments { get; set; } = true;
        public bool ModernizeCode { get; set; } = true;
        public string? SaDocumentPath { get; set; }
        public IFormFile? SaDocument { get; set; } // 新增
        public string? IntermediateJsonPath { get; set; }
        public IFormFile? IntermediateJson { get; set; } // 新增
    }
}
