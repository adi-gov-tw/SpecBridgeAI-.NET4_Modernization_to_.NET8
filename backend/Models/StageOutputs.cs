using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CodeUpdateAIBackEnd.Services.StageOutputs
{
    /// <summary>
    /// 🏗️ 階段 1: 系統架構師的輸出
    /// 
    /// 功能概述：
    /// - 定義系統的整體架構設計
    /// - 包含模組設計、路由配置、架構模式
    /// - 為後續階段提供架構基礎
    /// 
    /// 使用場景：
    /// - 多階段 AI Agent Pipeline 的第一階段
    /// - 系統架構分析和設計
    /// - 模組化開發指導
    /// 
    /// 特色功能：
    /// - 支援多種架構模式 (MVC, Clean Architecture 等)
    /// - 模組化設計支援
    /// - 靈活的路由配置
    /// - 環境配置管理
    /// </summary>
    public class ArchitectureDesign
    {
        public string ProjectName { get; set; } = string.Empty;
        public string OutputDirectory { get; set; } = string.Empty; // 🆕 輸出目錄
        public ArchitecturePattern Architecture { get; set; } = new();
        public List<ModuleDesign> Modules { get; set; } = new();
        public RoutingConfiguration Routing { get; set; } = new();
        public ConfigurationDesign Configuration { get; set; } = new();

        
        /// <summary>
        /// 🆕 功能清單 - 系統中所有功能的詳細描述
        /// 確保後續階段 (DeveloperAgent, TestEngineerAgent) 能正確理解和實作功能
        /// </summary>
        public List<FeatureItem> Features { get; set; } = new();

        /// <summary>
        /// 🚀 檔案清單規格 (File Manifest) - 規格驅動開發的核心
        /// 由 ArchitectAgent 預先定義所有需要生成的檔案
        /// DeveloperAgent 必須嚴格按照此清單生成程式碼,不得額外生成
        /// </summary>
        public List<FileManifestItem> FileManifest { get; set; } = new();

    }

    /// <summary>
    /// 📄 檔案清單項目 - 定義每個需要生成的檔案
    /// </summary>
    public class FileManifestItem
    {
        /// <summary>
        /// 檔案路徑 (相對於專案根目錄)
        /// 例如: "Controllers/HomeController.cs", "Views/Home/Index.cshtml"
        /// </summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>
        /// 檔案類型: Controller, Service, ServiceInterface, Model, ViewModel, View, Configuration
        /// </summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>
        /// 所屬功能名稱 (對應 FeatureItem.Name)
        /// </summary>
        public string FeatureName { get; set; } = string.Empty;

        /// <summary>
        /// 檔案用途描述
        /// </summary>
        public string Purpose { get; set; } = string.Empty;

        /// <summary>
        /// 是否必須生成 (true = 必須, false = 選擇性)
        /// </summary>
        public bool Required { get; set; } = true;

        /// <summary>
        /// 相依的其他檔案路徑
        /// </summary>
        public List<string> Dependencies { get; set; } = new();
    }

    /// <summary>
    /// 🎨 架構模式定義
    /// 
    /// 功能概述：
    /// - 定義系統採用的架構模式
    /// - 包含分層結構和依賴關係
    /// - 提供架構設計的標準化描述
    /// </summary>
    public class ArchitecturePattern
    {
        public string Pattern { get; set; } = "MVC";

        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Layers { get; set; } = new();

        public List<string> Dependencies { get; set; } = new();
    }

    /// <summary>
    /// 📦 模組設計定義
    /// 
    /// 功能概述：
    /// - 定義系統中的功能模組
    /// - 包含控制器、服務、模型、視圖的組織
    /// - 支援模組化開發架構
    /// </summary>
    public class ModuleDesign
    {
        public string Name { get; set; } = string.Empty;

        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Controllers { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Services { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Models { get; set; } = new();

        public List<string> Views { get; set; } = new();
    }

    public class RoutingConfiguration
    {
        public string Convention { get; set; } = "default";

        
        [JsonConverter(typeof(FlexibleStringListConverter))]

        public List<string> Areas { get; set; } = new();
    }

    public class ConfigurationDesign
    {

        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> AppSettings { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringListConverter))]

        public List<string> Environments { get; set; } = new();
    }

    /// <summary>

    /// 🆕 功能項目定義
    /// 
    /// 功能概述：
    /// - 描述系統中的單一功能
    /// - 包含功能名稱、類型、描述和相關檔案
    /// - 確保後續開發階段能正確理解和實作功能
    /// 
    /// 使用場景：
    /// - DeveloperAgent: 根據功能清單生成對應的程式碼
    /// - TestEngineerAgent: 驗證功能是否正確實作
    /// - 防止 LLM 生成不需要的功能或遺漏必要功能
    /// </summary>
    public class FeatureItem
    {
        /// <summary>
        /// 功能名稱 (例如: "登入功能", "薪資查詢")
        /// </summary>
        public string Name { get; set; } = string.Empty;
        
        /// <summary>
        /// 功能類型 (例如: "Authentication", "Data Query", "CRUD", "Report")
        /// </summary>
        public string Type { get; set; } = string.Empty;
        
        /// <summary>
        /// 功能描述 (詳細說明這個功能做什麼)
        /// </summary>
        public string Description { get; set; } = string.Empty;
        
        /// <summary>
        /// 功能優先級 (High, Medium, Low)
        /// </summary>
        public string Priority { get; set; } = "Medium";
        
        /// <summary>
        /// 相關的控制器
        /// </summary>
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> RelatedControllers { get; set; } = new();
        
        /// <summary>
        /// 相關的服務
        /// </summary>
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> RelatedServices { get; set; } = new();
        
        /// <summary>
        /// 相關的模型
        /// </summary>
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> RelatedModels { get; set; } = new();
        
        /// <summary>
        /// 相關的視圖
        /// </summary>
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> RelatedViews { get; set; } = new();
        
        /// <summary>
        /// 使用者角色 (例如: "Admin", "User", "Guest")
        /// </summary>
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> UserRoles { get; set; } = new();
        
        /// <summary>
        /// 功能備註 (額外的實作細節或注意事項)
        /// </summary>
        public string Notes { get; set; } = string.Empty;
    }

    /// <summary>

    /// 階段 2: 商業邏輯分析師的輸出
    /// </summary>
    public class BusinessLogicAnalysis
    {
        public Dictionary<string, ComponentDependencies> Dependencies { get; set; } = new();
        public Dictionary<string, DataFlowDefinition> DataFlows { get; set; } = new();

        
        [JsonConverter(typeof(FlexibleStringListConverter))]

        public List<string> BusinessRules { get; set; } = new();
    }

    public class ComponentDependencies
    {

        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Services { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Models { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Views { get; set; } = new();
    }

    public class DataFlowDefinition
    {
        public string Input { get; set; } = string.Empty;

        
        [JsonConverter(typeof(FlexibleStringListConverter))]

        public List<string> Validation { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string Success { get; set; } = string.Empty;
        
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string Failure { get; set; } = string.Empty;
    }

    /// <summary>
    /// 階段 3: UI/UX 設計師的輸出
    /// </summary>
    public class UIDesign
    {
        public Dictionary<string, PageDesign> Pages { get; set; } = new();
    }

    public class PageDesign
    {
        public string Layout { get; set; } = "_Layout.cshtml";

        
        [JsonConverter(typeof(FlexibleStringListConverter))]
        public List<string> Sections { get; set; } = new();
        

        public List<ComponentDesign> Components { get; set; } = new();
        
        [JsonConverter(typeof(FlexibleStringConverter))]  // 🆕 靈活轉換，支援字串或物件
        public string Styling { get; set; } = "Bootstrap 5";
        
        public string Responsiveness { get; set; } = "mobile-first";
    }

    public class ComponentDesign
    {
        public string Type { get; set; } = string.Empty;
        public List<FieldDesign> Fields { get; set; } = new();
        public List<ButtonDesign> Buttons { get; set; } = new();
    }

    public class FieldDesign
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string Validation { get; set; } = string.Empty;
    }

    public class ButtonDesign
    {
        public string Text { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Class { get; set; } = string.Empty;
    }

    /// <summary>
    /// 階段 5: 測試工程師的驗證結果
    /// </summary>
    public class ValidationResult
    {
        public bool Success { get; set; }
        public List<SyntaxError> SyntaxErrors { get; set; } = new();
        public CompilationResult CompilationResult { get; set; } = new();
        public ErrorReport? ErrorReport { get; set; }
        public int Iteration { get; set; }
    }

    public class SyntaxError
    {
        public string File { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public string Severity { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string OriginalCode { get; set; } = string.Empty;
        public string SuggestedFix { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    public class CompilationResult
    {
        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Output { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;
        public List<CompilationError> Errors { get; set; } = new();
    }

    public class CompilationError
    {
        public string File { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public class ErrorReport
    {
        public string Timestamp { get; set; } = string.Empty;
        public int Iteration { get; set; }
        public List<SyntaxError> Errors { get; set; } = new();
        public ErrorStatistics Statistics { get; set; } = new();
        public string Recommendation { get; set; } = string.Empty;
    }

    public class ErrorStatistics
    {
        public int TotalFiles { get; set; }
        public int ErrorsFound { get; set; }
        public int WarningsFound { get; set; }
        public int TotalTasks { get; set; }
        public int PendingTasks { get; set; }
    }

    /// <summary>

    /// 🧪 功能測試結果
    /// 
    /// 功能概述：
    /// - 記錄功能測試的執行結果
    /// - 包含路由測試、表單驗證測試、頁面導向測試等
    /// - 確保所有功能可用且正確導向
    /// </summary>
    public class FunctionalTestResult
    {
        public bool Success { get; set; }
        public int TotalTests { get; set; }
        public int PassedTests { get; set; }
        public int FailedTests { get; set; }
        public List<FunctionalTestCase> TestCases { get; set; } = new();
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// 🧪 單一功能測試案例
    /// </summary>
    public class FunctionalTestCase
    {
        /// <summary>
        /// 測試案例名稱 (例如: "登入按鈕導向登入頁面")
        /// </summary>
        public string Name { get; set; } = string.Empty;
        
        /// <summary>
        /// 測試類型 (Route, FormValidation, PageNavigation, Authentication)
        /// </summary>
        public string Type { get; set; } = string.Empty;
        
        /// <summary>
        /// 相關功能 (對應 FeatureItem.Name)
        /// </summary>
        public string RelatedFeature { get; set; } = string.Empty;
        
        /// <summary>
        /// 測試是否通過
        /// </summary>
        public bool Passed { get; set; }
        
        /// <summary>
        /// 預期結果 (例如: "導向 /Auth/Login")
        /// </summary>
        public string Expected { get; set; } = string.Empty;
        
        /// <summary>
        /// 實際結果 (例如: "404 Not Found")
        /// </summary>
        public string Actual { get; set; } = string.Empty;
        
        /// <summary>
        /// 錯誤訊息 (如果測試失敗)
        /// </summary>
        public string ErrorMessage { get; set; } = string.Empty;
        
        /// <summary>
        /// 測試的控制器和動作 (例如: "AuthController.Login")
        /// </summary>
        public string ControllerAction { get; set; } = string.Empty;
        
        /// <summary>
        /// 測試的路由 (例如: "/Auth/Login")
        /// </summary>
        public string Route { get; set; } = string.Empty;
    }

    /// <summary>
    /// 📋 錯誤修正任務列表
    /// </summary>
    public class ErrorFixTaskList
    {
        public List<ErrorFixTask> Tasks { get; set; } = new();
        public int TotalTasks { get; set; }
        public int CompletedTasks { get; set; }
        public int PendingTasks { get; set; }
        public ErrorStatistics? Statistics { get; set; }
        public int Iteration { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 📝 單一錯誤修正任務
    /// </summary>
    public class ErrorFixTask
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public List<string> ErrorCodes { get; set; } = new();
        public TaskStatus Status { get; set; } = TaskStatus.Pending;
        public int Priority { get; set; }
        public string FixStrategy { get; set; } = string.Empty;
        
        // 額外的錯誤詳細資訊
        public string ErrorSummary { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public int LineNumber { get; set; }
        public string ErrorCode { get; set; } = string.Empty;
        public string ErrorDetail { get; set; } = string.Empty;
        public string FixSolution { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string OriginalCode { get; set; } = string.Empty;
        public string FixedCode { get; set; } = string.Empty;
        
        /// <summary>
        /// 標記任務為已完成
        /// </summary>
        public void MarkAsCompleted()
        {
            Status = TaskStatus.Completed;
        }
    }

    /// <summary>
    /// 🏷️ 任務狀態
    /// </summary>
    public enum TaskStatus
    {
        Pending,
        InProgress,
        Completed,
        Failed
    }

    /// <summary>
    /// 🎯 任務優先級
    /// </summary>
    public enum TaskPriority
    {
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }

    /// <summary>

    /// 自定義 JsonConverter: 容錯處理 LLM 輸出的 string/array/object 類型不一致問題
    /// </summary>
    public class FlexibleStringConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    return reader.GetString();
                
                case JsonTokenType.StartArray:
                    // 如果是 array,讀取所有元素並用逗號連接
                    var list = new List<string>();
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    {
                        if (reader.TokenType == JsonTokenType.String)
                        {
                            list.Add(reader.GetString() ?? "");
                        }
                    }
                    return string.Join(", ", list);
                
                case JsonTokenType.StartObject:
                    // 如果是 object,嘗試序列化為 JSON 字串
                    using (var doc = JsonDocument.ParseValue(ref reader))
                    {
                        return doc.RootElement.GetRawText();
                    }
                
                case JsonTokenType.Number:
                    return reader.GetInt32().ToString();
                
                case JsonTokenType.True:
                    return "true";
                
                case JsonTokenType.False:
                    return "false";
                
                case JsonTokenType.Null:
                    return string.Empty;
                
                default:
                    throw new JsonException($"Unexpected token type: {reader.TokenType}");
            }
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }


    /// <summary>
    /// 自定義 JsonConverter: 容錯處理 List<string> 的各種 LLM 輸出格式
    /// 可處理: string[], string, object[] 等格式
    /// </summary>
    public class FlexibleStringListConverter : JsonConverter<List<string>>
    {
        public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var result = new List<string>();

            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    // 單一字串 → 轉為包含一個元素的 List
                    var singleValue = reader.GetString();
                    if (!string.IsNullOrEmpty(singleValue))
                    {
                        result.Add(singleValue);
                    }
                    break;

                case JsonTokenType.StartArray:
                    // 標準陣列
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    {
                        switch (reader.TokenType)
                        {
                            case JsonTokenType.String:
                                result.Add(reader.GetString() ?? "");
                                break;

                            case JsonTokenType.StartObject:
                                // 如果陣列元素是物件,嘗試取得 "name" 或第一個 string 屬性
                                using (var doc = JsonDocument.ParseValue(ref reader))
                                {
                                    var obj = doc.RootElement;
                                    
                                    // 優先嘗試 "name" 屬性
                                    if (obj.TryGetProperty("name", out var nameValue) && nameValue.ValueKind == JsonValueKind.String)
                                    {
                                        result.Add(nameValue.GetString() ?? "");
                                    }
                                    // 其次嘗試 "value" 屬性
                                    else if (obj.TryGetProperty("value", out var valueValue) && valueValue.ValueKind == JsonValueKind.String)
                                    {
                                        result.Add(valueValue.GetString() ?? "");
                                    }
                                    // 最後取第一個 string 屬性
                                    else
                                    {
                                        foreach (var prop in obj.EnumerateObject())
                                        {
                                            if (prop.Value.ValueKind == JsonValueKind.String)
                                            {
                                                result.Add(prop.Value.GetString() ?? "");
                                                break;
                                            }
                                        }
                                    }
                                }
                                break;

                            case JsonTokenType.Number:
                                result.Add(reader.GetInt32().ToString());
                                break;

                            case JsonTokenType.True:
                                result.Add("true");
                                break;

                            case JsonTokenType.False:
                                result.Add("false");
                                break;
                        }
                    }
                    break;

                case JsonTokenType.Null:
                    // Null → 空 List
                    break;

                default:
                    throw new JsonException($"Unexpected token type for List<string>: {reader.TokenType}");
            }

            return result;
        }

        public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var item in value)
            {
                writer.WriteStringValue(item);
            }
            writer.WriteEndArray();
        }
    }

}
