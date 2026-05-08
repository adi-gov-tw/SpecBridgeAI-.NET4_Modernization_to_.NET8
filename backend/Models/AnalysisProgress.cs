namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📊 分析進度模型
    /// 
    /// 功能概述：
    /// - 追蹤專案分析的即時進度
    /// - 包含狀態更新和錯誤處理
    /// - 支援進度報告和監控
    /// 
    /// 使用場景：
    /// - 專案分析進度追蹤
    /// - SignalR 即時進度報告
    /// - 前端進度條顯示
    /// 
    /// 特色功能：
    /// - 即時進度更新
    /// - 狀態管理
    /// - 錯誤處理
    /// - 檔案處理追蹤
    /// </summary>
    public class AnalysisProgress
    {
        public string FileId { get; set; } = string.Empty;
        public int TotalFiles { get; set; }
        public int CompletedFiles { get; set; }
        public int FailedFiles { get; set; }
        public string CurrentFile { get; set; } = string.Empty;
        public string Status { get; set; } = "NotStarted"; // NotStarted, InProgress, Completed, Failed
        public double ProgressPercentage { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string? ErrorMessage { get; set; }
        
        // Token 使用量統計
        public int TotalInputTokens { get; set; } = 0;      // 總輸入 token 數
        public int TotalOutputTokens { get; set; } = 0;     // 總輸出 token 數
        public int TotalTokensUsed { get; set; } = 0;       // 總 token 使用量
        public int ApiCallCount { get; set; } = 0;          // API 調用次數
        
        // 計算進度百分比的輔助方法
        public void UpdateProgress()
        {
            ProgressPercentage = TotalFiles > 0 ? (double)CompletedFiles / TotalFiles * 100 : 0;
        }
        
        // 更新 token 統計的輔助方法
        public void AddTokenUsage(int inputTokens, int outputTokens)
        {
            TotalInputTokens += inputTokens;
            TotalOutputTokens += outputTokens;
            TotalTokensUsed += (inputTokens + outputTokens);
            ApiCallCount++;
        }
    }
}
