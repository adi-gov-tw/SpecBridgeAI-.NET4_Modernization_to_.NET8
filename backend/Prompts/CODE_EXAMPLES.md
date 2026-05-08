# 📚 .NET 8 標準程式碼範例庫

> **用途**: 為 DeveloperAgent 提供標準程式碼範本，確保生成的程式碼符合專案規範
> **更新日期**: 2025-11-11

---

## 🎯 使用規則

1. **優先參考範例**: 遇到相同或類似功能時，直接使用範例程式碼並調整名稱
2. **保持結構一致**: Controller → Service → ViewModel → View 的結構必須與範例一致
3. **不要發明新模式**: 範例中沒有的模式不要自創
4. **遵循命名規範**: 檔案名稱、類別名稱、方法名稱必須與範例一致
5. **使用英文檔案名稱**: 從原始 Controller 檔案提取英文名稱，不要使用中文資料夾名稱

---

## 🔴 檔案命名重要規則 (2025-11-11)

### 正確的命名流程

**原始專案結構範例**:
```
最後測試\
  ├─ 假單查詢\                    ← 中文資料夾（功能描述）
  │   ├─ FormQueryController.cs   ← ✅ 英文檔案名稱（這才是正確的！）
  │   └─ FormQuery\
  │       └─ Index.cshtml
  │
  └─ 電子簽到\                     ← 中文資料夾（功能描述）
      ├─ ElectronicSignController.cs  ← ✅ 英文檔案名稱
      └─ ElectronicSign\
          └─ Index.cshtml
```

### 命名提取規則

1. **從 Controller 檔案提取英文名稱**
   ```
   檔案: FormQueryController.cs
   提取: FormQuery
   用於: 所有相關檔案的命名
   ```

2. **從資料夾路徑提取中文功能描述**
   ```
   路徑: 最後測試\假單查詢\FormQueryController.cs
   提取: "假單查詢"
   用於: 理解業務需求（不用於檔案命名）
   ```

3. **生成檔案清單**
   ```
   ✅ 正確:
   Controllers/FormQueryController.cs
   Services/IFormQueryService.cs
   Services/FormQueryService.cs
   Models/FormQueryViewModel.cs
   Views/FormQuery/Index.cshtml
   
   ❌ 錯誤:
   Controllers/假單查詢Controller.cs      ← 中文檔名，無法編譯！
   Controllers/LeaveQueryController.cs    ← 自己發明的名稱，與原始不符！
   ```

### 實際案例對照

| 原始檔案路徑 | 功能描述 | Controller 名稱 | 生成檔案範例 |
|-------------|---------|----------------|-------------|
| `電子簽到\ElectronicSignController.cs` | 電子簽到 | **ElectronicSign** | `ElectronicSignController.cs` |
| `假單查詢\FormQueryController.cs` | 假單查詢 | **FormQuery** | `FormQueryController.cs` |
| `公告管理\AnnouncementManagerController.cs` | 公告管理 | **AnnouncementManager** | `AnnouncementManagerController.cs` |
| `薪資查詢\SalaryQueryController.cs` | 薪資查詢 | **SalaryQuery** | `SalaryQueryController.cs` |

### 為什麼不能使用中文？

```csharp
// ❌ 錯誤: 使用中文類別名稱
namespace MyDashboardApp.Controllers
{
    public class 假單查詢Controller : Controller  // ← 編譯錯誤！C# 不允許中文類別名
    {
    }
}

// ❌ 錯誤: 使用中文檔案名稱
Views/假單查詢/Index.cshtml  // ← 路由錯誤！ASP.NET Core 路由不支援中文

// ✅ 正確: 使用英文
namespace MyDashboardApp.Controllers
{
    public class FormQueryController : Controller  // ← 正確！
    {
    }
}
Views/FormQuery/Index.cshtml  // ← 正確！
```

---

## 📋 目錄

- [1. 表單輸入功能 (Form Input)](#1-表單輸入功能)
  - [1.1 電子簽到 (ElectronicSign)](#11-電子簽到)
- [2. 查詢列表功能 (Query List)](#2-查詢列表功能)
  - [2.1 表單查詢 (FormQuery)](#21-表單查詢)
- [3. CRUD 功能 (Create/Read/Update/Delete)](#3-crud-功能)
  - [3.1 公告管理 (AnnouncementManager)](#31-公告管理)

---

## 1. 表單輸入功能

### 1.1 電子簽到

**功能特徵**: 單一表單提交、即時資料顯示、簡單驗證

#### 📁 Controller: `ElectronicSignController.cs`

```csharp
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using MyDashboardApp.Models;
using MyDashboardApp.Services;

namespace MyDashboardApp.Controllers
{
    public class ElectronicSignController : Controller
    {
        private readonly IElectronicSignService _service;

        public ElectronicSignController(IElectronicSignService service)
        {
            _service = service;
        }

        // GET: /ElectronicSign/Index
        public IActionResult Index()
        {
            // 🔴 初始化 ViewModel 並填入預設資料
            var model = new ElectronicSignViewModel
            {
                EmployeeNo = "E001", // TODO: 從當前登入使用者取得
                Department = "資訊部",
                EmployeeName = "張三"
            };
            return View(model);
        }

        // POST: /ElectronicSign/Index
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(ElectronicSignViewModel model)
        {
            // 🔴 驗證失敗時返回原表單
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // 🔴 呼叫 Service 提交資料
            var result = await _service.SubmitAsync(model);
            
            // 🔴 使用 TempData 傳遞訊息（避免重複提交）
            TempData["Message"] = result ? "打卡成功" : "打卡失敗";
            
            // 🔴 PRG 模式：Post-Redirect-Get
            return RedirectToAction(nameof(Index));
        }

        // GET: /ElectronicSign/CheckData
        public IActionResult CheckData()
        {
            // 🔴 輔助檢視頁面（可選）
            var sample = new { Status = "OK", Time = DateTime.Now };
            return View(sample);
        }
    }
}
```

**🔴 關鍵模式**:
1. **GET Action**: 初始化 ViewModel，填入預設資料
2. **POST Action**: 驗證 → 呼叫 Service → TempData → Redirect
3. **PRG 模式**: Post 後必須 Redirect，避免重複提交

---

#### 📁 Service Interface: `IElectronicSignService.cs`

```csharp
using System.Threading.Tasks;
using MyDashboardApp.Models;

namespace MyDashboardApp.Services
{
    public interface IElectronicSignService
    {
        /// <summary>
        /// 提交電子簽到資料
        /// </summary>
        /// <returns>成功返回 true，失敗返回 false</returns>
        Task<bool> SubmitAsync(ElectronicSignViewModel model);
    }
}
```

**🔴 回傳類型規則**:
- 簡單成功/失敗: 使用 `Task<bool>`
- 不要使用 `Task<ServiceResult>` 等自訂類型（除非已定義）

---

#### 📁 Service Implementation: `ElectronicSignService.cs`

```csharp
using System;
using System.Threading.Tasks;
using MyDashboardApp.Models;
using MyDashboardApp.Data;

namespace MyDashboardApp.Services
{
    public class ElectronicSignService : IElectronicSignService
    {
        private readonly AppDbContext _context;

        public ElectronicSignService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<bool> SubmitAsync(ElectronicSignViewModel model)
        {
            try
            {
                // 🔴 驗證必要欄位
                if (!model.ClockInWay.HasValue)
                {
                    return false;
                }

                // 🔴 ViewModel → Entity 轉換
                var record = new ClockInRecord
                {
                    Id = Guid.NewGuid(),
                    EmployeeNo = model.EmployeeNo ?? "Unknown",
                    EmployeeName = model.EmployeeName ?? "Unknown",
                    Department = model.Department ?? "Unknown",
                    ClockInType = (int)model.ClockInWay.Value,
                    ClockInDateTime = model.ClockInDateTime,
                    CreatedAt = DateTime.Now
                };

                // 🔴 儲存到資料庫
                _context.ClockInRecords.Add(record);
                await _context.SaveChangesAsync();
                return true;
            }
            catch
            {
                // 🔴 發生錯誤時返回 false
                return false;
            }
        }
    }
}
```

**🔴 Service 實作模式**:
1. **注入 DbContext**: 如果需要資料庫操作
2. **Try-Catch**: 捕捉例外並返回 false
3. **ViewModel → Entity**: 轉換資料模型
4. **返回 bool**: 簡單明瞭的成功/失敗指示

---

#### 📁 ViewModel: `ElectronicSignViewModel.cs`

```csharp
using System;
using System.ComponentModel.DataAnnotations;

namespace MyDashboardApp.Models
{
    public class ElectronicSignViewModel
    {
        [Display(Name = "員工編號")]
        public string? EmployeeNo { get; set; }
        
        [Display(Name = "部門")]
        public string? Department { get; set; }
        
        [Display(Name = "員工姓名")]
        public string? EmployeeName { get; set; }
        
        [Required(ErrorMessage = "請選擇打卡類型")]
        [Display(Name = "打卡類型")]
        public ClockInWayType? ClockInWay { get; set; }
        
        public DateTime ClockInDateTime { get; set; } = DateTime.Now;
    }
}
```

**🔴 ViewModel 規則**:
1. **使用 Data Annotations**: `[Required]`, `[Display]`, `[StringLength]` 等
2. **Nullable 屬性**: 非必填欄位使用 `?`
3. **預設值**: 合理的預設值（如 `DateTime.Now`）
4. **引用其他類型**: 必須確保類型已定義（如 `ClockInWayType`）

---

#### 📁 Enum: `ClockInWayType.cs`

```csharp
using System.ComponentModel.DataAnnotations;

namespace MyDashboardApp.Models
{
    public enum ClockInWayType
    {
        [Display(Name = "上班")]
        ClockIn = 0,
        
        [Display(Name = "下班")]
        ClockOut = 1
    }
}
```

**🔴 Enum 規則**:
1. **使用 Display Attribute**: 提供友善的顯示名稱
2. **明確的值**: 指定數值（0, 1, 2...）
3. **清楚的命名**: 英文名稱要見名知意

---

#### 📁 View: `Views/ElectronicSign/Index.cshtml`

```razor
@model MyDashboardApp.Models.ElectronicSignViewModel
@{
    ViewData["Title"] = "電子簽到";
}

<div class="container-fluid mt-4">
    <h2 class="text-center mb-4">
        <i class="fas fa-clock"></i> @ViewData["Title"]
    </h2>

    <!-- 🔴 即時時間顯示 -->
    <div class="card mb-4 shadow-sm">
        <div class="card-body text-center bg-light">
            <h5 class="card-title text-primary mb-3">
                <i class="fas fa-clock text-info"></i> 當前時間
            </h5>
            <h2 id="currentTime" class="text-dark fw-bold mb-0">載入中...</h2>
        </div>
    </div>

    <!-- 🔴 員工資訊顯示 -->
    <div class="card mb-4 shadow-sm">
        <div class="card-body">
            <h5 class="card-title mb-3">
                <i class="fas fa-user"></i> 員工資訊
            </h5>
            <div class="row">
                <div class="col-md-4">
                    <p><strong>員工編號:</strong> <span class="text-primary">@Model.EmployeeNo</span></p>
                </div>
                <div class="col-md-4">
                    <p><strong>部門:</strong> <span class="text-primary">@Model.Department</span></p>
                </div>
                <div class="col-md-4">
                    <p><strong>姓名:</strong> <span class="text-primary">@Model.EmployeeName</span></p>
                </div>
            </div>
        </div>
    </div>

    <!-- 🔴 打卡表單 -->
    <div class="card shadow-sm">
        <div class="card-body">
            <form asp-action="Index" method="post">
                @Html.AntiForgeryToken()
                
                <!-- 🔴 Hidden Fields: 傳遞員工資訊 -->
                <input type="hidden" asp-for="EmployeeNo" />
                <input type="hidden" asp-for="Department" />
                <input type="hidden" asp-for="EmployeeName" />
                
                <!-- 🔴 下拉選單 -->
                <div class="form-group mb-4">
                    <label asp-for="ClockInWay" class="form-label fw-bold"></label>
                    <select asp-for="ClockInWay" class="form-select form-select-lg" required>
                        <option value="">-- 請選擇打卡類型 --</option>
                        <option value="0">上班</option>
                        <option value="1">下班</option>
                    </select>
                    <span asp-validation-for="ClockInWay" class="text-danger"></span>
                </div>
                
                <!-- 🔴 提交按鈕 -->
                <div class="text-center mt-4">
                    <button type="submit" class="btn btn-primary btn-lg px-5 py-3">
                        <i class="fas fa-check-circle"></i> 確認打卡
                    </button>
                </div>
            </form>
        </div>
    </div>

    <!-- 🔴 訊息顯示 -->
    @if (TempData["Message"] != null)
    {
        <div class="alert alert-info alert-dismissible fade show mt-4" role="alert">
            <i class="fas fa-info-circle"></i> @TempData["Message"]
            <button type="button" class="btn-close" data-bs-dismiss="alert"></button>
        </div>
    }
</div>

<!-- 🔴 JavaScript: 即時更新時間 -->
@section Scripts {
<script>
function updateTime() {
    const now = new Date();
    const timeStr = now.toLocaleString('zh-TW', {
        year: 'numeric',
        month: '2-digit',
        day: '2-digit',
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit',
        hour12: false
    });
    document.getElementById('currentTime').textContent = timeStr;
}

// 🔴 立即執行並每秒更新
updateTime();
setInterval(updateTime, 1000);
</script>
@{await Html.RenderPartialAsync("_ValidationScriptsPartial");}
}
```

**🔴 View 必備元素**:
1. **@model 宣告**: 完整命名空間
2. **表單驗證**: `asp-validation-for`, `_ValidationScriptsPartial`
3. **防 CSRF**: `@Html.AntiForgeryToken()` 或 `asp-antiforgery`
4. **TempData 訊息**: 顯示操作結果
5. **Bootstrap 樣式**: 使用 card, form-control, btn 等

---

## 2. 查詢列表功能

### 2.1 表單查詢

**功能特徵**: 查詢條件 + 結果列表、匯出、分頁、多個操作按鈕

#### 📁 Controller: `FormQueryController.cs`

```csharp
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using MyDashboardApp.Models;
using MyDashboardApp.Services;

namespace MyDashboardApp.Controllers
{
    public class FormQueryController : Controller
    {
        private readonly IFormQueryService _service;

        public FormQueryController(IFormQueryService service)
        {
            _service = service;
        }

        // GET: /FormQuery/Index
        public async Task<IActionResult> Index()
        {
            // 🔴 查詢頁面必須初始化空的 ViewModel
            var vm = await _service.GetQueryAsync(new FormQueryViewModel());
            return View(vm);
        }

        // POST: /FormQuery/Index (執行查詢)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(FormQueryViewModel criteria)
        {
            // 🔴 將查詢條件傳給 Service，取得包含條件+結果的 ViewModel
            var vm = await _service.GetQueryAsync(criteria);
            return View(vm);
        }

        // GET: /FormQuery/Export
        public async Task<IActionResult> Export(FormQueryViewModel criteria)
        {
            // 🔴 匯出功能：返回檔案
            var bytes = await _service.ExportAsync(criteria);
            return File(bytes, "text/csv", $"FormQueryExport_{DateTime.Now:yyyyMMdd}.csv");
        }

        // GET: /FormQuery/Details/{id}
        public async Task<IActionResult> Details(Guid id)
        {
            // 🔴 明細頁面：返回 PartialView
            var item = await _service.GetDetailAsync(id);
            if (item == null) return NotFound();
            return PartialView("_Details", item);
        }

        // POST: /FormQuery/Resubmit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resubmit(Guid id)
        {
            // 🔴 單一項目操作：返回訊息 + Redirect
            var success = await _service.ResubmitAsync(id);
            TempData["Message"] = success ? "重新送出成功" : "重新送出失敗";
            return RedirectToAction(nameof(Index));
        }

        // GET: /FormQuery/Edit/{id}
        public async Task<IActionResult> Edit(Guid id)
        {
            var item = await _service.GetDetailAsync(id);
            if (item == null) return NotFound();
            return View(item);
        }

        // POST: /FormQuery/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, FormQueryResultItem model)
        {
            if (id != model.Id) return BadRequest();
            if (!ModelState.IsValid) return View(model);
            
            var success = await _service.UpdateAsync(model);
            TempData["Message"] = success ? "更新成功" : "更新失敗";
            return RedirectToAction(nameof(Index));
        }
    }
}
```

**🔴 查詢頁面 Controller 模式**:
1. **GET Index**: 返回空查詢條件 + 空結果
2. **POST Index**: 返回查詢條件 + 過濾後的結果
3. **Export**: 返回 File（CSV/Excel）
4. **Details**: 返回 PartialView（用於 Modal）
5. **操作 Actions**: POST → TempData → Redirect

---

#### 📁 Service: `FormQueryService.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MyDashboardApp.Models;

namespace MyDashboardApp.Services
{
    public class FormQueryService : IFormQueryService
    {
        // 🔴 模擬資料（實際專案應使用 DbContext）
        private static readonly List<FormQueryResultItem> _data = new()
        {
            new FormQueryResultItem 
            { 
                Id = Guid.NewGuid(), 
                FormNo = "F001", 
                FormType = "請假", 
                Status = "已核准", 
                CreatedDate = DateTime.Now.AddDays(-10) 
            },
            new FormQueryResultItem 
            { 
                Id = Guid.NewGuid(), 
                FormNo = "F002", 
                FormType = "加班", 
                Status = "待核准", 
                CreatedDate = DateTime.Now.AddDays(-5) 
            }
        };

        public Task<FormQueryViewModel> GetQueryAsync(FormQueryViewModel criteria)
        {
            // 🔴 查詢頁面標準模式：包裝成完整 ViewModel
            var result = new FormQueryViewModel
            {
                // 🔴 查詢條件（原樣返回）
                StartDate = criteria.StartDate,
                EndDate = criteria.EndDate,
                DepartmentCode = criteria.DepartmentCode,
                EmployeeNo = criteria.EmployeeNo,
                FormType = criteria.FormType,
                Status = criteria.Status,
                
                // 🔴 查詢結果（過濾後的資料）
                Results = _data
                    .Where(d =>
                        (!criteria.StartDate.HasValue || d.CreatedDate >= criteria.StartDate) &&
                        (!criteria.EndDate.HasValue || d.CreatedDate <= criteria.EndDate) &&
                        (string.IsNullOrWhiteSpace(criteria.FormType) || d.FormType == criteria.FormType) &&
                        (string.IsNullOrWhiteSpace(criteria.Status) || d.Status == criteria.Status))
                    .ToList(),
                    
                TotalCount = _data.Count
            };
            
            return Task.FromResult(result);
        }

        public Task<byte[]> ExportAsync(FormQueryViewModel criteria)
        {
            // 🔴 匯出功能：產生 CSV
            var csv = "Id,FormNo,FormType,Status,CreatedDate\n" +
                      string.Join("\n", _data.Select(d => 
                          $"{d.Id},{d.FormNo},{d.FormType},{d.Status},{d.CreatedDate:yyyy-MM-dd}"));
            return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(csv));
        }

        public Task<FormQueryResultItem?> GetDetailAsync(Guid id)
        {
            var item = _data.FirstOrDefault(d => d.Id == id);
            return Task.FromResult(item);
        }

        public Task<bool> ResubmitAsync(Guid id)
        {
            var item = _data.FirstOrDefault(d => d.Id == id);
            if (item == null) return Task.FromResult(false);
            
            item.Status = "重新送出";
            return Task.FromResult(true);
        }

        public Task<bool> UpdateAsync(FormQueryResultItem item)
        {
            var existing = _data.FirstOrDefault(d => d.Id == item.Id);
            if (existing == null) return Task.FromResult(false);
            
            // 🔴 更新資料
            existing.FormNo = item.FormNo;
            existing.FormType = item.FormType;
            existing.Status = item.Status;
            
            return Task.FromResult(true);
        }
    }
}
```

**🔴 查詢 Service 模式**:
1. **GetQueryAsync**: 返回完整 ViewModel（條件 + 結果）
2. **過濾邏輯**: 使用 LINQ Where 根據條件過濾
3. **ExportAsync**: 生成檔案位元組陣列
4. **操作方法**: 返回 bool 表示成功/失敗

---

#### 📁 ViewModel: `FormQueryViewModel.cs`

```csharp
using System;
using System.Collections.Generic;

namespace MyDashboardApp.Models
{
    public class FormQueryViewModel
    {
        // 🔴 查詢條件區塊
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? DepartmentCode { get; set; }
        public string? EmployeeNo { get; set; }
        public string? FormType { get; set; }
        public string? Status { get; set; }

        // 🔴 查詢結果區塊
        public List<FormQueryResultItem> Results { get; set; } = new();
        
        // 🔴 分頁資訊
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
        
        // 🔴 計算屬性
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    }
}
```

**🔴 查詢 ViewModel 標準結構**:
1. **查詢條件**: 上半部（對應表單欄位）
2. **查詢結果**: 中間部（List<ResultItem>）
3. **分頁資訊**: 下半部（Page, PageSize, TotalCount）

---

#### 📁 ResultItem: `FormQueryResultItem.cs`

```csharp
using System;

namespace MyDashboardApp.Models
{
    public class FormQueryResultItem
    {
        public Guid Id { get; set; }
        public string FormNo { get; set; } = string.Empty;
        public string FormType { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
    }
}
```

---

#### 📁 View: `Views/FormQuery/Index.cshtml`

```razor
@model MyDashboardApp.Models.FormQueryViewModel
@{
    ViewData["Title"] = "表單查詢";
}

<div class="container-fluid mt-4">
    <h2><i class="fas fa-search"></i> @ViewData["Title"]</h2>

    <!-- 🔴 查詢條件表單 -->
    <div class="card mb-4">
        <div class="card-body">
            <form asp-action="Index" method="post">
                @Html.AntiForgeryToken()
                
                <div class="row g-3">
                    <div class="col-md-3">
                        <label asp-for="StartDate" class="form-label">開始日期</label>
                        <input asp-for="StartDate" type="date" class="form-control" />
                    </div>
                    <div class="col-md-3">
                        <label asp-for="EndDate" class="form-label">結束日期</label>
                        <input asp-for="EndDate" type="date" class="form-control" />
                    </div>
                    <div class="col-md-3">
                        <label asp-for="FormType" class="form-label">表單類型</label>
                        <select asp-for="FormType" class="form-select">
                            <option value="">-- 全部 --</option>
                            <option value="請假">請假</option>
                            <option value="加班">加班</option>
                        </select>
                    </div>
                    <div class="col-md-3">
                        <label asp-for="Status" class="form-label">狀態</label>
                        <select asp-for="Status" class="form-select">
                            <option value="">-- 全部 --</option>
                            <option value="待核准">待核准</option>
                            <option value="已核准">已核准</option>
                            <option value="已退回">已退回</option>
                        </select>
                    </div>
                </div>
                
                <!-- 🔴 操作按鈕 -->
                <div class="mt-3">
                    <button type="submit" class="btn btn-primary">
                        <i class="fas fa-search"></i> 查詢
                    </button>
                    <a asp-action="Export" 
                       asp-route-startDate="@Model.StartDate?.ToString("yyyy-MM-dd")" 
                       asp-route-endDate="@Model.EndDate?.ToString("yyyy-MM-dd")"
                       class="btn btn-success">
                        <i class="fas fa-file-excel"></i> 匯出
                    </a>
                    <button type="reset" class="btn btn-secondary">
                        <i class="fas fa-redo"></i> 清除
                    </button>
                </div>
            </form>
        </div>
    </div>

    <!-- 🔴 查詢結果表格 -->
    @if (Model.Results != null && Model.Results.Any())
    {
        <div class="card">
            <div class="card-body">
                <h5 class="card-title">查詢結果 (共 @Model.TotalCount 筆)</h5>
                
                <div class="table-responsive">
                    <table class="table table-striped table-hover">
                        <thead class="table-dark">
                            <tr>
                                <th>表單編號</th>
                                <th>類型</th>
                                <th>狀態</th>
                                <th>建立日期</th>
                                <th style="width: 300px;">操作</th>
                            </tr>
                        </thead>
                        <tbody>
                        @foreach (var item in Model.Results)
                        {
                            <tr>
                                <td>@item.FormNo</td>
                                <td>@item.FormType</td>
                                <td>
                                    <span class="badge bg-primary">@item.Status</span>
                                </td>
                                <td>@item.CreatedDate.ToString("yyyy-MM-dd")</td>
                                <td>
                                    <!-- 🔴 查看明細（Modal） -->
                                    <button type="button" 
                                            class="btn btn-sm btn-info"
                                            data-bs-toggle="modal"
                                            data-bs-target="#detailModal"
                                            onclick="loadDetail('@item.Id')">
                                        <i class="fas fa-eye"></i> 明細
                                    </button>
                                    
                                    <!-- 🔴 編輯 -->
                                    <a asp-action="Edit" asp-route-id="@item.Id" 
                                       class="btn btn-sm btn-warning">
                                        <i class="fas fa-edit"></i> 編輯
                                    </a>
                                    
                                    <!-- 🔴 重新送出 -->
                                    <form asp-action="Resubmit" asp-route-id="@item.Id" 
                                          method="post" class="d-inline">
                                        @Html.AntiForgeryToken()
                                        <button type="submit" class="btn btn-sm btn-success"
                                                onclick="return confirm('確定重新送出？');">
                                            <i class="fas fa-redo"></i> 重新送出
                                        </button>
                                    </form>
                                </td>
                            </tr>
                        }
                        </tbody>
                    </table>
                </div>
                
                <!-- 🔴 分頁 -->
                <nav aria-label="分頁導航">
                    <ul class="pagination justify-content-center">
                        <li class="page-item @(Model.Page <= 1 ? "disabled" : "")">
                            <a class="page-link" asp-action="Index" asp-route-page="@(Model.Page - 1)">
                                上一頁
                            </a>
                        </li>
                        <li class="page-item active">
                            <span class="page-link">第 @Model.Page 頁</span>
                        </li>
                        <li class="page-item @(Model.Page >= Model.TotalPages ? "disabled" : "")">
                            <a class="page-link" asp-action="Index" asp-route-page="@(Model.Page + 1)">
                                下一頁
                            </a>
                        </li>
                    </ul>
                </nav>
            </div>
        </div>
    }
    else
    {
        <div class="alert alert-info">
            <i class="fas fa-info-circle"></i> 目前沒有符合條件的資料
        </div>
    }
</div>

<!-- 🔴 明細 Modal -->
<div class="modal fade" id="detailModal" tabindex="-1">
    <div class="modal-dialog modal-lg">
        <div class="modal-content">
            <div class="modal-header">
                <h5 class="modal-title">表單明細</h5>
                <button type="button" class="btn-close" data-bs-dismiss="modal"></button>
            </div>
            <div class="modal-body" id="detailContent">
                <!-- 由 Ajax 載入 -->
                <div class="text-center">
                    <div class="spinner-border" role="status">
                        <span class="visually-hidden">載入中...</span>
                    </div>
                </div>
            </div>
        </div>
    </div>
</div>

@section Scripts {
<script>
function loadDetail(id) {
    // 🔴 使用 Ajax 載入 PartialView
    fetch(`/FormQuery/Details/${id}`)
        .then(response => response.text())
        .then(html => {
            document.getElementById('detailContent').innerHTML = html;
        })
        .catch(error => {
            document.getElementById('detailContent').innerHTML = 
                '<div class="alert alert-danger">載入失敗</div>';
        });
}
</script>
}
```

**🔴 查詢頁面 View 必備元素**:
1. **查詢條件區**: 表單 + 查詢/匯出/清除按鈕
2. **結果表格**: 響應式表格 + 操作按鈕
3. **分頁導航**: 上一頁/下一頁
4. **Modal**: 用於顯示明細
5. **Ajax**: 動態載入 PartialView

---

## 3. 總結：功能類型對照表

| 功能類型 | 參考範例 | Controller 模式 | Service 回傳 | View 特徵 | PDF 下載 |
|---------|---------|----------------|-------------|----------|----------|
| **表單輸入** | ElectronicSign | GET初始化 + POST提交 | `Task<bool>` | 單一表單 | ❌ 不需要 |
| **查詢列表** | FormQuery | GET空查詢 + POST過濾 | `Task<ViewModel>` | 條件表單 + 結果表格 | ⚠️ 視需求 |
| **薪資查詢** | SalaryQuery | GET空查詢 + POST過濾 + ExportPdf | `Task<ViewModel>` | 條件表單 + 結果表格 + PDF按鈕 | ✅ **必須** |
| **CRUD** | AnnouncementManager | Index/Create/Edit/Delete | `Task<bool>` 或 `Task<T>` | 列表 + 編輯表單 | ❌ 不需要 |

---

## 🔴 DeveloperAgent 使用檢查清單

生成程式碼前，請確認：

- [ ] 找到對應的功能類型（表單輸入/查詢列表/CRUD）
- [ ] 複製對應的範例程式碼
- [ ] 調整命名空間為專案的 `DefaultNamespace`
- [ ] 調整類別名稱（Controller/Service/ViewModel）
- [ ] 調整屬性名稱（根據功能需求）
- [ ] 確認所有引用的類型都已定義（Enum/ViewModel/ResultItem）
- [ ] View 的 @model 與 Controller 傳入的類型一致
- [ ] Service 回傳類型與 View @model 匹配
- [ ] 所有 Service 都在 Program.cs 註冊

---

**📌 範例使用流程**:

1. **識別功能類型**: "電子簽到" → 表單輸入功能
2. **複製範例程式碼**: ElectronicSign 範例
3. **調整名稱**: ElectronicSign → MyFeature
4. **調整屬性**: ClockInWay → MyProperty
5. **驗證**: 檢查清單全部打勾
6. **生成**: 輸出檔案

這樣能確保生成的程式碼 100% 符合專案規範！
---

## 4. 🚨 薪資查詢 + PDF 下載完整範例 (CRITICAL)

> **重要**: 任何薪資查詢 (SalaryQuery) 功能都必須包含 PDF 下載功能！

### 4.1 必須生成的檔案清單

```
MyDashboardApp/
├── MyDashboardApp.csproj          ← 必須包含 QuestPDF 套件
├── Program.cs                      ← 必須註冊 IPdfService
├── Controllers/
│   └── SalaryQueryController.cs    ← 必須包含 ExportPdf Action
├── Models/
│   └── SalaryQueryViewModel.cs     ← 必須包含 SalaryRecord
├── Services/
│   ├── ISalaryQueryService.cs
│   ├── SalaryQueryService.cs
│   ├── IPdfService.cs              ← 🆕 PDF 服務介面
│   └── PdfService.cs               ← 🆕 PDF 服務實作
└── Views/
    └── SalaryQuery/
        └── Index.cshtml            ← 必須包含「下載 PDF」按鈕
```

### 4.2 .csproj 必須包含 QuestPDF

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <!-- 🔴 PDF 生成套件 - 必須！ -->
    <PackageReference Include="QuestPDF" Version="2024.3.10" />
  </ItemGroup>
</Project>
```

### 4.3 IPdfService.cs (PDF 服務介面)

```csharp
namespace MyDashboardApp.Services
{
    public interface IPdfService
    {
        byte[] GenerateSalaryReportPdf(List<SalaryRecord> records, string? startDate, string? endDate);
    }
}
```

### 4.4 PdfService.cs (PDF 服務實作)

**🚨 嚴重警告：PdfService 中使用的屬性名稱必須與 SalaryRecord 完全一致！**

| SalaryRecord 屬性 | 用途 | PdfService 中的使用方式 |
|------------------|------|------------------------|
| `YearMonth` | 年月 | `record.YearMonth` |
| `GrossPay` | 應領 | `record.GrossPay` |
| `Deductions` | 應扣 | `record.Deductions` |
| `NetPay` | 實領 | `record.NetPay` |

**❌ 絕對禁止使用以下屬性（會導致編譯錯誤）:**
- ❌ `EmployeeId` - 不存在
- ❌ `Amount` - 不存在
- ❌ `Salary` - 不存在
- ❌ `Date` - 不存在

```csharp
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using MyDashboardApp.Models;

namespace MyDashboardApp.Services
{
    public class PdfService : IPdfService
    {
        public PdfService()
        {
            // 🔴 必須設定社群版授權
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public byte[] GenerateSalaryReportPdf(List<SalaryRecord> records, string? startDate, string? endDate)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(30);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    // 標題區
                    page.Header().Element(c => ComposeHeader(c, startDate, endDate));
                    
                    // 內容區
                    page.Content().Element(c => ComposeContent(c, records));
                    
                    // 頁尾 (頁碼)
                    page.Footer().AlignCenter().Text(x =>
                    {
                        x.Span("第 ");
                        x.CurrentPageNumber();
                        x.Span(" 頁，共 ");
                        x.TotalPages();
                        x.Span(" 頁");
                    });
                });
            });

            return document.GeneratePdf();
        }

        private void ComposeHeader(IContainer container, string? startDate, string? endDate)
        {
            container.Column(column =>
            {
                column.Item().AlignCenter().Text("薪資查詢報表").Bold().FontSize(18);
                column.Item().AlignCenter().Text($"查詢期間: {startDate ?? "不限"} ~ {endDate ?? "不限"}").FontSize(10);
                column.Item().AlignRight().Text($"列印日期: {DateTime.Now:yyyy/MM/dd HH:mm}").FontSize(8);
                column.Item().PaddingVertical(10).LineHorizontal(1);
            });
        }

        private void ComposeContent(IContainer container, List<SalaryRecord> records)
        {
            container.Table(table =>
            {
                // 定義欄位
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1);   // 年月
                    columns.RelativeColumn(1);   // 應領
                    columns.RelativeColumn(1);   // 應扣
                    columns.RelativeColumn(1);   // 實領
                });

                // 表頭
                table.Header(header =>
                {
                    header.Cell().Background("#2c3e50").Padding(5).Text("年月").FontColor("#ffffff").Bold();
                    header.Cell().Background("#2c3e50").Padding(5).Text("應領").FontColor("#ffffff").Bold();
                    header.Cell().Background("#2c3e50").Padding(5).Text("應扣").FontColor("#ffffff").Bold();
                    header.Cell().Background("#2c3e50").Padding(5).Text("實領").FontColor("#ffffff").Bold();
                });

                // 資料列
                foreach (var record in records)
                {
                    table.Cell().BorderBottom(1).BorderColor("#dddddd").Padding(5).Text(record.YearMonth);
                    table.Cell().BorderBottom(1).BorderColor("#dddddd").Padding(5).AlignRight().Text($"{record.GrossPay:N0}");
                    table.Cell().BorderBottom(1).BorderColor("#dddddd").Padding(5).AlignRight().Text($"{record.Deductions:N0}");
                    table.Cell().BorderBottom(1).BorderColor("#dddddd").Padding(5).AlignRight().Text($"{record.NetPay:N0}");
                }

                // 合計列
                table.Cell().Background("#f8f9fa").Padding(5).Text("合計").Bold();
                table.Cell().Background("#f8f9fa").Padding(5).AlignRight().Text($"{records.Sum(r => r.GrossPay):N0}").Bold();
                table.Cell().Background("#f8f9fa").Padding(5).AlignRight().Text($"{records.Sum(r => r.Deductions):N0}").Bold();
                table.Cell().Background("#f8f9fa").Padding(5).AlignRight().Text($"{records.Sum(r => r.NetPay):N0}").Bold();
            });
        }
    }
}
```

### 4.5 SalaryQueryViewModel.cs (必須包含 SalaryRecord)

```csharp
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

    // 🔴 PDF 生成必須用到的資料結構
    public class SalaryRecord
    {
        public string YearMonth { get; set; } = string.Empty;
        public decimal GrossPay { get; set; }
        public decimal Deductions { get; set; }
        public decimal NetPay { get; set; }
    }
}
```

### 4.6 SalaryQueryController.cs (必須包含 ExportPdf)

```csharp
using Microsoft.AspNetCore.Mvc;
using MyDashboardApp.Models;
using MyDashboardApp.Services;
using System.Text.Json;

namespace MyDashboardApp.Controllers
{
    public class SalaryQueryController : Controller
    {
        private readonly ISalaryQueryService _salaryService;
        private readonly IPdfService _pdfService;  // 🔴 必須注入

        public SalaryQueryController(ISalaryQueryService salaryService, IPdfService pdfService)
        {
            _salaryService = salaryService;
            _pdfService = pdfService;  // 🔴 必須注入
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View(new SalaryQueryViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> Index(SalaryQueryViewModel model)
        {
            var result = await _salaryService.QuerySalaryAsync(model.EmployeeId, model.StartDate, model.EndDate);
            model.PythonOutput = result.PythonOutput;
            model.Records = result.Records;

            // 🔴 儲存查詢結果供 PDF 下載使用
            TempData["QueryRecords"] = JsonSerializer.Serialize(model.Records);
            TempData["StartDate"] = model.StartDate;
            TempData["EndDate"] = model.EndDate;

            return View(model);
        }

        // 🔴 PDF 下載 Action - 必須！
        [HttpPost]
        public IActionResult ExportPdf()
        {
            var recordsJson = TempData["QueryRecords"] as string;
            var startDate = TempData["StartDate"] as string;
            var endDate = TempData["EndDate"] as string;

            // 保留 TempData 供下次使用
            TempData.Keep("QueryRecords");
            TempData.Keep("StartDate");
            TempData.Keep("EndDate");

            if (string.IsNullOrEmpty(recordsJson))
            {
                TempData["Error"] = "請先執行查詢後再下載 PDF";
                return RedirectToAction("Index");
            }

            var records = JsonSerializer.Deserialize<List<SalaryRecord>>(recordsJson) ?? new();
            var pdfBytes = _pdfService.GenerateSalaryReportPdf(records, startDate, endDate);

            return File(pdfBytes, "application/pdf", $"薪資報表_{DateTime.Now:yyyyMMdd}.pdf");
        }
    }
}
```

### 4.7 Program.cs DI 註冊 (必須)

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// 🔴 服務註冊 - 必須包含 IPdfService
builder.Services.AddScoped<ISalaryQueryService, SalaryQueryService>();
builder.Services.AddScoped<IPdfService, PdfService>();  // 🔴 必須！

var app = builder.Build();
// ... 其他設定
```

### 4.8 View Index.cshtml (必須包含 PDF 按鈕)

```razor
@model MyDashboardApp.Models.SalaryQueryViewModel
@{
    ViewData["Title"] = "薪資查詢";
}

<div class="container mt-4">
    <h2>薪資查詢</h2>
    
    <!-- 查詢表單 -->
    <form method="post" class="card p-3 mb-4">
        <div class="row g-3">
            <div class="col-md-4">
                <label class="form-label">開始日期</label>
                <input type="date" asp-for="StartDate" class="form-control" />
            </div>
            <div class="col-md-4">
                <label class="form-label">結束日期</label>
                <input type="date" asp-for="EndDate" class="form-control" />
            </div>
            <div class="col-md-4 d-flex align-items-end">
                <button type="submit" class="btn btn-primary">查詢</button>
            </div>
        </div>
    </form>

    <!-- 🔴 查詢結果區 + PDF 下載按鈕 -->
    @if (!string.IsNullOrEmpty(Model?.PythonOutput) || Model?.Records?.Any() == true)
    {
        <div class="card">
            <div class="card-header d-flex justify-content-between align-items-center">
                <h5 class="mb-0">查詢結果</h5>
                
                <!-- 🔴 PDF 下載按鈕 - 必須！ -->
                <form method="post" asp-action="ExportPdf" class="d-inline">
                    <button type="submit" class="btn btn-success">
                        <i class="bi bi-file-pdf"></i> 下載 PDF
                    </button>
                </form>
            </div>
            <div class="card-body">
                <table class="table table-striped">
                    <thead>
                        <tr>
                            <th>年月</th>
                            <th class="text-end">應領</th>
                            <th class="text-end">應扣</th>
                            <th class="text-end">實領</th>
                        </tr>
                    </thead>
                    <tbody>
                        @foreach (var record in Model.Records)
                        {
                            <tr>
                                <td>@record.YearMonth</td>
                                <td class="text-end">@record.GrossPay.ToString("N0")</td>
                                <td class="text-end">@record.Deductions.ToString("N0")</td>
                                <td class="text-end">@record.NetPay.ToString("N0")</td>
                            </tr>
                        }
                    </tbody>
                </table>
            </div>
        </div>
    }
</div>
```

### 4.9 檢查清單 (生成前必須確認)

- [ ] ✅ .csproj 包含 `<PackageReference Include="QuestPDF" Version="2024.3.10" />`
- [ ] ✅ Services/IPdfService.cs 已建立
- [ ] ✅ Services/PdfService.cs 已建立，且建構函式設定 `LicenseType.Community`
- [ ] ✅ Program.cs 包含 `builder.Services.AddScoped<IPdfService, PdfService>();`
- [ ] ✅ Controller 注入 IPdfService
- [ ] ✅ Controller 包含 ExportPdf Action
- [ ] ✅ View 包含「下載 PDF」按鈕
- [ ] ✅ ViewModel 包含 SalaryRecord 類別