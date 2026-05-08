using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// Stage 0: Task Planner Agent
    /// 負責分析中介文件,識別功能模組,並生成詳細的任務清單
    /// </summary>
    public class TaskPlannerAgent
    {
        private readonly ILogger<TaskPlannerAgent> _logger;
        private readonly ILLMProviderService _llmService;
        private readonly LLMPromptRulesService _rulesService;

        public TaskPlannerAgent(
            ILogger<TaskPlannerAgent> logger,
            ILLMProviderService llmService,
            LLMPromptRulesService rulesService)
        {
            _logger = logger;
            _llmService = llmService;
            _rulesService = rulesService;
        }

        /// <summary>
        /// 分析原始程式碼並生成任務規劃
        /// </summary>
        public async Task<TaskPlan> PlanTasks(AnalysisResult analysisResult)
        {
            _logger.LogInformation("🎯 TaskPlannerAgent: 開始分析功能模組和生成任務清單...");

            var prompt = BuildTaskPlanningPrompt(analysisResult);
            
            // 附加關鍵規則文檔
            prompt = _rulesService.AppendRulesToPrompt(prompt, "TaskPlannerAgent");

            _logger.LogInformation("📝 發送任務規劃請求到 LLM...");
            var llmResponse = await _llmService.SendRequestAsync(prompt);

            var taskPlan = ParseTaskPlan(llmResponse, analysisResult);

            // 🆕 將 ErrorCodes 從 AnalysisResult 傳遞到 TaskPlan，讓後續 Agent 可以使用
            if (analysisResult.ErrorCodes != null && analysisResult.ErrorCodes.Any())
            {
                taskPlan.ErrorCodes = analysisResult.ErrorCodes;
                _logger.LogInformation("📋 已設定 ErrorCodes: {Count} 個錯誤代碼", taskPlan.ErrorCodes.Count);
            }

            _logger.LogInformation("✅ TaskPlannerAgent 完成!");
            _logger.LogInformation("   - 識別功能模組: {ModuleCount} 個", taskPlan.Modules.Count);
            _logger.LogInformation("   - 生成任務數量: {TaskCount} 個", taskPlan.Tasks.Count);

            return taskPlan;
        }

        private string BuildTaskPlanningPrompt(AnalysisResult analysisResult)
        {
            var sb = new StringBuilder();

            sb.AppendLine("你是專案管理師。根據功能需求，生成簡單的任務清單。");
            sb.AppendLine();
            sb.AppendLine("== 🎯 任務規劃原則 ==");
            sb.AppendLine();
            sb.AppendLine("**極簡設計**: 只需要 3 個任務就能完成所有工作！");
            sb.AppendLine();
            sb.AppendLine("1. **Task 1 - ArchitectAgent**: 分析 SystemFunctions，生成檔案清單");
            sb.AppendLine("   (例如: ElectronicSignController.cs, ElectronicSignService.cs...)");
            sb.AppendLine();
            sb.AppendLine("2. **Task 2 - DeveloperAgent**: 根據檔案清單，生成所有程式碼");
            sb.AppendLine("   (包含 Controllers, Services, Models, Views, 更新 Dashboard)");
            sb.AppendLine();
            sb.AppendLine("3. **Task 3 - ConfigurationAgent**: 在 Program.cs 註冊服務");
            sb.AppendLine("   (例如: builder.Services.AddScoped<IXxxService, XxxService>();)");
            sb.AppendLine();
            sb.AppendLine("就這麼簡單！不需要複雜的依賴關係和多個 Agent。");
            sb.AppendLine();
            sb.AppendLine("== 📁 專案資訊 ==");
            sb.AppendLine();
            sb.AppendLine($"專案名稱: {analysisResult.ProjectName}");
            sb.AppendLine($"分析檔案數: {analysisResult.AnalyzedFiles.Count}");
            sb.AppendLine();

            // 🔴 提取 SystemFunctions 資訊
            sb.AppendLine("== � 功能需求清單 (SystemFunctions) ==");
            sb.AppendLine();

            var systemFunctionsCount = 0;
            var functionList = new List<string>();

            foreach (var file in analysisResult.AnalyzedFiles)
            {
                if (file.SystemFunctions != null && file.SystemFunctions.Any())
                {
                    foreach (var func in file.SystemFunctions)
                    {
                        systemFunctionsCount++;
                        functionList.Add(func.FunctionName);
                        
                        // 🆕 日誌輸出：記錄 FrontendUI 和 BackendLogic 資訊
                        _logger.LogDebug("功能 {FunctionName} - FrontendUI: {FrontendUI}, BackendLogic: {BackendLogic}", 
                            func.FunctionName, 
                            func.FrontendUI ?? "(無)", 
                            func.BackendLogic ?? "(無)");
                        
                        sb.AppendLine($"【功能 #{systemFunctionsCount}】");
                        sb.AppendLine($"  🆔 ID: {func.FunctionId}");
                        sb.AppendLine($"  📌 名稱: {func.FunctionName}");
                        sb.AppendLine($"  📝 說明: {func.Description ?? "無"}");
                        
                        // 🆕 添加 FrontendUI 和 BackendLogic 資訊
                        if (!string.IsNullOrWhiteSpace(func.FrontendUI))
                        {
                            sb.AppendLine($"  🖥️ 前端UI元件: {func.FrontendUI}");
                        }
                        
                        if (!string.IsNullOrWhiteSpace(func.BackendLogic))
                        {
                            sb.AppendLine($"  ⚙️ 後端系統功能: {func.BackendLogic}");
                        }
                        
                        if (func.RelatedPages != null && func.RelatedPages.Any())
                        {
                            sb.AppendLine($"  🔗 相關頁面:");
                            foreach (var page in func.RelatedPages)
                            {
                                sb.AppendLine($"     → {page}");
                            }
                        }
                        
                        sb.AppendLine();
                    }
                }
            }

            if (systemFunctionsCount == 0)
            {
                sb.AppendLine("⚠️ 未找到 SystemFunctions 資訊！");
                sb.AppendLine("無法規劃任務。請確保中介文件包含 SystemFunctions 欄位。");
                return sb.ToString();
            }

            sb.AppendLine("════════════════════════════════════════════════════════════");
            sb.AppendLine($"✅ **總計: {systemFunctionsCount} 個功能**");
            sb.AppendLine();
            for (int i = 0; i < functionList.Count; i++)
            {
                sb.AppendLine($"   {i + 1}. {functionList[i]}");
            }
            sb.AppendLine("════════════════════════════════════════════════════════════");
            sb.AppendLine();

            // 🆕 加入使用者定義的錯誤代碼
            if (analysisResult.ErrorCodes != null && analysisResult.ErrorCodes.Any())
            {
                sb.AppendLine("== 🚨 錯誤代碼規範 (ErrorCodes) ==");
                sb.AppendLine();
                sb.AppendLine("以下是使用者定義的系統錯誤代碼，生成程式碼時必須使用這些標準化的錯誤碼：");
                sb.AppendLine();
                
                for (int i = 0; i < analysisResult.ErrorCodes.Count; i++)
                {
                    sb.AppendLine($"  {i + 1}. {analysisResult.ErrorCodes[i]}");
                }
                
                sb.AppendLine();
                sb.AppendLine("**重要**: 請在生成的程式碼中：");
                sb.AppendLine("  - 建立 ErrorCodes 常數類別");
                sb.AppendLine("  - 在 API Response 中使用這些錯誤碼");
                sb.AppendLine("  - 在例外處理中返回對應的錯誤碼");
                sb.AppendLine();
                
                _logger.LogInformation("📋 提供了 {ErrorCodeCount} 個錯誤代碼給 LLM", analysisResult.ErrorCodes.Count);
            }

            sb.AppendLine("════════════════════════════════════════════════════════════");
            sb.AppendLine();

            _logger.LogInformation("📊 提供了 {FunctionCount} 個系統功能給 LLM 分析", systemFunctionsCount);

            // 動態決定命名空間
            var suggestedNamespace = DetermineDefaultNamespace(analysisResult.ProjectName);
            
            // 輸出格式
            sb.AppendLine("== 📤 輸出格式 ==");
            sb.AppendLine();
            sb.AppendLine("**重要提示：Module 欄位生成規則**");
            sb.AppendLine();
            sb.AppendLine("每個 Module 除了基本資訊外，還需要包含以下欄位（根據 SystemFunction 的資訊生成）：");
            sb.AppendLine();
            sb.AppendLine("1. **InputFields（輸入欄位定義）**:");
            sb.AppendLine("   - 🆕 從「🖥️ 前端UI元件」欄位智能推導輸入欄位");
            sb.AppendLine("   - 分析 UI 描述中的輸入元件：輸入框(Input)、下拉選單(Select/Dropdown)、日期選擇器(DatePicker)、核取方塊(Checkbox)等");
            sb.AppendLine("   - 將文字描述解析為結構化的欄位定義");
            sb.AppendLine("   - 每個欄位應包含: Name（英文PascalCase）, DisplayName（中文）, DataType（string/DateTime/int/decimal/bool）, Required（布林值）");
            sb.AppendLine("   - 範例: 若 UI 描述為「日期選擇器、員工編號輸入框」，應生成 [{Name: \"EmployeeId\", DisplayName: \"員工編號\", DataType: \"string\", Required: true}, {Name: \"Date\", DisplayName: \"日期\", DataType: \"DateTime\", Required: true}]");
            sb.AppendLine();
            sb.AppendLine("2. **OutputFields（輸出欄位定義）**:");
            sb.AppendLine("   - 🆕 從「🖥️ 前端UI元件」欄位智能推導輸出欄位");
            sb.AppendLine("   - 分析 UI 描述中的輸出/顯示元件：表格(Table)、清單(List)、卡片(Card)、標籤(Label)、狀態顯示等");
            sb.AppendLine("   - 識別表格顯示欄位、查詢結果欄位、報表欄位");
            sb.AppendLine("   - 每個欄位應包含: Name（英文PascalCase）, DisplayName（中文）, DataType");
            sb.AppendLine("   - 範例: 若 UI 描述為「簽到狀態顯示、簽到時間標籤」，應生成 [{Name: \"CheckInStatus\", DisplayName: \"簽到狀態\", DataType: \"string\"}, {Name: \"CheckInTime\", DisplayName: \"簽到時間\", DataType: \"DateTime\"}]");
            sb.AppendLine();
            sb.AppendLine("3. **BusinessRules（業務規則列表）**:");
            sb.AppendLine("   - 從 SystemFunction 的說明中提取驗證規則、計算邏輯、權限限制等");
            sb.AppendLine();
            sb.AppendLine("4. **UIHints（UI 提示列表）**:");
            sb.AppendLine("   - 從 SystemFunction 或相關頁面中提取的使用者提示訊息");
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("請以 JSON 格式輸出，包含 3 個簡單任務:");
            sb.AppendLine();
            sb.AppendLine("```json");
            sb.AppendLine("{");
            sb.AppendLine($"  \"projectName\": \"{analysisResult.ProjectName}\",");
            sb.AppendLine($"  \"defaultNamespace\": \"{suggestedNamespace}\",");
            sb.AppendLine($"  \"moduleSummary\": \"共 {systemFunctionsCount} 個功能: {string.Join(", ", functionList)}\",");
            sb.AppendLine($"  \"overallSummary\": \"基於 {analysisResult.ProjectName} 實作 {systemFunctionsCount} 個功能\",");
            sb.AppendLine("  \"modules\": [");
            
            for (int i = 0; i < functionList.Count; i++)
            {
                sb.AppendLine("    {");
                sb.AppendLine($"      \"name\": \"{functionList[i]}\",");
                sb.AppendLine($"      \"description\": \"實作 {functionList[i]} 功能\",");
                sb.AppendLine("      \"relatedClasses\": [],");
                sb.AppendLine("      \"features\": [],");
                sb.AppendLine("      \"priority\": 1,");
                sb.AppendLine("      \"complexity\": \"Medium\",");
                sb.AppendLine("      \"inputFields\": [");
                sb.AppendLine("        {\"name\": \"欄位名稱(英文)\", \"displayName\": \"顯示名稱(中文)\", \"dataType\": \"string\", \"required\": true}");
                sb.AppendLine("      ],");
                sb.AppendLine("      \"outputFields\": [");
                sb.AppendLine("        {\"name\": \"欄位名稱(英文)\", \"displayName\": \"顯示名稱(中文)\", \"dataType\": \"string\"}");
                sb.AppendLine("      ],");
                sb.AppendLine("      \"businessRules\": [\"業務規則說明\"],");
                sb.AppendLine("      \"uiHints\": [\"UI 提示訊息\"]");
                sb.AppendLine(i < functionList.Count - 1 ? "    }," : "    }");
            }
            
            sb.AppendLine("  ],");
            sb.AppendLine("  \"tasks\": [");
            sb.AppendLine("    {");
            sb.AppendLine("      \"taskId\": 1,");
            sb.AppendLine("      \"agentName\": \"ArchitectAgent\",");
            sb.AppendLine("      \"title\": \"生成檔案清單\",");
            sb.AppendLine($"      \"description\": \"分析 {systemFunctionsCount} 個功能，生成對應的檔案清單\",");
            sb.AppendLine("      \"relatedModules\": [\"所有模組\"],");
            sb.AppendLine("      \"dependencies\": [],");
            sb.AppendLine("      \"expectedOutput\": \"FileManifest\",");
            sb.AppendLine("      \"priority\": 1");
            sb.AppendLine("    },");
            sb.AppendLine("    {");
            sb.AppendLine("      \"taskId\": 2,");
            sb.AppendLine("      \"agentName\": \"DeveloperAgent\",");
            sb.AppendLine("      \"title\": \"生成程式碼\",");
            sb.AppendLine($"      \"description\": \"根據檔案清單生成所有程式碼（Controllers, Services, Models, Views, Dashboard更新）\",");
            sb.AppendLine("      \"relatedModules\": [\"所有模組\"],");
            sb.AppendLine("      \"dependencies\": [1],");
            sb.AppendLine("      \"expectedOutput\": \"SourceCode\",");
            sb.AppendLine("      \"priority\": 1");
            sb.AppendLine("    },");
            sb.AppendLine("    {");
            sb.AppendLine("      \"taskId\": 3,");
            sb.AppendLine("      \"agentName\": \"ConfigurationAgent\",");
            sb.AppendLine("      \"title\": \"配置服務註冊\",");
            sb.AppendLine("      \"description\": \"在 Program.cs 註冊服務依賴注入\",");
            sb.AppendLine("      \"relatedModules\": [\"所有模組\"],");
            sb.AppendLine("      \"dependencies\": [2],");
            sb.AppendLine("      \"expectedOutput\": \"Configuration\",");
            sb.AppendLine("      \"priority\": 1");
            sb.AppendLine("    }");
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("✅ 就這麼簡單！3 個任務完成所有工作。");

            return sb.ToString();
        }

        /// <summary>
        /// 從 SystemFunction.UIDescription 或 PageFunctions.UIElements 提取輸入欄位
        /// 優先使用前端編輯後的 UIDescription,確保使用者修改生效
        /// </summary>
        private List<FieldDefinition> ExtractInputFieldsFromUIElements(List<UIElement>? uiElements)
        {
            var fields = new List<FieldDefinition>();
            
            if (uiElements == null || !uiElements.Any())
                return fields;

            foreach (var element in uiElements)
            {
                // 🚫 過濾掉不應該作為表單欄位的元件
                if (element.ElementType == "提示文字" ||
                    element.ElementName?.Contains("ValidationSummary", StringComparison.OrdinalIgnoreCase) == true ||
                    element.Purpose?.Contains("顯示表單驗證錯誤", StringComparison.OrdinalIgnoreCase) == true ||
                    element.Purpose?.Contains("顯示錯誤訊息", StringComparison.OrdinalIgnoreCase) == true)
                {
                    _logger.LogDebug($"    ⏭️ 跳過非表單元件: {element.ElementName} ({element.ElementType})");
                    continue;
                }
                
                // 提取所有輸入類型的元素 (包括按鈕、查詢條件等)
                if (element.ElementType == "輸入框" || 
                    element.ElementType == "下拉選單" || 
                    element.ElementType == "選擇框" || 
                    element.ElementType == "文字方塊" ||
                    element.ElementType == "日期選擇器" ||
                    element.ElementType == "時間選擇器" ||
                    element.ElementType == "複選框" ||
                    element.ElementType == "單選按鈕")
                {
                    var displayName = ExtractDisplayNameFromPurpose(element.Purpose ?? string.Empty);
                    
                    // 如果沒有 ElementName，嘗試從 Purpose 推斷
                    var fieldName = element.ElementName;
                    if (string.IsNullOrWhiteSpace(fieldName))
                    {
                        fieldName = ConvertToEnglishPropertyName(displayName);
                    }
                    
                    fields.Add(new FieldDefinition
                    {
                        Name = fieldName,
                        DisplayName = displayName,
                        DataType = InferDataType(fieldName, displayName),
                        Required = (element.Purpose?.Contains("必填") ?? false) || 
                                 (element.Purpose?.Contains("必須") ?? false) ||
                                 fieldName.ToLower().Contains("date"),
                        Description = element.Purpose ?? string.Empty
                    });
                }
            }

            return fields;
        }

        /// <summary>
        /// 從 UIElements 提取輸出欄位 (資料顯示類型的元件)
        /// 用於顯示唯讀資訊,如員工編號、姓名、部門等
        /// </summary>
        private List<FieldDefinition> ExtractOutputFieldsFromUIElements(List<UIElement>? uiElements)
        {
            var fields = new List<FieldDefinition>();
            
            if (uiElements == null || !uiElements.Any())
                return fields;

            _logger.LogDebug("  🔍 開始掃描 {Count} 個 UIElement 尋找輸出欄位...", uiElements.Count);
            
            foreach (var element in uiElements)
            {
                _logger.LogDebug("    - 元件: 名稱='{Name}', 類型='{Type}', 目的='{Purpose}'", 
                    element.ElementName, element.ElementType, element.Purpose);
                
                // 🚫 過濾掉不應該作為欄位的元件
                if (element.ElementType == "提示文字" ||
                    element.ElementType == "標籤" ||  // 標籤只是文字,不是資料
                    element.ElementType == "按鈕" ||
                    element.ElementType == "清單" ||
                    element.ElementName?.Contains("ValidationSummary", StringComparison.OrdinalIgnoreCase) == true ||
                    element.ElementName?.Contains("Label", StringComparison.OrdinalIgnoreCase) == true)  // 跳過 Label 結尾的元件
                {
                    _logger.LogDebug("      ❌ 已過濾 (類型={Type}, 名稱含ValidationSummary或Label={HasLabel})", 
                        element.ElementType, 
                        element.ElementName?.Contains("Label", StringComparison.OrdinalIgnoreCase) == true);
                    continue;
                }
                
                // 提取所有資料顯示類型的元素
                if (element.ElementType == "資料顯示" ||
                    element.ElementType == "表格欄位")
                {
                    var displayName = ExtractDisplayNameFromPurpose(element.Purpose ?? string.Empty);
                    
                    var fieldName = element.ElementName;
                    if (string.IsNullOrWhiteSpace(fieldName))
                    {
                        fieldName = ConvertToEnglishPropertyName(displayName);
                    }
                    
                    fields.Add(new FieldDefinition
                    {
                        Name = fieldName,
                        DisplayName = displayName,
                        DataType = InferDataType(fieldName, displayName),
                        Required = false,  // 輸出欄位通常不是必填
                        Description = element.Purpose ?? string.Empty
                    });
                    
                    _logger.LogDebug("      ✅ 已新增輸出欄位: {Name} - {DisplayName}", fieldName, displayName);
                }
                else
                {
                    _logger.LogDebug("      ⏭️ 跳過 (類型 '{Type}' 不是資料顯示或表格欄位)", element.ElementType);
                }
            }

            return fields;
        }

        /// <summary>
        /// 從表格Purpose文字或表格欄位UIElements解析輸出欄位
        /// 支援兩種方式:
        /// 1. 從 UIElement (ElementType="表格欄位") 直接提取
        /// 2. 從表格Purpose文字解析 (例如: "包括日期、類型、內容等資訊")
        /// </summary>
        private List<FieldDefinition> ParseOutputFieldsFromPurpose(string purpose, List<UIElement>? uiElements = null)
        {
            var fields = new List<FieldDefinition>();

            // 方法1: 優先從 UIElements 中提取 ElementType="表格欄位" 的元素
            if (uiElements != null)
            {
                foreach (var element in uiElements)
                {
                    if (element.ElementType == "表格欄位")
                    {
                        var displayName = ExtractDisplayNameFromPurpose(element.Purpose);
                        var fieldName = !string.IsNullOrWhiteSpace(element.ElementName) 
                            ? element.ElementName 
                            : ConvertToEnglishPropertyName(displayName);

                        fields.Add(new FieldDefinition
                        {
                            Name = fieldName,
                            DisplayName = displayName,
                            DataType = InferDataType(fieldName, displayName),
                            Required = false,
                            Description = element.Purpose
                        });
                    }
                }
            }

            // 方法2: 若沒有表格欄位UIElements，則從Purpose文字解析
            if (fields.Count == 0 && !string.IsNullOrWhiteSpace(purpose))
            {
                // 匹配 "包括XXX、XXX等" 或 "包含XXX、XXX" 的模式
                var match = System.Text.RegularExpressions.Regex.Match(purpose, @"包[括含](.+?)等");
                if (!match.Success)
                    match = System.Text.RegularExpressions.Regex.Match(purpose, @"包[括含](.+?)[\。\.]");
                
                if (match.Success)
                {
                    var fieldListText = match.Groups[1].Value;
                    var fieldNames = fieldListText.Split(new[] { '、', ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
                    
                    foreach (var fieldName in fieldNames)
                    {
                        var trimmed = fieldName.Trim();
                        if (string.IsNullOrEmpty(trimmed)) continue;
                        
                        fields.Add(new FieldDefinition
                        {
                            Name = ConvertToEnglishPropertyName(trimmed),
                            DisplayName = trimmed,
                            DataType = InferDataType("", trimmed),
                            Required = false,
                            Description = $"顯示{trimmed}"
                        });
                    }
                }
            }

            return fields;
        }

        /// <summary>
        /// 從Purpose文字中提取顯示名稱
        /// 例如: "選擇查詢的開始日期" → "開始日期"
        /// </summary>
        private string ExtractDisplayNameFromPurpose(string purpose)
        {
            if (string.IsNullOrWhiteSpace(purpose))
                return string.Empty;

            // 移除常見的前綴詞
            var prefixes = new[] { "選擇查詢的", "選擇", "輸入", "讓使用者輸入", "讓使用者選擇", "查詢的" };
            
            var result = purpose;
            foreach (var prefix in prefixes)
            {
                if (result.StartsWith(prefix))
                {
                    result = result.Substring(prefix.Length);
                    break;
                }
            }

            return result.Trim();
        }

        /// <summary>
        /// 將中文顯示名稱轉換為英文屬性名稱
        /// </summary>
        private string ConvertToEnglishPropertyName(string chineseName)
        {
            // 常見的中英文對應
            var mappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "日期", "Date" },
                { "開始日期", "StartDate" },
                { "結束日期", "EndDate" },
                { "填表日期", "SubmitDate" },
                { "申請時間", "ApplicationTime" },
                { "類型", "Type" },
                { "類別", "Category" },
                { "種類", "Kind" },
                { "內容", "Content" },
                { "描述", "Description" },
                { "說明", "Remark" },
                { "部門", "Department" },
                { "員工", "Employee" },
                { "姓名", "Name" },
                { "員工姓名", "EmployeeName" },
                { "申請人", "Applicant" },
                { "簽核者", "Approver" },
                { "審核者", "Reviewer" },
                { "狀態", "Status" },
                { "簽核狀態", "ApprovalStatus" },
                { "審核狀態", "ReviewStatus" },
                { "金額", "Amount" },
                { "數量", "Quantity" },
                { "薪資", "Salary" },
                { "年月", "YearMonth" },
                { "編號", "Number" },
                { "序號", "SerialNumber" },
                { "工號", "EmployeeNumber" },
                { "職位", "Position" },
                { "職稱", "Title" },
                { "備註", "Note" },
                { "附件", "Attachment" }
            };

            if (mappings.ContainsKey(chineseName))
                return mappings[chineseName];

            // 如果沒有對應，使用拼音或保持原樣(實際應用中可整合拼音庫)
            return chineseName.Replace(" ", "");
        }

        /// <summary>
        /// 根據欄位名稱推斷資料類型
        /// </summary>
        private string InferDataType(string fieldName, string displayName)
        {
            var lower = (fieldName + displayName).ToLower();

            // DateTime 類型
            if (lower.Contains("date") || lower.Contains("time") || 
                lower.Contains("日期") || lower.Contains("時間"))
                return "DateTime";

            // 數值類型
            if (lower.Contains("count") || lower.Contains("number") || 
                lower.Contains("數量") || lower.Contains("編號") || 
                lower.Contains("序號"))
                return "int";

            // 金額/薪資
            if (lower.Contains("amount") || lower.Contains("price") || 
                lower.Contains("salary") || lower.Contains("金額") || 
                lower.Contains("薪資"))
                return "decimal";

            // 布林類型
            if (lower.Contains("is") || lower.Contains("has") || 
                lower.Contains("can") || lower.Contains("enable"))
                return "bool";

            // 預設字串
            return "string";
        }

        /// <summary>
        /// 從 AnalysisResult 提取欄位資訊並豐富模組定義
        /// </summary>
        private void EnrichModulesWithFields(TaskPlan taskPlan, AnalysisResult analysisResult)
        {
            _logger.LogInformation("🔍 開始提取模組欄位資訊...");

            foreach (var module in taskPlan.Modules)
            {
                // 尋找對應的 SystemFunction
                var systemFunction = analysisResult.AnalyzedFiles
                    .SelectMany(f => f.SystemFunctions ?? new List<SystemFunction>())
                    .FirstOrDefault(sf => sf.FunctionName.Contains(module.Name) || 
                                        module.Name.Contains(sf.FunctionName));

                if (systemFunction != null)
                {
                    _logger.LogInformation("  📋 找到功能: {FunctionName}", systemFunction.FunctionName);
                    
                    // 🆕 傳遞手動新增標記
                    module.IsManuallyAdded = systemFunction.IsManuallyAdded;
                    if (module.IsManuallyAdded)
                    {
                        _logger.LogInformation("  📝 此功能為使用者手動新增，將由 LLM 基於文字描述生成程式碼");
                    }
                    
                    // ✨ 優先使用前端編輯後的 FrontendUI (如果存在)
                    List<UIElement> allUIElements;
                    
                    if (!string.IsNullOrWhiteSpace(systemFunction.FrontendUI))
                    {
                        _logger.LogInformation("  ✅ 使用前端編輯的 FrontendUI (長度: {Length} 字元)", systemFunction.FrontendUI.Length);
                        
                        // 🆕 保存完整的 FrontendUI 到模組,供 DeveloperAgent 使用
                        module.UIDescription = systemFunction.FrontendUI;
                        
                        // 從 FrontendUI 解析欄位
                        allUIElements = ParseUIElementsFromUIDescription(systemFunction.FrontendUI, systemFunction.FunctionName);
                        
                        // 提取輸入欄位
                        module.InputFields = ExtractInputFieldsFromUIElements(allUIElements);
                        _logger.LogInformation("    ✅ 提取 {Count} 個輸入欄位", module.InputFields.Count);
                        
                        // 🆕 提取輸出欄位 (資料顯示元件)
                        module.OutputFields = ExtractOutputFieldsFromUIElements(allUIElements);
                        _logger.LogInformation("    ✅ 提取 {Count} 個輸出欄位", module.OutputFields.Count);
                        
                        // FrontendUI 模式下,業務規則和 UI 提示需要從其他來源提取
                        // 這裡先設為空列表,後續可以從 SystemFunction.Description 或其他欄位解析
                        module.BusinessRules = new List<string>();
                        module.UIHints = new List<string>();
                        
                        _logger.LogInformation("    💡 FrontendUI 模式:業務規則和 UI 提示需額外處理");
                    }
                    else
                    {
                        _logger.LogInformation("  📄 使用原始 PageFunctions.UIElements");
                        // 尋找對應的 View 檔案 (包含 PageFunctions)
                        var viewFile = analysisResult.AnalyzedFiles
                            .FirstOrDefault(f => f.PageFunctions != null && 
                                               f.PageFunctions.Any(pf => 
                                                   pf.FunctionName.Contains(module.Name) || 
                                                   module.Name.Contains(pf.FunctionName)));

                        if (viewFile?.PageFunctions != null)
                        {
                            var pageFunction = viewFile.PageFunctions.First();
                            
                            // 提取輸入欄位
                            module.InputFields = ExtractInputFieldsFromUIElements(pageFunction.UIElements);
                            _logger.LogInformation("    ✅ 提取 {Count} 個輸入欄位", module.InputFields.Count);

                            // 提取輸出欄位 (優先從表格欄位UIElements，否則從表格Purpose解析)
                            var tableElement = pageFunction.UIElements?
                                .FirstOrDefault(e => e.ElementType == "表格");
                            
                            if (tableElement != null)
                            {
                                // 傳入 pageFunction.UIElements 以支援表格欄位提取
                                module.OutputFields = ParseOutputFieldsFromPurpose(tableElement.Purpose, pageFunction.UIElements);
                                _logger.LogInformation("    ✅ 提取 {Count} 個輸出欄位", module.OutputFields.Count);
                            }

                            // 提取業務規則和UI提示
                            ExtractBusinessRulesAndHints(module, pageFunction, viewFile);
                        }
                        else
                        {
                            _logger.LogWarning("    ⚠️ 未找到對應的 View 檔案");
                        }
                    }
                }
                else
                {
                    // 🆕 對於手動新增的功能，沒有對應的 SystemFunction 是正常的
                    // 檢查模組名稱是否看起來像手動新增的 (FUNC_ 前綴或沒有找到相關頁面)
                    _logger.LogInformation("  📝 未找到對應的 SystemFunction: {ModuleName}，將由 LLM 基於描述生成新程式碼", module.Name);
                    module.IsManuallyAdded = true;  // 標記為手動新增，讓 LLM 生成全新程式碼
                }
            }

            _logger.LogInformation("✅ 欄位資訊提取完成");
        }

        /// <summary>
        /// 從 PageFunctions 和 FileAnalysisResult 提取業務規則和UI提示
        /// </summary>
        private void ExtractBusinessRulesAndHints(TaskPlanModule module, PageFunction pageFunction, FileAnalysisResult viewFile)
        {
            // 1. 從 PageFunction.Description 提取業務規則
            if (!string.IsNullOrWhiteSpace(pageFunction.Description))
            {
                // 優先提取帶有特殊標記的句子（※、⚠️）
                var markedSentences = System.Text.RegularExpressions.Regex.Matches(
                    pageFunction.Description, 
                    @"[※⚠️][^。；\n]+[。；]?"
                );
                
                foreach (System.Text.RegularExpressions.Match match in markedSentences)
                {
                    module.BusinessRules.Add(match.Value.Trim());
                }
                
                // 再提取包含關鍵字的句子
                var sentences = pageFunction.Description.Split(new[] { '。', '；', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var sentence in sentences)
                {
                    var trimmed = sentence.Trim();
                    // 跳過已經透過標記提取的句子
                    if (trimmed.StartsWith("※") || trimmed.StartsWith("⚠"))
                        continue;
                        
                    if (trimmed.Contains("規則") || trimmed.Contains("密碼") || 
                        trimmed.Contains("驗證") || trimmed.Contains("計算") ||
                        trimmed.Contains("必須") || trimmed.Contains("不可") ||
                        trimmed.Contains("限制") || trimmed.Contains("條件"))
                    {
                        module.BusinessRules.Add(trimmed);
                    }
                }
            }

            // 2. 從 UIElements 提取帶有 ※ 或 ⚠️ 的提示訊息
            if (pageFunction.UIElements != null)
            {
                foreach (var element in pageFunction.UIElements)
                {
                    if (element.ElementType == "提示文字" || element.ElementType == "說明文字" ||
                        element.Purpose.Contains("※") || element.Purpose.Contains("⚠") ||
                        element.Purpose.Contains("注意") || element.Purpose.Contains("提醒"))
                    {
                        module.UIHints.Add(element.Purpose.Trim());
                    }
                }
            }

            // 3. 從 ClassSummary 或 QualityAnalysis 提取重要提示
            if (!string.IsNullOrWhiteSpace(viewFile.ClassSummary))
            {
                var summaryLines = viewFile.ClassSummary.Split('\n');
                foreach (var line in summaryLines)
                {
                    if (line.Contains("密碼") || line.Contains("※") || 
                        line.Contains("重要") || line.Contains("必須"))
                    {
                        module.BusinessRules.Add(line.Trim());
                    }
                }
            }

            // 4. 從 QualityAnalysis.Security 提取安全相關規則
            if (viewFile.QualityAnalysis?.Security != null)
            {
                var securityText = viewFile.QualityAnalysis.Security;
                if (securityText.Contains("密碼") || securityText.Contains("加密") || 
                    securityText.Contains("驗證") || securityText.Contains("身分證"))
                {
                    module.BusinessRules.Add($"安全規則: {securityText}");
                }
            }

            // 記錄提取結果
            if (module.BusinessRules.Any())
            {
                _logger.LogInformation("    📋 提取 {Count} 條業務規則", module.BusinessRules.Count);
            }
            if (module.UIHints.Any())
            {
                _logger.LogInformation("    💡 提取 {Count} 條UI提示", module.UIHints.Count);
            }
        }

          

        private TaskPlan ParseTaskPlan(string llmResponse, AnalysisResult analysisResult)
        {
            _logger.LogInformation("📊 解析 LLM 回應的任務規劃...");

            try
            {
                // 記錄原始回應的前 500 字元用於除錯
                var preview = llmResponse.Length > 500 ? llmResponse.Substring(0, 500) : llmResponse;
                _logger.LogDebug("LLM 回應預覽: {Preview}", preview);

                // 步驟 1: 提取 JSON 內容 (支援多種格式)
                string jsonContent = ExtractJsonContent(llmResponse);

                if (string.IsNullOrWhiteSpace(jsonContent))
                {
                    _logger.LogWarning("⚠️ 無法從 LLM 回應中提取有效的 JSON,使用預設任務規劃");
                    _logger.LogDebug("完整 LLM 回應:\n{Response}", llmResponse);
                    return CreateDefaultTaskPlan(analysisResult);
                }

                _logger.LogDebug("提取的 JSON 內容: {Json}", jsonContent.Length > 200 ? jsonContent.Substring(0, 200) + "..." : jsonContent);

                // 步驟 2: 反序列化 JSON
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true,
                    ReadCommentHandling = JsonCommentHandling.Skip
                };

                var parsedPlan = JsonSerializer.Deserialize<TaskPlanJson>(jsonContent, options);

                if (parsedPlan == null)
                {
                    _logger.LogWarning("⚠️ JSON 解析結果為 null,使用預設任務規劃");
                    return CreateDefaultTaskPlan(analysisResult);
                }

                // 轉換為 TaskPlan 物件
                var taskPlan = new TaskPlan
                {
                    ProjectName = parsedPlan.ProjectName ?? analysisResult.ProjectName,
                    DefaultNamespace = parsedPlan.DefaultNamespace ?? DetermineDefaultNamespace(analysisResult.ProjectName),
                    ModuleSummary = parsedPlan.ModuleSummary ?? string.Empty,
                    OverallSummary = parsedPlan.OverallSummary ?? string.Empty,
                    Modules = parsedPlan.Modules?.Select(m => new TaskPlanModule
                    {
                        Name = m.Name ?? string.Empty,
                        Description = m.Description ?? string.Empty,
                        RelatedClasses = m.RelatedClasses ?? new List<string>(),
                        Features = m.Features ?? new List<string>(),
                        Priority = m.Priority,
                        Complexity = m.Complexity ?? "Medium"
                    }).ToList() ?? new List<TaskPlanModule>(),
                    Tasks = parsedPlan.Tasks?.Select(t => new AgentTask
                    {
                        TaskId = t.TaskId,
                        AgentName = t.AgentName ?? string.Empty,
                        Title = t.Title ?? string.Empty,
                        Description = t.Description ?? string.Empty,
                        RelatedModules = t.RelatedModules ?? new List<string>(),
                        Dependencies = t.Dependencies ?? new List<int>(),
                        ExpectedOutput = t.GetExpectedOutputAsString(),
                        Priority = t.Priority
                    }).ToList() ?? new List<AgentTask>()
                };

                // ✨ 從中介 JSON 提取欄位資訊
                EnrichModulesWithFields(taskPlan, analysisResult);

                _logger.LogInformation("✅ 成功解析任務規劃");
                return taskPlan;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 解析任務規劃時發生錯誤,使用預設規劃");
                return CreateDefaultTaskPlan(analysisResult);
            }
        }

        /// <summary>
        /// 從 LLM 回應中提取 JSON 內容 (支援多種格式)
        /// </summary>
        private string ExtractJsonContent(string llmResponse)
        {
            if (string.IsNullOrWhiteSpace(llmResponse))
            {
                return string.Empty;
            }

            // 方法 1: 提取 ```json ... ``` 標記中的內容
            var jsonCodeBlockPattern = @"```json\s*(\{[\s\S]*?\})\s*```";
            var match = System.Text.RegularExpressions.Regex.Match(llmResponse, jsonCodeBlockPattern, System.Text.RegularExpressions.RegexOptions.Multiline);
            if (match.Success)
            {
                _logger.LogDebug("✅ 使用方法 1: 從 ```json 標記提取");
                return match.Groups[1].Value.Trim();
            }

            // 方法 2: 提取 ``` ... ``` 標記中的內容 (無 json 關鍵字)
            var codeBlockPattern = @"```\s*(\{[\s\S]*?\})\s*```";
            match = System.Text.RegularExpressions.Regex.Match(llmResponse, codeBlockPattern, System.Text.RegularExpressions.RegexOptions.Multiline);
            if (match.Success)
            {
                _logger.LogDebug("✅ 使用方法 2: 從 ``` 標記提取");
                return match.Groups[1].Value.Trim();
            }

            // 方法 3: 尋找第一個 { 到最後一個 } 的內容
            var firstBrace = llmResponse.IndexOf('{');
            var lastBrace = llmResponse.LastIndexOf('}');
            
            if (firstBrace >= 0 && lastBrace > firstBrace)
            {
                var jsonCandidate = llmResponse.Substring(firstBrace, lastBrace - firstBrace + 1);
                
                // 驗證是否為有效的 JSON 開頭
                if (jsonCandidate.TrimStart().StartsWith("{"))
                {
                    _logger.LogDebug("✅ 使用方法 3: 從第一個 {{ 到最後一個 }}");
                    return jsonCandidate.Trim();
                }
            }

            // 方法 4: 移除常見的 LLM 回應前綴 (例如: "好的,以下是..." 或 "Here is the JSON...")
            var lines = llmResponse.Split('\n');
            var jsonStartIndex = -1;
            
            for (int i = 0; i < lines.Length; i++)
            {
                var trimmedLine = lines[i].Trim();
                if (trimmedLine.StartsWith("{") || trimmedLine == "```json" || trimmedLine == "```")
                {
                    jsonStartIndex = i;
                    break;
                }
            }

            if (jsonStartIndex >= 0)
            {
                var remainingContent = string.Join("\n", lines.Skip(jsonStartIndex));
                
                // 遞歸呼叫,使用剩餘內容再次嘗試提取
                if (remainingContent != llmResponse) // 避免無限遞歸
                {
                    _logger.LogDebug("✅ 使用方法 4: 跳過前綴文字,從第 {Index} 行開始", jsonStartIndex);
                    return ExtractJsonContent(remainingContent);
                }
            }

            // 都失敗了,返回空字串
            _logger.LogWarning("⚠️ 所有 JSON 提取方法都失敗");
            return string.Empty;
        }

        /// <summary>
        /// 根據專案名稱決定預設命名空間
        /// </summary>
        /// <summary>
        /// 🔍 從基礎專案讀取實際命名空間 (2025-11-02 修正)
        /// 
        /// 核心原則: 這是「擴展模式」,必須使用基礎專案的實際命名空間
        /// 優先級: 
        ///   1. 從 Views/_ViewImports.cshtml 讀取 @using 指令
        ///   2. 從任何 .cs 檔案讀取 namespace 宣告
        ///   3. 預設使用 MyDashboardApp
        /// </summary>
        private string DetermineDefaultNamespace(string projectName)
        {
            const string BASE_PROJECT_PATH = @"c:\Users\pinchenglin\Desktop\輩分\VibeCoding\MyDashboardApp";
            
            _logger.LogInformation("🔍 [擴展模式] 從基礎專案讀取實際命名空間: {BasePath}", BASE_PROJECT_PATH);
            
            // 📋 策略 1: 從 _ViewImports.cshtml 讀取 (最可靠)
            var viewImportsPath = Path.Combine(BASE_PROJECT_PATH, "Views", "_ViewImports.cshtml");
            if (File.Exists(viewImportsPath))
            {
                try
                {
                    var content = File.ReadAllText(viewImportsPath);
                    // 尋找 @using XXX 模式 (第一行通常是根命名空間)
                    var match = System.Text.RegularExpressions.Regex.Match(content, @"@using\s+([A-Za-z_][A-Za-z0-9_\.]*)\s*$", System.Text.RegularExpressions.RegexOptions.Multiline);
                    if (match.Success)
                    {
                        var ns = match.Groups[1].Value;
                        // 排除子命名空間 (如 XXX.Models)
                        if (!ns.Contains("."))
                        {
                            _logger.LogInformation("✅ 從 _ViewImports.cshtml 讀取到命名空間: {Namespace}", ns);
                            return ns;
                        }
                        else
                        {
                            // 取根命名空間 (XXX.Models → XXX)
                            var rootNs = ns.Split('.')[0];
                            _logger.LogInformation("✅ 從 _ViewImports.cshtml 推導根命名空間: {Namespace}", rootNs);
                            return rootNs;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ 無法讀取 _ViewImports.cshtml");
                }
            }
            
            // 📋 策略 2: 從任何 Controller 檔案讀取
            var controllersPath = Path.Combine(BASE_PROJECT_PATH, "Controllers");
            if (Directory.Exists(controllersPath))
            {
                var csFiles = Directory.GetFiles(controllersPath, "*.cs");
                foreach (var csFile in csFiles)
                {
                    try
                    {
                        var content = File.ReadAllText(csFile);
                        var match = System.Text.RegularExpressions.Regex.Match(content, @"namespace\s+([A-Za-z_][A-Za-z0-9_\.]*)\s*$", System.Text.RegularExpressions.RegexOptions.Multiline);
                        if (match.Success)
                        {
                            var ns = match.Groups[1].Value;
                            // XXX.Controllers → XXX
                            var rootNs = ns.Contains(".") ? ns.Split('.')[0] : ns;
                            _logger.LogInformation("✅ 從 Controller 檔案讀取到根命名空間: {Namespace} (來源: {File})", rootNs, Path.GetFileName(csFile));
                            return rootNs;
                        }
                    }
                    catch { /* 忽略讀取錯誤 */ }
                }
            }
            
            // 📋 策略 3: 預設值
            _logger.LogWarning("⚠️ 無法從基礎專案讀取命名空間,使用預設值: MyDashboardApp");
            return "MyDashboardApp";
        }

        private TaskPlan CreateDefaultTaskPlan(AnalysisResult analysisResult)
        {
            _logger.LogInformation("📋 生成預設任務規劃...");

            var taskPlan = new TaskPlan
            {
                ProjectName = analysisResult.ProjectName,
                DefaultNamespace = DetermineDefaultNamespace(analysisResult.ProjectName),
                ModuleSummary = "系統包含多個功能模組,將基於現有的 MyDashboardApp 進行擴展。",
                OverallSummary = "本專案將透過多階段 AI Agent 流程,在現有的 MyDashboardApp 基礎上添加新功能模組,並更新 Dashboard 首頁整合這些功能。",
                Modules = new List<TaskPlanModule>
                {
                    new TaskPlanModule
                    {
                        Name = "核心業務模組",
                        Description = "包含主要業務邏輯",
                        RelatedClasses = new List<string> { "待分析" },
                        Features = new List<string> { "業務功能處理" },
                        Priority = 1,
                        Complexity = "Medium"
                    }
                },
                Tasks = new List<AgentTask>
                {
                    new AgentTask
                    {
                        TaskId = 1,
                        AgentName = "ArchitectAgent",
                        Title = "設計系統架構",
                        Description = "設計 ASP.NET Core MVC 的整體架構",
                        RelatedModules = new List<string> { "所有模組" },
                        Dependencies = new List<int>(),
                        ExpectedOutput = "SystemArchitecture",
                        Priority = 1
                    },
                    new AgentTask
                    {
                        TaskId = 2,
                        AgentName = "BusinessAnalystAgent",
                        Title = "分析業務邏輯",
                        Description = "分析業務邏輯和資料流",
                        RelatedModules = new List<string> { "所有模組" },
                        Dependencies = new List<int> { 1 },
                        ExpectedOutput = "BusinessLogic",
                        Priority = 1
                    },
                    new AgentTask
                    {
                        TaskId = 3,
                        AgentName = "UIDesignerAgent",
                        Title = "設計 UI/UX 並整合 Dashboard",
                        Description = "設計使用者介面和體驗，規劃如何整合到現有的 MyDashboardApp",
                        RelatedModules = new List<string> { "所有模組" },
                        Dependencies = new List<int> { 2 },
                        ExpectedOutput = "UIDesign",
                        Priority = 1
                    },
                    new AgentTask
                    {
                        TaskId = 4,
                        AgentName = "DeveloperAgent",
                        Title = "更新 Dashboard 首頁整合",
                        Description = "修改 Dashboard/Index.cshtml，將功能區塊卡片更新為實際功能的入口",
                        RelatedModules = new List<string> { "Dashboard整合" },
                        Dependencies = new List<int> { 1, 2, 3 },
                        ExpectedOutput = "更新的 Dashboard 首頁",
                        Priority = 1
                    },
                    new AgentTask
                    {
                        TaskId = 5,
                        AgentName = "DeveloperAgent",
                        Title = "生成功能模組程式碼",
                        Description = "為識別出的功能模組生成完整的 Controller, Views, Models",
                        RelatedModules = new List<string> { "所有模組" },
                        Dependencies = new List<int> { 1, 2, 3, 4 },
                        ExpectedOutput = "完整程式碼",
                        Priority = 2
                    }
                }
            };

            return taskPlan;
        }

        // JSON 反序列化用的內部類別
        private class TaskPlanJson
        {
            public string? ProjectName { get; set; }
            public string? DefaultNamespace { get; set; }
            public string? ModuleSummary { get; set; }
            public string? OverallSummary { get; set; }
            public List<ModuleJson>? Modules { get; set; }
            public List<TaskJson>? Tasks { get; set; }
        }

        private class ModuleJson
        {
            public string? Name { get; set; }
            public string? Description { get; set; }
            public List<string>? RelatedClasses { get; set; }
            public List<string>? Features { get; set; }
            public int Priority { get; set; }
            public string? Complexity { get; set; }
        }

        private class TaskJson
        {
            public int TaskId { get; set; }
            public string? AgentName { get; set; }
            public string? Title { get; set; }
            public string? Description { get; set; }
            public List<string>? RelatedModules { get; set; }
            public List<int>? Dependencies { get; set; }
            
            // 使用 JsonElement 來處理可能是字串或陣列的情況
            public JsonElement? ExpectedOutput { get; set; }
            
            public int Priority { get; set; }
            
            // 輔助方法: 將 ExpectedOutput 轉換為字串
            public string GetExpectedOutputAsString()
            {
                if (ExpectedOutput == null || ExpectedOutput.Value.ValueKind == JsonValueKind.Null)
                {
                    return string.Empty;
                }
                
                if (ExpectedOutput.Value.ValueKind == JsonValueKind.String)
                {
                    return ExpectedOutput.Value.GetString() ?? string.Empty;
                }
                
                if (ExpectedOutput.Value.ValueKind == JsonValueKind.Array)
                {
                    // 如果是陣列,將所有元素用逗號連接
                    var items = ExpectedOutput.Value.EnumerateArray()
                        .Select(e => e.GetString() ?? string.Empty)
                        .Where(s => !string.IsNullOrWhiteSpace(s));
                    return string.Join(", ", items);
                }
                
                // 其他情況,返回 JSON 字串
                return ExpectedOutput.Value.ToString();
            }
        }

        /// <summary>
        /// 從前端編輯的 UIDescription 文字解析出 UIElement 結構
        /// UIDescription 格式: "標籤「EmployeeNoLabel」- 顯示文字 '員工編號'; 資料顯示「EmpID」- 顯示目前登入員工的編號"
        /// </summary>
        private List<UIElement> ParseUIElementsFromUIDescription(string uiDescription, string functionName)
        {
            var elements = new List<UIElement>();
            
            if (string.IsNullOrWhiteSpace(uiDescription))
                return elements;
            
            _logger.LogDebug("  🔍 解析 UIDescription: {Preview}...", uiDescription.Substring(0, Math.Min(200, uiDescription.Length)));
            
            // 分割各個元件描述 (以分號或句號分隔)
            var componentDescriptions = uiDescription.Split(new[] { ';', '。' }, StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var desc in componentDescriptions)
            {
                var trimmed = desc.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    continue;
                
                // 🚫 跳過 ValidationSummary 和其他非表單元件
                if (trimmed.Contains("ValidationSummary", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Contains("顯示表單驗證錯誤", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Contains("顯示錯誤訊息", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Contains("提示文字", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogDebug("    ⏭️ 跳過非表單元件: {Component}", trimmed.Substring(0, Math.Min(50, trimmed.Length)));
                    continue;
                }
                
                // 提取元件類型和名稱: "標籤「EmployeeNoLabel」", "下拉選單「ClockInWayType」", "按鈕「btnSubmit」"
                var elementType = "資料顯示"; // 預設類型
                var elementName = "";
                
                // 識別元件類型關鍵字
                if (trimmed.StartsWith("標籤")) elementType = "標籤";
                else if (trimmed.StartsWith("輸入框") || trimmed.Contains("輸入框")) elementType = "輸入框";
                else if (trimmed.StartsWith("下拉選單") || trimmed.Contains("下拉選單")) elementType = "下拉選單";
                else if (trimmed.StartsWith("按鈕") || trimmed.Contains("按鈕")) elementType = "按鈕";
                else if (trimmed.StartsWith("資料顯示") || trimmed.Contains("資料顯示")) elementType = "資料顯示";
                else if (trimmed.StartsWith("清單") || trimmed.Contains("清單")) elementType = "清單";
                else if (trimmed.StartsWith("日期選擇器") || trimmed.Contains("日期")) elementType = "日期選擇器";
                else if (trimmed.StartsWith("時間選擇器") || trimmed.Contains("時間")) elementType = "時間選擇器";
                else if (trimmed.StartsWith("複選框") || trimmed.Contains("複選")) elementType = "複選框";
                
                // 提取名稱 (「...」之間的文字)
                var nameMatch = System.Text.RegularExpressions.Regex.Match(trimmed, @"[「『]([^」』]+)[」』]");
                if (nameMatch.Success)
                {
                    elementName = nameMatch.Groups[1].Value;
                }
                
                // 提取用途描述 (- 之後的文字)
                var purpose = trimmed;
                var dashIndex = trimmed.IndexOf("-");
                if (dashIndex > 0)
                {
                    purpose = trimmed.Substring(dashIndex + 1).Trim();
                }
                
                elements.Add(new UIElement
                {
                    ElementType = elementType,
                    ElementName = elementName,
                    Purpose = purpose
                });
                
                _logger.LogDebug("    ✅ 解析元件: {Type} - {Name}", elementType, elementName);
            }
            
            _logger.LogInformation("  ✅ 從 UIDescription 解析出 {Count} 個 UI 元件", elements.Count);
            return elements;
        }
    }
}
