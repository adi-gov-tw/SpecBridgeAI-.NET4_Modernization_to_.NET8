/**
 * .NET 8 轉換專案測試驗證系統 - 資料模型
 * 
 * 功能概述：
 * - 定義測試驗證系統的所有資料結構
 * - 包含測試結果、錯誤資訊、AI 修復建議等模型
 * - 支援 4 階段測試流程（靜態分析、依賴檢查、編譯測試、運行時測試）
 */

using System.ComponentModel.DataAnnotations;

namespace CodeUpdateAI.Models
{
    /// <summary>
    /// 測試驗證作業狀態
    /// </summary>
    public enum TestStatus
    {
        Pending = 0,        // 等待中
        Testing = 1,        // 測試中
        Completed = 2,      // 已完成
        Failed = 3,         // 測試失敗
        Cancelled = 4       // 已取消
    }

    /// <summary>
    /// 測試階段
    /// </summary>
    public enum TestStage
    {
        StaticAnalysis = 1,     // 靜態分析
        DependencyCheck = 2,    // 依賴檢查
        Compilation = 3,        // 編譯測試
        RuntimeTest = 4         // 運行時測試
    }

    /// <summary>
    /// 錯誤嚴重程度
    /// </summary>
    public enum ErrorSeverity
    {
        Critical = 0,   // 嚴重（阻斷）
        High = 1,       // 高（重要）
        Medium = 2,     // 中等
        Low = 3,        // 低（輕微）
        Info = 4        // 資訊
    }

    /// <summary>
    /// 測試驗證作業模型
    /// </summary>
    public class TestValidationJob
    {
        public string JobId { get; set; } = string.Empty;
        public string FileId { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public TestStatus Status { get; set; }
        public TestStage CurrentStage { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string? ErrorMessage { get; set; }
        
        // 測試結果
        public StaticAnalysisResult? StaticAnalysis { get; set; }
        public DependencyCheckResult? DependencyCheck { get; set; }
        public CompilationResult? Compilation { get; set; }
        public RuntimeTestResult? RuntimeTest { get; set; }
    }

    /// <summary>
    /// 靜態分析結果
    /// </summary>
    public class StaticAnalysisResult
    {
        public bool Success { get; set; }
        public List<StaticAnalysisIssue> Issues { get; set; } = new();
        public ProjectStructureInfo ProjectStructure { get; set; } = new();
        public List<ApiCompatibilityIssue> ApiCompatibility { get; set; } = new();
    }

    /// <summary>
    /// 靜態分析問題
    /// </summary>
    public class StaticAnalysisIssue
    {
        public string File { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public ErrorSeverity Severity { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// 專案結構資訊
    /// </summary>
    public class ProjectStructureInfo
    {
        public bool HasCsprojFile { get; set; }
        public string TargetFramework { get; set; } = string.Empty;
        public List<string> SourceFiles { get; set; } = new();
        public List<string> ConfigurationFiles { get; set; } = new();
        public List<string> MissingFiles { get; set; } = new();
    }

    /// <summary>
    /// API 兼容性問題
    /// </summary>
    public class ApiCompatibilityIssue
    {
        public string File { get; set; } = string.Empty;
        public int Line { get; set; }
        public string ApiName { get; set; } = string.Empty;
        public string OriginalNamespace { get; set; } = string.Empty;
        public string NewNamespace { get; set; } = string.Empty;
        public string Alternative { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// 專案套件參考（避免與 .NET SDK 的 PackageReference 類型衝突）
    /// </summary>
    public class ProjectPackageReference
    {
        public string PackageName { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string TargetFramework { get; set; } = string.Empty;
    }

    /// <summary>
    /// 依賴檢查結果
    /// </summary>
    public class DependencyCheckResult
    {
        public bool Success { get; set; }
        public List<ProjectPackageReference> PackageReferences { get; set; } = new();
        public List<PackageCompatibilityIssue> CompatibilityIssues { get; set; } = new();
        public List<MissingPackage> MissingPackages { get; set; } = new();
        public List<OutdatedPackage> OutdatedPackages { get; set; } = new();
    }

    /// <summary>
    /// 套件相容性問題
    /// </summary>
    public class PackageCompatibilityIssue
    {
        public string PackageName { get; set; } = string.Empty;
        public string CurrentVersion { get; set; } = string.Empty;
        public string RequiredVersion { get; set; } = string.Empty;
        public ErrorSeverity Severity { get; set; }
        public string Issue { get; set; } = string.Empty;
        public string Solution { get; set; } = string.Empty;
    }

    /// <summary>
    /// 缺少的套件
    /// </summary>
    public class MissingPackage
    {
        public string PackageName { get; set; } = string.Empty;
        public string RequiredVersion { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string InstallCommand { get; set; } = string.Empty;
    }

    /// <summary>
    /// 過時的套件
    /// </summary>
    public class OutdatedPackage
    {
        public string PackageName { get; set; } = string.Empty;
        public string CurrentVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string UpdateCommand { get; set; } = string.Empty;
        public string ChangelogUrl { get; set; } = string.Empty;
    }

    /// <summary>
    /// 編譯測試結果
    /// </summary>
    public class CompilationResult
    {
        public bool Success { get; set; }
        public List<CompilationError> Errors { get; set; } = new();
        public List<CompilationWarning> Warnings { get; set; } = new();
        public int TotalErrorCount { get; set; }
        public int TotalWarningCount { get; set; }
        public TimeSpan CompilationTime { get; set; }
        public string BuildOutput { get; set; } = string.Empty;
    }

    /// <summary>
    /// 編譯錯誤
    /// </summary>
    public class CompilationError
    {
        public string File { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public string ErrorCode { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string CodeSnippet { get; set; } = string.Empty;
        public ErrorSeverity Severity { get; set; }
        public AIFixSuggestion? FixSuggestion { get; set; }
    }

    /// <summary>
    /// 編譯警告
    /// </summary>
    public class CompilationWarning
    {
        public string File { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public string WarningCode { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string CodeSnippet { get; set; } = string.Empty;
        public ErrorSeverity Severity { get; set; }
    }

    /// <summary>
    /// 運行時測試結果
    /// </summary>
    public class RuntimeTestResult
    {
        public bool Success { get; set; }
        public bool CanStart { get; set; }
        public List<RuntimeError> StartupErrors { get; set; } = new();
        public List<PortInfo> ListeningPorts { get; set; } = new();
        public HealthCheckResult? HealthCheck { get; set; }
        public TimeSpan StartupTime { get; set; }
        public string ConsoleOutput { get; set; } = string.Empty;
    }

    /// <summary>
    /// 運行時錯誤
    /// </summary>
    public class RuntimeError
    {
        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string StackTrace { get; set; } = string.Empty;
        public ErrorSeverity Severity { get; set; }
        public DateTime Timestamp { get; set; }
    }

    /// <summary>
    /// 端口資訊
    /// </summary>
    public class PortInfo
    {
        public int Port { get; set; }
        public string Protocol { get; set; } = string.Empty;
        public bool IsListening { get; set; }
        public string? ProcessName { get; set; }
    }

    /// <summary>
    /// 健康檢查結果
    /// </summary>
    public class HealthCheckResult
    {
        public bool IsHealthy { get; set; }
        public string Status { get; set; } = string.Empty;
        public Dictionary<string, object> Details { get; set; } = new();
        public TimeSpan ResponseTime { get; set; }
    }

    /// <summary>
    /// AI 修復建議
    /// </summary>
    public class AIFixSuggestion
    {
        public string Explanation { get; set; } = string.Empty;
        public List<string> Steps { get; set; } = new();
        public string FixedCode { get; set; } = string.Empty;
        public string OriginalCode { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty; // "簡單", "中等", "困難"
        public int EstimatedTimeMinutes { get; set; }
        public List<string> RelatedDocumentation { get; set; } = new();
        public string Confidence { get; set; } = string.Empty; // "高", "中", "低"
    }

    /// <summary>
    /// 測試進度更新
    /// </summary>
    public class TestProgressUpdate
    {
        public string JobId { get; set; } = string.Empty;
        public TestStage CurrentStage { get; set; }
        public int ProgressPercentage { get; set; }
        public string CurrentMessage { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }

    /// <summary>
    /// 上傳檔案請求
    /// </summary>
    public class UploadFileRequest
    {
        [Required]
        public string FileName { get; set; } = string.Empty;
        
        // 🔐 安全性：使用 nullable 類型防止 Under-Posting 攻擊
        // 如果不使用 nullable，攻擊者可以省略此欄位，系統會使用預設值 0
        [Required]
        public long? FileSize { get; set; }
        
        [Required]
        public string ContentType { get; set; } = string.Empty;
    }

    /// <summary>
    /// 開始測試請求
    /// </summary>
    public class StartTestRequest
    {
        [Required]
        public string FileId { get; set; } = string.Empty;
        
        public bool IncludeStaticAnalysis { get; set; } = true;
        public bool IncludeDependencyCheck { get; set; } = true;
        public bool IncludeCompilation { get; set; } = true;
        public bool IncludeRuntimeTest { get; set; } = true;
        public int RuntimeTestTimeoutSeconds { get; set; } = 30;
    }

    /// <summary>
    /// 測試結果摘要
    /// </summary>
    public class TestResultSummary
    {
        public string JobId { get; set; } = string.Empty;
        public TestStatus Status { get; set; }
        public int TotalIssues { get; set; }
        public int CriticalIssues { get; set; }
        public int HighIssues { get; set; }
        public int MediumIssues { get; set; }
        public int LowIssues { get; set; }
        public Dictionary<string, int> IssuesByStage { get; set; } = new();
        public List<string> TopIssues { get; set; } = new();
        public bool HasFixableIssues { get; set; }
        public string OverallGrade { get; set; } = string.Empty; // "A", "B", "C", "D", "F"
    }
}
