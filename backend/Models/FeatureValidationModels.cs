using System;
using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 功能驗證結果
    /// </summary>
    public class FeatureValidationResult
    {
        /// <summary>
        /// 驗證是否成功完成
        /// </summary>
        public bool ValidationCompleted { get; set; }

        /// <summary>
        /// 驗證時間戳
        /// </summary>
        public DateTime ValidationTimestamp { get; set; } = DateTime.Now;

        /// <summary>
        /// 總功能數量
        /// </summary>
        public int TotalFeatures { get; set; }

        /// <summary>
        /// 已實作的功能數量
        /// </summary>
        public int ImplementedFeatures { get; set; }

        /// <summary>
        /// 部分實作的功能數量
        /// </summary>
        public int PartiallyImplementedFeatures { get; set; }

        /// <summary>
        /// 未實作的功能數量
        /// </summary>
        public int MissingFeatures { get; set; }

        /// <summary>
        /// 各功能驗證詳情
        /// </summary>
        public List<FeatureValidationItem> Features { get; set; } = new();

        /// <summary>
        /// 驗證摘要
        /// </summary>
        public string Summary { get; set; } = string.Empty;

        /// <summary>
        /// 整體實作率百分比
        /// </summary>
        public double ImplementationRate => TotalFeatures > 0 
            ? Math.Round((double)(ImplementedFeatures + PartiallyImplementedFeatures * 0.5) / TotalFeatures * 100, 2) 
            : 0;
    }

    /// <summary>
    /// 單一功能驗證項目
    /// </summary>
    public class FeatureValidationItem
    {
        /// <summary>
        /// 功能模組名稱
        /// </summary>
        public string ModuleName { get; set; } = string.Empty;

        /// <summary>
        /// 功能描述
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// 實作狀態
        /// </summary>
        public ImplementationStatus Status { get; set; }

        /// <summary>
        /// 相關的 Controller 檔案
        /// </summary>
        public List<string> Controllers { get; set; } = new();

        /// <summary>
        /// 相關的 Service 檔案
        /// </summary>
        public List<string> Services { get; set; } = new();

        /// <summary>
        /// 相關的 View 檔案
        /// </summary>
        public List<string> Views { get; set; } = new();

        /// <summary>
        /// 相關的 Model 檔案
        /// </summary>
        public List<string> Models { get; set; } = new();

        /// <summary>
        /// 預期的功能點 (舊版相容)
        /// </summary>
        public List<string> ExpectedFeatures { get; set; } = new();

        /// <summary>
        /// 已找到的功能點 (舊版相容)
        /// </summary>
        public List<string> FoundFeatures { get; set; } = new();

        /// <summary>
        /// 缺失的功能點 (舊版相容)
        /// </summary>
        public List<string> MissingFeaturePoints { get; set; } = new();

        /// <summary>
        /// 🆕 預期的 UI 元素 (前端顯示為主)
        /// 例如：["時間顯示", "員工編號", "員工姓名", "簽到方式"]
        /// </summary>
        public List<UIElementValidation> ExpectedUIElements { get; set; } = new();

        /// <summary>
        /// 🆕 已實作的 UI 元素數量
        /// </summary>
        public int ImplementedUIElementCount { get; set; }

        /// <summary>
        /// 🆕 總預期 UI 元素數量
        /// </summary>
        public int TotalUIElementCount { get; set; }

        /// <summary>
        /// 🆕 UI 元素實作率
        /// </summary>
        public double UIElementImplementationRate => TotalUIElementCount > 0
            ? Math.Round((double)ImplementedUIElementCount / TotalUIElementCount * 100, 1)
            : 0;

        /// <summary>
        /// 驗證備註
        /// </summary>
        public string Notes { get; set; } = string.Empty;

        /// <summary>
        /// 🆕 是否為使用者手動新增的功能（非從程式碼分析得出）
        /// 手動新增的功能可以讓 LLM 基於文字描述生成全新程式碼
        /// </summary>
        public bool IsManuallyAdded { get; set; }
    }

    /// <summary>
    /// 🆕 UI 元素驗證項目
    /// </summary>
    public class UIElementValidation
    {
        /// <summary>
        /// UI 元素名稱 (例如: "員工編號", "簽到時間")
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// UI 元素類型 (例如: "輸入欄位", "顯示欄位", "按鈕", "下拉選單")
        /// </summary>
        public string ElementType { get; set; } = string.Empty;

        /// <summary>
        /// 是否已在 View 中實作
        /// </summary>
        public bool IsImplemented { get; set; }

        /// <summary>
        /// 找到的位置 (例如: "Views/ElectronicSign/Index.cshtml")
        /// </summary>
        public string? FoundInFile { get; set; }

        /// <summary>
        /// 備註
        /// </summary>
        public string? Notes { get; set; }
    }

    /// <summary>
    /// 實作狀態
    /// </summary>
    public enum ImplementationStatus
    {
        /// <summary>未實作</summary>
        NotImplemented = 0,
        /// <summary>部分實作</summary>
        PartiallyImplemented = 1,
        /// <summary>已實作</summary>
        Implemented = 2
    }
}
