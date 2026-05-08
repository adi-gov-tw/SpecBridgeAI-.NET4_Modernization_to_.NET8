using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Services.StageOutputs
{
    /// <summary>
    /// 任務規劃輸出 - Stage 0 的結果
    /// 包含從原始程式碼分析出的功能模組和任務清單
    /// </summary>
    public class TaskPlan
    {
        /// <summary>
        /// 專案名稱
        /// </summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>
        /// 預設命名空間 (根命名空間)
        /// 例如: "ConvertedProject" 或 "MyApp"
        /// 用於生成所有 C# 檔案的命名空間
        /// </summary>
        public string DefaultNamespace { get; set; } = "ConvertedProject";

        /// <summary>
        /// 識別出的功能模組列表
        /// </summary>
        public List<TaskPlanModule> Modules { get; set; } = new();

        /// <summary>
        /// 詳細任務清單 - 為每個 Agent 分配的具體任務
        /// </summary>
        public List<AgentTask> Tasks { get; set; } = new();

        /// <summary>
        /// 模組摘要說明
        /// </summary>
        public string ModuleSummary { get; set; } = string.Empty;

        /// <summary>
        /// 整體任務概述
        /// </summary>
        public string OverallSummary { get; set; } = string.Empty;

        /// <summary>
        /// 錯誤代碼規範 - 從 feature-list 頁面設定的錯誤碼清單
        /// 例如: ["E001: 系統錯誤", "E002: 資料驗證失敗", "E003: 權限不足"]
        /// 用於生成 ErrorCodes.cs 常數類別和統一的錯誤處理
        /// </summary>
        public List<string> ErrorCodes { get; set; } = new();
    }

    /// <summary>
    /// 任務規劃模組 (TaskPlan 專用,避免與 Models.FunctionalModule 衝突)
    /// </summary>
    public class TaskPlanModule
    {
        /// <summary>
        /// 模組名稱 (例如: "電子簽到模組", "薪資查詢模組")
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// 模組描述
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// 相關的類別列表 (從 ClassSummary 分析得出)
        /// </summary>
        public List<string> RelatedClasses { get; set; } = new();

        /// <summary>
        /// 主要功能點
        /// </summary>
        public List<string> Features { get; set; } = new();

        /// <summary>
        /// 模組優先級 (1=最高, 5=最低)
        /// </summary>
        public int Priority { get; set; } = 3;

        /// <summary>
        /// 預估複雜度 (Low, Medium, High)
        /// </summary>
        public string Complexity { get; set; } = "Medium";

        /// <summary>
        /// 輸入欄位定義 (查詢條件、表單輸入欄位)
        /// 從中介 JSON 的 PageFunctions.UIElements 提取
        /// </summary>
        public List<FieldDefinition> InputFields { get; set; } = new();

        /// <summary>
        /// 輸出欄位定義 (表格顯示欄位、查詢結果欄位)
        /// 從中介 JSON 的 View HTML 或 DataDisplay 提取
        /// </summary>
        public List<FieldDefinition> OutputFields { get; set; } = new();

        /// <summary>
        /// UI 元件完整描述 (從 SystemFunction.UIDescription 取得)
        /// 包含每個 UI 元件的類型、名稱和用途說明
        /// </summary>
        public string? UIDescription { get; set; }

        /// <summary>
        /// 業務規則 (例如: 密碼規則、驗證規則、計算公式等)
        /// </summary>
        public List<string> BusinessRules { get; set; } = new();

        /// <summary>
        /// UI 提示訊息 (例如: 頁面頂部的提示文字、注意事項等)
        /// </summary>
        public List<string> UIHints { get; set; } = new();

        /// <summary>
        /// 🆕 是否為使用者手動新增的功能（非從程式碼分析得出）
        /// 手動新增的功能將由 LLM 基於文字描述生成全新程式碼
        /// </summary>
        public bool IsManuallyAdded { get; set; }
    }

    /// <summary>
    /// 欄位定義 - 用於描述輸入/輸出欄位的結構化資訊
    /// </summary>
    public class FieldDefinition
    {
        /// <summary>
        /// 欄位名稱 (英文屬性名稱,例如: "StartDate", "EmployeeName")
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// 顯示名稱 (中文或本地化名稱,例如: "開始日期", "員工姓名")
        /// </summary>
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>
        /// 資料類型 (例如: "string", "DateTime", "int", "decimal", "bool")
        /// </summary>
        public string DataType { get; set; } = "string";

        /// <summary>
        /// 是否必填
        /// </summary>
        public bool Required { get; set; } = false;

        /// <summary>
        /// 欄位說明 (額外的描述或用途說明)
        /// </summary>
        public string? Description { get; set; }
    }

    /// <summary>
    /// Agent 任務
    /// </summary>
    public class AgentTask
    {
        /// <summary>
        /// 任務編號
        /// </summary>
        public int TaskId { get; set; }

        /// <summary>
        /// 負責的 Agent 名稱 (例如: "ArchitectAgent", "DeveloperAgent")
        /// </summary>
        public string AgentName { get; set; } = string.Empty;

        /// <summary>
        /// 任務標題
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// 任務詳細描述
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// 相關的功能模組
        /// </summary>
        public List<string> RelatedModules { get; set; } = new();

        /// <summary>
        /// 依賴的前置任務 ID
        /// </summary>
        public List<int> Dependencies { get; set; } = new();

        /// <summary>
        /// 預期輸出
        /// </summary>
        public string ExpectedOutput { get; set; } = string.Empty;

        /// <summary>
        /// 任務優先級
        /// </summary>
        public int Priority { get; set; } = 3;
    }
}
