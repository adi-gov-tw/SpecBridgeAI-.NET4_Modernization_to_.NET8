using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// 階段 4: 程式設計師 Agent
    /// 負責根據前三階段的設計生成高品質程式碼
    /// </summary>
    public class DeveloperAgent
    {
        private readonly ILogger<DeveloperAgent> _logger;
        private readonly ILLMProviderService _llmService;
        private readonly IMinimalProjectTemplateService _templateService;
        private readonly CodeSyntaxValidatorService _syntaxValidator;
        private readonly LLMPromptRulesService _rulesService;

        public DeveloperAgent(
            ILogger<DeveloperAgent> logger,
            ILLMProviderService llmService,
            IMinimalProjectTemplateService templateService,
            CodeSyntaxValidatorService syntaxValidator,
            LLMPromptRulesService rulesService)
        {
            _logger = logger;
            _llmService = llmService;
            _templateService = templateService;
            _syntaxValidator = syntaxValidator;
            _rulesService = rulesService;
        }

        public async Task<ConversionResult> GenerateCode(
            TaskPlan taskPlan,
            ArchitectureDesign architecture,
            BusinessLogicAnalysis businessLogic,
            UIDesign uiDesign)
        {
            _logger.LogInformation("👨‍💻 階段 4: 程式設計師開始生成程式碼...");

            // 1. 建立基礎專案
            var request = new ConversionUploadRequest
            {
                TempDirectory = architecture.ProjectName,
                OutputDirectory = architecture.OutputDirectory,
                TargetFramework = "net8.0"
            };
            var baseProject = await _templateService.CreateMinimumViableProjectAsync(request);

            // 🆕 2. 按功能模組分批生成（避免 token 限制）
            var allGeneratedFiles = new List<string>();
            
            if (architecture.Features != null && architecture.Features.Any())
            {
                _logger.LogInformation($"📦 發現 {architecture.Features.Count} 個功能模組，將分批生成...");
                
                for (int i = 0; i < architecture.Features.Count; i++)
                {
                    var feature = architecture.Features[i];
                    var controllerName = feature.RelatedControllers?.FirstOrDefault() ?? feature.Name;
                    _logger.LogInformation($"\n🔨 [{i + 1}/{architecture.Features.Count}] 生成模組: {feature.Name} (Controller: {controllerName})");
                    
                    // 為當前功能建立臨時的 Architecture
                    var featureArchitecture = new ArchitectureDesign
                    {
                        ProjectName = architecture.ProjectName,
                        OutputDirectory = architecture.OutputDirectory,
                        Features = new List<FeatureItem> { feature },
                        FileManifest = architecture.FileManifest?
                            .Where(f => f.FeatureName == feature.Name)
                            .ToList() ?? new List<FileManifestItem>()
                    };
                    
                    // 生成當前功能的程式碼 (使用輕量級 prompt 避免 token 超限)
                    var prompt = BuildLightweightDeveloperPrompt(taskPlan, featureArchitecture, feature, baseProject);
                    prompt = _rulesService.AppendRulesToPrompt(prompt, "DeveloperAgent");
                    
                    _logger.LogInformation($"📝 發送 {feature.Name} 程式碼生成請求到 LLM...");
                    var llmResponse = await _llmService.SendRequestAsync(prompt);

                    _logger.LogInformation($"📊 解析 {feature.Name} 生成的程式碼...");
                    var generatedFiles = ParseGeneratedCode(llmResponse, baseProject);
                    
                    _logger.LogInformation($"✅ {feature.Name} 生成完成: {generatedFiles.Count} 個檔案");
                    allGeneratedFiles.AddRange(generatedFiles);
                    
                    // 短暫延遲避免 API 限流
                    if (i < architecture.Features.Count - 1)
                    {
                        await Task.Delay(500);
                    }
                }
                
                _logger.LogInformation($"\n📦 所有模組生成完成，總計: {allGeneratedFiles.Count} 個檔案");
                
                // 🆕 統一生成完整的 NavigationService (包含所有功能模組)
                _logger.LogInformation("\n🧭 生成完整的 NavigationService...");
                var navigationServiceFile = GenerateCompleteNavigationService(taskPlan, architecture, baseProject);
                if (!string.IsNullOrEmpty(navigationServiceFile))
                {
                    allGeneratedFiles.Add(navigationServiceFile);
                    _logger.LogInformation("✅ NavigationService 生成完成，包含 {Count} 個功能模組", architecture.Features.Count + 1); // +1 for Dashboard
                }
                
                // 🔐 CSP 安全修正：生成外部 JavaScript 檔案，避免使用 unsafe-inline
                _logger.LogInformation("\n📜 生成 form-utils.js (CSP 安全修正)...");
                var formUtilsFile = GenerateFormUtilsScript(baseProject, taskPlan);
                if (!string.IsNullOrEmpty(formUtilsFile))
                {
                    allGeneratedFiles.Add(formUtilsFile);
                    _logger.LogInformation("✅ form-utils.js 生成完成，所有表單事件已移至外部腳本");
                }
            }
            else
            {
                // 備選方案：一次性生成（向後兼容）
                _logger.LogInformation("⚠️ 未找到 Features 清單，使用傳統一次性生成模式");
                var prompt = BuildDeveloperPrompt(taskPlan, architecture, businessLogic, uiDesign, baseProject);
                prompt = _rulesService.AppendRulesToPrompt(prompt, "DeveloperAgent");
                
                _logger.LogInformation("📝 發送程式碼生成請求到 LLM...");
                var llmResponse = await _llmService.SendRequestAsync(prompt);

                _logger.LogInformation("📊 解析生成的程式碼...");
                allGeneratedFiles = ParseGeneratedCode(llmResponse, baseProject);
            }

            // 3. 驗證檔案清單 (規格驅動開發核心) - 暫時停用
            // if (architecture.FileManifest != null && architecture.FileManifest.Any())
            // {
            //     ValidateGeneratedFilesAgainstManifest(allGeneratedFiles, architecture.FileManifest, baseProject.OutputDirectory);
            // }

            // 4. 驗證依賴關係 (確保所有引用的類型都存在)
            _logger.LogInformation("🔍 驗證類型依賴關係...");
            ValidateTypeDependencies(baseProject.OutputDirectory);

            // 5. 驗證 Controller-Service 注入 (Rule 1.5.15)
            _logger.LogInformation("🔍 驗證 Controller-Service 注入...");
            ValidateControllerServiceInjection(baseProject.OutputDirectory);

            _logger.LogInformation($"📦 基礎專案檔案數: {baseProject.ResultFiles.Count}");
            _logger.LogInformation($"📝 新生成檔案數: {allGeneratedFiles.Count}");
            
            baseProject.ResultFiles.AddRange(allGeneratedFiles);
            baseProject.ResultFiles = baseProject.ResultFiles.Distinct().ToList();

            _logger.LogInformation($"✅ 程式碼生成完成 - 總計: {baseProject.ResultFiles.Count} 個檔案 (基礎 + 新生成)");
            _logger.LogInformation($"   📄 包含: Program.cs, .csproj, Controllers, Services, Models, Views");
            
            return baseProject;
        }

        /// <summary>
        /// 輕量級 Prompt 建構器 - 專為分批生成設計,只包含必要的核心規則
        /// </summary>
        private string BuildLightweightDeveloperPrompt(
            TaskPlan taskPlan,
            ArchitectureDesign architecture,
            FeatureItem feature,
            ConversionResult baseProject)
        {
            var defaultNamespace = taskPlan.DefaultNamespace ?? "ConvertedProject";
            
            // 只生成當前功能的檔案清單
            var featureFileManifest = architecture.FileManifest != null && architecture.FileManifest.Any()
                ? GenerateFileManifestTable(architecture.FileManifest)
                : "請依據功能描述生成必要的檔案";
            
            // 🆕 從 TaskPlan 中找到對應的模組資訊
            var module = taskPlan.Modules?.FirstOrDefault(m => 
                m.Name == feature.Name || 
                feature.Name.Contains(m.Name) || 
                m.Name.Contains(feature.Name));
            
            // 🆕 生成輸入欄位表格
            var inputFieldsTable = module?.InputFields != null && module.InputFields.Any()
                ? GenerateFieldDefinitionTable(module.InputFields, "輸入欄位")
                : "**無明確輸入欄位定義**";
            
            // 🆕 生成輸出欄位表格
            var outputFieldsTable = module?.OutputFields != null && module.OutputFields.Any()
                ? GenerateFieldDefinitionTable(module.OutputFields, "輸出欄位")
                : "**無明確輸出欄位定義**";
            
            // 🆕 生成業務規則列表
            var businessRulesList = module?.BusinessRules != null && module.BusinessRules.Any()
                ? string.Join("\n", module.BusinessRules.Select((rule, i) => $"  {i + 1}. {rule}"))
                : "  (無明確業務規則)";
            
            // 🆕 生成 UI 提示列表
            var uiHintsList = module?.UIHints != null && module.UIHints.Any()
                ? string.Join("\n", module.UIHints.Select((hint, i) => $"  {i + 1}. {hint}"))
                : "  (無 UI 提示)";
            
            // 🆕 生成 ErrorCodes 區塊
            var errorCodesSection = "";
            if (taskPlan.ErrorCodes != null && taskPlan.ErrorCodes.Any())
            {
                var errorCodesList = string.Join("\n", taskPlan.ErrorCodes.Select(code => $"  - {code}"));
                errorCodesSection = $@"== 🚨 錯誤代碼規範 (ErrorCodes) ==

以下是專案定義的錯誤代碼，請在生成程式碼時使用這些錯誤碼：

{errorCodesList}

**必須遵守的錯誤處理規則**:
1. **建立 ErrorCodes 常數類別** (如果尚未存在):
   - 路徑: `Models/ErrorCodes.cs`
   - 為每個錯誤碼建立對應的常數
   
2. **在 Service 層使用錯誤碼**:
   - 驗證失敗時返回對應的錯誤碼
   - 使用 ErrorCodes 常數而非硬編碼字串

3. **在 Controller 層處理錯誤**:
   - 根據錯誤碼設定適當的 HTTP 狀態碼
   - 回傳結構化的錯誤回應

4. **在 View 中顯示錯誤訊息**:
   - 使用 TempData 或 ViewBag 傳遞錯誤訊息
   - 顯示使用者友善的錯誤描述

";
            }
            
            // 🆕 獲取 UIDescription (完整的 UI 元件描述)
            var uiDescription = module?.UIDescription ?? string.Empty;
            var uiDescriptionSection = !string.IsNullOrWhiteSpace(uiDescription)
                ? $@"== 🎨 UI 元件詳細描述 (CRITICAL - 必須嚴格遵守此佈局) ==

{uiDescription}

**重要**:
- 以上描述了頁面上每個 UI 元件的類型、名稱和用途
- 「資料顯示」類型的元件應在表單區域上方顯示，不是放在表格內
- 「標籤」類型的元件顯示靜態文字標題
- 「下拉選單」、「輸入框」等為使用者輸入的表單元件
- 「按鈕」用於觸發操作
- 頁面佈局應參照這些描述的順序和位置關係
"
                : "";
            
            var prompt = $@"你是資深 .NET 開發工程師。現在需要為 **{feature.Name}** 功能生成程式碼。

== 📋 基本資訊 ==

**專案命名空間**: `{defaultNamespace}`
**功能名稱**: {feature.Name}
**功能類型**: {feature.Type}
**功能描述**: {feature.Description}

**相關檔案**:
- Controllers: {string.Join(", ", feature.RelatedControllers ?? new List<string>())}
- Services: {string.Join(", ", feature.RelatedServices ?? new List<string>())}
- Models: {string.Join(", ", feature.RelatedModels ?? new List<string>())}
- Views: {string.Join(", ", feature.RelatedViews ?? new List<string>())}

{uiDescriptionSection}

== 🔑 欄位定義 (CRITICAL - 必須嚴格遵守) ==

{inputFieldsTable}

{outputFieldsTable}

**ViewModel 生成規則**:
1. **必須包含所有 InputFields** - 每個輸入欄位對應一個屬性 (用於使用者輸入)
2. **必須包含所有 OutputFields** - 用於在頁面上顯示靜態資料 (如員工資訊、系統資料等)
3. 屬性名稱使用 **Name** 欄位 (英文PascalCase)
4. 屬性類型使用 **DataType** 欄位
5. 添加 `[Display(Name = ""DisplayName"")]` 屬性標註

**View 生成規則**:
1. **OutputFields 是靜態顯示欄位** - 應在表單上方以標籤+值的形式顯示，不是放在表格內
2. **InputFields 是使用者輸入欄位** - 以表單控制項呈現
3. 使用 **DisplayName** 作為標籤文字
4. 參考 UIDescription 中描述的佈局順序和位置關係

⚠️ **嚴禁將 UI 規格描述文字直接顯示在頁面上**:
- ❌ 不要把「選擇簽到/簽退方式（例如：上班、下班、外勤等），為必填欄位」當成 label
- ❌ 不要把「多選部門清單，供使用者篩選假單所屬部門」這樣的規格描述當成 label 顯示
- ❌ 不要顯示「例如：...」「（例如：...）」「為必填欄位」這類描述
- ❌ 不要顯示元件 ID 名稱如「DepartmentListData」、「ClockInWayType」
- ❌ 不要顯示技術細節如「AJAX 載入」、「以逗號分隔」、「來源於 ViewBag」
- ✅ Label 只顯示簡短文字: 「簽到方式」「補卡原因」「部門」「員工」「狀態」

⚠️ **「資料顯示」欄位必須正確處理 ViewBag**:
- 規格中的「資料顯示」+「來源於 ViewBag.XXX」表示需要在 Controller 設定 ViewBag，View 中顯示
- 🔴 禁止: `HttpContext.Session.GetString()` - 會報錯 ""Session has not been configured""
- ✅ 正確: `ViewBag.EmpID = User.FindFirst(""EmpID"")?.Value ?? ""E001"";`
- View: `<input type=""text"" class=""form-control"" value=""@ViewBag.EmpID"" readonly />`
- 必須顯示: 員工編號、員工姓名、所屬部門 等欄位

== 📝 業務規則 ==

{businessRulesList}

**實作要求**:
- 業務規則應在 Service 層實作驗證邏輯
- 可在 ViewModel 添加對應的 Validation Attributes
- 可在 Controller 的 POST 方法中添加自訂驗證
```

{errorCodesSection}

== 📌 核心規則 (Core Rules) ==

### 0. 表單控制項類型對應 (🔴 CRITICAL - 最高優先級)

**⚠️ 這是最常見的錯誤！絕對禁止把「下拉選單」生成為「勾選框」！**

| UI 規格關鍵字 | ✅ 正確 HTML | ❌ 絕對禁止 |
|--------------|-----------|--------|
| 下拉選單、下拉式選單 | `<select class=""form-select"">` | checkbox |
| 多選下拉選單 | `<select class=""form-select"" multiple>` | 多個 checkbox |
| 勾選框、核取方塊 | `<input type=""checkbox"">` | select |
| 日期選擇器 | `<input type=""date"">` | text |

**🔴 常見錯誤欄位 - 這些都必須是 `<select>` 下拉選單：**
- 部門 (Department) → `<select>`
- 員工 (Employee) → `<select>`
- 狀態 (Status) → `<select>`
- 表單類別 (FormType) → `<select>`
- 請假類別 (LeaveType) → `<select>`
- 簽到方式 (ClockInType) → `<select>`
- 補卡原因 (Reason) → `<select>`

**🔴 表單類別/假單類別 必須包含的選項 (CRITICAL - 即使中介文件沒寫也必須生成)**:
```html
<label asp-for=""Category"" class=""form-label"">類別</label>
<select asp-for=""Category"" class=""form-select"">
    <option value="""">-- 請選擇類別 --</option>
    <option>請假單</option>
    <option>假單刪除申請單</option>
    <option>加班單</option>
    <option>加班單刪除申請單</option>
    <option>補刷卡申請單</option>
</select>
```

**注意**: 
- 使用 `Category` 作為屬性名稱 (DB 調用用此名稱)
- `<option>` 不需要 `value` 屬性，直接用文字內容作為值

**範例 - 部門、員工、狀態、類別 都是下拉選單**:
```html
<label class=""form-label"">部門</label>
<select asp-for=""DepartmentId"" class=""form-select"">
    <option value="""">請選擇</option>
</select>

<label class=""form-label"">狀態</label>
<select asp-for=""Status"" class=""form-select"">
    <option value="""">全部</option>
</select>
```

**勾選框只用於是/否選項 (布林值開關)**:
```html
<div class=""form-check"">
    <input type=""checkbox"" asp-for=""IsActive"" class=""form-check-input"" />
    <label class=""form-check-label"">啟用</label>
</div>
```

### 1. 類型與命名空間規範

**必須使用正確的類型名稱**:
- ✅ `NavigationMenuItem` (用於選單項目,不是 MenuItem)
- ✅ 使用 `{defaultNamespace}` 作為根命名空間
- ⚠️ 不要使用: MenuItem, MyNamespace, YourNamespace, ExampleProject

**Using 指示詞範例**:
```csharp
using {defaultNamespace}.Models;
using {defaultNamespace}.Services;
using {defaultNamespace}.Controllers;
```

**Razor View 範例**:
```razor
@model {defaultNamespace}.Models.YourViewModel
var menuItems = NavigationService?.GetMenuItems()?.ToList() ?? new List<NavigationMenuItem>();
```

### 2. 檔案清單規範

{featureFileManifest}

**檢查清單**:
```
□ 所有檔案路徑都符合清單
□ 所有檔案名稱都使用英文(不使用中文)
□ Controller/Service/Model 名稱與清單一致
```

### 3. 即時時間顯示 (僅限簽到/打卡功能)

**⚠️ 重要: 只在電子簽到/打卡相關的 View 中添加**

如果 **ControllerName 包含 ""ElectronicSign""、""Clock""、""Attendance"" 或 ""SignIn""**,才在該 View 加入即時時間顯示:

```razor
<!-- 實時時間卡片 -->
<div class=""card border-primary mb-4"">
    <div class=""card-body text-center"">
        <h4>現在時間</h4>
        <div id=""currentDateTime"" class=""display-4 text-primary"">載入中...</div>
        <div id=""currentDay"" class=""fs-5"">載入中...</div>
    </div>
</div>

@section Scripts {{
    <script>
        function updateDateTime() {{
            const now = new Date();
            const timeString = now.toLocaleString('zh-TW', {{
                year: 'numeric', month: '2-digit', day: '2-digit',
                hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false
            }});
            const days = ['星期日', '星期一', '星期二', '星期三', '星期四', '星期五', '星期六'];
            document.getElementById('currentDateTime').textContent = timeString;
            document.getElementById('currentDay').textContent = days[now.getDay()];
        }}
        updateDateTime();
        setInterval(updateDateTime, 1000);
    </script>
}}
```

**❌ 錯誤範例** (Dashboard 不應有時間顯示):
- Dashboard/Index.cshtml ❌
- Home/Index.cshtml ❌

**✅ 正確範例** (只有簽到頁面):
- ElectronicSign/Index.cshtml ✅
- Attendance/Clock.cshtml ✅

### 4. Service DI 註冊

**確保在 Program.cs 中註冊Service**:
```csharp
// 在 var builder = WebApplication.CreateBuilder(args); 之後:
builder.Services.AddScoped<I{InferControllerName(feature.Name, architecture)}Service, {InferControllerName(feature.Name, architecture)}Service>();
```

**注意**: NavigationService 會在所有功能生成完成後自動生成,無需在此階段處理。

### 5. 🔴 ILogger 擴充方法錯誤 (CS1973 - CRITICAL)

**⚠️ 禁止在 Logger 方法中使用字串插值！**

Logger 方法例如 LogInformation、LogWarning、LogError 不可使用 $ 字串插值。
必須使用 placeholder 語法 + 參數列表。

❌ 錯誤寫法: _logger.LogInformation($""簽到: "" + model.ClockInType);
❌ 錯誤寫法: 在 Log 方法的第一個參數中使用 $ 開頭的插值字串

✅ 正確寫法: _logger.LogInformation(""簽到成功"");
✅ 正確寫法: _logger.LogInformation(""簽到: Placeholder"", model.ClockInType);
✅ 正確寫法: _logger.LogError(""錯誤: Placeholder"", ex.Message);

**規則**:
- 禁止: _logger.LogXxx($""..."") - 會導致 CS1973
- 正確: _logger.LogXxx(""...Placeholder..."", variable)

### 6. 🐍 Python 腳本執行 (所有查詢功能必須)

**如果功能包含「查詢」按鈕,必須注入並呼叫 IPythonExecutorService**:

1. **腳本命名規則**: 小寫 controller 名稱 + "".py"" (例如: `salaryquery.py`)
2. **Controller 必須注入 IPythonExecutorService**
3. **POST Action 必須呼叫 Python 腳本**
4. **ViewModel 必須包含 PythonOutput 屬性**
5. **View 必須顯示 Python 執行結果**

**查詢功能判斷條件**: 功能類型包含 ""Query"", ""查詢"", ""Search"" 或有 ""查詢"" 按鈕

### 6. Controller 與 ViewModel 結構

**ViewModel 範例** (根據 InputFields 和 OutputFields 生成):

⚠️ **ViewModel 禁止事項**:
- ❌ 不要使用 `bool?` (Nullable Boolean) 作為 checkbox 綁定屬性 — 會導致 InvalidOperationException
- ✅ Checkbox 屬性必須是 `bool`，並設定預設值: `public bool IsUrgent {{ get; set; }} = false;`

```csharp
using System.ComponentModel.DataAnnotations;

namespace {defaultNamespace}.Models
{{
    public class {InferControllerName(feature.Name, architecture)}ViewModel
    {{
{GenerateViewModelPropertiesExample(module)}

        // 🐍 Python 腳本執行結果 (查詢功能必須)
        public string? PythonOutput {{ get; set; }}
    }}
}}
```

**Controller 基本結構** (含 Python 腳本呼叫):
```csharp
using Microsoft.AspNetCore.Mvc;
using {defaultNamespace}.Models;
using {defaultNamespace}.Services;

namespace {defaultNamespace}.Controllers
{{
    public class {InferControllerName(feature.Name, architecture)}Controller : Controller
    {{
        private readonly I{InferControllerName(feature.Name, architecture)}Service _service;
        private readonly IPythonExecutorService _pythonService;  // 🐍 必須注入
        private readonly ILogger<{InferControllerName(feature.Name, architecture)}Controller> _logger;

        public {InferControllerName(feature.Name, architecture)}Controller(
            I{InferControllerName(feature.Name, architecture)}Service service,
            IPythonExecutorService pythonService,  // 🐍 必須注入
            ILogger<{InferControllerName(feature.Name, architecture)}Controller> logger)
        {{
            _service = service;
            _pythonService = pythonService;  // 🐍 必須注入
            _logger = logger;
        }}

        public IActionResult Index()
        {{
            var model = new {InferControllerName(feature.Name, architecture)}ViewModel();
            return View(model);
        }}

        [HttpPost]
        public async Task<IActionResult> Index({InferControllerName(feature.Name, architecture)}ViewModel model)
        {{
            if (!ModelState.IsValid)
                return View(model);

            // 🐍 準備查詢參數並執行 Python 腳本
            var scriptName = ""{InferControllerName(feature.Name, architecture).ToLower()}.py"";
            
            // 將查詢條件包成 JSON 傳給 Python
            var queryParams = new QueryParameters
            {{
                StartDate = model.StartDate?.ToString(""yyyy/MM/dd""),
                EndDate = model.EndDate?.ToString(""yyyy/MM/dd""),
                ExtraParams = new Dictionary<string, object>()  // 可加入其他參數
            }};
            
            var pythonResult = await _pythonService.ExecuteScriptWithJsonAsync(scriptName, queryParams);
            
            if (pythonResult.Success)
            {{
                model.PythonOutput = pythonResult.Output;
                _logger.LogInformation(""Python 腳本 {{Script}} 執行成功"", scriptName);
            }}
            else
            {{
                model.PythonOutput = $""腳本執行失敗: {{pythonResult.Error}}"";
                _logger.LogWarning(""Python 腳本 {{Script}} 執行失敗: {{Error}}"", scriptName, pythonResult.Error);
            }}

            // 注意：資料現在由 Python 腳本處理並輸出，不再需要 Service 查詢假資料
            return View(model);
        }}
    }}
}}
```

**View 範例** (Python 輸出放在表單下方，無標題無框框，無「查無資料」訊息):

⚠️ **Razor View 禁止事項 (避免 CS1106 錯誤)**:
- ❌ 不要在 .cshtml 中使用 `this` 關鍵字定義擴充方法
- ❌ 不要在 @functions 區塊中定義 static 方法帶 `this` 參數
- ✅ 如需輔助方法，使用普通方法（不帶 `this`）或放在獨立的 .cs 檔案

```razor
@model {defaultNamespace}.Models.{InferControllerName(feature.Name, architecture)}ViewModel

<h2>{feature.Description}</h2>

<!-- UI 提示訊息 -->
@if (Model != null)
{{
{GenerateUIHintsExample(module)}
}}

<!-- 1. 輸入表單 (上方) -->
<form method=""post"" asp-action=""Index"" id=""queryForm"">
{GenerateInputFormExample(module)}
    <button type=""submit"" class=""btn btn-primary"">查詢</button>
    <button type=""button"" class=""btn btn-secondary"" id=""btnClear"">清除</button>
</form>

<!-- 2. 🐍 Python 輸出 (中間 - 無標題、無 card、簡單 pre) -->
<!-- Python 腳本會處理資料並直接輸出結果，不需要額外的「查無資料」訊息 -->
@if (!string.IsNullOrEmpty(Model?.PythonOutput))
{{
    <div class=""mb-3"">
        <pre class=""p-3 bg-light border rounded"" style=""white-space: pre-wrap; font-family: monospace;"">@Model.PythonOutput</pre>
    </div>
}}

@section Scripts {{
    <script src=""~/js/form-utils.js""></script>
}}
```

== 📤 輸出格式 (CRITICAL - 必須嚴格遵守) ==

**你必須使用 ```aiagent-file 格式輸出所有檔案**,否則程式碼將無法被解析!

**正確格式** (注意 Path 和 Type 首字母大寫):
```aiagent-file
Path: Controllers/{InferControllerName(feature.Name, architecture)}Controller.cs
Type: Controller
---
using Microsoft.AspNetCore.Mvc;
using {defaultNamespace}.Models;
using {defaultNamespace}.Services;

namespace {defaultNamespace}.Controllers
{{
    public class {InferControllerName(feature.Name, architecture)}Controller : Controller
    {{
        // Controller 完整程式碼
    }}
}}
```

```aiagent-file
Path: Services/I{InferControllerName(feature.Name, architecture)}Service.cs
Type: Interface
---
namespace {defaultNamespace}.Services
{{
    public interface I{InferControllerName(feature.Name, architecture)}Service
    {{
        // Interface 完整程式碼
    }}
}}
```

```aiagent-file
Path: Services/{InferControllerName(feature.Name, architecture)}Service.cs
Type: Service
---
namespace {defaultNamespace}.Services
{{
    public class {InferControllerName(feature.Name, architecture)}Service : I{InferControllerName(feature.Name, architecture)}Service
    {{
        // Service 完整程式碼
    }}
}}
```

```aiagent-file
Path: Models/{InferControllerName(feature.Name, architecture)}ViewModel.cs
Type: Model
---
namespace {defaultNamespace}.Models
{{
    public class {InferControllerName(feature.Name, architecture)}ViewModel
    {{
        // ViewModel 完整程式碼
    }}
}}
```

```aiagent-file
Path: Views/{InferControllerName(feature.Name, architecture)}/Index.cshtml
Type: View
---
@model {defaultNamespace}.Models.{InferControllerName(feature.Name, architecture)}ViewModel

<!-- View 完整程式碼 -->
```

**重要提醒**:
- ✅ 使用 ```aiagent-file (三個反引號 + aiagent-file)
- ✅ 第一行: Path: 檔案路徑 (大寫P)
- ✅ 第二行: Type: 檔案類型 (大寫T,可選)
- ✅ 第三行: --- (三個破折號)
- ✅ 第四行開始: 完整程式碼
- ❌ 不要使用 <FILE> XML 標籤
- ❌ 不要使用 ```csharp 或 ```cs
- ❌ 不要使用小寫 path: 或 type:

開始生成 **{feature.Name}** 功能的完整程式碼:
";
            
            return prompt;
        }

        /// <summary>
        /// 生成 ViewModel 屬性範例 (基於 InputFields 和 OutputFields)
        /// </summary>
        private string GenerateViewModelPropertiesExample(TaskPlanModule? module)
        {
            if (module == null) return "        // TODO: 根據功能需求定義屬性";

            var properties = new List<string>();
            
            // 生成 InputFields 屬性
            if (module.InputFields != null && module.InputFields.Any())
            {
                properties.Add("        // === 輸入欄位 (查詢條件) ===");
                foreach (var field in module.InputFields)
                {
                    var required = field.Required ? "[Required]" : "";
                    properties.Add($"        {required}");
                    properties.Add($"        [Display(Name = \"{field.DisplayName}\")]");
                    properties.Add($"        public {field.DataType}? {field.Name} {{ get; set; }}");
                    properties.Add("");
                }
            }
            
            // 生成 OutputFields 屬性 (作為結果集合)
            if (module.OutputFields != null && module.OutputFields.Any())
            {
                properties.Add("        // === 輸出欄位 (查詢結果) ===");
                properties.Add($"        public List<{module.Name}ResultItem> Results {{ get; set; }} = new();");
                properties.Add("");
                properties.Add($"        public class {module.Name}ResultItem");
                properties.Add("        {");
                foreach (var field in module.OutputFields)
                {
                    properties.Add($"            [Display(Name = \"{field.DisplayName}\")]");
                    properties.Add($"            public {field.DataType}? {field.Name} {{ get; set; }}");
                    properties.Add("");
                }
                properties.Add("        }");
            }
            
            return string.Join("\n", properties);
        }

        /// <summary>
        /// 生成 UIHints 顯示範例
        /// </summary>
        private string GenerateUIHintsExample(TaskPlanModule? module)
        {
            if (module?.UIHints == null || !module.UIHints.Any())
                return "";

            var hints = new List<string>
            {
                "    <div class=\"alert alert-info\" role=\"alert\">"
            };
            
            foreach (var hint in module.UIHints)
            {
                hints.Add($"        <div><i class=\"bi bi-info-circle\"></i> {hint}</div>");
            }
            
            hints.Add("    </div>");
            return string.Join("\n", hints);
        }

        /// <summary>
        /// 生成輸入表單範例 (基於 InputFields)
        /// </summary>
        private string GenerateInputFormExample(TaskPlanModule? module)
        {
            if (module?.InputFields == null || !module.InputFields.Any())
                return "    <!-- 無輸入欄位 -->";

            var formElements = new List<string>();
            foreach (var field in module.InputFields)
            {
                var inputType = GetHtmlInputType(field.DataType);
                formElements.Add($"    <div class=\"mb-3\">");
                formElements.Add($"        <label for=\"{field.Name}\" class=\"form-label\">{field.DisplayName}</label>");
                formElements.Add($"        <input type=\"{inputType}\" class=\"form-control\" id=\"{field.Name}\" name=\"{field.Name}\" asp-for=\"{field.Name}\" />");
                formElements.Add($"    </div>");
            }
            
            return string.Join("\n", formElements);
        }

        /// <summary>
        /// 生成輸出表格範例 (基於 OutputFields)
        /// </summary>
        private string GenerateOutputTableExample(TaskPlanModule? module)
        {
            if (module?.OutputFields == null || !module.OutputFields.Any())
                return "";

            var tableElements = new List<string>
            {
                "    <table class=\"table table-striped\">",
                "        <thead>",
                "            <tr>"
            };
            
            // 生成表頭
            foreach (var field in module.OutputFields)
            {
                tableElements.Add($"                <th>{field.DisplayName}</th>");
            }
            tableElements.Add("            </tr>");
            tableElements.Add("        </thead>");
            tableElements.Add("        <tbody>");
            tableElements.Add("            @foreach (var item in Model.Results)");
            tableElements.Add("            {");
            tableElements.Add("                <tr>");
            
            // 生成表格行
            foreach (var field in module.OutputFields)
            {
                tableElements.Add($"                    <td>@item.{field.Name}</td>");
            }
            
            tableElements.Add("                </tr>");
            tableElements.Add("            }");
            tableElements.Add("        </tbody>");
            tableElements.Add("    </table>");
            
            return string.Join("\n", tableElements);
        }

        /// <summary>
        /// 生成清除表單的 JavaScript (基於 InputFields)
        /// </summary>
        private string GenerateClearFormScript(TaskPlanModule? module)
        {
            if (module?.InputFields == null || !module.InputFields.Any())
                return "    // 無輸入欄位需要清除";

            var clearStatements = new List<string>();
            foreach (var field in module.InputFields)
            {
                clearStatements.Add($"    document.getElementById('{field.Name}').value = '';");
            }
            
            return string.Join("\n", clearStatements);
        }

        /// <summary>
        /// 根據 C# 型別推斷 HTML input type
        /// </summary>
        private string GetHtmlInputType(string dataType)
        {
            return dataType.ToLower() switch
            {
                "datetime" => "date",
                "int" => "number",
                "decimal" => "number",
                "bool" => "checkbox",
                _ => "text"
            };
        }

        /// <summary>
        /// 生成完整的 NavigationService,包含所有功能模組
        /// </summary>
        private string GenerateCompleteNavigationService(
            TaskPlan taskPlan,
            ArchitectureDesign architecture,
            ConversionResult baseProject)
        {
            var defaultNamespace = taskPlan.DefaultNamespace ?? "ConvertedProject";
            var outputDir = baseProject.OutputDirectory;
            
            // 生成所有選單項目
            var menuItems = new List<string>
            {
                @"                new NavigationMenuItem
                {
                    Title = ""首頁"",
                    Controller = ""Dashboard"",
                    Action = ""Index"",
                }"
            };
            
            // 為每個功能生成選單項目
            if (architecture.Features != null && architecture.Features.Any())
            {
                foreach (var feature in architecture.Features)
                {
                    var controllerName = InferControllerName(feature.Name, architecture);
                    var icon = InferIconForModule(feature.Name);
                    var description = feature.Description ?? $"{feature.Name}功能";
                    
                    menuItems.Add($@"                new NavigationMenuItem
                {{
                    Title = ""{feature.Name}"",
                    Controller = ""{controllerName}"",
                    Action = ""Index"",
                }}");
                }
            }
            
            var menuItemsCode = string.Join(",\n", menuItems);
            
            var navigationServiceCode = $@"namespace {defaultNamespace}.Services
{{
    public class NavigationService : INavigationService
    {{
        public List<NavigationMenuItem> GetMenuItems()
        {{
            return new List<NavigationMenuItem>
            {{
{menuItemsCode}
            }};
        }}
    }}
}}";
            
            // 寫入檔案
            var filePath = Path.Combine(outputDir, "Services", "NavigationService.cs");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                File.WriteAllText(filePath, navigationServiceCode);
                _logger.LogInformation("✅ 生成檔案: {Path}", filePath);
                return filePath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 生成 NavigationService 失敗");
                return string.Empty;
            }
        }

        /// <summary>
        /// 🔐 CSP 安全修正：生成外部 JavaScript 檔案
        /// 將所有表單相關的 inline event handlers 改為外部腳本綁定
        /// 符合 Content Security Policy 規範，移除對 'unsafe-inline' 的依賴
        /// </summary>
        private string GenerateFormUtilsScript(ConversionResult baseProject, TaskPlan taskPlan)
        {
            var outputDir = baseProject.OutputDirectory;
            
            // 收集所有模組的 input fields 用於生成 clearForm 邏輯
            var allInputFields = new List<string>();
            if (taskPlan.Modules != null)
            {
                foreach (var module in taskPlan.Modules)
                {
                    if (module.InputFields != null)
                    {
                        allInputFields.AddRange(module.InputFields.Select(f => f.Name));
                    }
                }
            }
            
            // 生成 clearForm 函式，清除所有已知的欄位
            var clearFieldStatements = allInputFields.Any()
                ? string.Join("\n", allInputFields.Distinct().Select(f => 
                    $"        var el_{f} = document.getElementById('{f}');\n        if (el_{f}) el_{f}.value = '';"))
                : "        // 無已知欄位，使用通用清除邏輯";
            
            var formUtilsJs = $@"/**
 * 🔐 CSP 安全表單工具庫
 * 此檔案由 DeveloperAgent 自動生成
 * 目的：將 inline event handlers 移至外部腳本，符合 Content Security Policy 規範
 * 生成時間: {DateTime.Now:yyyy-MM-dd HH:mm:ss}
 */

(function() {{
    'use strict';
    
    /**
     * 清除表單所有輸入欄位
     */
    function clearForm() {{
        // 1. 清除特定已知欄位
{clearFieldStatements}
        
        // 2. 通用清除：所有 input, select, textarea
        var form = document.getElementById('queryForm');
        if (form) {{
            var inputs = form.querySelectorAll('input:not([type=""submit""]):not([type=""button""]), select, textarea');
            inputs.forEach(function(input) {{
                if (input.type === 'checkbox' || input.type === 'radio') {{
                    input.checked = false;
                }} else {{
                    input.value = '';
                }}
            }});
        }}
        
        console.log('✅ 表單已清除');
    }}
    
    /**
     * DOMContentLoaded 時綁定事件
     */
    function init() {{
        // 綁定清除按鈕
        var btnClear = document.getElementById('btnClear');
        if (btnClear) {{
            btnClear.addEventListener('click', clearForm);
            console.log('✅ 已綁定清除按鈕事件');
        }}
        
        // 綁定表單提交事件 (可選：添加驗證邏輯)
        var queryForm = document.getElementById('queryForm');
        if (queryForm) {{
            queryForm.addEventListener('submit', function(e) {{
                // 可在此添加表單驗證邏輯
                console.log('📤 表單提交中...');
            }});
        }}
    }}
    
    // 確保 DOM 載入完成後再綁定事件
    if (document.readyState === 'loading') {{
        document.addEventListener('DOMContentLoaded', init);
    }} else {{
        init();
    }}
    
    // 暴露全域函式供其他腳本使用 (向後相容)
    window.clearForm = clearForm;
    
}})();
";
            
            // 寫入檔案
            var filePath = Path.Combine(outputDir, "wwwroot", "js", "form-utils.js");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                File.WriteAllText(filePath, formUtilsJs);
                _logger.LogInformation("✅ 生成檔案: {Path}", filePath);
                return filePath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 生成 form-utils.js 失敗");
                return string.Empty;
            }
        }

        private string BuildDeveloperPrompt(
            TaskPlan taskPlan,
            ArchitectureDesign architecture,
            BusinessLogicAnalysis businessLogic,
            UIDesign uiDesign,
            ConversionResult baseProject)
        {
            var architectureJson = JsonSerializer.Serialize(architecture, 
                new JsonSerializerOptions { WriteIndented = true });

            var businessLogicJson = JsonSerializer.Serialize(businessLogic, 
                new JsonSerializerOptions { WriteIndented = true });

            var uiDesignJson = JsonSerializer.Serialize(uiDesign, 
                new JsonSerializerOptions { WriteIndented = true });

            // 🆕 生成功能清單摘要 (更易讀的格式)
            var featuresSummary = architecture.Features.Any()
                ? string.Join("\n", architecture.Features.Select((f, i) =>
                    $"{i + 1}. **{f.Name}** ({f.Type}) - 優先級: {f.Priority}\n" +
                    $"   描述: {f.Description}\n" +
                    $"   相關檔案: Controllers: [{string.Join(", ", f.RelatedControllers)}], " +
                    $"Services: [{string.Join(", ", f.RelatedServices)}], " +
                    $"Models: [{string.Join(", ", f.RelatedModels)}], " +
                    $"Views: [{string.Join(", ", f.RelatedViews)}]\n" +
                    (string.IsNullOrEmpty(f.Notes) ? "" : $"   備註: {f.Notes}\n")))
                : "無功能清單";

            // 🆕 若功能清單缺少 Authentication/Login，但 UI 設計或商業邏輯包含 Login 元素，則強制要求生成認證功能
            var hasAuthFeature = architecture.Features != null && architecture.Features.Any(f =>
                (!string.IsNullOrEmpty(f.Type) && f.Type.IndexOf("auth", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(f.Name) && (f.Name.IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("auth", StringComparison.OrdinalIgnoreCase) >= 0))
            );

            var uiSuggestsAuth = false;
            try
            {
                if (uiDesign != null && uiDesign.Pages != null)
                {
                    uiSuggestsAuth = uiDesign.Pages.Any(p =>
                        (!string.IsNullOrEmpty(p.Key) && (p.Key.IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0 || p.Key.IndexOf("auth", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                        (p.Value.Components != null && p.Value.Components.Any(c => 
                            c.Fields != null && c.Fields.Any(f => !string.IsNullOrEmpty(f.Type) && f.Type.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)))
                    );
                }
            }
            catch
            {
                // 忽略 uiDesign 欄位存取例外，保守處理
                uiSuggestsAuth = false;
            }

            var extraAuthInstruction = string.Empty;
            if (!hasAuthFeature && uiSuggestsAuth)
            {
                extraAuthInstruction = @"\n== 🔐 強制生成認證功能 (AUTOMATICALLY ADDED) ==\n\n" +
                    "在您的 UI 設計中偵測到 Login/Register 表單元件，但功能清單中未包含 Authentication 類型的功能。為避免遺漏，請在本次生成中**必須**實作下列認證相關檔案與功能:\n\n" +
                    "- Controller: AuthController (Actions: Login [GET/POST], Logout, Register [GET/POST])\n" +
                    "- Views: Views/Auth/Login.cshtml, Views/Auth/Register.cshtml, Views/Auth/_LoginPartial.cshtml\n" +
                    "- Service: IAuthService + AuthService (示範記憶體用戶資料、Login/Logout/Register 驗證邏輯)\n" +
                    "- Models/ViewModels: LoginViewModel, RegisterViewModel, AuthUserDto\n" +
                    "- Program.cs DI 註冊: builder.Services.AddScoped<IAuthService, AuthService>();\n\n" +
                    "要求: 使用安全的表單驗證, 密碼不要以明文保存(示範可使用 Hash 模擬), Login POST 必須進行 ModelState 驗證並返回合適的錯誤訊息。\n" +
                    "請在產生的檔案清單中包含上述每一個檔案，並將其加入功能清單說明。\n";
            }

            var defaultNamespace = taskPlan.DefaultNamespace ?? "ConvertedProject";

            // 🚀 生成檔案清單 (規格驅動開發核心)
            var fileManifestSummary = architecture.FileManifest != null && architecture.FileManifest.Any()
                ? GenerateFileManifestTable(architecture.FileManifest)
                : "⚠️ 警告: 架構師未提供檔案清單,請依據功能清單自行判斷";
            
            // 🆕 動態生成 NavigationService 範例 (基於 TaskPlan.Modules)
            var navigationMenuExample = GenerateNavigationMenuExample(taskPlan, architecture);
            
            var prompt = $@"你是資深 .NET 開發工程師,負責實作高品質、可維護的程式碼。

== � 類型與命名空間規範 (Type and Namespace Standards) ==

**類型命名規則說明**:

### 必須使用正確的類型名稱:

**正確的類型名稱**:
- ✅ `NavigationMenuItem` (用於選單項目)
- ✅ 使用 Prompt 中指定的 `{defaultNamespace}` 作為根命名空間
- ✅ 使用實際的專案名稱,不使用佔位符

**不應使用的名稱**:
- ⚠️ `MenuItem` (應使用 `NavigationMenuItem`)
- ⚠️ `MyNamespace` (應使用 Prompt 中的 DefaultNamespace)
- ⚠️ `YourNamespace` (這是佔位符,請使用實際命名空間)
- ⚠️ `YourProjectName` (請使用 Prompt 中的實際專案名稱)
- ⚠️ 以 `My`, `Your`, `Example` 開頭的命名空間

**Using 指示詞範例**:
```csharp
// 推薦寫法:
using {defaultNamespace}.Models;
using {defaultNamespace}.Services;
using {defaultNamespace}.Controllers;

// 請避免使用:
// using YourNamespace;
// using MyApp.Models;
// using ExampleProject.Services;
```

**Razor View 類型使用範例**:
```razor
<!-- 推薦寫法: -->
var menuItems = NavigationService?.GetMenuItems()?.ToList() ?? new List<NavigationMenuItem>();

<!-- 請避免: -->
<!-- var menuItems = NavigationService?.GetMenuItems()?.ToList() ?? new List<MenuItem>(); -->
```

**NavigationService 類型定義標準**:
```csharp
// 標準定義 (在 INavigationService.cs 中):
public class NavigationMenuItem
{{
    public string Title {{ get; set; }} = string.Empty;
    public string Controller {{ get; set; }} = string.Empty;
    public string Action {{ get; set; }} = string.Empty;
}}

public interface INavigationService
{{
    List<NavigationMenuItem> GetMenuItems();  // 使用 NavigationMenuItem
}}
```

**命名空間使用規則**:
1. **所有檔案都應使用**: `{defaultNamespace}`
2. **子命名空間格式**:
   - Controllers: `{defaultNamespace}.Controllers`
   - Services: `{defaultNamespace}.Services`
   - Models: `{defaultNamespace}.Models`

**類型存在性檢查清單**:
生成程式碼前,請確認:
```
□ 所使用的所有類型都在 fileManifest 中定義
□ NavigationMenuItem 已定義在 INavigationService.cs
□ 沒有使用 MenuItem、MyNamespace、YourNamespace
□ 所有 using 指示詞都使用實際的命名空間
□ 沒有發明新的類型名稱
```

---

== 📌 重要功能要求 (Important Feature Requirements) ==

### 要求 1: NavigationService 必須包含所有功能模組

請確保 NavigationService 包含所有識別出的功能模組: 
{navigationMenuExample}
```

### 規則 2: 電子簽到必須顯示即時時間

**問題**: 電子簽到頁面沒有時間顯示，使用者無法確認簽到時間！

**強制要求**:
```razor
<!-- ✅ 必須: 時間顯示區塊 -->
<div class=""card border-primary"">
    <div class=""card-body text-center"">
        <h4>現在時間</h4>
        <div id=""currentDateTime"" class=""display-4 text-primary"">載入中...</div>
        <div id=""currentDay"">載入中...</div>
    </div>
</div>

<!-- ✅ 必須: JavaScript 實時更新 -->
@section Scripts {{
    <script>
        function updateDateTime() {{
            const now = new Date();
            const timeString = now.toLocaleString('zh-TW', {{
                year: 'numeric', month: '2-digit', day: '2-digit',
                hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false
            }});
            const days = ['星期日', '星期一', '星期二', '星期三', '星期四', '星期五', '星期六'];
            document.getElementById('currentDateTime').textContent = timeString;
            document.getElementById('currentDay').textContent = days[now.getDay()];
        }}
        updateDateTime();
        setInterval(updateDateTime, 1000);
    </script>
}}
```

**功能檢查清單**:
```
□ NavigationService 包含 Dashboard + 所有功能模組
□ 電子簽到有 currentDateTime 和 currentDay 元素
□ 電子簽到有 updateDateTime 函數和計時器
```

---

== 🎯 範例程式碼使用指南 (Code Example Usage Guide) ==

**範例程式碼位置**: `Prompts/CODE_EXAMPLES.md`

**使用流程**:
1. **識別功能類型**: 根據功能描述判斷類型（表單輸入/查詢列表/CRUD）
2. **查找對應範例**: 在 CODE_EXAMPLES.md 中找到最接近的範例
3. **複製完整結構**: 複製範例的 Controller → Service → ViewModel → View
4. **調整名稱**: 將範例中的類別名稱、屬性名稱調整為當前功能的名稱
5. **驗證依賴**: 確保所有引用的類型（Enum、ViewModel）都已生成

**功能類型快速對照**:
- � **表單輸入功能** (例如：電子簽到、資料填寫)
  → 使用 `ElectronicSign` 範例
  → 特徵：單一表單、提交按鈕、成功/失敗訊息
  
- � **查詢列表功能** (例如：表單查詢、資料檢視)
  → 使用 `FormQuery` 範例
  → 特徵：查詢條件表單、結果表格、匯出按鈕、分頁
  
- � **CRUD 功能** (例如：公告管理、資料維護)
  → 使用 `AnnouncementManager` 範例
  → 特徵：列表頁、新增頁、編輯頁、刪除功能

**使用範例的優點**:
1. 確保程式碼結構一致
2. 避免編譯錯誤（範例已驗證）
3. 符合專案規範（命名、模式、錯誤處理）
4. 減少修正次數（第一次就正確）

**範例使用檢查清單**:
```
□ 我已查閱 CODE_EXAMPLES.md
□ 我找到了最接近的功能範例
□ 我複製了完整的 Controller-Service-ViewModel-View 結構
□ 我調整了所有類別名稱和屬性名稱
□ 我確認 View @model 與 Controller 傳入類型一致
□ 我確認 Service 回傳類型與 View 需求一致
□ 我確認所有引用的 Enum/ViewModel 都已定義
```

== ⚠️ 重要術語區分 (避免混淆) ==

**電子簽到 vs 電子簽章**:
- 📍 **電子簽到 (Clock-in/Attendance)**: 員工打卡、上下班簽到、出勤記錄系統
  - 關鍵字: 打卡、簽到、簽退、出勤、上班時間、下班時間、考勤
  - 功能: 記錄時間戳記、選擇上班/下班、補卡原因、出勤統計
  - 資料: ClockInTime、ClockInType (上班/下班)、AttendanceRecord

- ✍️ **電子簽章 (Electronic Signature)**: 文件簽名、數位簽章系統
  - 關鍵字: 簽名、簽章、文件、合約、審核、核准
  - 功能: 文件簽署、簽名影像、PDF生成、簽核流程
  - 資料: SignatureImage、DocumentId、SignerName、ApprovalStatus

**如果功能描述中提到「打卡」、「上下班」、「出勤」，請實作電子簽到系統，而非電子簽章！**

== 🔴🔴🔴 檔案清單強制規則 (CRITICAL - 規格驅動開發) 🔴🔴🔴 ==

**您必須嚴格遵守以下檔案清單規格,這是整個專案的核心約束:**

{fileManifestSummary}

**檔案清單檢查規則**:
1. ✅ **只能生成**上表中列出的檔案（Path 必須完全匹配）
2. ✅ **必須生成**所有標記為 Required=true 的檔案
3. ❌ **絕對禁止**生成表格以外的任何檔案
4. ❌ **絕對禁止**自己發明新的 Controller/Service/Model
5. ❌ **絕對禁止**使用中文檔案名稱（必須使用表格中的英文名稱）
6. ❌ **絕對禁止**為子功能創建獨立的 Controller（例如：假單查詢只有一個 FormQueryController，不要為「匯出查詢結果」創建獨立的 Controller）

**🔴 檔案命名規則 (Rule 1.0 - 2025-11-11)**:
- ✅ **正確**: Controllers/FormQueryController.cs, Services/IFormQueryService.cs
- ❌ **錯誤**: Controllers/假單查詢Controller.cs, Controllers/匯出查詢結果Controller.cs
- ✅ **View 可包含前置底線**: Views/FormQuery/_FormQuerySummary.cshtml
- ❌ **禁止使用中文資料夾名稱**: Views/假單查詢/Index.cshtml

**檔案路徑範例**:
```
功能: 假單查詢 (FormQuery)
✅ Controllers/FormQueryController.cs
✅ Services/IFormQueryService.cs
✅ Services/FormQueryService.cs
✅ Models/FormQueryViewModel.cs
✅ Views/FormQuery/Index.cshtml
✅ Views/FormQuery/_FormQuerySummary.cshtml  (partial view)
❌ Controllers/假單查詢Controller.cs
❌ Controllers/匯出查詢結果Controller.cs
❌ Services/I假單詳細資訊頁面Service.cs
```

**生成前檢查清單**:
```
□ 我已仔細閱讀檔案清單表格
□ 我知道要生成幾個檔案 (數量: ___)
□ 我確認每個檔案的 Path 和 Type 都正確
□ 我確認不會生成表格以外的檔案
□ 我確認每個檔案都對應到正確的功能
□ 我確認所有檔案名稱都使用英文（沒有中文）
□ 我確認不會為子功能創建獨立的 Controller
```

== 🎯 功能清單 (僅供理解業務邏輯) ==

以下功能清單用於理解業務需求,但**檔案生成必須以上方的檔案清單為準**:

{featuresSummary}
{extraAuthInstruction}

== 📝 預設命名空間 (CRITICAL) ==

**🔴 極為重要**: 所有 C# 檔案必須使用以下命名空間:

**根命名空間**: `{defaultNamespace}`

**子命名空間格式**:
- Controllers: `{defaultNamespace}.Controllers`
- Services: `{defaultNamespace}.Services`
- Models: `{defaultNamespace}.Models`
- ViewModels: `{defaultNamespace}.ViewModels`
- DTOs: `{defaultNamespace}.DTOs`

**_ViewImports.cshtml 必須使用**:
```razor
@using {defaultNamespace}
@using {defaultNamespace}.Models
@using {defaultNamespace}.ViewModels
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
```

⚠️ **絕對禁止**:
- ❌ 使用 ""ConvertedProject"" (除非 DefaultNamespace 就是 ConvertedProject)
- ❌ 自己發明命名空間名稱
- ❌ 使用範例中的命名空間

== 🔴 必要基礎類型 (CRITICAL - 避免編譯錯誤) ==

**無論功能清單如何，您都必須生成以下基礎類型以避免編譯錯誤**:

1. **ErrorViewModel** (Models/ErrorViewModel.cs):
```csharp
namespace {defaultNamespace}.Models
{{{{
    public class ErrorViewModel
    {{{{
        public string? RequestId {{ get; set; }}
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
        public string? ErrorMessage {{ get; set; }} = ""發生未預期的錯誤"";
    }}}}
}}}}
```

2. **如果任何 ViewModel 使用 Enum 類型，必須定義這些 Enum**:
   - 掃描所有生成的檔案，如果發現使用了 `ClockInWayType`、`ClockInReasonType` 等 Enum
   - 必須在 Models/ 資料夾中定義這些 Enum

3. **常見 Enum 定義範例**:
```csharp
// Models/ClockInWayType.cs
namespace {defaultNamespace}.Models
{{{{
    public enum ClockInWayType
    {{{{
        Normal = 0,         // 正常上班
        Overtime = 1,       // 加班
        Leave = 2,          // 請假
        BusinessTrip = 3    // 出差
    }}}}
}}}}

// Models/ClockInReasonType.cs  
namespace {defaultNamespace}.Models
{{{{
    public enum ClockInReasonType
    {{{{
        OnTime = 0,         // 準時
        Late = 1,           // 遲到
        EarlyLeave = 2,     // 早退
        Sick = 3,           // 病假
        Personal = 4        // 事假
    }}}}
}}}}
```

**檢查規則**:
- ✅ 掃描所有生成的檔案，檢查是否使用了任何 Enum 類型
- ✅ 如果使用了 Enum，必須在同一個專案中定義該 Enum
- ✅ 如果 Views/Shared/Error.cshtml 存在，必須生成 ErrorViewModel
- ✅ 所有基礎類型必須使用正確的命名空間: `{defaultNamespace}.Models`

== 📋 任務規劃結果 (TaskPlannerAgent 識別的功能模組) ==

**專案名稱**: {taskPlan.ProjectName}
**預設命名空間**: {defaultNamespace}

**識別出的功能模組** ({taskPlan.Modules.Count} 個):
{GenerateTaskPlanModulesSummary(taskPlan)}

**⚠️ 重要提醒**: 
- ✅ 您必須為**每個功能模組**生成對應的 Controller、Service、Models 和 Views
- ✅ NavigationService 必須包含 Dashboard + 上述所有功能模組
- ✅ 功能模組的優先級僅供參考,所有模組都必須實作

== 已完成的設計文件 ==

**架構設計:**
{architectureJson}

**商業邏輯分析:**
{businessLogicJson}

**UI/UX 設計:**
{uiDesignJson}

== 基礎專案狀態 ==
專案名稱: {baseProject.ProjectName}
現有檔案: {baseProject.ResultFiles.Count} 個
基礎結構: ✅ **已完成** (包含 .sln, .csproj, Program.cs, appsettings.json, _Layout.cshtml 等)

⚠️ **重要**: 基礎專案檔案已由系統自動生成，**無需重複生成**。您只需要生成以下檔案：
- Controllers (業務功能控制器)
- Services (業務邏輯服務 + 介面)
- Models (資料模型和 ViewModels)
- Views (UI 視圖)

🤖 **配置工程師將在下一階段處理**：
- ✅ 自動分析您的程式碼並更新 .csproj 添加必要的 NuGet 套件
- ✅ 自動在 Program.cs 中註冊所有 Services
- ✅ 自動更新 appsettings.json 添加必要配置

💡 **因此您只需專注於業務邏輯實作**：
- 不用擔心 Program.cs 的服務註冊
- 不用擔心缺少 NuGet 套件
- 只需確保程式碼邏輯正確，語法無誤

⚠️ **所有實作規則、語法要求、錯誤預防規則等詳細內容已自動附加於本提示的末尾**

== ⚠️ 嚴格輸出格式要求 (CRITICAL) ⚠️ ==

🔴 **您必須立即開始輸出程式碼，不要有任何前言或說明**

每個檔案都必須使用以下格式（不可省略任何部分）:

```aiagent-file
Path: Controllers/HomeController.cs
Type: Controller
Description: 首頁控制器
Dependencies: Microsoft.AspNetCore.Mvc
---
using Microsoft.AspNetCore.Mvc;

namespace {{YourProjectName}}.Controllers
{{{{
    public class HomeController : Controller
    {{{{
        public IActionResult Index()
        {{{{
            return View();
        }}}}
    }}}}
}}}}
```

🔴 **格式檢查清單**:
- ✅ 開始標記必須是 ```aiagent-file（不是 ```csharp 或 ```cs）
- ✅ 必須有 Path: 和 Type: 兩行 metadata
- ✅ 必須有 `---` 分隔線
- ✅ 必須有完整的程式碼內容
- ✅ 必須有 ``` 結束標記

== 🔴🔴🔴 必須生成的核心檔案 (CRITICAL - 不可遺漏) 🔴🔴🔴 ==

**無論功能清單如何，以下檔案是系統核心，必須優先生成：**

### 1. NavigationService (側邊欄導航系統)

**必須生成的檔案**:
- `Services/INavigationService.cs` - 導航服務介面
- `Services/NavigationService.cs` - 導航服務實作(包含所有功能模組)

**為什麼重要**: 使用者需要透過側邊欄訪問所有功能,如果沒有 NavigationService,所有功能都無法導航!

**生成範例** (已根據任務規劃自動產生):
{navigationMenuExample}

### 2. 🔴 重要提醒: 基礎專案已包含 Dashboard 和 NavigationService

**MyDashboardApp 基礎專案已經包含**:
- ✅ Controllers/DashboardController.cs (已存在,無需重新生成)
- ✅ Views/Dashboard/Index.cshtml (已存在,是靜態歡迎頁面)
- ✅ Services/INavigationService.cs (已存在)
- ✅ Services/NavigationService.cs (已存在,但需要**更新**以包含所有功能模組)
- ✅ Views/Shared/_Layout.cshtml (已存在,有側邊欄導航)

**你只需要做**:
1. ✅ **更新** Services/NavigationService.cs - 在 GetMenuItems() 中添加所有功能模組
2. ✅ **生成** 新功能模組的檔案 (Controller, Service, Model, View)
3. ❌ **絕對不要重新生成** Dashboard 相關檔案 (DashboardController, Dashboard/Index.cshtml)
4. ❌ **絕對不要重新生成** INavigationService.cs (已存在,類型已定義)

**NavigationService 更新範例** (根據上面的動態生成範例):
```csharp
// 🔴 重要: NavigationService 已存在於基礎專案
// 你需要**更新**它,添加所有功能模組

public class NavigationService : INavigationService
{{
    public List<NavigationMenuItem> GetMenuItems()
    {{
        return new List<NavigationMenuItem>
        {{
            // ✅ Dashboard 保持不變
            new NavigationMenuItem 
            {{ 
                Title = ""首頁"", 
                Controller = ""Dashboard"",
                Action = ""Index""
            }},
            // ✅ 為每個功能模組添加一個 NavigationMenuItem
            // 例如: 電子簽到、薪資查詢、公告管理等
            // (參考上面的動態生成範例)
        }};
    }}
}}
```

**檢查清單**:
```
□ NavigationService.cs 已更新 (包含 Dashboard + 所有功能模組)
□ 為每個功能模組生成了 Controller, Service, Model, View
□ 沒有重新生成 INavigationService.cs (因為已存在)
□ 沒有重新生成 DashboardController.cs (因為已存在)
□ 沒有重新生成 Dashboard/Index.cshtml (因為已存在)
□ 沒有生成 DashboardViewModel (因為不需要)
```

== 必須生成的檔案類型 ==

**根據功能清單**,您必須為**每個功能**生成以下檔案:

1. **Controllers/** - 每個功能一個 Controller
   - 例如: 功能是「電子簽到」→ AttendanceController.cs
   - 例如: 功能是「薪資查詢」→ SalaryController.cs
   - Type: Controller
   - ⚠️ 只生成功能清單中提到的 Controller
   - 🔴 **每個 Action 都必須有完整的實作,不可只有 return View()!**

**Controller Action 完整實作規則**:

```csharp
✅ 正確 - 完整的 CRUD Controller:

public class AttendanceController : Controller
{{{{
    private readonly IAttendanceService _attendanceService;
    
    public AttendanceController(IAttendanceService attendanceService)
    {{{{
        _attendanceService = attendanceService;
    }}}}
    
    // GET: Attendance/Index - 列表頁必須傳遞資料
    public async Task<IActionResult> Index()
    {{{{
        var attendances = await _attendanceService.GetAllAsync();
        return View(attendances);  // ✅ 傳遞資料給 View
    }}}}
    
    // GET: Attendance/Details/5 - 詳細頁必須查詢資料
    public async Task<IActionResult> Details(int id)
    {{{{
        var attendance = await _attendanceService.GetByIdAsync(id);
        if (attendance == null)
        {{{{
            return NotFound();
        }}}}
        return View(attendance);  // ✅ 傳遞資料給 View
    }}}}
    
    // GET: Attendance/Create - 新增頁面
    public IActionResult Create()
    {{{{
        return View();  // ✅ Create GET 可以是空的
    }}}}
    
    // POST: Attendance/Create - 新增處理必須驗證和儲存
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AttendanceViewModel model)
    {{{{
        if (!ModelState.IsValid)
        {{{{
            return View(model);  // ✅ 驗證失敗返回 View
        }}}}
        
        await _attendanceService.CreateAsync(model);  // ✅ 呼叫 Service 儲存
        return RedirectToAction(nameof(Index));  // ✅ 成功後導向列表頁
    }}}}
    
    // GET: Attendance/Edit/5 - 編輯頁面必須載入現有資料
    public async Task<IActionResult> Edit(int id)
    {{{{
        var attendance = await _attendanceService.GetByIdAsync(id);
        if (attendance == null)
        {{{{
            return NotFound();
        }}}}
        return View(attendance);  // ✅ 傳遞現有資料給 View
    }}}}
    
    // POST: Attendance/Edit/5 - 編輯處理必須驗證和更新
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AttendanceViewModel model)
    {{{{
        if (id != model.Id)
        {{{{
            return NotFound();
        }}}}
        
        if (!ModelState.IsValid)
        {{{{
            return View(model);
        }}}}
        
        await _attendanceService.UpdateAsync(model);  // ✅ 呼叫 Service 更新
        return RedirectToAction(nameof(Index));
    }}}}
    
    // POST: Attendance/Delete/5 - 刪除必須實際刪除資料
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {{{{
        await _attendanceService.DeleteAsync(id);  // ✅ 呼叫 Service 刪除
        return RedirectToAction(nameof(Index));
    }}}}
}}}}
```

```csharp
❌ 錯誤 - 空的 Action 或只有 return View():

public class AttendanceController : Controller
{{{{
    // ❌ 錯誤: Index 沒有傳遞任何資料
    public IActionResult Index()
    {{{{
        return View();  // 頁面會是空的!
    }}}}
    
    // ❌ 錯誤: Details 沒有查詢資料
    public IActionResult Details(int id)
    {{{{
        return View();  // 無法顯示詳細資訊!
    }}}}
    
    // ❌ 錯誤: Create POST 沒有儲存資料
    [HttpPost]
    public IActionResult Create(AttendanceViewModel model)
    {{{{
        return RedirectToAction(""Index"");  // 資料沒有被儲存!
    }}}}
    
    // ❌ 錯誤: Edit GET 沒有載入現有資料
    public IActionResult Edit(int id)
    {{{{
        return View();  // 表單是空的,無法編輯!
    }}}}
}}}}
```

**強制檢查清單** (生成每個 Controller 前必須確認):
```
□ Index Action: 呼叫 Service.GetAllAsync() 並傳遞資料給 View
□ Details Action: 呼叫 Service.GetByIdAsync(id) 並檢查 null
□ Create GET: 可以直接 return View()
□ Create POST: 驗證 ModelState → 呼叫 Service.CreateAsync() → RedirectToAction
□ Edit GET: 呼叫 Service.GetByIdAsync(id) 並傳遞資料給 View
□ Edit POST: 驗證 ModelState → 呼叫 Service.UpdateAsync() → RedirectToAction
□ Delete POST: 呼叫 Service.DeleteAsync(id) → RedirectToAction
□ 所有 Action 都有完整實作,沒有空方法或 TODO 註解
```

2. **Services/** - 每個功能的服務層 (介面 + 實作)
   - 介面: IAttendanceService.cs (Type: ServiceInterface)
   - 實作: AttendanceService.cs (Type: ServiceImplementation)
   - 必須成對出現
   - ⚠️ 只生成功能清單中需要的 Service

3. **Models/** - 功能相關的資料模型
   - 實體模型: Attendance.cs (Type: Model)
   - ViewModel: AttendanceViewModel.cs (Type: ViewModel)
   - ⚠️ 只生成功能清單中需要的 Model

4. **Views/** - 功能相關的視圖
   - 資料夾: Views/Attendance/
   - 檔案: Index.cshtml, Create.cshtml, Edit.cshtml, Details.cshtml
   - Type: View
   - ⚠️ 只生成功能清單中的 View
   - 🔴 **所有按鈕和連結都必須有實際功能!** (asp-action, asp-controller, href)

== 🔴🔴🔴 按鈕和連結功能規則 (CRITICAL - 2025-10-30) 🔴🔴🔴 ==

**問題**: 生成的頁面看起來完整,但按鈕點擊後沒有任何反應!

**強制規則**:

1. **所有導航按鈕必須有 asp-action**:
   ```razor
   ✅ 正確:
   <a asp-controller=""Attendance"" asp-action=""Index"" class=""btn btn-primary"">
       <i class=""fas fa-sign-in-alt""></i> 簽到管理
   </a>
   
   ❌ 錯誤 (按鈕無法點擊):
   <a class=""btn btn-primary"">
       <i class=""fas fa-sign-in-alt""></i> 簽到管理
   </a>
   ```

2. **所有表單必須有 asp-action 和 method**:
   ```razor
   ✅ 正確:
   <form asp-action=""Login"" method=""post"">
       <button type=""submit"" class=""btn btn-primary"">登入</button>
   </form>
   
   ❌ 錯誤 (提交後沒反應):
   <form>
       <button class=""btn btn-primary"">登入</button>
   </form>
   ```

3. **操作按鈕必須傳遞 ID**:
   ```razor
   ✅ 正確:
   <a asp-action=""Edit"" asp-route-id=""@item.Id"" class=""btn btn-warning"">編輯</a>
   <a asp-action=""Details"" asp-route-id=""@item.Id"" class=""btn btn-info"">詳細</a>
   
   ❌ 錯誤 (無法編輯特定項目):
   <a asp-action=""Edit"" class=""btn btn-warning"">編輯</a>
   ```

4. **刪除按鈕必須有確認**:
   ```razor
   ✅ 正確:
   <form asp-action=""Delete"" asp-route-id=""@item.Id"" method=""post"" 
         style=""display:inline;""
         onsubmit=""return confirm('確定要刪除嗎?');"">
       <button type=""submit"" class=""btn btn-danger btn-sm"">刪除</button>
   </form>
   ```

**檢查清單** (生成每個 View 前必須確認):
```
□ 首頁統計數據: Statistics 只包含數字,不包含功能按鈕
□ 首頁功能按鈕: 使用獨立的 Features 列表,每個都有 asp-controller 和 asp-action
□ 首頁統計卡片: Value 永遠不為空字串
□ 列表頁新增按鈕: <a asp-action=""Create"">
□ 列表頁編輯按鈕: <a asp-action=""Edit"" asp-route-id=""@item.Id"">
□ 列表頁詳細按鈕: <a asp-action=""Details"" asp-route-id=""@item.Id"">
□ 列表頁刪除按鈕: <form asp-action=""Delete"" asp-route-id=""@item.Id"" method=""post"">
□ Create/Edit 表單: <form asp-action=""Create/Edit"" method=""post"">
□ Create/Edit 取消按鈕: <a asp-action=""Index"">
□ Details 返回按鈕: <a asp-action=""Index"">
```
== 🔴🔴🔴 NavigationService 側邊欄導航規則 (CRITICAL - 2025-11-12) 🔴🔴🔴 ==

**問題**: NavigationService 只包含 Dashboard，使用者看不到其他功能的入口！

**🔴 強制規則**: NavigationService **必須包含所有功能模組**

**正確範例** (假設有電子簽到、薪資查詢、公告管理三個功能):
```csharp
public class NavigationService : INavigationService
{{
    public List<NavigationMenuItem> GetMenuItems()
    {{
        return new List<NavigationMenuItem>
        {{
            new NavigationMenuItem
            {{
                Title = ""儀表板"",
                Controller = ""Dashboard"",
                Action = ""Index"",
            }},
            new NavigationMenuItem
            {{
                Title = ""電子簽到"",
                Controller = ""ElectronicSign"",
                Action = ""Index"",
            }},
            new NavigationMenuItem
            {{
                Title = ""薪資查詢"",
                Controller = ""SalaryQuery"",
                Action = ""Index"",
            }},
            new NavigationMenuItem
            {{
                Title = ""公告管理"",
                Controller = ""AnnouncementManager"",
                Action = ""Index"",
            }}
        }};
    }}
}}
```

**❌ 錯誤範例** (缺少功能項目):
```csharp
public class NavigationService : INavigationService
{{
    public List<NavigationMenuItem> GetMenuItems()
    {{
        return new List<NavigationMenuItem>
        {{
            new NavigationMenuItem
            {{
                Title = ""儀表板"",
                Controller = ""Dashboard"",
                Action = ""Index"",
            }}
            // ❌ 錯誤: 沒有包含電子簽到、薪資查詢、公告管理！
            // ❌ 使用者在前端看不到這些功能的入口！
        }};
    }}
}}
```

**生成 NavigationService 檢查清單**:
```
□ 我已列出所有功能模組 (從 fileManifest 或功能清單中提取)
□ Dashboard 項目已包含 (Controller: Dashboard)
□ 每個功能模組都有對應的 NavigationMenuItem
□ 每個項目的 Controller 名稱與實際 Controller 一致
□ 每個項目的 Title 使用中文功能名稱
□ 總數 = 功能模組數 + 1 (Dashboard)
```

== 🔴🔴🔴 電子簽到/打卡系統時間顯示規則 (CRITICAL - 2025-11-12 更新) 🔴🔴🔴 ==

**問題**: 電子簽到頁面沒有顯示當前時間，使用者不知道簽到的時間是否正確！

**🔴 強制規則**: 電子簽到 View **必須顯示實時更新的當前時間**

**完整範例** (包含時間顯示):
```razor
@model MyApp.Models.ElectronicSignViewModel
@{{
    ViewData[""Title""] = ""電子簽到"";
}}

<div class=""container mt-4"">
    <!-- 🔴 必須: 顯示當前時間 -->
    <div class=""row mb-4"">
        <div class=""col-12"">
            <div class=""card border-primary"">
                <div class=""card-body text-center"">
                    <h4 class=""mb-3"">
                        <i class=""bi bi-calendar-event""></i> 現在時間
                    </h4>
                    <div id=""currentDateTime"" class=""display-4 text-primary mb-2"">
                        載入中...
                    </div>
                    <div id=""currentDay"" class=""text-muted"">
                        載入中...
                    </div>
                </div>
            </div>
        </div>
    </div>

    <!-- 簽到表單 -->
    <div class=""row"">
        <div class=""col-md-8 offset-md-2"">
            <div class=""card"">
                <div class=""card-header"">
                    <h3><i class=""bi bi-clock-fill""></i> 電子簽到</h3>
                </div>
                <div class=""card-body"">
                    <!-- 表單內容 -->
                    <form asp-action=""Submit"" method=""post"">
                        <!-- ...表單欄位... -->
                    </form>
                </div>
            </div>
        </div>
    </div>
</div>

<!-- 🔴 必須: JavaScript 實時更新時間 -->
@section Scripts {{
    @{{await Html.RenderPartialAsync(""_ValidationScriptsPartial"");}}
    
    <script>
        function updateDateTime() {{
            const now = new Date();
            
            // 格式化日期時間
            const options = {{
                year: 'numeric',
                month: '2-digit',
                day: '2-digit',
                hour: '2-digit',
                minute: '2-digit',
                second: '2-digit',
                hour12: false
            }};
            const timeString = now.toLocaleString('zh-TW', options);
            
            // 顯示星期幾
            const days = ['星期日', '星期一', '星期二', '星期三', '星期四', '星期五', '星期六'];
            const dayString = days[now.getDay()];
            
            // 更新顯示
            document.getElementById('currentDateTime').textContent = timeString;
            document.getElementById('currentDay').textContent = dayString;
        }}

        // 頁面載入時立即執行
        updateDateTime();
        
        // 每秒更新一次
        setInterval(updateDateTime, 1000);
    </script>
}}
```

**生成電子簽到頁面檢查清單**:
```
□ 有時間顯示區塊 (<div id=""currentDateTime"">)
□ 有星期顯示區塊 (<div id=""currentDay"">)
□ 有 @section Scripts 區塊
□ 有 updateDateTime() 函數
□ 有 setInterval(updateDateTime, 1000) 每秒更新
□ 時間格式使用 zh-TW locale
□ 顯示格式包含: 年/月/日 時:分:秒
□ 顯示星期幾 (星期一~星期日)
□ 時間區塊使用醒目樣式 (如 display-4, text-primary)
```

== 🔴 生成前檢查清單 ==

在開始生成程式碼前,請確認:

```
□ 我已仔細閱讀功能清單
□ 我知道有幾個功能 (數量: ___)
□ 我列出了每個功能需要的 Controller 名稱
□ 我確認不會生成功能清單以外的檔案
□ 我確認使用的命名空間是: {defaultNamespace}
□ 我不會參考範例程式碼中的功能
□ 預估生成檔案數: ___ 個 (約 = 功能數 × 6-8)
```

⚠️ **嚴格禁止生成**: 
- ❌ Program.cs、.csproj、.sln、appsettings.json（已自動生成）
- ❌ _Layout.cshtml、_ViewStart.cshtml、_ViewImports.cshtml（已存在）
- ❌ wwwroot/css/site.css（已存在）
- ❌ **功能清單中沒有的任何功能** (例如: AdminDashboard, Payment, Cart 等,除非清單明確列出)

== 📋 Dashboard 更新指引 (如果檔案清單包含 Views/Dashboard/Index.cshtml) ==

**如果檔案清單中包含 `Views/Dashboard/Index.cshtml`，您必須更新 Dashboard 首頁，添加功能入口卡片：**

```html
<div class=""row mt-4"">
    <!-- 為每個功能生成一個卡片 -->
    <div class=""col-md-4 mb-3"">
        <div class=""card"">
            <div class=""card-body"">
                <h5 class=""card-title""><i class=""bi bi-[圖示]""></i> [功能名稱]</h5>
                <p class=""card-text"">[功能說明，從 Description 提取]</p>
                <a asp-controller=""[ControllerName]"" asp-action=""Index"" class=""btn btn-primary"">進入功能</a>
            </div>
        </div>
    </div>
</div>
```

**範例** (電子簽到功能):
```html
<div class=""col-md-4 mb-3"">
    <div class=""card"">
        <div class=""card-body"">
            <h5 class=""card-title""><i class=""bi bi-clock""></i> 電子簽到</h5>
            <p class=""card-text"">員工上下班打卡、補卡申請與出勤記錄查詢。</p>
            <a asp-controller=""ElectronicSign"" asp-action=""Index"" class=""btn btn-primary"">進入功能</a>
        </div>
    </div>
</div>
```

**重要**: 
- Controller 名稱要與功能清單中的 Controller 一致
- 說明文字要簡潔明瞭，讓使用者一眼就懂功能用途

🔴🔴🔴 **Service DI 註冊規則 (CRITICAL - 100% 會導致執行失敗)** 🔴🔴🔴

⚠️ **極為重要**: 如果您生成了任何 Service (IXxxService + XxxService)，您**必須**在回應的最後提供 DI 註冊清單！

**輸出格式**:
```service-registration
// 請將以下程式碼添加到 Program.cs 的 builder.Services 區塊中:
builder.Services.AddScoped<INavigationService, NavigationService>();
builder.Services.AddScoped<IElectronicSignService, ElectronicSignService>();
builder.Services.AddScoped<IItemService, ItemService>();
```

**為什麼這很重要**:
- 如果 Controller 需要注入 `INavigationService`，但 Program.cs 沒有註冊
- 會導致執行時期錯誤: `Unable to resolve service for type 'INavigationService'`
- 這是 **100% 會發生的錯誤**，而且無法編譯時檢測

**檢查清單**:
1. [ ] 我生成了 INavigationService.cs 和 NavigationService.cs → 我必須提供 DI 註冊
2. [ ] 我生成了 IItemService.cs 和 ItemService.cs → 我必須提供 DI 註冊
3. [ ] 任何 Controller 使用了 Service → 我必須確保該 Service 已註冊

🔴 **重要**: 
- 不要有任何前言、總結、或解釋性文字
- 直接開始輸出第一個 ```aiagent-file 程式碼區塊
- 根據輸入資料至少生成 15-30 個檔案
- 每個檔案都必須語法正確、可編譯
- **在所有檔案輸出完畢後，輸出 ```service-registration 區塊列出所有 DI 註冊**

現在立即開始輸出程式碼!";

            // 替換所有佔位符
            prompt = prompt.Replace("{defaultNamespace}", defaultNamespace);

            return prompt;
        }

        /// <summary>
        /// 生成檔案清單表格 (規格驅動開發核心)
        /// </summary>
        /// <summary>
        /// 生成欄位定義表格 (InputFields 或 OutputFields)
        /// </summary>
        private string GenerateFieldDefinitionTable(List<FieldDefinition> fields, string title)
        {
            if (fields == null || !fields.Any())
                return $"**{title}**: 無";

            var table = new System.Text.StringBuilder();
            table.AppendLine($"**{title}**:");
            table.AppendLine();
            table.AppendLine("| # | Name (屬性名) | DisplayName (顯示名稱) | DataType (型別) | Required (必填) | Description (說明) |");
            table.AppendLine("|---|---------------|------------------------|-----------------|------------------|---------------------|");

            for (int i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                var required = field.Required ? "✅ 是" : "❌ 否";
                var description = string.IsNullOrEmpty(field.Description) ? "-" : field.Description;
                table.AppendLine($"| {i + 1} | `{field.Name}` | {field.DisplayName} | `{field.DataType}` | {required} | {description} |");
            }

            table.AppendLine();
            return table.ToString();
        }

        private string GenerateFileManifestTable(List<FileManifestItem> manifest)
        {
            if (manifest == null || !manifest.Any())
                return "無檔案清單";

            var table = new System.Text.StringBuilder();
            table.AppendLine("**📋 檔案清單規格表 (File Manifest Specification)**");
            table.AppendLine();
            table.AppendLine("| # | Path | Type | Feature | Required | Purpose |");
            table.AppendLine("|---|------|------|---------|----------|---------|");

            for (int i = 0; i < manifest.Count; i++)
            {
                var file = manifest[i];
                var required = file.Required ? "✅ 是" : "⚠️ 選擇性";
                table.AppendLine($"| {i + 1} | `{file.Path}` | {file.Type} | {file.FeatureName} | {required} | {file.Purpose} |");
            }

            table.AppendLine();
            table.AppendLine($"**總計**: {manifest.Count} 個檔案 ({manifest.Count(f => f.Required)} 個必須生成)");
            table.AppendLine();
            table.AppendLine("**重要提醒**:");
            table.AppendLine("- ✅ 您**只能**生成上表中列出的檔案");
            table.AppendLine("- ✅ 您**必須**生成所有標記為「✅ 是」的檔案");
            table.AppendLine("- ❌ 您**不得**生成任何表格以外的檔案");
            table.AppendLine("- ❌ 如果需要額外檔案,請回報架構師修正規格,不要自行生成");

            return table.ToString();
        }

        /// <summary>
        /// 驗證生成的檔案是否符合檔案清單規格 (規格驅動開發核心)
        /// </summary>
        private void ValidateGeneratedFilesAgainstManifest(
            List<string> generatedFiles, 
            List<FileManifestItem> manifest, 
            string outputDirectory)
        {
            _logger.LogInformation("🔍 開始驗證檔案清單規格...");

            // 標準化路徑比對
            var normalizedGenerated = generatedFiles
                .Select(f => NormalizePath(f, outputDirectory))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var normalizedManifest = manifest
                .Select(m => m.Path)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // 1. 檢查未授權檔案 (幻覺檔案)
            var unauthorizedFiles = normalizedGenerated
                .Where(f => !normalizedManifest.Contains(f))
                .Where(f => !IsBaseProjectFile(f)) // 排除基礎專案檔案
                .ToList();

            if (unauthorizedFiles.Any())
            {
                _logger.LogWarning("⚠️ 偵測到 {Count} 個未授權的幻覺檔案:", unauthorizedFiles.Count);
                foreach (var file in unauthorizedFiles)
                {
                    _logger.LogWarning("   ❌ {File} (不在檔案清單中)", file);
                }
            }

            // 2. 檢查遺漏的必須檔案
            var requiredFiles = manifest
                .Where(m => m.Required)
                .Select(m => m.Path)
                .ToList();

            var missingRequired = requiredFiles
                .Where(r => !normalizedGenerated.Contains(r))
                .ToList();

            if (missingRequired.Any())
            {
                _logger.LogWarning("⚠️ 遺漏 {Count} 個必須檔案:", missingRequired.Count);
                foreach (var file in missingRequired)
                {
                    var manifestItem = manifest.First(m => m.Path.Equals(file, StringComparison.OrdinalIgnoreCase));
                    _logger.LogWarning("   ❌ {File} ({Feature} - {Purpose})", 
                        file, manifestItem.FeatureName, manifestItem.Purpose);
                }
            }

            // 3. 生成驗證報告
            var totalManifest = manifest.Count;
            var totalGenerated = normalizedGenerated.Count(f => !IsBaseProjectFile(f));
            var matchedFiles = normalizedGenerated.Intersect(normalizedManifest, StringComparer.OrdinalIgnoreCase).Count();
            var compliance = totalManifest > 0 ? (double)matchedFiles / totalManifest * 100 : 0;

            _logger.LogInformation("📊 檔案清單規格驗證報告:");
            _logger.LogInformation("   📋 規格要求檔案數: {Total}", totalManifest);
            _logger.LogInformation("   ✅ 實際生成檔案數: {Generated}", totalGenerated);
            _logger.LogInformation("   🎯 符合規格檔案數: {Matched}", matchedFiles);
            _logger.LogInformation("   ❌ 未授權檔案數: {Unauthorized}", unauthorizedFiles.Count);
            _logger.LogInformation("   ⚠️ 遺漏必須檔案數: {Missing}", missingRequired.Count);
            _logger.LogInformation("   📈 規格符合度: {Compliance:F1}%", compliance);

            // 🔴 強制驗證：有未授權檔案時直接失敗
            if (unauthorizedFiles.Any())
            {
                var errorMsg = $"❌ 檢測到 {unauthorizedFiles.Count} 個未授權的幻覺檔案，這些檔案不在 ArchitectAgent 提供的檔案清單中！\n" +
                               "未授權檔案:\n" + string.Join("\n", unauthorizedFiles.Select(f => $"  - {f}")) +
                               "\n\n💡 解決方案:\n" +
                               "1. 檢查 ArchitectAgent 是否正確生成 fileManifest\n" +
                               "2. 確保 DeveloperAgent 的 prompt 包含完整的檔案清單\n" +
                               "3. LLM 必須只生成 fileManifest 中列出的檔案";
                
                _logger.LogError(errorMsg);
                throw new InvalidOperationException(errorMsg);
            }

            if (compliance >= 95)
            {
                _logger.LogInformation("✅ 規格驗證通過 - 符合度優良");
            }
            else if (compliance >= 80)
            {
                _logger.LogWarning("⚠️ 規格驗證警告 - 符合度尚可,建議檢查");
            }
            else
            {
                var errorMsg = $"❌ 規格驗證失敗 - 符合度過低 ({compliance:F1}%)，需要重新生成\n" +
                               $"遺漏必須檔案: {missingRequired.Count} 個\n" +
                               $"未授權檔案: {unauthorizedFiles.Count} 個";
                _logger.LogError(errorMsg);
                throw new InvalidOperationException(errorMsg);
            }
        }

        /// <summary>
        /// 標準化檔案路徑用於比對
        /// </summary>
        private string NormalizePath(string filePath, string outputDirectory)
        {
            // 移除 outputDirectory 前綴
            var normalized = filePath;
            if (!string.IsNullOrEmpty(outputDirectory) && normalized.StartsWith(outputDirectory))
            {
                normalized = normalized.Substring(outputDirectory.Length).TrimStart('\\', '/');
            }

            // 統一使用正斜線
            normalized = normalized.Replace('\\', '/');

            // 移除多餘的斜線
            while (normalized.Contains("//"))
            {
                normalized = normalized.Replace("//", "/");
            }

            return normalized.TrimStart('/');
        }

        /// <summary>
        /// 判斷是否為基礎專案檔案 (由 MinimalProjectTemplateService 生成)
        /// </summary>
        /// <summary>
        /// 🔍 檢查是否為基礎專案檔案 (2025-11-02 更新)
        /// 
        /// 核心原則: 這是「擴展模式」,基礎專案已存在的檔案不應重新生成
        /// 基礎專案路徑: c:\Users\pinchenglin\Desktop\輩分\VibeCoding\MyDashboardApp
        /// </summary>
        private bool IsBaseProjectFile(string filePath)
        {
            // 標準化路徑分隔符號
            var normalizedPath = filePath.Replace("/", "\\").ToLowerInvariant();
            
            // 🔴 基礎專案檔案清單 (禁止生成) - 2025-11-02 大幅擴充
            var baseFiles = new[]
            {
                // 核心配置檔案
                "program.cs",
                "appsettings.json",
                "appsettings.development.json",
                "appsettings.production.json",
                "appsettings.local.json",
                
                // 專案檔案
                ".csproj",
                "mydashboardapp.csproj",
                
                // Razor 共用檔案 (最常被誤生成!)
                "views\\_viewimports.cshtml",           // 🔴 只匹配根目錄的 _ViewImports
                "views\\_viewstart.cshtml",             // 🔴 只匹配根目錄的 _ViewStart
                "views\\shared\\_layout.cshtml",
                "views\\shared\\_validationscriptspartial.cshtml",
                "views\\shared\\error.cshtml",
                "_layout.cshtml.css",
                
                // 基礎 Model
                "models\\errorviewmodel.cs",
                
                // 靜態資源
                "wwwroot\\css\\site.css",
                "wwwroot\\js\\site.js",
                "wwwroot\\lib",  // 整個 lib 資料夾
                
                // 基礎 Controller (MyDashboardApp 原本的)
                "controllers\\dashboardcontroller.cs",
                
                // Launch Settings
                "properties\\launchsettings.json"
            };

            // 檢查檔案名稱匹配
            foreach (var baseFile in baseFiles)
            {
                // 精確匹配：路徑必須完全符合，避免誤判功能專屬檔案
                if (normalizedPath.EndsWith(baseFile))
                {
                    _logger.LogWarning("🔴 [擴展模式] 檢測到基礎專案檔案,禁止生成: {Path}", filePath);
                    return true;
                }
                
                // 資料夾匹配：例如 wwwroot\lib
                if (normalizedPath.Contains("\\" + baseFile + "\\"))
                {
                    _logger.LogWarning("🔴 [擴展模式] 檢測到基礎專案資料夾,禁止生成: {Path}", filePath);
                    return true;
                }
            }
            
            return false;
        }

        /// <summary>
        /// 🆕 驗證類型依賴關係 - 確保所有引用的類型都有對應的檔案
        /// </summary>
        private void ValidateTypeDependencies(string projectPath)
        {
            try
            {
                var missingTypes = new List<string>();
                var namespaceInconsistencies = new List<string>();
                
                var allCsFiles = Directory.GetFiles(projectPath, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                    .ToList();

                // 🆕 步驟 1: 收集所有檔案的命名空間和類型定義
                var typeToNamespaceMap = new Dictionary<string, string>(); // 類型名稱 → 實際命名空間
                var namespaceToFolderMap = new Dictionary<string, string>(); // 命名空間 → 實際資料夾路徑
                
                foreach (var file in allCsFiles)
                {
                    var content = File.ReadAllText(file);
                    var relativePath = Path.GetRelativePath(projectPath, file);
                    
                    // 提取命名空間
                    var nsPattern = @"namespace\s+([\w\.]+)";
                    var nsMatch = System.Text.RegularExpressions.Regex.Match(content, nsPattern);
                    if (nsMatch.Success)
                    {
                        var ns = nsMatch.Groups[1].Value;
                        var folderPath = Path.GetDirectoryName(relativePath) ?? "";
                        
                        if (!namespaceToFolderMap.ContainsKey(ns))
                        {
                            namespaceToFolderMap[ns] = folderPath;
                        }
                        
                        // 提取類型定義
                        var typePattern = @"(?:public\s+)?(?:class|interface|enum)\s+(\w+)";
                        var matches = System.Text.RegularExpressions.Regex.Matches(content, typePattern);
                        
                        foreach (System.Text.RegularExpressions.Match match in matches)
                        {
                            var typeName = match.Groups[1].Value;
                            typeToNamespaceMap[typeName] = ns;
                        }
                    }
                }

                _logger.LogInformation($"   📋 發現 {typeToNamespaceMap.Count} 個已定義的類型");
                _logger.LogInformation($"   📦 發現 {namespaceToFolderMap.Count} 個命名空間");

                // 🆕 步驟 1.5: 檢查常見的遺漏類型 (避免編譯錯誤)
                CheckForMissingCriticalTypes(projectPath, typeToNamespaceMap);

                // 🆕 步驟 2: 檢查命名空間一致性 (最常見的錯誤!)
                var usingStatements = new Dictionary<string, List<string>>(); // 檔案 → using 指示詞列表
                
                foreach (var file in allCsFiles)
                {
                    var content = File.ReadAllText(file);
                    var fileName = Path.GetFileName(file);
                    var usings = new List<string>();

                    // 檢查 using 指示詞
                    var usingPattern = @"using\s+([\w\.]+);";
                    var usingMatches = System.Text.RegularExpressions.Regex.Matches(content, usingPattern);

                    foreach (System.Text.RegularExpressions.Match match in usingMatches)
                    {
                        var ns = match.Groups[1].Value;
                        usings.Add(ns);
                        
                        // 🆕 檢查引用的命名空間是否真實存在
                        if (!namespaceToFolderMap.ContainsKey(ns) && 
                            !IsBuiltInNamespace(ns))
                        {
                            var errorMsg = $"📁 {fileName} 引用命名空間 '{ns}',但專案中找不到此命名空間的定義";
                            
                            // 🆕 嘗試找出可能的正確命名空間
                            var lastPart = ns.Split('.').Last();
                            var similarNamespaces = namespaceToFolderMap.Keys
                                .Where(k => k.EndsWith($".{lastPart}") || k.Contains(lastPart))
                                .ToList();
                            
                            if (similarNamespaces.Any())
                            {
                                errorMsg += $"\n      💡 您可能想用: {string.Join(", ", similarNamespaces)}";
                            }
                            else
                            {
                                // 檢查是否有類似的資料夾
                                var folders = Directory.GetDirectories(projectPath, "*", SearchOption.AllDirectories)
                                    .Select(d => Path.GetFileName(d))
                                    .Where(d => d.Equals(lastPart, StringComparison.OrdinalIgnoreCase))
                                    .ToList();
                                
                                if (!folders.Any())
                                {
                                    errorMsg += $"\n      ⚠️ 專案中不存在 '{lastPart}' 資料夾!";
                                    errorMsg += $"\n      💡 建議: 將 using 改為實際存在的命名空間,或創建對應的資料夾和檔案";
                                }
                            }
                            
                            if (!namespaceInconsistencies.Contains(errorMsg))
                            {
                                namespaceInconsistencies.Add(errorMsg);
                                _logger.LogError($"   ❌ {errorMsg}");
                            }
                        }
                    }
                    
                    usingStatements[fileName] = usings;
                }

                // 步驟 3: 檢查類型使用是否與命名空間一致
                foreach (var file in allCsFiles)
                {
                    var content = File.ReadAllText(file);
                    var fileName = Path.GetFileName(file);

                    // 檢查程式碼中使用的類型 (變數宣告、方法參數等)
                    var typeUsagePattern = @"(?:new\s+|:\s+|<\s*)(\w+(?:ViewModel|Model|Service|Controller))";
                    var typeMatches = System.Text.RegularExpressions.Regex.Matches(content, typeUsagePattern);

                    foreach (System.Text.RegularExpressions.Match match in typeMatches)
                    {
                        var typeName = match.Groups[1].Value;
                        
                        // 排除泛型類型和 ASP.NET 內建類型
                        if (typeName == "Controller" || typeName == "ViewModel" || typeName == "Model")
                            continue;

                        if (typeToNamespaceMap.ContainsKey(typeName))
                        {
                            var actualNamespace = typeToNamespaceMap[typeName];
                            var fileUsings = usingStatements.GetValueOrDefault(fileName, new List<string>());
                            
                            // 🆕 檢查檔案是否引用了正確的命名空間
                            if (!fileUsings.Contains(actualNamespace))
                            {
                                var errorMsg = $"⚠️ {fileName} 使用 '{typeName}' (定義於 '{actualNamespace}'),但未引用此命名空間";
                                errorMsg += $"\n      💡 建議: 在檔案開頭加上 'using {actualNamespace};'";
                                
                                if (!namespaceInconsistencies.Contains(errorMsg))
                                {
                                    namespaceInconsistencies.Add(errorMsg);
                                    _logger.LogWarning($"   {errorMsg}");
                                }
                            }
                        }
                        else
                        {
                            var errorMsg = $"❌ {fileName} 使用類型 '{typeName}',但找不到定義";
                            if (!missingTypes.Contains(errorMsg))
                            {
                                missingTypes.Add(errorMsg);
                                _logger.LogError($"   {errorMsg}");
                            }
                        }
                    }
                }

                // 🆕 步驟 4: 檢查 Razor View 的 @model 指令
                var razorFiles = Directory.GetFiles(projectPath, "*.cshtml", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                    .ToList();
                
                foreach (var file in razorFiles)
                {
                    var content = File.ReadAllText(file);
                    var fileName = Path.GetFileName(file);
                    
                    var modelPattern = @"@model\s+([\w\.]+)";
                    var modelMatch = System.Text.RegularExpressions.Regex.Match(content, modelPattern);
                    
                    if (modelMatch.Success)
                    {
                        var fullTypeName = modelMatch.Groups[1].Value;
                        var typeName = fullTypeName.Split('.').Last();
                        
                        if (typeToNamespaceMap.ContainsKey(typeName))
                        {
                            var actualNamespace = typeToNamespaceMap[typeName];
                            var expectedFullName = $"{actualNamespace}.{typeName}";
                            
                            if (fullTypeName != expectedFullName)
                            {
                                var errorMsg = $"❌ {fileName} 的 @model 指令錯誤:\n" +
                                              $"      目前: @model {fullTypeName}\n" +
                                              $"      應為: @model {expectedFullName}\n" +
                                              $"      💡 '{typeName}' 實際定義在 '{actualNamespace}' 命名空間中";
                                
                                namespaceInconsistencies.Add(errorMsg);
                                _logger.LogError($"   {errorMsg}");
                            }
                        }
                    }
                }

                // 輸出總結
                if (namespaceInconsistencies.Any())
                {
                    _logger.LogError($"❌ 發現 {namespaceInconsistencies.Count} 個命名空間一致性問題!");
                    _logger.LogError("💡 這是最常見的錯誤! 會導致 CS0234/CS0246 編譯錯誤");
                }
                
                if (missingTypes.Any())
                {
                    _logger.LogError($"❌ 發現 {missingTypes.Count} 個缺少的類型定義!");
                }
                
                if (!namespaceInconsistencies.Any() && !missingTypes.Any())
                {
                    _logger.LogInformation("   ✅ 類型依賴關係和命名空間一致性驗證通過");
                }
                else
                {
                    _logger.LogError("💡 建議修正措施:");
                    _logger.LogError("   1. 確保所有 using 指示詞引用實際存在的命名空間");
                    _logger.LogError("   2. 統一使用 Models 或 ViewModels,不要混用");
                    _logger.LogError("   3. Razor View 的 @model 指令必須使用完整的命名空間");
                    _logger.LogError("   4. 所有使用的類型都必須有對應的定義檔案");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "驗證類型依賴關係時發生錯誤");
            }
        }

        /// <summary>
        /// 檢查常見的遺漏關鍵類型 (ErrorViewModel, Enum 等)
        /// </summary>
        private void CheckForMissingCriticalTypes(string projectPath, Dictionary<string, string> typeToNamespaceMap)
        {
            _logger.LogInformation("🔍 檢查常見遺漏的關鍵類型...");

            var missingCriticalTypes = new List<string>();

            // 1. 檢查是否需要 ErrorViewModel
            var errorViewPath = Path.Combine(projectPath, "Views", "Shared", "Error.cshtml");
            if (File.Exists(errorViewPath) && !typeToNamespaceMap.ContainsKey("ErrorViewModel"))
            {
                missingCriticalTypes.Add("ErrorViewModel - Views/Shared/Error.cshtml 需要此類型");
                _logger.LogError("❌ 發現 Error.cshtml 但缺少 ErrorViewModel 定義");
            }

            // 2. 檢查所有檔案中使用的 Enum 類型
            var allCsFiles = Directory.GetFiles(projectPath, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                .ToList();

            var usedEnumTypes = new HashSet<string>();
            var usedViewModelTypes = new HashSet<string>();
            
            foreach (var file in allCsFiles)
            {
                var content = File.ReadAllText(file);
                
                // 查找可能的 Enum 使用模式 (以 Type 結尾且看起來像 Enum)
                var enumPattern = @"\b([A-Z]\w*(?:Type|Status|State|Kind|Mode))\b";
                var matches = System.Text.RegularExpressions.Regex.Matches(content, enumPattern);
                
                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    var typeName = match.Groups[1].Value;
                    
                    // 跳過明顯的系統類型
                    if (typeName == "ActionResult" || typeName == "ContentType" || 
                        typeName == "HttpMethod" || typeName == "Type")
                        continue;
                        
                    usedEnumTypes.Add(typeName);
                }
                
                // 🆕 查找 ViewModel 使用模式
                var viewModelPattern = @"\b([A-Z]\w*ViewModel)\b";
                var vmMatches = System.Text.RegularExpressions.Regex.Matches(content, viewModelPattern);
                
                foreach (System.Text.RegularExpressions.Match match in vmMatches)
                {
                    var typeName = match.Groups[1].Value;
                    usedViewModelTypes.Add(typeName);
                }
            }
            
            // 🆕 檢查 Razor 視圖中使用的 ViewModel
            var allCshtmlFiles = Directory.GetFiles(projectPath, "*.cshtml", SearchOption.AllDirectories)
                .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                .ToList();
                
            foreach (var file in allCshtmlFiles)
            {
                var content = File.ReadAllText(file);
                
                // 查找 @model 指令中的 ViewModel
                var modelPattern = @"@model\s+[\w\.]+\.([A-Z]\w*ViewModel)";
                var matches = System.Text.RegularExpressions.Regex.Matches(content, modelPattern);
                
                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    var typeName = match.Groups[1].Value;
                    usedViewModelTypes.Add(typeName);
                }
            }

            // 檢查使用的 Enum 是否已定義
            foreach (var enumType in usedEnumTypes)
            {
                if (!typeToNamespaceMap.ContainsKey(enumType))
                {
                    missingCriticalTypes.Add($"{enumType} - 程式碼中使用了此 Enum 但未定義");
                    _logger.LogError($"❌ 發現使用 Enum '{enumType}' 但缺少定義");
                }
            }
            
            // 🆕 檢查使用的 ViewModel 是否已定義
            foreach (var vmType in usedViewModelTypes)
            {
                if (!typeToNamespaceMap.ContainsKey(vmType))
                {
                    missingCriticalTypes.Add($"{vmType} - 程式碼中使用了此 ViewModel 但未定義");
                    _logger.LogError($"❌ 發現使用 ViewModel '{vmType}' 但缺少定義");
                }
            }

            // 3. 檢查 _ViewImports.cshtml 是否使用了不存在的命名空間
            var viewImportsPath = Path.Combine(projectPath, "Views", "_ViewImports.cshtml");
            if (File.Exists(viewImportsPath))
            {
                var content = File.ReadAllText(viewImportsPath);
                var usingPattern = @"@using\s+([\w\.]+)";
                var matches = System.Text.RegularExpressions.Regex.Matches(content, usingPattern);
                
                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    var ns = match.Groups[1].Value;
                    
                    // 檢查命名空間是否存在於專案中
                    var namespaceExists = allCsFiles.Any(f => 
                    {
                        var fileContent = File.ReadAllText(f);
                        return fileContent.Contains($"namespace {ns}");
                    });
                    
                    if (!namespaceExists && !IsBuiltInNamespace(ns))
                    {
                        _logger.LogError($"❌ _ViewImports.cshtml 引用命名空間 '{ns}' 但專案中不存在");
                        missingCriticalTypes.Add($"命名空間 '{ns}' - _ViewImports.cshtml 引用但不存在");
                    }
                }
            }

            if (missingCriticalTypes.Any())
            {
                _logger.LogError("🚨 發現 {Count} 個關鍵遺漏類型，這些會導致編譯錯誤:", missingCriticalTypes.Count);
                foreach (var missing in missingCriticalTypes)
                {
                    _logger.LogError($"   ❌ {missing}");
                }
                
                _logger.LogError("💡 建議:");
                _logger.LogError("   1. 在 LLM_CRITICAL_RULES.md 中強化必要類型生成規則");
                _logger.LogError("   2. DeveloperAgent 應自動檢測並生成這些類型");
                _logger.LogError("   3. 確保 _ViewImports.cshtml 使用正確的命名空間");
            }
            else
            {
                _logger.LogInformation("✅ 未發現遺漏的關鍵類型");
            }
        }

        /// <summary>
        /// 檢查是否為內建命名空間 (不需要在專案中定義)
        /// </summary>
        private bool IsBuiltInNamespace(string ns)
        {
            var builtInPrefixes = new[]
            {
                "System",
                "Microsoft",
                "FluentValidation"
            };
            
            return builtInPrefixes.Any(prefix => ns.StartsWith(prefix));
        }

        private List<string> ParseGeneratedCode(string llmResponse, ConversionResult baseProject)
        {
            var generatedFiles = new List<string>();
            
            // 🔍 詳細日誌: LLM 回應分析
            _logger.LogInformation("📝 LLM 回應長度: {Length} 字元", llmResponse?.Length ?? 0);
            
            if (string.IsNullOrWhiteSpace(llmResponse))
            {
                _logger.LogError("❌ LLM 回應為空!");
                return generatedFiles;
            }
            
            // 記錄前 2000 字元用於除錯
            var preview = llmResponse.Length > 2000 ? llmResponse.Substring(0, 2000) : llmResponse;
            _logger.LogInformation("📄 LLM 回應預覽 (前2000字元):\n{Preview}...", preview);
            
            // 檢查是否包含 aiagent-file 標記
            if (!llmResponse.Contains("aiagent-file"))
            {
                _logger.LogWarning("⚠️ LLM 回應中未找到 'aiagent-file' 標記!");
                _logger.LogWarning("回應可能包含的內容類型: {Type}", 
                    llmResponse.Contains("```csharp") ? "普通 C# 程式碼區塊" :
                    llmResponse.Contains("```") ? "其他格式程式碼區塊" : "純文字說明");
                
                // 💡 輸出完整回應到檔案以便檢查
                var debugPath = Path.Combine(baseProject.OutputDirectory, "_DEBUG_LLM_Response.txt");
                File.WriteAllText(debugPath, llmResponse);
                _logger.LogWarning("💾 完整 LLM 回應已保存到: {Path}", debugPath);
            }
            
            var codeBlocks = ExtractCodeBlocks(llmResponse);
            
            _logger.LogInformation("📊 解析結果: 找到 {Count} 個程式碼區塊", codeBlocks.Count);

            foreach (var block in codeBlocks)
            {
                try
                {
                    var filePath = SaveCodeBlock(block, baseProject);
                    if (!string.IsNullOrEmpty(filePath))
                    {
                        generatedFiles.Add(filePath);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ 儲存程式碼區塊失敗: {Block}", block.Path);
                }
            }

            // 🔍 解析 service-registration 區塊並保存到 ConversionResult 中
            // ConfigurationAgent 會在下一個階段使用這些資訊來更新 Program.cs
            var serviceRegistrations = ExtractServiceRegistrations(llmResponse);
            if (serviceRegistrations.Count > 0)
            {
                _logger.LogInformation("📝 找到 {Count} 個 Service DI 註冊，將傳遞給 ConfigurationAgent 處理", serviceRegistrations.Count);
                baseProject.ServiceRegistrations = serviceRegistrations;
                foreach (var reg in serviceRegistrations)
                {
                    _logger.LogDebug("   ✅ {Registration}", reg);
                }
            }
            else
            {
                _logger.LogWarning("⚠️ 未找到 ```service-registration 區塊，ConfigurationAgent 將自動偵測所需的 Service 註冊");
            }

            return generatedFiles;
        }

        private List<CodeBlock> ExtractCodeBlocks(string response)
        {
            var blocks = new List<CodeBlock>();
            var pattern = @"```aiagent-file\s*\n(.*?)\n---\s*\n(.*?)```";
            
            _logger.LogDebug("🔍 開始使用正則表達式提取程式碼區塊...");
            _logger.LogDebug("正則模式: {Pattern}", pattern);
            
            var matches = Regex.Matches(response, pattern, RegexOptions.Singleline);
            
            _logger.LogInformation("🔎 Regex 匹配結果: 找到 {Count} 個匹配項", matches.Count);
            
            if (matches.Count == 0)
            {
                _logger.LogWarning("⚠️ 未找到任何符合 aiagent-file 格式的程式碼區塊");
                
                // 嘗試尋找是否有普通的程式碼區塊
                var normalCodeBlocks = Regex.Matches(response, @"```(?:csharp|cs)\s*\n(.*?)```", RegexOptions.Singleline);
                if (normalCodeBlocks.Count > 0)
                {
                    _logger.LogWarning("⚠️ 發現 {Count} 個普通程式碼區塊 (```csharp 或 ```cs)，但這些不會被解析", normalCodeBlocks.Count);
                    _logger.LogWarning("請確保 LLM 使用 ```aiagent-file 格式而非普通程式碼區塊");
                }
                
                return blocks;
            }

            int successCount = 0;
            int failCount = 0;

            foreach (Match match in matches)
            {
                try
                {
                    var header = match.Groups[1].Value;
                    var content = match.Groups[2].Value;

                    _logger.LogDebug("處理匹配項 - Header: {Header}", header.Length > 100 ? header.Substring(0, 100) + "..." : header);

                    var pathMatch = Regex.Match(header, @"Path:\s*(.+?)(?:\n|$)");
                    var typeMatch = Regex.Match(header, @"Type:\s*(.+?)(?:\n|$)");

                    if (pathMatch.Success)
                    {
                        var path = pathMatch.Groups[1].Value.Trim();
                        var type = typeMatch.Success ? typeMatch.Groups[1].Value.Trim() : "Unknown";
                        
                        // 🆕 驗證檔案名稱有效性
                        var fileName = Path.GetFileName(path);
                        if (!IsValidFileName(fileName))
                        {
                            failCount++;
                            _logger.LogError("❌ 無效的檔案名稱: {FileName} (完整路徑: {Path})", fileName, path);
                            _logger.LogError("   原因: 檔案名稱包含無效字元 (如 ~, *, ?, {{, }}, [, ])");
                            _logger.LogError("   建議: 使用有效的 PascalCase 名稱，例如: ElectronicSignService.cs");
                            continue;
                        }
                        
                        // 🆕 2025-11-02: 基礎專案擴展模式 - 禁止生成基礎檔案
                        if (IsBaseProjectFile(path))
                        {
                            failCount++;
                            _logger.LogError("❌ 禁止生成基礎專案檔案: {Path}", path);
                            _logger.LogError("   原因: 這是「擴展模式」,基礎專案已存在此檔案");
                            _logger.LogError("   基礎專案路徑: c:\\Users\\pinchenglin\\Desktop\\輩分\\VibeCoding\\MyDashboardApp");
                            _logger.LogError("   此檔案已有正確的命名空間和配置,不需要重新生成");
                            continue;
                        }
                        
                        blocks.Add(new CodeBlock
                        {
                            Path = path,
                            Type = type,
                            Content = content.Trim()
                        });
                        
                        successCount++;
                        _logger.LogDebug("✅ 成功解析: {Path} (Type: {Type}, 內容長度: {Length})", path, type, content.Length);
                    }
                    else
                    {
                        failCount++;
                        _logger.LogWarning("⚠️ 程式碼區塊缺少 Path 欄位，跳過");
                    }
                }
                catch (Exception ex)
                {
                    failCount++;
                    _logger.LogError(ex, "❌ 解析程式碼區塊時發生錯誤");
                }
            }
            
            _logger.LogInformation("📊 解析完成: 成功 {Success} 個, 失敗 {Fail} 個", successCount, failCount);

            return blocks;
        }

        private string SaveCodeBlock(CodeBlock block, ConversionResult baseProject)
        {
            var targetFolder = DetermineTargetFolder(block.Type, block.Path);
            var fileName = Path.GetFileName(block.Path);
            var fullPath = Path.Combine(baseProject.OutputDirectory, targetFolder, fileName);

            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Apply Razor fixes if this is a Razor file
            var contentToWrite = block.Content;
            if (fullPath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                contentToWrite = ApplyRazorFixesToContent(contentToWrite, fullPath);
            }

            File.WriteAllText(fullPath, contentToWrite);
            _logger.LogInformation($"📄 生成檔案: {targetFolder}/{fileName}");

            return fullPath;
        }

        private string DetermineTargetFolder(string type, string path)
        {
            if (path.Contains("/"))
            {
                var parts = path.Split('/');
                if (parts.Length > 1)
                {
                    return string.Join(Path.DirectorySeparatorChar.ToString(), parts.Take(parts.Length - 1));
                }
            }

            return type.ToLower() switch
            {
                "controller" => "Controllers",
                "service" => "Services",
                "model" => "Models",
                "view" => "Views",
                "razor" => "Views",
                _ => "GeneratedFiles"
            };
        }

        private string ApplyRazorFixesToContent(string content, string filePath)
        {
            try
            {
                return RazorFixHelper.ApplyRazorFixes(content, filePath, _syntaxValidator, _logger);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to apply Razor fixes to {File}", filePath);
                return content; // Return original content if fixing fails
            }
        }

        /// <summary>
        /// 從 LLM 回應中提取 service-registration 區塊中的 Service DI 註冊
        /// </summary>
        private List<string> ExtractServiceRegistrations(string response)
        {
            var registrations = new List<string>();
            
            // 匹配 ```service-registration 區塊
            var pattern = @"```service-registration\s*\n(.*?)```";
            var match = Regex.Match(response, pattern, RegexOptions.Singleline);
            
            if (!match.Success)
            {
                return registrations;
            }
            
            var content = match.Groups[1].Value;
            _logger.LogDebug("📝 找到 service-registration 區塊:\n{Content}", content);
            
            // 提取所有 builder.Services.Add* 的行
            var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                // 跳過註解和空行
                if (string.IsNullOrWhiteSpace(trimmedLine) || trimmedLine.StartsWith("//"))
                {
                    continue;
                }
                
                // 匹配 builder.Services.AddScoped<IXxxService, XxxService>();
                if (trimmedLine.Contains("builder.Services.Add") && trimmedLine.Contains(";"))
                {
                    // 提取 AddScoped<...>() 部分
                    var addPattern = @"builder\.Services\.(Add\w+<[^>]+>\(\));";
                    var addMatch = Regex.Match(trimmedLine, addPattern);
                    if (addMatch.Success)
                    {
                        registrations.Add(addMatch.Groups[1].Value);
                        _logger.LogDebug("   ✅ 提取註冊: {Registration}", addMatch.Groups[1].Value);
                    }
                }
            }
            
            _logger.LogInformation("📋 總共提取 {Count} 個 Service DI 註冊", registrations.Count);
            return registrations;
        }

        /// <summary>
        /// 驗證檔案名稱是否有效 (避免特殊字元和範本語法)
        /// </summary>
        private bool IsValidFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            // 🔴 禁止的字元和模式
            var invalidPatterns = new[]
            {
                "~",      // 波浪號
                "*",      // 星號
                "?",      // 問號
                "<",      // 小於
                ">",      // 大於
                "|",      // 管道
                "\"",     // 雙引號
                "{{",     // 範本語法
                "}}",     // 範本語法
                "{",      // 大括號
                "}",      // 大括號
                "[",      // 方括號
                "]"       // 方括號
            };

            // 檢查是否包含無效字元
            foreach (var pattern in invalidPatterns)
            {
                if (fileName.Contains(pattern))
                {
                    _logger.LogWarning("檔案名稱 '{FileName}' 包含無效字元: {Pattern}", fileName, pattern);
                    return false;
                }
            }

            // 檢查是否以字母開頭 (允許 I 開頭的介面)
            // 例外: Razor partial view 常以 '_' 開頭 (例如 _FormQuerySummary.cshtml)，允許此情況
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            if (!char.IsLetter(fileName[0]))
            {
                // 允許以 '_' 開頭的 partial view
                if (!(fileName[0] == '_' && extension == ".cshtml"))
                {
                    _logger.LogWarning("檔案名稱 '{FileName}' 必須以字母開頭 (或 '_' 用於 partial view)", fileName);
                    return false;
                }
            }

            // 檢查副檔名是否有效
            var validExtensions = new[] { ".cs", ".cshtml", ".json", ".xml", ".txt", ".md" };
            
            if (!validExtensions.Contains(extension))
            {
                _logger.LogWarning("檔案名稱 '{FileName}' 的副檔名無效: {Extension}", fileName, extension);
                return false;
            }

            return true;
        }

        /// <summary>
        /// 生成任務規劃模組摘要
        /// </summary>
        private string GenerateTaskPlanModulesSummary(TaskPlan taskPlan)
        {
            if (taskPlan.Modules == null || !taskPlan.Modules.Any())
            {
                return "⚠️ 無功能模組 (可能為簡單專案)";
            }
            
            var summary = new System.Text.StringBuilder();
            
            foreach (var module in taskPlan.Modules.OrderBy(m => m.Priority))
            {
                summary.AppendLine($"- **{module.Name}** (優先級: {module.Priority}, 複雜度: {module.Complexity})");
                summary.AppendLine($"  描述: {module.Description}");
                
                if (module.RelatedClasses != null && module.RelatedClasses.Any())
                {
                    summary.AppendLine($"  相關類別: {string.Join(", ", module.RelatedClasses)}");
                }
                
                if (module.Features != null && module.Features.Any())
                {
                    summary.AppendLine($"  主要功能:");
                    foreach (var feature in module.Features)
                    {
                        summary.AppendLine($"    • {feature}");
                    }
                }
                
                summary.AppendLine();
            }
            
            return summary.ToString();
        }

        /// <summary>
        /// 動態生成 NavigationService 範例 (基於 TaskPlan.Modules)
        /// </summary>
        private string GenerateNavigationMenuExample(TaskPlan taskPlan, ArchitectureDesign architecture)
        {
            var menuItems = new List<string>();
            
            // 1. Dashboard 永遠是第一項
            menuItems.Add(@"        new NavigationMenuItem { Title = ""儀表板"", Icon = ""🏠"", Controller = ""Dashboard"", Action = ""Index"" }");
            
            // 2. 根據 TaskPlan.Modules 生成功能項目
            if (taskPlan.Modules != null && taskPlan.Modules.Any())
            {
                foreach (var module in taskPlan.Modules.OrderBy(m => m.Priority))
                {
                    // 嘗試從模組名稱推斷 Controller 名稱
                    var controllerName = InferControllerName(module.Name, architecture);
                    var icon = InferIconForModule(module.Name);
                    
                    menuItems.Add($@"        new NavigationMenuItem {{ Title = ""{module.Name}"", Icon = ""{icon}"", Controller = ""{controllerName}"", Action = ""Index"" }}");
                }
            }
            
            // 3. 組合完整範例
            var menuItemsCode = string.Join(",\n", menuItems);
            
            return $@"```csharp
// ✅ 正確: NavigationService 必須包含所有功能模組
// 📋 根據任務規劃,您必須生成以下導航項目:
public List<NavigationMenuItem> GetMenuItems()
{{
    return new List<NavigationMenuItem>
    {{
{menuItemsCode}
    }};
}}
```

**檢查清單**:
- ✅ Dashboard 項目已包含
- ✅ 每個功能模組都有對應的 NavigationMenuItem (總計: {menuItems.Count} 項)
- ✅ Controller 名稱與實際 Controller 一致
";
        }

        /// <summary>
        /// 從模組名稱推斷 Controller 名稱
        /// </summary>
        private string InferControllerName(string moduleName, ArchitectureDesign architecture)
        {
            // 0. 移除模組名稱開頭的數字和標點（如 "2.加班申請" -> "加班申請"）
            var normalizedName = System.Text.RegularExpressions.Regex.Replace(moduleName, @"^\d+[\.\s、\-]*", "").Trim();
            
            // 1. 優先從 architecture.Features 中查找匹配的 Controller
            if (architecture.Features != null)
            {
                var feature = architecture.Features.FirstOrDefault(f => 
                    f.Name.Equals(moduleName, StringComparison.OrdinalIgnoreCase) ||
                    f.Name.Equals(normalizedName, StringComparison.OrdinalIgnoreCase));
                
                if (feature?.RelatedControllers != null && feature.RelatedControllers.Any())
                {
                    var controllerName = feature.RelatedControllers.First();
                    // 移除 "Controller" 後綴 (如果有)
                    return controllerName.Replace("Controller", "");
                }
            }
            
            // 2. 如果找不到,根據常見模組名稱映射（使用正規化後的名稱）
            // 這個映射表基於實際專案結構建立
            var commonMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // ===== 遠東專案模組映射 (基於實際 Controller 檔案名稱) =====
                // 假單相關
                { "假單查詢", "FormQuery" },
                { "假單申請", "LeaveForm" },
                { "假單刪除申請", "LeaveCancelForm" },
                { "假單刪除", "LeaveCancelForm" },
                
                // 電子簽到相關
                { "電子簽到", "ElectronicSign" },
                { "員工電子簽到", "ElectronicSign" },
                
                // 薪資相關
                { "薪資查詢", "SalaryQuery" },
                { "薪資管理", "Salary" },
                { "薪資計算", "SalaryCalculation" },
                
                // 加班相關
                { "加班申請", "OverTimeForm" },
                { "加班單申請", "OverTimeForm" },
                { "加班單刪除申請", "OverTimeCancelForm" },
                { "加班單刪除", "OverTimeCancelForm" },
                { "加班管理", "OverTime" },
                { "加班查詢", "OverTimeQuery" },
                { "加班", "OverTime" },
                
                // ===== 通用模組映射 =====
                // 打卡/出勤相關
                { "打卡系統", "Attendance" },
                { "出勤管理", "Attendance" },
                { "考勤統計", "AttendanceReport" },
                { "出勤紀錄", "AttendanceRecord" },
                
                // 公告相關
                { "公告管理", "AnnouncementManager" },
                { "公告", "Announcement" },
                
                // 表單相關
                { "表單查詢", "FormQuery" },
                { "表單申請", "FormApplication" },
                
                // 員工/部門相關
                { "員工管理", "Employee" },
                { "部門管理", "Department" },
                { "人員管理", "Personnel" },
                
                // 請假相關
                { "請假管理", "Leave" },
                { "請假申請", "LeaveForm" },
                { "請假刪除申請", "LeaveCancelForm" },
                { "請假", "Leave" },
                
                // 其他常見模組
                { "儀表板", "Dashboard" },
                { "首頁", "Home" },
                { "登入", "Login" },
                { "帳號管理", "Account" },
                { "權限管理", "Permission" },
                { "系統設定", "SystemSetting" },
                { "報表", "Report" },
                { "統計報表", "StatisticsReport" }
            };
            
            // 先嘗試完全匹配
            if (commonMappings.TryGetValue(normalizedName, out var mappedName))
            {
                return mappedName;
            }
            
            // 也嘗試原始名稱
            if (commonMappings.TryGetValue(moduleName, out mappedName))
            {
                return mappedName;
            }
            
            // 3. 嘗試關鍵字組合推斷（按優先順序排列）
            var keywordMappings = new List<(string Chinese, string English)>
            {
                // 複合詞優先（避免被拆解）
                ( "加班單刪除", "OverTimeCancelForm" ),
                ( "假單刪除", "LeaveCancelForm" ),
                ( "加班單", "OverTimeForm" ),
                ( "假單", "LeaveForm" ),
                ( "電子簽到", "ElectronicSign" ),
                
                // 單一關鍵字
                ( "加班", "OverTime" ),
                ( "請假", "Leave" ),
                ( "出勤", "Attendance" ),
                ( "薪資", "Salary" ),
                ( "員工", "Employee" ),
                ( "部門", "Department" ),
                ( "公告", "Announcement" ),
                ( "表單", "Form" ),
                ( "簽到", "Sign" ),
                ( "打卡", "Punch" ),
                ( "報表", "Report" ),
                ( "統計", "Statistics" ),
                ( "查詢", "Query" ),
                ( "管理", "Management" ),
                ( "申請", "Form" ),  // 申請通常對應 xxxForm
                ( "刪除", "Cancel" ), // 刪除申請通常對應 xxxCancelForm
                ( "審核", "Approval" ),
                ( "紀錄", "Record" )
            };
            
            var resultParts = new List<string>();
            var processedName = normalizedName;
            
            foreach (var (Chinese, English) in keywordMappings)
            {
                if (processedName.Contains(Chinese))
                {
                    resultParts.Add(English);
                    processedName = processedName.Replace(Chinese, "");
                }
            }
            
            if (resultParts.Count > 0)
            {
                // 組合成 Controller 名稱
                return string.Join("", resultParts);
            }
            
            // 4. 移除常見關鍵字並轉換為 PascalCase
            var cleanName = normalizedName
                .Replace("系統", "")
                .Replace("模組", "")
                .Replace("功能", "")
                .Replace("管理", "Manager")
                .Replace("查詢", "Query")
                .Trim();
            
            // 5. 如果仍然包含中文,記錄警告並使用 RelatedControllers 或報錯
            if (cleanName.Any(c => c >= 0x4E00 && c <= 0x9FFF))
            {
                _logger.LogWarning("⚠️ 無法推斷模組 '{ModuleName}' 的英文 Controller 名稱,請在 ArchitectureDesign.Features 中設定 RelatedControllers", moduleName);
                
                // 最後嘗試:從 FileManifest 中查找 Controller 檔案
                if (architecture.FileManifest != null)
                {
                    var controllerFile = architecture.FileManifest.FirstOrDefault(f => 
                        f.Path.Contains("Controller") && f.Type == "Controller");
                    if (controllerFile != null)
                    {
                        var fileName = Path.GetFileNameWithoutExtension(controllerFile.Path);
                        return fileName.Replace("Controller", "");
                    }
                }
                
                // 完全找不到,使用通用名稱並記錄錯誤
                _logger.LogError("❌ 模組 '{ModuleName}' 缺少英文 Controller 名稱,將使用 'Module' 作為預設值", moduleName);
                return "Module";
            }
            
            return cleanName;
        }

        /// <summary>
        /// 為模組選擇適當的圖示
        /// </summary>
        private string InferIconForModule(string moduleName)
        {
            var iconMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "簽到", "" },
                { "電子簽到", "" },
                { "打卡", "" },
                { "出勤", "" },
                { "考勤", "" },
                { "薪資", "" },
                { "工資", "" },
                { "公告", "" },
                { "通知", "" },
                { "表單", "" },
                { "員工", "" },
                { "人員", "" },
                { "部門", "" },
                { "請假", "" },
                { "加班", "" },
                { "統計", "" },
                { "報表", "" },
                { "設定", "" },
                { "設置", "" },
                { "管理", "" }
            };
            
            // 查找匹配的關鍵字
            foreach (var kvp in iconMappings)
            {
                if (moduleName.Contains(kvp.Key))
                {
                    return kvp.Value;
                }
            }
            
            // 預設圖示
            return "";
        }

        /// <summary>
        /// 驗證 Controller-Service 注入 (Rule 1.5.15)
        /// 確保 Controller 有注入 Service 並且有使用
        /// </summary>
        private void ValidateControllerServiceInjection(string projectPath)
        {
            try
            {
                _logger.LogInformation("   🔍 開始驗證 Controller-Service 注入...");
                
                var controllers = Directory.GetFiles(Path.Combine(projectPath, "Controllers"), "*Controller.cs", SearchOption.TopDirectoryOnly);
                var views = Directory.GetFiles(Path.Combine(projectPath, "Views"), "*.cshtml", SearchOption.AllDirectories);
                
                var issues = new List<string>();
                var warnings = new List<string>();
                
                foreach (var controllerPath in controllers)
                {
                    var controllerName = Path.GetFileNameWithoutExtension(controllerPath);
                    var controllerContent = File.ReadAllText(controllerPath);
                    
                    // 找到對應的 Views
                    var controllerViewFolder = controllerName.Replace("Controller", "");
                    var controllerViews = views.Where(v => v.Contains($"\\Views\\{controllerViewFolder}\\")).ToList();
                    
                    foreach (var viewPath in controllerViews)
                    {
                        var viewContent = File.ReadAllText(viewPath);
                        var viewName = Path.GetFileNameWithoutExtension(viewPath);
                        
                        // 檢查 View 是否有 @model 指令
                        var modelMatch = Regex.Match(viewContent, @"@model\s+([\w\.<>]+)", RegexOptions.Multiline);
                        
                        if (modelMatch.Success)
                        {
                            var modelType = modelMatch.Groups[1].Value;
                            _logger.LogInformation($"      📄 {controllerViewFolder}/{viewName}.cshtml 期望 Model: {modelType}");
                            
                            // 檢查 Controller 是否有對應的 Action
                            var actionPattern = $@"public\s+IActionResult\s+{viewName}\s*\([^)]*\)";
                            var actionMatch = Regex.Match(controllerContent, actionPattern, RegexOptions.Multiline);
                            
                            if (actionMatch.Success)
                            {
                                // 提取 Action 方法內容
                                var actionStart = actionMatch.Index;
                                var braceCount = 0;
                                var inAction = false;
                                var actionContent = new System.Text.StringBuilder();
                                
                                for (int i = actionStart; i < controllerContent.Length; i++)
                                {
                                    var ch = controllerContent[i];
                                    actionContent.Append(ch);
                                    
                                    if (ch == '{')
                                    {
                                        braceCount++;
                                        inAction = true;
                                    }
                                    else if (ch == '}')
                                    {
                                        braceCount--;
                                        if (inAction && braceCount == 0)
                                            break;
                                    }
                                }
                                
                                var actionBody = actionContent.ToString();
                                
                                // 檢查 1: Action 是否只有 return View() 沒有傳遞 Model
                                if (Regex.IsMatch(actionBody, @"return\s+View\s*\(\s*\)\s*;"))
                                {
                                    var issue = $"❌ {controllerName}.{viewName}(): View 期望 Model ({modelType}) 但 Action 沒有傳遞!\n" +
                                               $"      修正: return View(model); 而不是 return View();";
                                    issues.Add(issue);
                                    _logger.LogError($"   {issue}");
                                }
                                // 檢查 2: Action 是否有呼叫 Service
                                else if (!Regex.IsMatch(actionBody, @"_\w+Service\.\w+\("))
                                {
                                    var warning = $"⚠️  {controllerName}.{viewName}(): Action 可能沒有呼叫 Service 方法\n" +
                                                 $"      建議: var model = _xxxService.GetXXXData(); return View(model);";
                                    warnings.Add(warning);
                                    _logger.LogWarning($"   {warning}");
                                }
                                else
                                {
                                    _logger.LogInformation($"      ✅ {controllerName}.{viewName}(): 正確使用 Service 並傳遞 Model");
                                }
                            }
                            else
                            {
                                var warning = $"⚠️  找不到 {controllerName}.{viewName}() Action 方法";
                                warnings.Add(warning);
                                _logger.LogWarning($"   {warning}");
                            }
                        }
                    }
                    
                    // 檢查 Controller 是否有注入 Service
                    var constructorPattern = @"public\s+" + Regex.Escape(controllerName) + @"\s*\(([^)]+)\)";
                    var constructorMatch = Regex.Match(controllerContent, constructorPattern);
                    
                    if (constructorMatch.Success)
                    {
                        var parameters = constructorMatch.Groups[1].Value;
                        var hasServiceInjection = Regex.IsMatch(parameters, @"I\w+Service");
                        
                        if (hasServiceInjection)
                        {
                            // 檢查是否有使用注入的 Service
                            var serviceFieldPattern = @"private\s+readonly\s+(I\w+Service)\s+(_\w+);";
                            var serviceMatches = Regex.Matches(controllerContent, serviceFieldPattern);
                            
                            foreach (Match serviceMatch in serviceMatches)
                            {
                                var serviceName = serviceMatch.Groups[2].Value; // _xxxService
                                
                                // 檢查 Service 是否被使用
                                var usagePattern = Regex.Escape(serviceName) + @"\.\w+\(";
                                if (!Regex.IsMatch(controllerContent, usagePattern))
                                {
                                    var warning = $"⚠️  {controllerName} 注入了 {serviceName} 但沒有使用\n" +
                                                 $"      建議: 在 Action 中呼叫 {serviceName}.GetXXXData()";
                                    warnings.Add(warning);
                                    _logger.LogWarning($"   {warning}");
                                }
                            }
                        }
                        else
                        {
                            _logger.LogInformation($"      ℹ️  {controllerName} 沒有注入 Service (可能是簡單頁面)");
                        }
                    }
                }
                
                // 總結報告
                if (issues.Any())
                {
                    _logger.LogError($"\n   ❌ 發現 {issues.Count} 個 Controller-Service 注入問題:");
                    foreach (var issue in issues)
                    {
                        _logger.LogError($"   {issue}");
                    }
                    _logger.LogError("\n   💡 這些問題會導致 View 顯示空資料,請修正!");
                }
                
                if (warnings.Any())
                {
                    _logger.LogWarning($"\n   ⚠️  發現 {warnings.Count} 個警告:");
                    foreach (var warning in warnings.Take(5)) // 只顯示前 5 個
                    {
                        _logger.LogWarning($"   {warning}");
                    }
                }
                
                if (!issues.Any() && !warnings.Any())
                {
                    _logger.LogInformation("   ✅ Controller-Service 注入驗證通過!");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "   ⚠️  Controller-Service 注入驗證發生錯誤");
            }
        }

        private class CodeBlock
        {
            public string Path { get; set; } = string.Empty;
            public string Type { get; set; } = string.Empty;
            public string Content { get; set; } = string.Empty;
        }
    }
}
