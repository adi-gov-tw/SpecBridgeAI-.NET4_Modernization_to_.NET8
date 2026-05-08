using System;
using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 資安掃描結果
    /// </summary>
    public class SecurityScanResult
    {
        /// <summary>
        /// 掃描是否成功完成
        /// </summary>
        public bool ScanCompleted { get; set; }

        /// <summary>
        /// 掃描時間戳
        /// </summary>
        public DateTime ScanTimestamp { get; set; } = DateTime.Now;

        /// <summary>
        /// 總共掃描的檔案數量
        /// </summary>
        public int TotalFilesScanned { get; set; }

        /// <summary>
        /// 發現的弱點總數
        /// </summary>
        public int TotalVulnerabilitiesFound { get; set; }

        /// <summary>
        /// 自動修正的弱點數量
        /// </summary>
        public int VulnerabilitiesFixed { get; set; }

        /// <summary>
        /// 無法自動修正的弱點數量
        /// </summary>
        public int VulnerabilitiesRemaining { get; set; }

        /// <summary>
        /// 弱點詳細列表
        /// </summary>
        public List<SecurityVulnerability> Vulnerabilities { get; set; } = new();

        /// <summary>
        /// 掃描摘要
        /// </summary>
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// 單一資安弱點
    /// </summary>
    public class SecurityVulnerability
    {
        /// <summary>
        /// 弱點 ID
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// 弱點類型
        /// </summary>
        public VulnerabilityType Type { get; set; }

        /// <summary>
        /// 嚴重程度 (Critical, High, Medium, Low, Info)
        /// </summary>
        public SeverityLevel Severity { get; set; }

        /// <summary>
        /// 弱點名稱
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// 弱點描述
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// 檔案路徑
        /// </summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>
        /// 行號
        /// </summary>
        public int LineNumber { get; set; }

        /// <summary>
        /// 問題程式碼片段
        /// </summary>
        public string CodeSnippet { get; set; } = string.Empty;

        /// <summary>
        /// 是否已自動修正
        /// </summary>
        public bool IsFixed { get; set; }

        /// <summary>
        /// 修正後的程式碼片段（若已修正）
        /// </summary>
        public string? FixedCodeSnippet { get; set; }

        /// <summary>
        /// 修正建議（若無法自動修正）
        /// </summary>
        public string? Recommendation { get; set; }

        /// <summary>
        /// CWE ID（通用弱點枚舉）
        /// </summary>
        public string? CweId { get; set; }

        /// <summary>
        /// OWASP 分類
        /// </summary>
        public string? OwaspCategory { get; set; }
    }

    /// <summary>
    /// 弱點類型
    /// </summary>
    public enum VulnerabilityType
    {
        /// <summary>SQL 注入</summary>
        SqlInjection,
        /// <summary>跨站腳本攻擊</summary>
        XSS,
        /// <summary>路徑遍歷</summary>
        PathTraversal,
        /// <summary>硬編碼密碼/密鑰</summary>
        HardcodedSecrets,
        /// <summary>不安全的加密</summary>
        InsecureCryptography,
        /// <summary>敏感資料洩漏</summary>
        SensitiveDataExposure,
        /// <summary>不安全的反序列化</summary>
        InsecureDeserialization,
        /// <summary>CSRF 攻擊</summary>
        CSRF,
        /// <summary>開放重定向</summary>
        OpenRedirect,
        /// <summary>不安全的隨機數</summary>
        InsecureRandom,
        /// <summary>日誌注入</summary>
        LogInjection,
        /// <summary>命令注入</summary>
        CommandInjection,
        /// <summary>XML 外部實體注入</summary>
        XXE,
        /// <summary>HTTP 響應分割</summary>
        HttpResponseSplitting,
        /// <summary>其他</summary>
        Other
    }

    /// <summary>
    /// 嚴重程度
    /// </summary>
    public enum SeverityLevel
    {
        /// <summary>資訊</summary>
        Info = 0,
        /// <summary>低風險</summary>
        Low = 1,
        /// <summary>中風險</summary>
        Medium = 2,
        /// <summary>高風險</summary>
        High = 3,
        /// <summary>嚴重</summary>
        Critical = 4
    }
}
