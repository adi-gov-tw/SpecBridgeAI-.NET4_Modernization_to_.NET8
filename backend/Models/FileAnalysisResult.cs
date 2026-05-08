using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📄 檔案分析結果模型
    /// 
    /// 功能概述：
    /// - 封裝單個檔案的詳細分析結果
    /// - 包含類別、方法、依賴關係等分析
    /// - 支援多種檔案類型的分析
    /// 
    /// 使用場景：
    /// - 代碼檔案分析結果
    /// - 轉換優先級評估
    /// - 品質分析報告
    /// 
    /// 特色功能：
    /// - 支援 C# 類別分析
    /// - 支援 Razor 頁面功能分析
    /// - 依賴關係追蹤
    /// - 轉換複雜度評估
    /// - 系統功能清單生成
    /// </summary>
    public class FileAnalysisResult
    {
        public required string FileName { get; set; }
        public string? FilePath { get; set; } // 🔧 新增：檔案路徑
        public string? FileType { get; set; } // 🔧 新增：檔案類型
        public string? Purpose { get; set; } // 🔧 新增：檔案用途
        public List<string>? Dependencies { get; set; } // 🔧 新增：依賴關係
        public string? ArchitecturalRole { get; set; }
        public string? ClassSummary { get; set; }
        public List<ClassDependency>? ClassDependencies { get; set; }
        public List<MethodDetail>? Methods { get; set; }
        public QualityAnalysis? QualityAnalysis { get; set; }
        public string? ErrorMessage { get; set; } // Added to store error messages
        
        // 新增：轉換相關屬性
        public string? Complexity { get; set; } = "Medium";
        public int ConversionPriority { get; set; } = 1;
        
        // 新增：支援 CSHTML 頁面功能分析
        public List<PageFunction>? PageFunctions { get; set; }
        public List<DataDisplay>? DataDisplay { get; set; }
        public List<NavigationElement>? NavigationElements { get; set; }
        
        // 新增：系統功能清單標記 - 專門用於產製最終功能清單
        public List<SystemFunction>? SystemFunctions { get; set; }
    }

    public class ClassDependency
    {
        public required string DependencyName { get; set; }
        public required string Usage { get; set; }
    }

    public class MethodDetail
    {
        public required string MethodSignature { get; set; }
        public required string Summary { get; set; }
        public List<ParameterDetail>? Parameters { get; set; }
        
        // 支持兩種命名方式，以兼容不同的 Prompt 輸出
        [JsonPropertyName("ReturnValue")]
        public ReturnValue? ReturnValue { get; set; }
        
        public List<string>? LogicSteps { get; set; }
        
        // 向後兼容：如果 JSON 中使用 Detail，也能正確反序列化
        [JsonIgnore]
        public ReturnValue? Detail 
        { 
            get => ReturnValue; 
            set => ReturnValue = value; 
        }
    }

    public class ParameterDetail
    {
        public required string Name { get; set; }
        public required string Type { get; set; }
        public required string Description { get; set; }

    }

    public class ReturnValue
    {

        public required string Type { get; set; }
        public required string Description { get; set; }

    }

    // 新增：頁面功能模型
    public class PageFunction
    {
        public required string FunctionName { get; set; }
        public required string Description { get; set; }
        public List<UIElement>? UIElements { get; set; }
        public List<string>? UserActions { get; set; }
    }

    public class UIElement
    {
        public required string ElementType { get; set; }
        public required string ElementName { get; set; }
        public required string Purpose { get; set; }
    }

    public class DataDisplay
    {
        public required string DataType { get; set; }
        public required string DisplayMethod { get; set; }
        public required string InteractionLevel { get; set; }
    }

    public class NavigationElement
    {
        public required string Type { get; set; }
        public required string Description { get; set; }
    }

    // 新增：系統功能標記 - 專門用於產製最終功能清單
    public class SystemFunction
    {
        public required string FunctionId { get; set; }           // 功能識別碼 (例如：AUTH_001, USER_001)
        public required string FunctionName { get; set; }         // 功能名稱 (例如：使用者登入, 員工資料管理)
        public required string Category { get; set; }             // 功能分類 (例如：身份驗證, 人事管理, 報表功能)
        public required string Description { get; set; }          // 功能描述
        public required string BusinessValue { get; set; }        // 業務價值說明
        public List<string>? UserRoles { get; set; }             // 適用使用者角色
        public List<string>? RelatedPages { get; set; }          // 相關頁面
        public string? Priority { get; set; }                    // 功能重要性 (高/中/低)
        public string? ComplexityLevel { get; set; }             // 複雜度 (簡單/中等/複雜)
        public string? Input { get; set; }                       // 輸入說明
        public string? Output { get; set; }                      // 輸出說明
        public string? UIDescription { get; set; }               // 🆕 前端UI元件描述 (從 PageFunctions.UIElements 整合)
        public string? FrontendUI { get; set; }                  // 🆕 前端UI元件描述
        public string? BackendLogic { get; set; }                // 🆕 後端系統功能說明
        public bool IsManuallyAdded { get; set; }                // 🆕 標記是否為使用者手動新增的功能（非從程式碼分析得出）
    }

    public class QualityAnalysis
    {

        public required string Readability { get; set; }
        public required string Maintainability { get; set; }
        public required string Security { get; set; }
        public required string BestPractices { get; set; }

    }
}
