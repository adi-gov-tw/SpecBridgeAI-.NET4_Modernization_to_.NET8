🔴 LLM Fixed Transcoding Rules (Concise, Clean Version)

## 🚨🚨🚨 CRITICAL: PDF 報表生成規則 (優先級最高) 🚨🚨🚨

**任何包含「薪資」、「Salary」、「查詢」、「Query」的功能模組，必須強制生成 PDF 下載功能。**

### 🔴 PDF 套件強制規定 (嚴禁違反)

**✅ 必須使用: QuestPDF**
```xml
<PackageReference Include="QuestPDF" Version="2024.3.10" />
```

**❌ 絕對禁止使用以下套件 (會導致編譯錯誤):**
- ❌ **iTextSharp** - 禁止使用！
- ❌ **iText7** - 禁止使用！
- ❌ **PDFsharp** - 禁止使用！
- ❌ **Spire.PDF** - 禁止使用！

**如果你使用 iTextSharp，會得到 CS0246 錯誤！必須使用 QuestPDF！**

### 自動觸發條件 (滿足任一即觸發):
1. 功能名稱包含: 薪資、Salary、報表、Report
2. 功能類型為: Query、Report、Data Query
3. 功能描述包含: 查詢、下載、匯出、PDF、列印

### ✅ 必須生成的 PDF 相關檔案:
1. **Services/IPdfService.cs** - PDF 服務介面
2. **Services/PdfService.cs** - PDF 服務實作 (使用 QuestPDF)
3. **.csproj** 必須包含: `<PackageReference Include="QuestPDF" Version="2024.3.10" />`
4. **Controller** 必須有 `ExportPdf` Action
5. **View** 必須有「下載 PDF」按鈕

### 🔴🔴🔴 SalaryRecord 類別定義位置 (嚴禁遺漏) 🔴🔴🔴

**SalaryRecord 必須定義在 Models/SalaryQueryViewModel.cs 檔案中：**

```csharp
// 檔案: Models/SalaryQueryViewModel.cs
namespace MyDashboardApp.Models
{
    public class SalaryQueryViewModel
    {
        public string? StartDate { get; set; }
        public string? EndDate { get; set; }
        public string? EmployeeId { get; set; }
        public string? PythonOutput { get; set; }
        public List<SalaryRecord> Records { get; set; } = new();
    }

    // 🔴🔴🔴 SalaryRecord 必須定義在這裡！🔴🔴🔴
    public class SalaryRecord
    {
        public string YearMonth { get; set; } = string.Empty;  // 年月
        public decimal GrossPay { get; set; }                   // 應領
        public decimal Deductions { get; set; }                 // 應扣
        public decimal NetPay { get; set; }                     // 實領
    }
}
```

**❌ 禁止遺漏 SalaryRecord 類別定義！會導致 CS0246 錯誤！**

### 🔴 PdfService.cs 正確的 using 語句

```csharp
// 檔案: Services/PdfService.cs
using QuestPDF.Fluent;        // ✅ 必須
using QuestPDF.Helpers;       // ✅ 必須
using QuestPDF.Infrastructure; // ✅ 必須
using MyDashboardApp.Models;   // ✅ 必須 (引用 SalaryRecord)

namespace MyDashboardApp.Services
{
    public class PdfService : IPdfService
    {
        public PdfService()
        {
            QuestPDF.Settings.License = LicenseType.Community; // ✅ 必須
        }
        // ...
    }
}
```

**❌ 禁止使用以下 using (會導致 CS0246 錯誤):**
```csharp
// ❌ 禁止！
using iTextSharp.text;
using iTextSharp.text.pdf;
```

### ⚠️ 絕對不可遺漏:
```csharp
// PdfService 建構函式必須設定授權
public PdfService() 
{
    QuestPDF.Settings.License = LicenseType.Community;
}
```

```csharp
// Program.cs 必須註冊 DI
builder.Services.AddScoped<IPdfService, PdfService>();
```

---

0) Before You Generate Code

Always read CODE_EXAMPLES.md first.
Copy the full example for the detected feature type, then adjust names and properties.

Feature mapping:

Single-form → ElectronicSign

Query+List → FormQuery (含 PDF 下載)

CRUD → AnnouncementManager

Salary/薪資查詢 → SalaryQuery (強制含 PDF 下載)

1) Naming & File Scope

English filenames only.
Derive the module name from the *Controller.cs file (e.g., FormQueryController.cs → FormQuery).
Chinese folder names are for business understanding only, never for filenames.

Namespace: {DefaultNamespace} with subnamespaces .Controllers, .Services, .Models.

**專案基礎檔案規則**:
- ❌ 不重新生成完整的 Program.cs、appsettings.json
- ✅ **但必須輸出需要加入的套件引用** (如 QuestPDF) 
- ✅ **必須輸出需要加入的 DI 註冊** (如 IPdfService)

**📋 輸出格式 - 專案設定變更**:
```
=== 專案設定變更 (需手動加入或使用 BaseProjectMerger) ===

1. .csproj 需加入套件:
<PackageReference Include="QuestPDF" Version="2024.3.10" />

2. Program.cs 需加入 DI 註冊:
builder.Services.AddScoped<IPdfService, PdfService>();
```

Generate only new feature files:
Controllers, Services (interface + implementation), Models, Views/Module/*.

2) Module Discovery (Strict Whitelist)

Parse all *Controller.cs files; the parent folder name = module (support Chinese & English).

Never invent modules (e.g., FileManager, UserManager).
The only exception: Dashboard.

Each module must include at least:
Controller / IService / Service / ViewModel / Views/Index.cshtml.

3) Routing & Dependency Injection (DI)

Default route in Program.cs must point to an existing controller (Dashboard/Index preferred).

Controllers must call their injected services (no unused DI).

Every View @inject service must be registered in DI; if missing, add interface + implementation.

No business logic inside Program.cs — only DI registration.

4) Type Consistency (Controller–Service–View)

Service return type = View @model type, including PartialViews.

Query pages: use a wrapper ViewModel (search fields + Results collection); Service returns IEnumerable<T>.

No undefined types.
If needed, define ServiceResult or any ViewModel under Models/.

Prefer ViewModels over DTOs or Records.

5) UI / Forms (Key Rules)

🌐 **Language & Localization (CRITICAL)**:

- **ALL UI text MUST be in Traditional Chinese (繁體中文)**.
- **NEVER use English labels** for user-facing elements (buttons, labels, dropdowns, placeholders).
- Examples:
  - ✅ "上班" / "下班" (NOT "On" / "Off")
  - ✅ "查詢" / "清除" (NOT "Search" / "Clear")
  - ✅ "開始日期" / "結束日期" (NOT "Start Date" / "End Date")

ElectronicSign Page (mandatory minimal UI):

<select> with exactly "上班" / "下班" in Traditional Chinese.

Large submit button labeled "送出" or "打卡".

Live clock updating each second.

PRG pattern with TempData message.

ElectronicSignViewModel: includes int? ClockInType, DateTime ClockInDateTime, etc.

Prefer Enums instead of raw ints in ViewModels.

Follow PRG flow: [HttpPost] → validate → call service → TempData → RedirectToAction("Index").

Every property used in Views must exist in the ViewModel.

**ElectronicSign Feedback (CRITICAL)**:

After successful clock-in, MUST display user feedback message with SPECIFIC FORMAT:

```csharp
// Controller [HttpPost] action MUST include:
[HttpPost]
public IActionResult Index(ElectronicSignViewModel model)
{
    if (!ModelState.IsValid)
    {
        return View(model);
    }
    
    try
    {
        var result = _service.RecordClockIn(model);
        
        // MUST set success message with EXACT format
        string clockType = model.ClockInType == 0 ? "上班" : "下班";
        string timestamp = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
        TempData["SuccessMessage"] = $"進出別: {clockType}";
        TempData["ClockInTime"] = $"申請時間: {timestamp}";
        
        return RedirectToAction("Index");
    }
    catch (Exception ex)
    {
        TempData["ErrorMessage"] = $"簽到失敗：{ex.Message}";
        return RedirectToAction("Index");
    }
}
```

```html
<!-- View MUST display feedback in this EXACT format -->
@if (TempData["SuccessMessage"] != null)
{
    <div class="alert alert-success alert-dismissible fade show" role="alert">
        <div><strong>@TempData["SuccessMessage"]</strong></div>
        <div><strong>@TempData["ClockInTime"]</strong></div>
        <button type="button" class="btn-close" data-bs-dismiss="alert"></button>
    </div>
}

@if (TempData["ErrorMessage"] != null)
{
    <div class="alert alert-danger alert-dismissible fade show" role="alert">
        <strong>✗</strong> @TempData["ErrorMessage"]
        <button type="button" class="btn-close" data-bs-dismiss="alert"></button>
    </div>
}
```

**Feedback Message Requirements (MANDATORY)**:
1. **Success message MUST display TWO separate lines**:
   - Line 1: `"進出別: {上班/下班}"`
   - Line 2: `"申請時間: {yyyy/MM/dd HH:mm:ss}"`
2. Error message format: `"簽到失敗：{error detail}"`
3. Use Bootstrap alert classes: `alert-success` for success, `alert-danger` for errors
4. Include dismiss button for user convenience
5. Display at the top of the form (before form elements)
6. **Date format MUST be `yyyy/MM/dd` with slashes, NOT dashes**

**Example Messages**:
- ✅ "進出別: 上班" + "申請時間: 2025/01/14 09:00:00"
- ✅ "進出別: 下班" + "申請時間: 2025/01/14 18:00:00"
- ❌ "簽到失敗：無效的簽到類型"

📋 **Query Pages (FormQuery / SalaryQuery / LeaveQuery) - Mandatory UI Elements**:

**SalaryQuery (薪資查詢) MUST include**:
- 開始日期 (StartDate) - date picker with placeholder="yyyy/MM/dd"
- 結束日期 (EndDate) - date picker with placeholder="yyyy/MM/dd"
- 查詢 button
- 清除 button
- Results table displaying salary records

**LeaveQuery / FormQuery (假單查詢/表單查詢) MUST include**:
- 開始日期 (StartDate) - date picker with placeholder="yyyy/MM/dd"
- 結束日期 (EndDate) - date picker with placeholder="yyyy/MM/dd"
- 類別 (Category) - dropdown with these exact options (使用 asp-for="Category"):
  - "-- 請選擇類別 --" (value="")
  - "請假單" (no value attribute needed)
  - "假單刪除申請單"
  - "加班單"
  - "加班單刪除申請單"
  - "補刷卡申請單"
- 查詢 button
- 清除 button
- Results table displaying leave records

**ViewModel 必須包含**:
```csharp
public string? Category { get; set; }  // 類別 - 用於 DB 調用
```

**Date Input Requirements (CRITICAL)**:
1. All date inputs MUST have `placeholder="yyyy/MM/dd"` attribute
2. Date format MUST use slashes (/) NOT dashes (-)
3. Before user fills date, display "yyyy/MM/dd" as placeholder
4. Example: `<input type="date" id="StartDate" name="StartDate" class="form-control" placeholder="yyyy/MM/dd" />`

### 表單控制項類型對應 (🔴 CRITICAL - 最高優先級)

**⚠️ 嚴格遵守 UI 規格中的控制項類型！這是最常見的錯誤！**

**🔴 絕對禁止：把「下拉選單」生成為「勾選框 checkbox」！**

| UI 規格關鍵字 | ✅ 正確的 HTML 元素 | ❌ 絕對禁止 |
|--------------|-----------------|-----------------|
| 下拉選單、下拉式選單 | `<select class="form-select">` | checkbox ||
| 多選下拉選單 | `<select class="form-select" multiple>` | 多個 checkbox |
| 勾選框、核取方塊 | `<input type="checkbox">` | select |
| 單選按鈕 | `<input type="radio">` | select |
| 日期選擇器 | `<input type="date">` | text input |
| 文字輸入 | `<input type="text">` | - |

**🔴 常見錯誤欄位 - 這些都必須是 `<select>` 下拉選單：**
- 部門 (Department) → `<select>`
- 員工 (Employee) → `<select>`
- 狀態 (Status) → `<select>`
- 表單類別 (FormType) → `<select>`
- 請假類別 (LeaveType) → `<select>`
- 簽到方式 (ClockInType) → `<select>`
- 補卡原因 (Reason) → `<select>`

**🔴🔴🔴 表單類別/假單類別 必須包含的選項 (CRITICAL - 即使中介文件沒寫也必須生成) 🔴🔴🔴**:
```html
<label asp-for="Category" class="form-label">類別</label>
<select asp-for="Category" class="form-select">
    <option value="">-- 請選擇類別 --</option>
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

**下拉選單範例 (CORRECT)**:
```html
<!-- 單選下拉選單 -->
<label for="Status" class="form-label">狀態</label>
<select id="Status" asp-for="Status" class="form-select">
    <option value="">請選擇</option>
    <option value="1">待審核</option>
    <option value="2">已核准</option>
</select>

<!-- 多選下拉選單 -->
<label for="DepartmentListData" class="form-label">部門</label>
<select id="DepartmentListData" asp-for="DepartmentIds" class="form-select" multiple>
    <option value="HR">人資部</option>
    <option value="IT">資訊部</option>
</select>
```

**勾選框範例 (只在需要 是/否 選項時使用)**:
```html
<!-- 勾選框僅用於布林值開關 -->
<div class="form-check">
    <input type="checkbox" id="IsActive" asp-for="IsActive" class="form-check-input" />
    <label for="IsActive" class="form-check-label">啟用</label>
</div>
```

**❌ 常見錯誤 - 把下拉選單誤用為勾選框**:
```html
❌ 錯誤: 部門應該是下拉選單，不是勾選框
<div class="form-check">
    <input type="checkbox" id="Department" />
    <label>部門</label>
</div>

✅ 正確: 部門使用下拉選單
<label for="Department" class="form-label">部門</label>
<select id="Department" asp-for="DepartmentId" class="form-select">
    <option value="">請選擇部門</option>
</select>
```

### UI 描述文字 vs 實際顯示文字 (CRITICAL - 禁止混淆)

**⚠️ 嚴格禁止：不要把 UI 規格描述文字直接顯示在頁面上！**

UI 規格描述（如 `「多選部門清單，供使用者篩選假單所屬部門」`）是給**開發者**看的規格說明，**不是給使用者看的 UI 文字**！

```html
❌ 錯誤: 把規格描述當成 label 顯示
<label>多選部門清單，供使用者篩選假單所屬部門</label>
<select id="DepartmentListData">...</select>

❌ 錯誤: 把技術說明顯示在頁面上
<p>下拉選單「DepartmentListData」 - 多選部門清單，供使用者篩選假單所屬部門</p>

✅ 正確: 只顯示簡短的標籤文字
<label for="DepartmentListData" class="form-label">部門</label>
<select id="DepartmentListData" class="form-select" multiple>...</select>
```

**規則**:
- ✅ Label 只顯示: 「部門」「員工」「起始日期」「結束日期」「狀態」「簽到方式」「補卡原因」等簡短文字
- ❌ 不顯示: 「供使用者篩選...」「變更時會觸發...」「儲存選取的...」「為必填欄位」等描述文字
- ❌ 不顯示: 「例如：...」「（例如：上班、下班、外勤等）」這類範例說明
- ❌ 不顯示: 元件 ID 名稱如「DepartmentListData」「StatuslistData」「ClockInWayType」
- ❌ 不顯示: 技術細節如「AJAX 載入」「隱藏欄位」「以逗號分隔」「由 JavaScript 動態產生」

**Label 文字對應表 (規格描述 → 實際顯示)**:
| 規格描述 | ✅ 正確 Label |
|---------|--------------|
| 選擇簽到/簽退方式（例如：上班、下班、外勤等），為必填欄位 | 簽到方式 |
| 選擇補卡原因（例如：忘記打卡、系統錯誤等），為必填欄位 | 補卡原因 |
| 多選部門清單，供使用者篩選假單所屬部門 | 部門 |
| 多選員工清單，供使用者篩選假單所屬員工 | 員工 |
| 選擇查詢的開始日期，格式為 YYYY/MM/DD | 起始日期 |
| 顯示目前登入員工的編號，來源於 ViewBag.EmpID | 員工編號 |
| 顯示目前登入員工的姓名，來源於 ViewBag.EmpName | 員工姓名 |
| 顯示員工所屬部門名稱，來源於 ViewBag.SignDeptName | 所屬部門 |

### ViewBag 資料顯示 (CRITICAL - 資料顯示欄位)

**當規格說「資料顯示」+ 「來源於 ViewBag.XXX」時，必須在 View 和 Controller 中正確處理：**

**🔴 禁止使用 HttpContext.Session - 會導致 InvalidOperationException！**

### ILogger 擴充方法錯誤 (CS1973 - CRITICAL)

**🔴 禁止使用字串插値 ($"..{var}..") 於 Logger 方法！**

```csharp
// ❌ 錯誤: CS1973 - 擴充方法無法動態分派
_logger.LogInformation($"簽到成功: {model.ClockInType}");
_logger.LogWarning($"操作失敗: {result.Message}");

// ✅ 正確: 使用結構化日誌參數
_logger.LogInformation("簽到成功: {ClockInType}", model.ClockInType);
_logger.LogWarning("操作失敗: {Message}", result.Message);
_logger.LogError("錯誤: {Error}, 使用者: {UserId}", ex.Message, userId);
```

**規則**:
- ❌ 禁止: `_logger.LogXxx($"...{variable}...")` 
- ✅ 正確: `_logger.LogXxx("...{Placeholder}...", variable)`

**Controller 必須設定 ViewBag (使用服務或 Claims，禁止 Session)**:
```csharp
public IActionResult Index()
{
    // ❌ 禁止: HttpContext.Session.GetString() - 會報錯 Session has not been configured
    // ✅ 正確: 從 User Claims 或服務取得員工資訊
    ViewBag.EmpID = User.FindFirst("EmpID")?.Value ?? "E001";
    ViewBag.EmpName = User.FindFirst("EmpName")?.Value ?? User.Identity?.Name ?? "員工";
    ViewBag.SignDeptName = User.FindFirst("DeptName")?.Value ?? "部門";
    return View();
}
```

**View 必須顯示 ViewBag 資料**:
```html
<!-- 員工資訊顯示區 -->
<div class="row mb-3">
    <div class="col-md-4">
        <label class="form-label">員工編號</label>
        <input type="text" class="form-control" value="@ViewBag.EmpID" readonly />
    </div>
    <div class="col-md-4">
        <label class="form-label">員工姓名</label>
        <input type="text" class="form-control" value="@ViewBag.EmpName" readonly />
    </div>
    <div class="col-md-4">
        <label class="form-label">所屬部門</label>
        <input type="text" class="form-control" value="@ViewBag.SignDeptName" readonly />
    </div>
</div>

<!-- 表單輸入區 -->
<div class="row mb-3">
    <div class="col-md-6">
        <label for="ClockInWayType" class="form-label">簽到方式</label>
        <select id="ClockInWayType" asp-for="ClockInWayType" class="form-select" required>
            <option value="">請選擇</option>
            <option value="上班">上班</option>
            <option value="下班">下班</option>
            <option value="外勤">外勤</option>
        </select>
    </div>
    <div class="col-md-6">
        <label for="ClockInReasonType" class="form-label">補卡原因</label>
        <select id="ClockInReasonType" asp-for="ClockInReasonType" class="form-select" required>
            <option value="">請選擇</option>
            <option value="忘記打卡">忘記打卡</option>
            <option value="系統錯誤">系統錯誤</option>
        </select>
    </div>
</div>
```

**正確的 Form UI 範例**:
```html
<div class="row mb-3">
    <div class="col-md-3">
        <label for="StartDate" class="form-label">起始日期</label>
        <input type="date" id="StartDate" asp-for="StartDate" class="form-control" />
    </div>
    <div class="col-md-3">
        <label for="EndDate" class="form-label">結束日期</label>
        <input type="date" id="EndDate" asp-for="EndDate" class="form-control" />
    </div>
    <div class="col-md-3">
        <label for="DepartmentId" class="form-label">部門</label>
        <select id="DepartmentId" asp-for="DepartmentId" class="form-select">
            <option value="">請選擇</option>
        </select>
    </div>
    <div class="col-md-3">
        <label for="Status" class="form-label">狀態</label>
        <select id="Status" asp-for="Status" class="form-select">
            <option value="">全部</option>
        </select>
    </div>
</div>
<div class="mb-3">
    <button type="submit" class="btn btn-primary">查詢</button>
    <button type="button" class="btn btn-secondary" id="btnClear">清除</button>
</div>
```

**ViewModel Requirements for Query Pages**:
```csharp
public class LeaveQueryViewModel
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Category { get; set; }  // 類別
    public List<LeaveRecord> Results { get; set; } = new();
}

public class SalaryQueryViewModel
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public List<SalaryRecord> Results { get; set; } = new();
}
```

**Button Labels (Traditional Chinese)**:
- 查詢 (Query/Search)
- 清除 (Clear)
- 送出 (Submit)
- 新增 (Add)
- 編輯 (Edit)
- 刪除 (Delete)
- 返回 (Back/Return)

**Query Validation (CRITICAL - NEW)**:

Query pages MUST validate date inputs before displaying results:

```csharp
[HttpPost]
public IActionResult Index(LeaveQueryViewModel model)
{
    // MUST validate dates are filled
    if (!model.StartDate.HasValue || !model.EndDate.HasValue)
    {
        ModelState.AddModelError("", "請填寫開始日期和結束日期");
        return View(model);
    }
    
    // Validate date range
    if (model.StartDate > model.EndDate)
    {
        ModelState.AddModelError("", "開始日期不能晚於結束日期");
        return View(model);
    }
    
    // Query data
    model.Results = _service.QueryLeaves(model.StartDate.Value, model.EndDate.Value, model.Category);
    return View(model);
}
```

```html
<!-- View MUST display validation errors -->
@if (!ViewData.ModelState.IsValid)
{
    <div class="alert alert-warning alert-dismissible fade show" role="alert">
        @Html.ValidationSummary(false, "", new { @class = "text-danger" })
        <button type="button" class="btn-close" data-bs-dismiss="alert"></button>
    </div>
}

<!-- Results should only display when there are results -->
@if (Model.Results != null && Model.Results.Any())
{
    <table class="table">
        <!-- table content -->
    </table>
}
else if (Model.StartDate.HasValue && Model.EndDate.HasValue)
{
    <div class="alert alert-info">
        查無資料
    </div>
}
```

**Query Validation Requirements**:
1. **MUST check if StartDate and EndDate are filled before querying**
2. If dates are empty, show error: "請填寫開始日期和結束日期"
3. If StartDate > EndDate, show error: "開始日期不能晚於結束日期"
4. **DO NOT display results table if dates are not filled**
5. Show "查無資料" message only if dates are valid but no results found
6. Use `ModelState.AddModelError()` to display validation messages
7. Display validation errors at the top of the form

**🔐 CSP 安全修正 - Clear Button Implementation (CRITICAL)**:

為符合 Content Security Policy 安全規範，**禁止使用 inline event handlers**（如 `onclick="..."`）。
改用 `id` 屬性 + 外部 JavaScript 檔案 `form-utils.js` 進行事件綁定。

```html
<!-- ✅ CSP 安全：使用 id 屬性，事件由外部腳本 form-utils.js 綁定 -->
<form method="post" asp-action="Index" id="queryForm">
    <!-- 表單欄位 -->
    <button type="submit" class="btn btn-primary">查詢</button>
    <button type="button" class="btn btn-secondary" id="btnClear">清除</button>
</form>

<!-- 🔐 引用外部腳本（由 _Layout.cshtml 自動引入，View 不需重複引用） -->
@section Scripts {
    <script src="~/js/form-utils.js"></script>
}
```

**⚠️ 禁止使用的寫法（會違反 CSP 安全政策）**:
```html
<!-- ❌ WRONG: inline onclick 會被 CSP 阻擋 -->
<button type="button" onclick="clearForm()">清除</button>

<!-- ❌ WRONG: inline script 會被 CSP 阻擋 -->
<script>
function clearForm() { ... }
</script>
```

**Key Requirements for CSP-Safe Clear Button**:
1. Use `type="button"` (NOT `type="submit"`) to prevent form submission
2. Use `id="btnClear"` 讓外部腳本 form-utils.js 綁定事件
3. 表單必須設定 `id="queryForm"` 以便腳本識別
4. 所有 JavaScript 邏輯都在外部檔案 `wwwroot/js/form-utils.js` 中
5. `_Layout.cshtml` 已全局引入 form-utils.js，無需在 View 重複引用

**正確的 View 結構**:
```html
<form method="post" asp-action="Index" id="queryForm">
    <div class="mb-3">
        <label asp-for="StartDate" class="form-label"></label>
        <input asp-for="StartDate" type="date" class="form-control" />
    </div>
    <button type="submit" class="btn btn-primary">查詢</button>
    <button type="button" class="btn btn-secondary" id="btnClear">清除</button>
</form>
```

6) Service Implementation (Python 腳本處理所有資料)

**⚠️ 重要：查詢頁面不生成任何假資料 (Seed Data)**

由於查詢功能完全由 Python 腳本處理：
- ❌ **禁止** Service 中的假資料 (Seed Data) - 不要生成 E001, 52000, 54000 等假資料
- ❌ **禁止** View 中的「查無資料」訊息
- ❌ **禁止** Results 集合和相關的表格顯示邏輯
- ❌ **禁止** 在 Service 中寫死任何員工編號、薪資金額、日期等模擬資料

**正確做法**:
- ✅ Service 只需定義介面，不需實作資料查詢邏輯
- ✅ Python 腳本會直接輸出查詢結果
- ✅ 所有資料處理邏輯都在 Python 中完成
- ✅ Controller 呼叫 Python 腳本並將結果傳給 View

Never use throw new NotImplementedException().
Service 方法可以返回空集合或 Task.CompletedTask。

🐍 **Python Script Execution (CRITICAL - Query Pages MUST Call Python with JSON)**

**All Query pages MUST call corresponding .py script when user clicks 查詢 button, passing query parameters as JSON.**

**Architecture Overview**:
- Python scripts (.py files) are placed in the project root directory (same level as Program.cs)
- `IPythonExecutorService` and `PythonExecutorService` are pre-built in the template
- Each query feature has its own .py script (e.g., `SalaryQuery` → `salaryquery.py`)
- **Query parameters are serialized to JSON and passed to Python via Base64 encoding**

**Script Naming Convention**:
- Script name = lowercase controller name + ".py"
- Examples:
  - SalaryQueryController → `salaryquery.py`
  - FormQueryController → `formquery.py`
  - LeaveQueryController → `leavequery.py`

**Controller Implementation (MANDATORY for all Query pages)**:

```csharp
public class SalaryQueryController : Controller
{
    private readonly ISalaryQueryService _service;
    private readonly IPythonExecutorService _pythonService;  // MUST inject
    private readonly ILogger<SalaryQueryController> _logger;

    public SalaryQueryController(
        ISalaryQueryService service,
        IPythonExecutorService pythonService,  // MUST inject
        ILogger<SalaryQueryController> logger)
    {
        _service = service;
        _pythonService = pythonService;  // MUST inject
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Index(SalaryQueryViewModel model)
    {
        // 1. Validate dates
        if (!model.StartDate.HasValue || !model.EndDate.HasValue)
        {
            ModelState.AddModelError("", "請填寫開始日期和結束日期");
            return View(model);
        }

        // 2. 🐍 準備查詢參數 JSON 並執行 Python 腳本 (MANDATORY)
        var scriptName = "salaryquery.py";
        
        // 將查詢條件包成 JSON 傳給 Python
        var queryParams = new QueryParameters
        {
            StartDate = model.StartDate?.ToString("yyyy/MM/dd"),
            EndDate = model.EndDate?.ToString("yyyy/MM/dd"),
            ExtraParams = new Dictionary<string, object>()  // 可加入其他查詢參數
        };
        
        var pythonResult = await _pythonService.ExecuteScriptWithJsonAsync(scriptName, queryParams);
        
        if (pythonResult.Success)
        {
            model.PythonOutput = pythonResult.Output;
            _logger.LogInformation("Python script executed successfully");
        }
        else
        {
            _logger.LogWarning("Python script failed: {Error}", pythonResult.Error);
            model.PythonOutput = $"腳本執行失敗: {pythonResult.Error}";
        }

        // 注意：資料由 Python 腳本處理並輸出，不需要 Service 查詢
        return View(model);
    }
}
```

**ViewModel (簡化版 - 不再需要 Results)**:

```csharp
public class SalaryQueryViewModel
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    
    // 🐍 Python 腳本執行結果 (MUST include)
    public string? PythonOutput { get; set; }
    
    // ❌ 不再需要 Results 集合，資料由 Python 輸出
    // public List<SalaryRecord> Results { get; set; } = new();
}
```

**View Layout (簡化版 - 無「查無資料」，無 Results 表格)**:

```html
@model SalaryQueryViewModel

<!-- 1. Query Form (TOP) -->
<form method="post" asp-action="Index">
    <div class="row mb-3">
        <div class="col-md-4">
            <label class="form-label">開始日期</label>
            <input type="date" asp-for="StartDate" class="form-control" />
        </div>
        <div class="col-md-4">
            <label class="form-label">結束日期</label>
            <input type="date" asp-for="EndDate" class="form-control" />
        </div>
        <div class="col-md-4 d-flex align-items-end">
            <button type="submit" class="btn btn-primary me-2">查詢</button>
            <button type="button" class="btn btn-secondary" onclick="clearForm()">清除</button>
        </div>
    </div>
</form>

<!-- 2. Python Output (MIDDLE - NO title, NO card, NO "查無資料") -->
<!-- Python 腳本會處理資料並直接輸出結果 -->
@if (!string.IsNullOrEmpty(Model?.PythonOutput))
{
    <div class="mb-3">
        <pre class="p-3 bg-light border rounded" style="white-space: pre-wrap; font-family: monospace;">@Model.PythonOutput</pre>
    </div>
}

<!-- ❌ 不再需要 Results 表格和「查無資料」訊息 -->
```

**Python Output Display Rules (CRITICAL)**:
1. **NO card header** - Do NOT use `<div class="card-header">` or title text like "Python 腳本執行結果"
2. **NO blue background** - Do NOT use `bg-info` class
3. **Simple styling only** - Use `<pre class="p-3 bg-light border rounded">`
4. **Position: AFTER form** - NOT at the top of page
5. **Clean output** - Just show Python stdout directly
6. **NO "查無資料" message** - Python script handles all output including "no data" scenarios

**❌ WRONG (Do NOT do this)**:
```html
<div class="card mb-3">
    <div class="card-header bg-info text-white">Python 腳本執行結果</div>
    <div class="card-body"><pre>...</pre></div>
</div>

<!-- ❌ WRONG: 不要顯示「查無資料」 -->
@if (Model.Results == null || !Model.Results.Any())
{
    <div class="alert alert-info">查無資料</div>
}
```

**✅ CORRECT**:
```html
<!-- 只顯示 Python 輸出，不需要額外的訊息 -->
@if (!string.IsNullOrEmpty(Model?.PythonOutput))
{
    <pre class="p-3 bg-light border rounded" style="white-space: pre-wrap;">@Model.PythonOutput</pre>
}
```

**DI Registration in Program.cs (Auto-included in template)**:

```csharp
// 🐍 PythonExecutorService is already registered in template
builder.Services.AddScoped<IPythonExecutorService, PythonExecutorService>();
```

**Python Script Requirements**:
1. Each query feature MUST have a corresponding .py file in project root
2. Script name follows convention: `{controllername}.py` (lowercase)
3. Script should output results to stdout (will be captured and displayed)
4. Script encoding should be UTF-8 to support Chinese characters
5. **Script MUST accept `--json-base64` argument containing Base64-encoded JSON query parameters**

**Example Python Script (salaryquery.py) - 接收 JSON 參數**:

```python
#!/usr/bin/env python
# -*- coding: utf-8 -*-
# salaryquery.py - 薪資查詢腳本

import sys
import json
import base64
import datetime

def parse_args():
    """解析命令列參數，取得 JSON 查詢條件"""
    params = {}
    
    for i, arg in enumerate(sys.argv[1:], 1):
        if arg == '--json-base64' and i < len(sys.argv):
            try:
                # 解碼 Base64 並解析 JSON
                json_str = base64.b64decode(sys.argv[i + 1]).decode('utf-8')
                params = json.loads(json_str)
            except Exception as e:
                print(f"參數解析錯誤: {e}")
    
    return params

def main():
    # 取得查詢參數
    params = parse_args()
    
    start_date = params.get('startDate', '未指定')
    end_date = params.get('endDate', '未指定')
    extra = params.get('extraParams', {})
    
    print("=" * 40)
    print("薪資查詢 Python 腳本執行中...")
    print(f"執行時間: {datetime.datetime.now().strftime('%Y/%m/%d %H:%M:%S')}")
    print("=" * 40)
    print(f"\n📅 查詢條件:")
    print(f"   開始日期: {start_date}")
    print(f"   結束日期: {end_date}")
    print("=" * 40)
    
    # TODO: 在此加入實際的資料查詢邏輯
    print("\n✓ 資料處理完成")
    print("(此處可連接資料庫或 API 進行實際查詢)")

if __name__ == '__main__':
    main()
```



7) Syntax & Runtime Safety

Use nullable (?) or default initializers.

Razor null safety: @(Model?.Name ?? ""), check collection nulls before loops.

If Error view exists: include Views/Shared/Error.cshtml + Models/ErrorViewModel.cs.

No Session usage; use ViewBag for demo display.

8) Navigation Service (Revised)

Do NOT generate Services/NavigationService.cs — it will be auto-generated after all features are created.

You MUST generate:
Services/INavigationService.cs containing:

namespace {DefaultNamespace}.Services
{
    public class NavigationMenuItem
    {
        public string Title { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public interface INavigationService
    {
        List<NavigationMenuItem> GetMenuItems();
    }
}


Register in Program.cs:

builder.Services.AddScoped<INavigationService, NavigationService>();


Warning:
When generating in batches, never create NavigationService.cs manually — it will overwrite other modules’ menus.

9) Output Formats (Fixed)

Case-sensitive format requirements:

Use Path: (capital P) and Type: (capital T).

Use exactly --- as a separator.

Do NOT use lowercase path: or type: (will fail parsing).

Do NOT generate NavigationService.cs (system auto-generates it).

Example (Correct):

```aiagent-file
Path: Controllers/XXXController.cs
Type: Controller
---
// file content
```


After all files:

```service-registration
builder.Services.AddScoped<IXXXService, XXXService>();
builder.Services.AddScoped<INavigationService, NavigationService>(); // Keep this line
```

10) Pre/Post Generation Checks (Must Pass)
Before Generation

Read CODE_EXAMPLES.md and follow structure + error handling (Try-Catch, ModelState, TempData).

Build module whitelist from all *Controller.cs files — no more, no less.

Use {DefaultNamespace}; don’t generate base files.

Types / Data Flow

Service ↔ Controller ↔ View types must match (partials included).

Query pages use wrapper ViewModel (criteria + Results).

All View-referenced properties exist in ViewModel.

DI & Routing

All services registered (including those used via @inject) before app = builder.Build().

Default route points to an existing controller (prefer Dashboard).

INavigationService.cs only; its implementation is auto-generated later.

Data & Implementations

No NotImplementedException — Service 方法可以返回空集合或 Task.CompletedTask.

**禁止生成假資料** — 所有查詢資料由 Python 腳本處理。

Announcement filters must actually work.

Output Integrity

Emit only files listed in fileManifest — path & count must match exactly.

Append the service-registration block.

Common Issues & Fixes
1️⃣ Token Limit (34K+)

Problem: Large full prompt (rules + examples + JSON) hit token limits.
Fix: Use lightweight batch prompts — only 1 feature’s logic + minimal rules (~3K tokens).

2️⃣ NavigationService Overwrites

Problem: Each batch overwrote the menu.
Fix: Don’t generate NavigationService.cs in batches; system generates it once after all features.

3️⃣ Output Format Parsing Failures

Problem: Lowercase path: / type: broke parsing.
Fix: Use Path: / Type: (capitalized).

4️⃣ Missing DI Registrations

Problem: Controllers injected services not registered in Program.cs.
Fix: Ensure every IXXXService has a corresponding builder.Services.AddScoped<IXXXService, XXXService>();.
Check count of controllers vs DI registrations (Dashboard excluded).

Quick Don’ts

### ViewModel Namespace Consistency (NEW)

- Inspect the target project before referencing `MyDashboardApp.ViewModels` (or any `*.ViewModels`) namespace.
- If no `ViewModels` folder/namespace exists, do **not** invent one. Reuse the namespace declared in the existing file (e.g., `MyDashboardApp.Models.ElectronicSignViewModel`).
- Never mix different namespaces for the same DTO/ViewModel within a single feature. Either add the file under the declared namespace or update every `using`/type reference to the actual namespace.
- Always add/adjust `using` directives so that a referenced namespace is physically present in the project; otherwise, compilation will fail (CS0234/CS0246).


❌ Don’t invent modules, names, or types.

❌ Don’t mismatch Service return types and View models.

❌ Don’t use raw int where an Enum fits.

❌ Don't skip PRG/TempData patterns.

❌ Don't forget to create INavigationService.cs.

❌ Don't generate NavigationService.cs (it's auto-built).

❌ Don't use lowercase path: / type: in code blocks.

### UI Language & Required Fields (CRITICAL - NEW)

❌ Don't use English UI text — **MUST use Traditional Chinese (繁體中文)** for all user-facing labels, buttons, dropdowns.

❌ Don't create ElectronicSign with "On/Off" — use **"上班"/"下班"**.

❌ Don't create SalaryQuery without **開始日期, 結束日期, 查詢, 清除** buttons.

❌ Don't create LeaveQuery without:
  - **開始日期, 結束日期** (date pickers)
  - **類別** dropdown with exactly 5 options: 請假單, 假單刪除申請單, 加班單, 加班單刪除申請單, 補刷卡申請單
  - **查詢, 清除** buttons

❌ Don't use English button labels — use **查詢/清除/送出/新增/編輯/刪除/返回**.

❌ Don't create any seed data — **Python 腳本處理所有資料，不需要假資料**.

❌ Don't implement 清除 (Clear) button with `type="submit"` — use `type="button"` with JavaScript.

❌ Don't forget to add `clearForm()` JavaScript function when creating Query pages.

❌ Don't make Clear button post to server — it should reset form fields client-side only.

❌ Don't forget to display TempData feedback messages in ElectronicSign page.

❌ Don't use generic messages — use specific Traditional Chinese feedback like "上班簽到成功！時間：{timestamp}".

❌ Don't skip Try-Catch in ElectronicSign [HttpPost] action — must handle errors and show feedback.

### Query Pages Validation & Display (CRITICAL - NEW)

❌ Don't allow query without date validation — **MUST check if StartDate and EndDate are filled**.

❌ Don't display results when dates are empty — **MUST validate dates before showing results table**.

❌ Don't use generic error messages — use **"請填寫開始日期和結束日期"** for empty dates.

❌ Don't forget date range validation — **StartDate must not be later than EndDate**.

❌ Don't use dashes in date format — **MUST use `yyyy/MM/dd` format with slashes (/)**.

❌ Don't forget date input placeholders — all date inputs **MUST have `placeholder="yyyy/MM/dd"`**.

❌ Don't leave results visible after clear — **clearForm() MUST hide results table**.

❌ Don't implement clear button as submit — **MUST use `type="button"` with JavaScript**.

❌ Don't forget to clear validation errors — **clearForm() MUST hide validation messages**.

❌ Don't show empty table — show **"查無資料"** message only when dates are valid but no results found.

### ElectronicSign Feedback Format (CRITICAL - NEW)

❌ Don't use single-line feedback — **MUST display "進出別:" and "申請時間:" on separate lines**.

❌ Don't use wrong date format — **MUST use `yyyy/MM/dd HH:mm:ss` with slashes in feedback**.

❌ Don't forget to display both TempData values — **MUST show both SuccessMessage and ClockInTime**.

### Python Script Execution (CRITICAL - NEW)

❌ Don't create Query pages without injecting `IPythonExecutorService` — **ALL query controllers MUST inject it**.

❌ Don't forget to call Python script in [HttpPost] query action — **MUST call `_pythonService.ExecuteScriptWithJsonAsync()` with QueryParameters**.

❌ Don't forget `PythonOutput` property in ViewModel — **ALL query ViewModels MUST include `public string? PythonOutput { get; set; }`**.

❌ Don't put Python output at TOP of page — **MUST be AFTER form**.

❌ Don't use card/header styling for Python output — **NO `card-header`, NO `bg-info`, NO title text**.

❌ Don't add "Python 腳本執行結果" title — **Just use simple `<pre class="p-3 bg-light border rounded">`**.

❌ Don't use wrong script naming — **Script name MUST be lowercase controller name + ".py"** (e.g., `salaryquery.py`).

❌ Don't forget `async Task<IActionResult>` — **Query POST actions with Python MUST be async**.

❌ Don't skip Python error handling — **MUST check `pythonResult.Success` and log errors**.

❌ Don't display "查無資料" message — **Python script handles all output, including no-data scenarios**.

❌ Don't use `ExecuteScriptAsync()` without JSON — **MUST use `ExecuteScriptWithJsonAsync()` to pass query parameters as JSON**.

❌ Don't include Results collection in ViewModel — **資料由 Python 腳本處理，不需要 C# 的 Results 集合**.

❌ Don't create seed data for Query pages — **Python 腳本處理所有資料，不需要假資料**.

### Razor View Syntax Errors (CRITICAL - CS1106 Prevention)

❌ Don't define extension methods in Razor views — **CS1106: Extension methods must be defined in non-generic static class**.

❌ Don't use `this` keyword in method parameters in `.cshtml` files — **Razor views cannot contain extension methods**.

❌ Don't define static classes in Razor views — **Put all static/extension methods in separate `.cs` files under `/Helpers` or `/Extensions` folder**.

❌ Don't use `@functions` block for extension methods — **`@functions` block in Razor is NOT a static class**.

### Checkbox with Nullable Boolean (CRITICAL - InvalidOperationException Prevention)

❌ Don't use `bool?` (Nullable Boolean) with `<input type="checkbox" asp-for="...">` — **MUST use `bool` (non-nullable)**.

❌ Don't define checkbox properties as `public bool? IsSelected { get; set; }` — **InvalidOperationException: 'asp-for' must be of type 'System.Boolean'**.

**正確做法**:
```csharp
// ❌ 錯誤: Nullable bool 會導致 checkbox 錯誤
public class FormQueryViewModel
{
    public bool? IsUrgent { get; set; }  // ❌ InvalidOperationException!
}

// ✅ 正確: 使用非 Nullable bool
public class FormQueryViewModel
{
    public bool IsUrgent { get; set; } = false;  // ✅ 有預設值
}
```

```razor
@* ❌ 錯誤: bool? 與 checkbox 不相容 *@
<input type="checkbox" asp-for="IsUrgent" />  @* 如果 IsUrgent 是 bool? 會報錯 *@

@* ✅ 正確: 確保 ViewModel 中的屬性是 bool (非 Nullable) *@
<input type="checkbox" asp-for="IsUrgent" class="form-check-input" />
```

**規則總結**:
- ✅ Checkbox 屬性必須是 `bool`，不能是 `bool?`
- ✅ 給 bool 屬性設定預設值: `= false` 或 `= true`
- ❌ 不要使用 `Nullable<bool>` 或 `bool?` 作為 checkbox 綁定

**正確做法**:
```csharp
// ✅ 正確: 在 Helpers/StringExtensions.cs 中定義擴充方法
namespace MyProject.Helpers
{
    public static class StringExtensions
    {
        public static string ToTitleCase(this string str) => ...;
    }
}
```

```razor
@* ❌ 錯誤: 不要在 .cshtml 中定義擴充方法 *@
@functions {
    public static string ToTitleCase(this string str) => ...; // CS1106 錯誤!
}
```

**如果需要在 View 中使用輔助方法**:
```razor
@* ✅ 正確: 使用 @functions 定義普通方法（非擴充方法）*@
@functions {
    string FormatDate(DateTime? date) => date?.ToString("yyyy/MM/dd") ?? "-";
}

<span>@FormatDate(Model.StartDate)</span>
```

### PDF Report Generation (CONDITIONAL - Based on Feature List)

**觸發條件**: 功能清單中提到「PDF」、「下載」、「匯出」、「報表」、「列印」

✅ 如果功能清單提到上述關鍵字 → 生成 PDF 下載功能
❌ 如果功能清單沒提到 → 不需要生成 PDF 功能

**當需要生成 PDF 功能時**:

❌ Don't forget QuestPDF package — **MUST add `<PackageReference Include="QuestPDF" Version="2024.3.10" />` to .csproj**.

❌ Don't forget IPdfService — **MUST create `Services/IPdfService.cs` and `Services/PdfService.cs`**.

❌ Don't forget DI registration — **MUST add `builder.Services.AddScoped<IPdfService, PdfService>();` in Program.cs**.

❌ Don't forget QuestPDF license — **PdfService constructor MUST set `QuestPDF.Settings.License = LicenseType.Community;`**.

❌ Don't forget PDF button in View — **Query result section MUST include "下載 PDF" button with `<form method="post" asp-action="ExportPdf">`**.

❌ Don't forget TempData for PDF — **Query [HttpPost] MUST save results to TempData for PDF generation**.

❌ Don't create PDF without header — **PDF MUST include: 報表標題, 查詢期間, 列印日期**.

❌ Don't create PDF without footer — **PDF MUST include page numbers: "第 X 頁，共 Y 頁"**.

❌ Don't forget summary row — **PDF with numeric columns MUST include 合計 (sum) row**.

**PDF Service 必要結構**:
```csharp
public class PdfService : IPdfService
{
    public PdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community; // 必要!
    }

    public byte[] GenerateSalaryReportPdf(List<SalaryRecord> records, string? startDate, string? endDate)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
                page.Header().Element(c => ComposeHeader(c, "報表標題", startDate, endDate));
                page.Content().Element(c => ComposeContent(c, records));
                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("第 "); x.CurrentPageNumber();
                    x.Span(" 頁，共 "); x.TotalPages(); x.Span(" 頁");
                });
            });
        });
        return document.GeneratePdf();
    }
}
```

**Controller ExportPdf Action 必要結構**:
```csharp
[HttpPost]
public IActionResult ExportPdf()
{
    var recordsJson = TempData["QueryRecords"] as string;
    TempData.Keep("QueryRecords");
    
    if (string.IsNullOrEmpty(recordsJson))
    {
        TempData["Error"] = "請先執行查詢後再下載 PDF";
        return RedirectToAction("Index");
    }
    
    var records = System.Text.Json.JsonSerializer.Deserialize<List<SalaryRecord>>(recordsJson);
    var pdfBytes = _pdfService.GenerateSalaryReportPdf(records!, startDate, endDate);
    return File(pdfBytes, "application/pdf", $"報表_{DateTime.Now:yyyyMMdd}.pdf");
}
```

**View PDF Button 必要結構**:
```razor
@if (!string.IsNullOrEmpty(Model?.PythonOutput))
{
    <div class="d-flex justify-content-between align-items-center mb-2">
        <h5 class="mb-0">查詢結果</h5>
        <form method="post" asp-action="ExportPdf" class="d-inline">
            <button type="submit" class="btn btn-success">
                <i class="bi bi-file-pdf"></i> 下載 PDF
            </button>
        </form>
    </div>
}
```