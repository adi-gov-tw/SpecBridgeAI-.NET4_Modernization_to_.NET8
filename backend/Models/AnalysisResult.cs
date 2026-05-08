namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📊 專案分析結果模型
    /// 
    /// 功能概述：
    /// - 封裝專案分析的完整結果
    /// - 整合多個檔案的分析結果
    /// - 提供專案結構和依賴信息
    /// 
    /// 使用場景：
    /// - 專案上傳後的分析結果
    /// - 代碼轉換前的分析階段
    /// - 專案結構和依賴分析
    /// 
    /// 特色功能：
    /// - 支援多檔案分析結果
    /// - 包含專案元數據
    /// - 分析進度追蹤
    /// - 錯誤處理和狀態管理
    /// </summary>
    public class AnalysisResult
    {
        /// <summary>
        /// 專案名稱
        /// </summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>
        /// 分析的檔案數量
        /// </summary>
        public int FilesAnalyzed { get; set; }

        /// <summary>
        /// 每個檔案的分析結果
        /// </summary>
        public List<FileAnalysisResult> FileResults { get; set; } = new();

        /// <summary>
        /// 已分析的檔案 (別名,用於向後相容)
        /// </summary>
        public List<FileAnalysisResult> AnalyzedFiles => FileResults;

        /// <summary>
        /// 功能模組 (從檔案分析中提取)
        /// </summary>
        public List<FunctionalModule> FunctionalModules { get; set; } = new();

        /// <summary>
        /// 分析日期
        /// </summary>
        public DateTime AnalysisDate { get; set; } = DateTime.Now;

        /// <summary>
        /// 專案總結
        /// </summary>
        public string? ProjectSummary { get; set; }

        /// <summary>
        /// 識別的模組
        /// </summary>
        public List<string>? IdentifiedModules { get; set; }

        /// <summary>
        /// 🆕 錯誤代碼清單 (從功能清單頁面收集)
        /// 用於 LLM 生成標準化的錯誤處理邏輯
        /// </summary>
        public List<string> ErrorCodes { get; set; } = new();
    }
}
