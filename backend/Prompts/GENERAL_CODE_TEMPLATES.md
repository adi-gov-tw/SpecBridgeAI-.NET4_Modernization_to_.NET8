# 🔴 通用程式碼模板 (2025-12-16)

> **用途**: 為每個功能模組提供統一的程式碼範本
> **參考**: converted_dotnet8_2025-11-07 成功範例
> **更新**: 新增 PDF 報表下載功能支援

---

## ⚠️ 重要：查詢功能不使用假資料

**所有查詢功能（SalaryQuery, LeaveQuery, FormQuery 等）必須：**
- ❌ **禁止** 在 Service 中生成假資料（Seed Data）
- ❌ **禁止** 使用 static List 模擬資料庫
- ✅ **必須** 透過 Python 腳本處理所有資料查詢
- ✅ Service 方法可以返回空集合或 Task.CompletedTask
- ✅ **必須** 實作 PDF 報表下載功能 (參見 PDF_GENERATION_RULES.md)

**以下模板中的假資料範例僅供非查詢功能參考，查詢功能請參考 Python 腳本執行範例。**

---

## 📄 PDF 報表下載功能 (依功能清單決定)

**條件式生成**: 只有當功能清單中明確提到以下關鍵字時，才需要實作 PDF 功能：

| 觸發關鍵字 | 範例 |
|-----------|------|
| PDF | 「下載 PDF」、「匯出 PDF」 |
| 下載 | 「下載報表」、「下載功能」 |
| 匯出 | 「匯出資料」、「匯出報表」 |
| 報表 | 「薪資報表」、「查詢報表」 |
| 列印 | 「列印功能」、「列印報表」 |

**如果功能清單有提到上述關鍵字**:
- 📦 在 .csproj 加入 `QuestPDF` 套件
- 📁 建立 `Services/IPdfService.cs` 和 `Services/PdfService.cs`
- 🎯 在 Controller 加入 `ExportPdf` Action
- 🔘 在 View 加入「下載 PDF」按鈕
- 📋 在 Program.cs 註冊 `IPdfService`

**如果功能清單沒有提到**: 不需要生成 PDF 功能

**詳細規範請參考**: [PDF_GENERATION_RULES.md](PDF_GENERATION_RULES.md)

---

## 📋 完整功能模組架構

**每個功能需要 6 個基本檔案**:
1. Controller (`Controllers/{ModuleName}Controller.cs`)
2. Service Interface (`Services/I{ModuleName}Service.cs`)
3. Service Implementation (`Services/{ModuleName}Service.cs`)
4. ViewModel (`Models/{ModuleName}ViewModel.cs`)
5-6. Views (`Views/{ModuleName}/Index.cshtml`, `Details.cshtml` 等)

**如果功能清單提到 PDF/下載/匯出/報表/列印，額外需要**:
7. **PDF Service Interface** (`Services/IPdfService.cs`)
8. **PDF Service Implementation** (`Services/PdfService.cs`)

---

## 1. Controller 模板

```csharp
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using MyDashboardApp.Models;     // ✅ 統一使用 Models (不是 ViewModels)
using MyDashboardApp.Services;   // ✅ 注入 Service

namespace MyDashboardApp.Controllers
{
    public class {{ModuleName}}Controller : Controller
    {
        private readonly I{{ModuleName}}Service _service;

        public {{ModuleName}}Controller(I{{ModuleName}}Service service)
        {
            _service = service;
        }

        // GET: /{{ModuleName}}/Index
        public async Task<IActionResult> Index()
        {
            var vm = await _service.GetQueryAsync(new {{ModuleName}}ViewModel());
            return View(vm);
        }

        // POST: /{{ModuleName}}/Index (查詢)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index({{ModuleName}}ViewModel criteria)
        {
            var vm = await _service.GetQueryAsync(criteria);
            return View(vm);
        }

        // GET: /{{ModuleName}}/Export (匯出)
        public async Task<IActionResult> Export({{ModuleName}}ViewModel criteria)
        {
            var bytes = await _service.ExportAsync(criteria);
            return File(bytes, "text/csv", "{{ModuleName}}Export.csv");
        }

        // GET: /{{ModuleName}}/Details/{id} (明細)
        public async Task<IActionResult> Details(Guid id)
        {
            var item = await _service.GetDetailAsync(id);
            if (item == null) return NotFound();
            return View(item);
        }
    }
}
```

---

## 2. Service Interface 模板

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyDashboardApp.Models;  // ✅ 引用 ViewModel 命名空間

namespace MyDashboardApp.Services
{
    public interface I{{ModuleName}}Service
    {
        Task<{{ModuleName}}ViewModel> GetQueryAsync({{ModuleName}}ViewModel criteria);
        Task<byte[]> ExportAsync({{ModuleName}}ViewModel criteria);
        Task<{{ModuleName}}ResultItem?> GetDetailAsync(Guid id);
        Task<bool> UpdateAsync({{ModuleName}}ResultItem item);
        Task<bool> CancelAsync(Guid id);
    }
}
```

---

## 3. Service Implementation 模板

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MyDashboardApp.Models;  // ✅ 引用 ViewModel 命名空間

namespace MyDashboardApp.Services
{
    public class {{ModuleName}}Service : I{{ModuleName}}Service
    {
        // ✅ 使用 static List 模擬資料庫 (簡化範例)
        private static readonly List<{{ModuleName}}ResultItem> _data = new()
        {
            new {{ModuleName}}ResultItem 
            { 
                Id = Guid.NewGuid(), 
                Name = "範例資料 1", 
                Status = "Active", 
                CreatedDate = DateTime.Now.AddDays(-10) 
            },
            new {{ModuleName}}ResultItem 
            { 
                Id = Guid.NewGuid(), 
                Name = "範例資料 2", 
                Status = "Pending", 
                CreatedDate = DateTime.Now.AddDays(-5) 
            }
        };

        public Task<{{ModuleName}}ViewModel> GetQueryAsync({{ModuleName}}ViewModel criteria)
        {
            var result = new {{ModuleName}}ViewModel
            {
                StartDate = criteria.StartDate,
                EndDate = criteria.EndDate,
                Status = criteria.Status,
                Results = _data
                    .Where(d =>
                        (!criteria.StartDate.HasValue || d.CreatedDate >= criteria.StartDate) &&
                        (!criteria.EndDate.HasValue || d.CreatedDate <= criteria.EndDate) &&
                        (string.IsNullOrWhiteSpace(criteria.Status) || d.Status == criteria.Status))
                    .ToList(),
                TotalCount = _data.Count
            };
            return Task.FromResult(result);
        }

        public Task<byte[]> ExportAsync({{ModuleName}}ViewModel criteria)
        {
            // ✅ 產生簡易 CSV 作為範例
            var csv = "Id,Name,Status,CreatedDate\n" +
                      string.Join("\n", _data.Select(d => $"{d.Id},{d.Name},{d.Status},{d.CreatedDate:yyyy-MM-dd}"));
            return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(csv));
        }

        public Task<{{ModuleName}}ResultItem?> GetDetailAsync(Guid id)
        {
            var item = _data.FirstOrDefault(d => d.Id == id);
            return Task.FromResult(item);
        }

        public Task<bool> UpdateAsync({{ModuleName}}ResultItem item)
        {
            var existing = _data.FirstOrDefault(d => d.Id == item.Id);
            if (existing == null) return Task.FromResult(false);
            
            existing.Name = item.Name;
            existing.Status = item.Status;
            return Task.FromResult(true);
        }

        public Task<bool> CancelAsync(Guid id)
        {
            var item = _data.FirstOrDefault(d => d.Id == id);
            if (item == null) return Task.FromResult(false);
            
            item.Status = "Cancelled";
            return Task.FromResult(true);
        }
    }
}
```

---

## 4. ViewModel 模板

```csharp
using System;
using System.Collections.Generic;

namespace MyDashboardApp.Models  // ✅ 使用 Models (不是 ViewModels)
{
    public class {{ModuleName}}ViewModel
    {
        // ✅ 查詢條件
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Status { get; set; }
        public string? Keyword { get; set; }

        // ✅ 查詢結果
        public List<{{ModuleName}}ResultItem> Results { get; set; } = new();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
    }

    // ✅ 查詢結果項目 (可定義在同一檔案或分開)
    public class {{ModuleName}}ResultItem
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public DateTime? UpdatedDate { get; set; }
    }
}
```

---

## 5. View Index.cshtml 模板

```razor
@model MyDashboardApp.Models.{{ModuleName}}ViewModel
@{
    ViewData["Title"] = "{{DisplayName}}";
}

<h2>@(ViewData["Title"]?.ToString() ?? string.Empty)</h2>

<!-- ✅ 查詢表單 -->
<form asp-action="Index" method="post" class="mb-4">
    <div class="row">
        <div class="col-md-3">
            <input type="date" asp-for="StartDate" class="form-control" placeholder="開始日期" />
        </div>
        <div class="col-md-3">
            <input type="date" asp-for="EndDate" class="form-control" placeholder="結束日期" />
        </div>
        <div class="col-md-3">
            <input type="text" asp-for="Keyword" class="form-control" placeholder="關鍵字" />
        </div>
        <div class="col-md-3">
            <button type="submit" class="btn btn-primary">查詢</button>
            <a asp-action="Export" class="btn btn-success ml-2">匯出</a>
        </div>
    </div>
</form>

<!-- ✅ 查詢結果表格 -->
@if (Model.Results != null && Model.Results.Any())
{
    <table class="table table-striped">
        <thead>
            <tr>
                <th>名稱</th>
                <th>狀態</th>
                <th>建立日期</th>
                <th>操作</th>
            </tr>
        </thead>
        <tbody>
        @foreach (var item in Model.Results)
        {
            <tr>
                <td>@item.Name</td>
                <td>@item.Status</td>
                <td>@item.CreatedDate.ToString("yyyy-MM-dd")</td>
                <td>
                    <a asp-action="Details" asp-route-id="@item.Id" class="btn btn-sm btn-info">明細</a>
                </td>
            </tr>
        }
        </tbody>
    </table>
}
else
{
    <p>目前沒有資料。</p>
}
```

---

## 6. View Details.cshtml 模板

```razor
@model MyDashboardApp.Models.{{ModuleName}}ResultItem
@{
    ViewData["Title"] = "{{DisplayName}}明細";
}

<h2>@(ViewData["Title"]?.ToString() ?? string.Empty)</h2>

<div class="card">
    <div class="card-body">
        <dl class="row">
            <dt class="col-sm-3">ID</dt>
            <dd class="col-sm-9">@Model.Id</dd>

            <dt class="col-sm-3">名稱</dt>
            <dd class="col-sm-9">@Model.Name</dd>

            <dt class="col-sm-3">狀態</dt>
            <dd class="col-sm-9">@Model.Status</dd>

            <dt class="col-sm-3">建立日期</dt>
            <dd class="col-sm-9">@Model.CreatedDate.ToString("yyyy-MM-dd HH:mm:ss")</dd>
        </dl>
    </div>
</div>

<div class="mt-3">
    <a asp-action="Index" class="btn btn-secondary">返回列表</a>
</div>
```

---

## 📋 命名規範總結

### 成功範例對應表

| 功能中文名 | 模組英文名 | Controller | Service Interface | Service Implementation | ViewModel |
|-----------|-----------|-----------|-------------------|----------------------|-----------|
| 表單查詢 | FormQuery | FormQueryController | IFormQueryService | FormQueryService | FormQueryViewModel |
| 薪資查詢 | SalaryQuery | SalaryQueryController | ISalaryQueryService | SalaryQueryService | SalaryQueryViewModel |
| 員工簽到 | EmployeeSignIn | EmployeeSignInController | IEmployeeSignInService | EmployeeSignInService | EmployeeSignInViewModel |
| 公告管理 | AnnouncementManager | AnnouncementManagerController | IAnnouncementManagerService | AnnouncementManagerService | AnnouncementManagerViewModel |
| 檔案管理 | FileManager | FileManagerController | IFileManagerService | FileManagerService | FileManagerViewModel |

### 檔案結構範例

```
功能：表單查詢 (FormQuery)
├── Controllers/FormQueryController.cs
├── Services/IFormQueryService.cs
├── Services/FormQueryService.cs
├── Models/FormQueryViewModel.cs
├── Models/FormQueryResultItem.cs
└── Views/FormQuery/
    ├── Index.cshtml
    ├── Details.cshtml
    └── Export.cshtml

功能：薪資查詢 (SalaryQuery)
├── Controllers/SalaryQueryController.cs
├── Services/ISalaryQueryService.cs
├── Services/SalaryQueryService.cs
├── Models/SalaryQueryViewModel.cs
├── Models/SalaryInfo.cs
└── Views/SalaryQuery/
    ├── Index.cshtml
    ├── Detail.cshtml
    ├── Export.cshtml
    ├── SalarySummary.cshtml
    └── PayrollDetail.cshtml
```

---

## 🔴 強制規則檢查清單

```
□ Controller 名稱：{ModuleName}Controller.cs
□ Service Interface：I{ModuleName}Service.cs
□ Service Implementation：{ModuleName}Service.cs
□ ViewModel：{ModuleName}ViewModel.cs (在 Models/ 資料夾)
□ View 資料夾：Views/{ModuleName}/
□ 所有檔案命名一致使用同一個 {ModuleName}
□ 統一使用 MyDashboardApp.Models 命名空間
□ Controller 注入 I{ModuleName}Service
□ Service 方法有實際實作 (不使用 NotImplementedException)
□ ViewModel 包含查詢條件 + 查詢結果
□ View @model 使用完整命名空間: MyDashboardApp.Models.{ViewModel}
□ 所有檔案名稱使用英文 PascalCase (禁止中文)
□ using 語句正確引用 MyDashboardApp.Models 和 MyDashboardApp.Services
```

---

## 🎯 實際應用範例 (參考成功轉碼)

### FormQuery 模組 (表單查詢)
- ✅ Controller: 完整實作 GET/POST Index, Export, Details
- ✅ Service: 使用 static List 模擬資料，提供查詢/匯出功能
- ✅ ViewModel: 包含 StartDate, EndDate, FormType, Status 等查詢條件
- ✅ View: Bootstrap 表格，支援排序、分頁

### SalaryQuery 模組 (薪資查詢)
- ✅ Controller: 支援 Index, Export, SalarySummary, PayrollDetail 多個 Action
- ✅ Service: 複雜查詢邏輯，支援 PDF 生成
- ✅ ViewModel: SalaryQueryViewModel + SalaryInfo 輔助類別
- ✅ View: 多個視圖 (Index, Detail, Export, SalarySummary)

### EmployeeSignIn 模組 (員工簽到)
- ✅ Controller: PRG 模式，使用 TempData 顯示成功訊息
- ✅ Service: ClockIn 記錄儲存，今日記錄查詢
- ✅ ViewModel: ClockInType Enum，員工資訊屬性
- ✅ View: 即時時間顯示，簡潔 UI

---

## 💡 關鍵成功要素

1. **命名一致性**: 同一模組所有檔案使用相同的基礎名稱
2. **命名空間統一**: 全部使用 `MyDashboardApp.Models` (不是 ViewModels)
3. **完整實作**: Service 不留 `NotImplementedException`，提供示範資料
4. **正確引用**: using 語句正確，@model 使用完整命名空間
5. **英文命名**: 所有檔案名稱使用英文 PascalCase
6. **結構完整**: Controller-Service-View 三層架構齊全

---

**更新日期**: 2025-11-11
**參考來源**: converted_dotnet8_2025-11-07 (1) 成功轉碼範例
