/**
 * .NET 8 轉換專案測試驗證服務介面
 * 
 * 功能概述：
 * - 定義測試驗證系統的核心服務介面
 * - 包含 4 階段測試流程的管理
 * - 提供測試結果和進度追蹤功能
 */

using CodeUpdateAI.Models;

namespace CodeUpdateAI.Interfaces.Service
{
    /// <summary>
    /// 專案測試驗證服務介面
    /// </summary>
    public interface IProjectTestService
    {
        /// <summary>
        /// 開始測試驗證作業
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <param name="request">測試設定</param>
        /// <returns>測試作業 ID</returns>
        Task<string> StartTestAsync(string fileId, StartTestRequest request);

        /// <summary>
        /// 獲取測試進度
        /// </summary>
        /// <param name="jobId">測試作業 ID</param>
        /// <returns>測試進度更新</returns>
        Task<TestProgressUpdate?> GetTestProgressAsync(string jobId);

        /// <summary>
        /// 獲取測試結果
        /// </summary>
        /// <param name="jobId">測試作業 ID</param>
        /// <returns>完整測試結果</returns>
        Task<TestValidationJob?> GetTestResultAsync(string jobId);

        /// <summary>
        /// 獲取測試結果摘要
        /// </summary>
        /// <param name="jobId">測試作業 ID</param>
        /// <returns>測試結果摘要</returns>
        Task<TestResultSummary?> GetTestSummaryAsync(string jobId);

        /// <summary>
        /// 取消測試作業
        /// </summary>
        /// <param name="jobId">測試作業 ID</param>
        /// <returns>是否成功取消</returns>
        Task<bool> CancelTestAsync(string jobId);

        /// <summary>
        /// 獲取測試歷史記錄
        /// </summary>
        /// <param name="page">頁碼</param>
        /// <param name="pageSize">每頁大小</param>
        /// <returns>分頁測試歷史記錄</returns>
        Task<PagedResult<TestValidationJob>> GetTestHistoryAsync(int page, int pageSize);

        /// <summary>
        /// 生成測試報告
        /// </summary>
        /// <param name="jobId">測試作業 ID</param>
        /// <param name="format">報告格式</param>
        /// <returns>報告檔案資料</returns>
        Task<byte[]?> GenerateTestReportAsync(string jobId, string format);

        /// <summary>
        /// 執行靜態分析
        /// </summary>
        /// <param name="projectPath">專案路徑</param>
        /// <returns>靜態分析結果</returns>
        Task<StaticAnalysisResult> PerformStaticAnalysisAsync(string projectPath);

        /// <summary>
        /// 執行依賴檢查
        /// </summary>
        /// <param name="projectPath">專案路徑</param>
        /// <returns>依賴檢查結果</returns>
        Task<DependencyCheckResult> PerformDependencyCheckAsync(string projectPath);

        /// <summary>
        /// 執行編譯測試
        /// </summary>
        /// <param name="projectPath">專案路徑</param>
        /// <returns>編譯測試結果</returns>
        Task<CompilationResult> PerformCompilationTestAsync(string projectPath);

        /// <summary>
        /// 執行運行時測試
        /// </summary>
        /// <param name="projectPath">專案路徑</param>
        /// <param name="timeoutSeconds">超時時間（秒）</param>
        /// <returns>運行時測試結果</returns>
        Task<RuntimeTestResult> PerformRuntimeTestAsync(string projectPath, int timeoutSeconds = 30);
    }

    /// <summary>
    /// AI 修復建議服務介面
    /// </summary>
    public interface IAIFixSuggestionService
    {
        /// <summary>
        /// 為編譯錯誤生成修復建議
        /// </summary>
        /// <param name="error">編譯錯誤</param>
        /// <returns>AI 修復建議</returns>
        Task<AIFixSuggestion> GenerateFixSuggestionAsync(CompilationError error);

        /// <summary>
        /// 為 API 兼容性問題生成修復建議
        /// </summary>
        /// <param name="issue">API 兼容性問題</param>
        /// <returns>AI 修復建議</returns>
        Task<AIFixSuggestion> GenerateApiFixSuggestionAsync(ApiCompatibilityIssue issue);

        /// <summary>
        /// 批量生成修復建議
        /// </summary>
        /// <param name="errors">錯誤列表</param>
        /// <returns>修復建議列表</returns>
        Task<List<AIFixSuggestion>> GenerateBatchFixSuggestionsAsync(List<CompilationError> errors);
    }

    /// <summary>
    /// 檔案儲存服務介面（擴展）
    /// </summary>
    public interface IFileStorageService
    {
        /// <summary>
        /// 儲存檔案
        /// </summary>
        /// <param name="file">檔案</param>
        /// <returns>檔案 ID</returns>
        Task<string> SaveFileAsync(IFormFile file);

        /// <summary>
        /// 獲取檔案資訊
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>檔案資訊</returns>
        Task<FileInfo?> GetFileInfoAsync(string fileId);

        /// <summary>
        /// 檢查檔案是否存在
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>檔案是否存在</returns>
        Task<bool> FileExistsAsync(string fileId);

        /// <summary>
        /// 獲取檔案路徑
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>檔案路徑</returns>
        Task<string?> GetFilePathAsync(string fileId);

        /// <summary>
        /// 取得解壓後的測試專案根目錄
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>專案根目錄路徑</returns>
        string GetTestProjectPath(string fileId);

        /// <summary>
        /// 刪除檔案
        /// </summary>
        /// <param name="fileId">檔案 ID</param>
        /// <returns>是否成功刪除</returns>
        Task<bool> DeleteFileAsync(string fileId);
    }

    /// <summary>
    /// 分頁結果
    /// </summary>
    public class PagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    }
}

