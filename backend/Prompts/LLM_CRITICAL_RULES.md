# 🔴 LLM 程式碼生成關鍵規則 (CRITICAL RULES)

> **本文件包含所有 AI Agent 在生成程式碼時必須嚴格遵守的規則**
> 
> **適用範圍**: ArchitectAgent, BusinessAnalystAgent, UIDesignerAgent, DeveloperAgent
> 
> **更新日期**: 2025-12-16

---

## 📋 目錄

1. [命名空間規則 (極為重要!)](#1-命名空間規則)
2. [功能名稱精確匹配規則](#2-功能名稱精確匹配規則)
3. [檔案清單強制規則 (規格驅動開發核心)](#3-檔案清單強制規則)
4. [語法正確性規則](#4-語法正確性規則)
5. [執行時期錯誤預防規則](#5-執行時期錯誤預防規則)
6. [Service DI 註冊規則](#6-service-di-註冊規則)
7. [範例程式碼使用規則](#7-範例程式碼使用規則)
8. [UI 設計應用規則](#8-ui-設計應用規則)
9. [完整性檢查清單](#9-完整性檢查清單)
10. [輸出格式規則](#10-輸出格式規則)
11. [📄 PDF 報表生成規則 (查詢功能必要)](#11-pdf-報表生成規則)

---

## 1. 命名空間規則

### 🔴🔴🔴 極為重要 - 100% 導致編譯失敗 🔴🔴🔴

### 🔴 適用階段: ArchitectAgent, DeveloperAgent, UIDesignerAgent

**問題**: 使用錯誤的命名空間會導致所有檔案編譯失敗!

### Rule 1.1: 使用 TaskPlan 中的 DefaultNamespace

**🆕 TaskPlannerAgent (Stage 0) 已決定專案的預設命名空間**:
- 你會在 Prompt 中看到: `預設命名空間: {DefaultNamespace}`
- 例如: `預設命名空間: MyApp`
- 例如: `預設命名空間: ConvertedProject`

**🔴 強制規則**:
```
在生成任何 C# 檔案時:
1. 必須使用 TaskPlan 提供的 DefaultNamespace
2. 絕對不要自己發明命名空間名稱
3. 子命名空間格式:
   - Controllers → {DefaultNamespace}.Controllers
   - Services → {DefaultNamespace}.Services  
   - Models → {DefaultNamespace}.Models
   - ViewModels → {DefaultNamespace}.ViewModels
   - DTOs → {DefaultNamespace}.DTOs
```

### Rule 1.2: _ViewImports.cshtml 的 Using 指令

**❌ 錯誤** (使用不存在的命名空間):
```razor
@using ConvertedProject
@using ConvertedProject.Models
@using ConvertedProject.ViewModels
```

**✅ 正確** (使用 TaskPlan 提供的 DefaultNamespace):
```razor
@using MyApp
@using MyApp.Models
@using MyApp.ViewModels
```

### Rule 1.3: Controller 命名空間範例

**✅ 正確格式**:
```csharp
using Microsoft.AspNetCore.Mvc;
using MyApp.Services;        // ← 使用 DefaultNamespace
using MyApp.ViewModels;      // ← 使用 DefaultNamespace

namespace MyApp.Controllers  // ← 使用 DefaultNamespace.Controllers
{
    public class HomeController : Controller
    {
        // ...
    }
}
```

### Rule 1.4: Service 命名空間範例

**✅ 正確格式**:
```csharp
using MyApp.Models;          // ← 使用 DefaultNamespace

namespace MyApp.Services     // ← 使用 DefaultNamespace.Services
{
    public interface IUserService
    {
        // ...
    }
    
    public class UserService : IUserService
    {
        // ...
    }
}
```

### ⚠️ 命名空間錯誤檢查清單

```
生成程式碼前必須確認:

□ 我已閱讀 Prompt 中的「預設命名空間: XXX」
□ 我將使用 XXX 作為所有檔案的根命名空間
□ Controllers 使用 XXX.Controllers
□ Services 使用 XXX.Services
□ Models 使用 XXX.Models
□ _ViewImports.cshtml 使用 @using XXX
□ 我沒有使用 "ConvertedProject" (除非 DefaultNamespace 就是 ConvertedProject)
```

---

## 1.6. 基礎專案擴展模式 (2025-11-02 新增)

### 🔴🔴🔴 極為重要 - 這是擴展而非新建 🔴🔴🔴

### 🔴 適用階段: 所有 Agent (TaskPlannerAgent, ArchitectAgent, DeveloperAgent, ConfigurationAgent)

**核心概念**: 這不是創建新專案,而是**擴展現有的基礎專案**!

**真實錯誤案例 (2025-11-02)**:
```
❌ 基礎專案:
   - MyDashboardApp (命名空間)
   - Program.cs (已存在,配置完整)
   - Views/_ViewImports.cshtml (已存在,命名空間設定完整)
   - Models/ErrorViewModel.cs (已存在)

❌ LLM 錯誤行為:
   1. 生成了新的 Program.cs (using MyApp.Services) ← 錯誤的命名空間
   2. 生成了新的 _ViewImports.cshtml (IntermediateAnalysisresults...) ← 完全錯誤
   3. 在 Controllers 中使用 MyProject.Controllers ← 應該是 MyDashboardApp.Controllers
   
問題根因: LLM 誤以為要創建新專案,忽略了基礎專案的結構
```

### Rule 1.6.1: 禁止生成基礎專案已存在的檔案

**🔴 絕對禁止生成以下檔案**:

```
❌ 禁止生成清單:

1. Program.cs - 基礎專案已存在且配置完整
2. appsettings.*.json - 基礎專案已存在
3. *.csproj - 基礎專案已存在
4. Views/_ViewImports.cshtml - 基礎專案已存在且命名空間已設定
5. Views/_ViewStart.cshtml - 基礎專案已存在
6. Views/Shared/_Layout.cshtml - 基礎專案已存在
7. Views/Shared/Error.cshtml - 基礎專案已存在
8. Models/ErrorViewModel.cs - 基礎專案已存在
9. wwwroot/css/site.css - 基礎專案已存在
10. wwwroot/js/site.js - 基礎專案已存在
```

#### **🔴 特別警告: Program.cs 路由配置錯誤 (2025-11-02 新增)**

**問題**: 如果不慎生成了 Program.cs,必須確保預設路由正確!

**真實錯誤案例 (2025-11-02)**:
```csharp
❌ 錯誤的 Program.cs:
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
    // ☝️ 指向 Home/Index,但專案沒有 HomeController!

結果: 
- 訪問 http://localhost:5119/ 
- 路由到 Home/Index 
- 找不到 HomeController 
- HTTP 404 錯誤

基礎專案實際情況:
- ✅ 有 DashboardController
- ❌ 沒有 HomeController
- 首頁應該是 Dashboard/Index
```

**✅ 正確的路由配置**:

```csharp
// 方案 A: 從基礎專案讀取正確的預設 Controller
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");
    // ☝️ 正確! 指向實際存在的 DashboardController

// 方案 B: 根據功能清單決定首頁
如果功能清單包含:
- "儀表板功能" → {controller=Dashboard}
- "首頁功能" → {controller=Home}
- "電子簽到功能" (唯一功能) → {controller=ElectronicSign}
```

**🔴 強制檢查清單 (如果生成 Program.cs)**:

```
□ 步驟 1: 確認基礎專案的首頁 Controller
   → 檢查基礎專案 Program.cs 的路由配置
   → 例如: {controller=Dashboard} → 預設是 DashboardController

□ 步驟 2: 確認該 Controller 在轉碼結果中存在
   → 如果預設是 Dashboard,確保生成了 DashboardController.cs
   → 如果預設是 Home,確保生成了 HomeController.cs

□ 步驟 3: 不要使用 ASP.NET Core 範本的預設值
   ❌ 不要盲目使用 {controller=Home} (範本預設值)
   ✅ 使用基礎專案的實際配置

□ 步驟 4: 如果不確定,使用第一個功能作為首頁
   → 功能清單第一個: "電子簽到"
   → 路由配置: {controller=ElectronicSign}
```

**最佳實踐**: 

```
🔴 最安全的做法: 不要生成 Program.cs!

如果 ConfigurationAgent 需要配置路由:
1. 讀取基礎專案的 Program.cs
2. 提取預設路由配置
3. 生成 RouteConfiguration.txt 說明檔案:

檔名: RouteConfiguration.txt
內容:
「基礎專案的預設路由配置為:」
{controller=Dashboard}/{action=Index}/{id?}

「新增功能的路由:」
- /ElectronicSign/Index - 電子簽到首頁
- /ElectronicSign/CheckData - 電子簽到資料查詢
- /Layout/Areas - 版面配置

「無需修改 Program.cs」
```

### Rule 1.6.2: 擴展模式下只生成新功能檔案

**✅ 應該生成的檔案 (新功能相關)**:

```
✅ 功能: 電子簽到

應該生成:
   Controllers/ElectronicSignController.cs
   Services/IElectronicSignService.cs
   Services/ElectronicSignService.cs
   Models/ClockInWayType.cs
   Models/ClockInReasonType.cs
   Models/ElectronicSignViewModel.cs
   Views/ElectronicSign/Index.cshtml
   Views/ElectronicSign/CheckData.cshtml

不應該生成:
   ❌ Program.cs (基礎專案已有)
   ❌ _ViewImports.cshtml (基礎專案已有)
   ❌ _Layout.cshtml (基礎專案已有)
   ❌ ErrorViewModel.cs (基礎專案已有)
```

### Rule 1.6.3: 命名空間必須與基礎專案一致

**🔴 TaskPlannerAgent 責任**:
- 從基礎專案的 `Views/_ViewImports.cshtml` 讀取實際命名空間
- 從基礎專案的 Controller 檔案讀取實際命名空間
- **絕對不要**自行生成或猜測命名空間

**✅ 正確流程**:
```
步驟 1: TaskPlannerAgent 讀取基礎專案
   → 開啟 c:\...\MyDashboardApp\Views\_ViewImports.cshtml
   → 讀到 @using MyDashboardApp
   → 設定 DefaultNamespace = "MyDashboardApp"

步驟 2: 所有後續 Agent 使用 MyDashboardApp
   → ArchitectAgent: namespace MyDashboardApp.Controllers
   → DeveloperAgent: namespace MyDashboardApp.Services
   → UIDesignerAgent: @model MyDashboardApp.Models.XXXViewModel
```

### Rule 1.6.4: Service 註冊規則 (Program.cs 已存在)

**問題**: Program.cs 已存在,如何註冊新的 Service?

**❌ 錯誤做法**:
```csharp
// 生成新的 Program.cs (禁止!)
using MyApp.Services;  // ← 錯誤命名空間

builder.Services.AddScoped<IElectronicSignService, ElectronicSignService>();
```

**✅ 正確做法** (ConfigurationAgent 責任):
```csharp
// 只生成 ServiceRegistration.txt (註冊指引)

檔名: ServiceRegistration.txt
內容:
「請在 Program.cs 中 AddControllersWithViews() 之後新增以下 Service 註冊:」

builder.Services.AddScoped<IElectronicSignService, ElectronicSignService>();
builder.Services.AddScoped<ILayoutService, LayoutService>();

「使用的命名空間:」
using MyDashboardApp.Services;
```

### Rule 1.6.5: 擴展模式檢查清單

**🔴 生成任何檔案前必須確認**:

```
□ 步驟 1: 確認這是「擴展模式」
   → 基礎專案路徑: c:\...\MyDashboardApp
   → 基礎專案已存在 Program.cs, _ViewImports.cshtml 等

□ 步驟 2: 確認命名空間
   → TaskPlan.DefaultNamespace = "MyDashboardApp"
   → 不要使用 MyApp, MyProject, ConvertedProject, IntermediateAnalysisresults 等

□ 步驟 3: 確認不生成基礎檔案
   ✓ 不生成 Program.cs
   ✓ 不生成 _ViewImports.cshtml
   ✓ 不生成 _Layout.cshtml
   ✓ 不生成 ErrorViewModel.cs

□ 步驟 4: 只生成新功能相關檔案
   ✓ 新 Controller: XXXController.cs
   ✓ 新 Service: IXXXService.cs, XXXService.cs
   ✓ 新 Model: XXXViewModel.cs, XXXType.cs
   ✓ 新 View: Views/XXX/*.cshtml

□ 步驟 5: 所有命名空間使用 MyDashboardApp
   ✓ namespace MyDashboardApp.Controllers
   ✓ namespace MyDashboardApp.Services
   ✓ @model MyDashboardApp.Models.XXXViewModel
```

### ⚠️ 真實案例對比

**❌ 錯誤輸出** (2025-11-02 實際發生):
```
生成檔案:
✓ Program.cs (using MyApp.Services) ← 禁止生成!
✓ _ViewImports.cshtml (@using IntermediateAnalysis...) ← 禁止生成!
✓ Controllers/ElectronicSignController.cs (namespace MyProject.Controllers) ← 錯誤命名空間

結果: 20+ 編譯錯誤,完全無法編譯
```

**✅ 正確輸出** (修正後):
```
不生成:
❌ Program.cs (基礎專案已有)
❌ _ViewImports.cshtml (基礎專案已有)

只生成:
✓ Controllers/ElectronicSignController.cs (namespace MyDashboardApp.Controllers)
✓ Services/IElectronicSignService.cs (namespace MyDashboardApp.Services)
✓ Services/ElectronicSignService.cs (namespace MyDashboardApp.Services)
✓ Models/ClockInWayType.cs (namespace MyDashboardApp.Models)
✓ Views/ElectronicSign/Index.cshtml (@model MyDashboardApp.Models.ElectronicSignViewModel)
✓ ServiceRegistration.txt (Service 註冊指引)

結果: 0 編譯錯誤,可直接編譯
```



---

## 1.5. 必要基礎類型生成規則 (2025-11-02 新增)

### 🔴🔴🔴 極為重要 - 避免編譯錯誤 🔴🔴🔴

### 🔴 適用階段: DeveloperAgent

**問題**: 即使功能清單正確，缺少基礎類型仍會導致編譯錯誤！

**真實錯誤案例 (2025-11-02)**:
```
❌ 實際發生的編譯錯誤:
1. CS0246: 找不到類型或命名空間名稱 'ErrorViewModel'
2. CS0246: 找不到類型或命名空間名稱 'ClockInWayType'  
3. CS0246: 找不到類型或命名空間名稱 'ClockInReasonType'
4. CS0246: 找不到類型或命名空間名稱 'MyDashboardApp' (命名空間錯誤)

根因: 這些類型在其他檔案中被引用，但 LLM 忘記生成定義檔案
```

### Rule 1.5.1: ErrorViewModel 強制生成規則

**🔴 無條件必須生成**: 如果基礎專案包含 `Views/Shared/Error.cshtml`，必須生成 `ErrorViewModel`

```csharp
✅ 必須生成 Models/ErrorViewModel.cs:

namespace {DefaultNamespace}.Models
{
    public class ErrorViewModel
    {
        public string? RequestId { get; set; }
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
        public string? ErrorMessage { get; set; } = "發生未預期的錯誤";
        public string? Details { get; set; }
    }
}
```

### Rule 1.5.2: Enum 類型自動檢測生成規則

**🔴 強制規則**: 掃描所有生成的檔案，如果發現使用 Enum 類型，必須定義它們

```
自動檢測模式:
1. 掃描所有 .cs 檔案的內容
2. 尋找以下模式的類型: *Type, *Status, *State, *Kind, *Mode
3. 如果發現使用但未定義，立即生成對應的 Enum

常見 Enum 範例:
- ClockInWayType (簽到方式)
- ClockInReasonType (簽到原因)  
- PaymentStatus (支付狀態)
- OrderState (訂單狀態)
- UserRole (使用者角色)
```

**✅ Enum 定義格式**:

```csharp
// 範例: Models/ClockInWayType.cs
namespace {DefaultNamespace}.Models
{
    /// <summary>
    /// 簽到方式類型
    /// </summary>
    public enum ClockInWayType
    {
        [Display(Name = "正常上班")]
        Normal = 0,
        
        [Display(Name = "加班")]
        Overtime = 1,
        
        [Display(Name = "請假")]
        Leave = 2,
        
        [Display(Name = "出差")]
        BusinessTrip = 3
    }
}

// 範例: Models/ClockInReasonType.cs  
namespace {DefaultNamespace}.Models
{
    /// <summary>
    /// 簽到原因類型
    /// </summary>
    public enum ClockInReasonType
    {
        [Display(Name = "準時")]
        OnTime = 0,
        
        [Display(Name = "遲到")]
        Late = 1,
        
        [Display(Name = "早退")]
        EarlyLeave = 2,
        
        [Display(Name = "病假")]
        Sick = 3,
        
        [Display(Name = "事假")]
        Personal = 4
    }
}
```

### Rule 1.5.3: _ViewImports.cshtml 命名空間修正規則

**🔴 極為重要**: _ViewImports.cshtml 必須使用正確的命名空間

```razor
❌ 錯誤 (常見問題):
@using MyDashboardApp          ← 硬編碼，可能不正確
@using MyDashboardApp.Models

✅ 正確 (動態替換):
@using {DefaultNamespace}       ← 使用 TaskPlan 的實際命名空間
@using {DefaultNamespace}.Models
@using {DefaultNamespace}.ViewModels
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
```

### Rule 1.5.4: 必要類型生成檢查清單

**🔴 生成任何檔案前，必須執行以下檢查**:

```
□ 步驟 1: 檢查基礎專案是否有 Views/Shared/Error.cshtml
  → 如果有，我必須生成 ErrorViewModel.cs

□ 步驟 2: 掃描我要生成的所有檔案內容
  → 尋找所有 Enum 類型使用 (*Type, *Status, *State 等)
  → 列出發現的 Enum: ___________

□ 步驟 3: 為每個發現的 Enum 生成定義檔案
  → 使用 {DefaultNamespace}.Models 命名空間
  → 包含 [Display(Name = "")] 屬性
  → 包含 XML 文檔註解

□ 步驟 4: 檢查 _ViewImports.cshtml 
  → 確保使用 {DefaultNamespace} 而非硬編碼
  → 如果基礎專案已有此檔案，不要重複生成

□ 步驟 5: 確認所有 using 指令的命名空間都會存在
  → 檢查每個 using 指令引用的命名空間
  → 確保對應的資料夾和檔案會被生成
```

### ⚠️ 真實案例警示

**2025-11-02 實際轉換失敗案例**:

```
原始錯誤:
1. ElectronicSignViewModel.cs 使用 ClockInWayType 但未定義
2. _ViewImports.cshtml 引用 MyDashboardApp 但實際命名空間是其他
3. Error.cshtml 使用 ErrorViewModel 但未生成

修正後必須生成:
✅ Models/ClockInWayType.cs
✅ Models/ClockInReasonType.cs  
✅ Models/ErrorViewModel.cs
✅ 修正 _ViewImports.cshtml 命名空間
```

**防止重複發生的強制措施**:
1. DeveloperAgent 在生成前自動檢測依賴類型
2. 自動生成所有必要的基礎類型
3. 驗證所有命名空間引用的正確性
4. 在 ValidateTypeDependencies 中報告遺漏問題

### Rule 1.5.5: 檔案名稱有效性規則 (2025-11-02 新增)

**🔴 超高危險**: 無效的檔案名稱會導致編譯錯誤和檔案系統問題！

**問題**: LLM 可能生成包含特殊字元的無效檔案名稱

**真實錯誤案例 (2025-11-02)**:
```
❌ 實際發生的錯誤:
1. Services/~Service.cs - 波浪號是無效的檔案名稱開頭
2. Controllers/~Controller.cs - 波浪號檔案
3. Views/~/Areas.cshtml - 波浪號資料夾名稱
4. Models/*ViewModel.cs - 星號是無效字元

原因: LLM 將範本變數 {{FeatureName}} 或佔位符誤認為實際檔案名稱
```

#### **禁止的檔案名稱模式**:

```
🔴 絕對禁止生成以下檔案:

❌ 包含波浪號 (~):
   - ~Service.cs
   - ~Controller.cs  
   - I~Service.cs
   - Views/~/Areas.cshtml

❌ 包含星號 (*):
   - *Service.cs
   - *Controller.cs
   - Models/*ViewModel.cs

❌ 包含問號 (?):
   - ?Service.cs

❌ 包含其他特殊字元:
   - <Service>.cs, >Service.cs
   - Service|.cs
   - Service:.cs
   - Service".cs

❌ 包含範本語法:
   - {{Feature}}Controller.cs
   - {FeatureName}Service.cs
   - [Feature]Model.cs
```

#### **✅ 正確的檔案名稱規則**:

```
1. 只使用字母、數字、底線、連字號
2. 必須以字母開頭 (不能以數字或特殊字元開頭)
3. 使用 PascalCase 命名 (每個單字首字母大寫)
4. 檔案名稱必須與類別名稱完全一致

✅ 正確範例:
   - ElectronicSignService.cs
   - AttendanceController.cs
   - UserViewModel.cs
   - IPaymentService.cs
   - ClockInWayType.cs

❌ 錯誤範例:
   - ~Service.cs (波浪號)
   - 1Service.cs (數字開頭)
   - service.cs (小寫開頭)
   - My-Service.cs (連字號在中間，應該用 MyService.cs)
```

#### **檔案名稱生成檢查清單**:

```
🔴 生成每個檔案前必須檢查:

□ 步驟 1: 確認功能名稱已明確
   例如: "電子簽到" → ElectronicSign

□ 步驟 2: 根據功能名稱生成檔案名稱
   ✓ Controller: ElectronicSignController.cs
   ✓ Service: ElectronicSignService.cs
   ✓ ServiceInterface: IElectronicSignService.cs
   ✓ Model: ElectronicSignViewModel.cs

□ 步驟 3: 檢查檔案名稱不包含:
   ✓ 波浪號 (~)
   ✓ 星號 (*)
   ✓ 問號 (?)
   ✓ 範本語法 ({{...}}, {...}, [...])
   ✓ 特殊字元 (<, >, |, :, ")

□ 步驟 4: 確認檔案名稱符合:
   ✓ 以字母開頭
   ✓ 使用 PascalCase
   ✓ 與類別名稱完全一致
   ✓ 包含正確的副檔名 (.cs, .cshtml)
```

#### **處理範本和佔位符**:

```
如果看到範本或佔位符，必須替換為實際名稱:

❌ 錯誤 (保留範本):
   Path: Controllers/{{Feature}}Controller.cs
   Path: Services/~Service.cs
   Path: Models/*ViewModel.cs

✅ 正確 (替換為實際名稱):
   Path: Controllers/ElectronicSignController.cs
   Path: Services/ElectronicSignService.cs
   Path: Models/ElectronicSignViewModel.cs
```

### Rule 1.5.6: 命名空間格式驗證規則 (2025-11-02 新增)

**🔴 超高危險**: 命名空間格式錯誤會導致編譯失敗！

**問題**: 命名空間大小寫不一致或格式錯誤

**真實錯誤案例 (2025-11-02)**:
```
❌ 錯誤的命名空間格式:
1. IntermediateAnalysisresults945a14e9e5d549b2a65a97e63ee37ff4
   應該是: intermediate_AnalysisResults_945a14e9e5d549b2a65a97e63ee37ff4

2. MyDashBoardApp  
   應該是: MyDashboardApp (Board 是一個單字)

3. my_dashboard_app
   應該是: MyDashboardApp (C# 使用 PascalCase)
```

#### **命名空間格式規則**:

```
✅ 正確格式:
1. 使用 PascalCase (每個單字首字母大寫)
2. 保留原始字串中的底線 (_) 和連字號
3. 不要改變大小寫模式
4. 完全使用 TaskPlan.DefaultNamespace

✅ 正確範例:
   - MyDashboardApp
   - intermediate_AnalysisResults_945a14e9e5d549b2a65a97e63ee37ff4
   - ConvertedProject_2024
   - Enterprise_HR_System

❌ 錯誤範例:
   - mydashboardapp (全小寫)
   - MYDASHBOARDAPP (全大寫)
   - IntermediateAnalysisresults... (遺失底線和大小寫)
   - my-dashboard-app (使用連字號而非 PascalCase)
```

#### **命名空間檢查清單**:

```
🔴 使用命名空間前必須確認:

□ 步驟 1: 從 Prompt 中複製 DefaultNamespace
   例如: "預設命名空間: intermediate_AnalysisResults_945a..."

□ 步驟 2: 完全按照原樣使用，不做任何修改
   ✓ 保留所有底線 (_)
   ✓ 保留大小寫
   ✓ 保留數字

□ 步驟 3: 檢查所有檔案使用相同的命名空間
   ✓ Controllers: {DefaultNamespace}.Controllers
   ✓ Services: {DefaultNamespace}.Services
   ✓ Models: {DefaultNamespace}.Models

□ 步驟 4: 避免常見錯誤
   ❌ 不要移除底線
   ❌ 不要改變大小寫
   ❌ 不要簡化或縮短
   ❌ 不要自己發明新的命名空間
```

### Rule 1.5.7: 禁止引用不存在的命名空間 (2025-11-02 新增)

**🔴 超高危險**: 引用不存在的命名空間會導致編譯錯誤！

**問題**: 在 using 指令中引用從未定義的命名空間

**真實錯誤案例 (2025-11-02)**:
```
❌ 錯誤:
@using IntermediateAnalysisresults945a14e9e5d549b2a65a97e63ee37ff4.Extensions

問題: 
1. Extensions 命名空間從未被定義
2. 沒有任何檔案在 Extensions/ 資料夾中
3. 導致 CS0234 錯誤
```

#### **命名空間引用規則**:

```
🔴 只能引用以下命名空間:

✅ 允許引用:
1. {DefaultNamespace} (根命名空間)
2. {DefaultNamespace}.Controllers
3. {DefaultNamespace}.Services
4. {DefaultNamespace}.Models
5. {DefaultNamespace}.ViewModels (如果有 ViewModels 資料夾)
6. Microsoft.AspNetCore.*
7. System.*
8. 第三方套件 (NuGet)

❌ 禁止引用:
1. {DefaultNamespace}.Extensions (除非你真的創建了這個資料夾和檔案)
2. {DefaultNamespace}.Utilities (除非你真的創建了)
3. {DefaultNamespace}.Helpers (除非你真的創建了)
4. 任何你沒有實際創建檔案的命名空間
```

#### **檢查清單**:

```
🔴 添加 using 指令前必須確認:

□ 步驟 1: 我要引用的命名空間對應的資料夾存在嗎?
   例如: using XXX.Extensions → 必須有 Extensions/ 資料夾

□ 步驟 2: 該資料夾中有檔案嗎?
   例如: Extensions/ 資料夾中至少有一個 .cs 檔案

□ 步驟 3: 如果是功能相關的命名空間
   ✓ 只使用 Models, Controllers, Services, ViewModels
   ✓ 不要創建 Extensions, Utilities, Helpers 等

□ 步驟 4: 如果真的需要擴充方法或工具類
   → 放在 Models 或 Services 命名空間中
   → 不要創建新的命名空間
```

#### **Razor View 中的 @using 指令特別規則**:

```
🔴 Razor View (.cshtml) 中的 @using 指令更加危險:

❌ 常見錯誤:
@using MyDashboardApp.Extensions
@model MyDashboardApp.Models.ElectronicSignViewModel

<dd>@Model.ClockInWay.GetDisplayName()</dd>  <!-- GetDisplayName() 不存在! -->

問題:
1. Extensions 命名空間不存在 → CS0234 錯誤
2. GetDisplayName() 方法未定義 → 執行時期錯誤
3. 即使通過編譯,執行時也會失敗

✅ 正確做法 - Enum 顯示方式:

方案 A: 直接顯示 Enum 值 (最簡單)
@model MyDashboardApp.Models.ElectronicSignViewModel

<dd>@Model.ClockInWay</dd>  <!-- 顯示: Normal, Overtime 等 -->

方案 B: 使用 Display 屬性 (需要創建 Extension)
1. 創建 Extensions/EnumExtensions.cs:
   namespace MyDashboardApp.Extensions
   {
       public static class EnumExtensions
       {
           public static string GetDisplayName(this Enum value)
           {
               var field = value.GetType().GetField(value.ToString());
               var attribute = field?.GetCustomAttribute<DisplayAttribute>();
               return attribute?.Name ?? value.ToString();
           }
       }
   }

2. View 中使用:
   @using MyDashboardApp.Extensions
   <dd>@Model.ClockInWay.GetDisplayName()</dd>  <!-- 顯示: "正常上班" -->

方案 C: 使用字典映射 (不需要 Extension)
@{
    var wayNames = new Dictionary<ClockInWayType, string>
    {
        { ClockInWayType.Normal, "正常上班" },
        { ClockInWayType.Overtime, "加班" },
        { ClockInWayType.Leave, "請假" },
        { ClockInWayType.BusinessTrip, "出差" }
    };
}
<dd>@wayNames[Model.ClockInWay]</dd>
```

#### **Razor View @using 檢查清單**:

```
🔴 在 Razor View 中添加 @using 前必須確認:

□ 步驟 1: 這個命名空間在專案中真的存在嗎?
   → 檢查是否有對應的資料夾
   → 檢查資料夾中是否有 .cs 檔案

□ 步驟 2: 如果是為了擴充方法
   → 確認擴充方法類別已經生成
   → 確認方法簽名正確
   → 確認所有依賴的命名空間都引用了

□ 步驟 3: 如果看到 Model.XXX.GetDisplayName()
   ✓ 優先考慮直接顯示 Enum 值
   ✓ 或使用字典映射
   ✓ 避免創建 Extensions 命名空間 (除非專案規模很大)

□ 步驟 4: Razor View 中只使用以下 @using
   ✓ @using {DefaultNamespace}.Models
   ✓ @using {DefaultNamespace}.ViewModels
   ✓ @using Microsoft.AspNetCore.Mvc.TagHelpers
   ❌ 不要使用 Extensions, Utilities, Helpers 等
```

#### **真實錯誤案例與修正**:

```
❌ 2025-11-02 實際錯誤:

// Views/ElectronicSign/CheckData.cshtml
@using MyDashboardApp.Extensions  // ← CS0234: Extensions 不存在
@model MyDashboardApp.Models.ElectronicSignViewModel

<dd>@Model.ClockInWay.GetDisplayName()</dd>

✅ 修正方案 (簡單):
@model MyDashboardApp.Models.ElectronicSignViewModel

<dd>@Model.ClockInWay</dd>  <!-- 直接顯示 Enum 值 -->

✅ 修正方案 (完整,如果需要中文顯示):
1. 創建 Extensions/EnumExtensions.cs
2. View 中保留 @using MyDashboardApp.Extensions
3. 確保 GetDisplayName() 方法存在
```

### Rule 1.5.8: 類型命名一致性規則 (2025-11-02 新增)

**🔴 超高危險**: 類型命名不一致會導致編譯錯誤！

**問題**: Service 中使用的 ViewModel 名稱與實際定義的不一致

**真實錯誤案例 (2025-11-02)**:
```
❌ 錯誤案例:

// Services/ILayoutService.cs
public interface ILayoutService
{
    LayoutInfoViewModel GetLayoutInfo();  // ← 使用 LayoutInfoViewModel
}

// Services/LayoutService.cs
public class LayoutService : ILayoutService
{
    public LayoutInfoViewModel GetLayoutInfo()  // ← 使用 LayoutInfoViewModel
    {
        return new LayoutInfoViewModel { ... };
    }
}

// Models/LayoutViewModel.cs (實際生成的)
public class LayoutViewModel  // ← 但定義的是 LayoutViewModel
{
    public string Title { get; set; }
}

結果: CS0246 錯誤 - 找不到類型 'LayoutInfoViewModel'
```

#### **命名一致性規則**:

```
🔴 所有相關檔案必須使用完全相同的類型名稱:

✅ 正確做法 - 命名一致:

方案 A: 都使用 LayoutViewModel
├─ Services/ILayoutService.cs
│  └─ LayoutViewModel GetLayoutInfo();
├─ Services/LayoutService.cs
│  └─ public LayoutViewModel GetLayoutInfo() { ... }
└─ Models/LayoutViewModel.cs
   └─ public class LayoutViewModel { ... }

方案 B: 都使用 LayoutInfoViewModel
├─ Services/ILayoutService.cs
│  └─ LayoutInfoViewModel GetLayoutInfo();
├─ Services/LayoutService.cs
│  └─ public LayoutInfoViewModel GetLayoutInfo() { ... }
└─ Models/LayoutInfoViewModel.cs
   └─ public class LayoutInfoViewModel { ... }
```

#### **常見命名不一致錯誤**:

```
❌ 錯誤模式 1: 功能名稱不一致

Service 使用: ElectronicSignViewModel
Model 定義: SignInViewModel
→ 錯誤! 名稱不匹配

❌ 錯誤模式 2: 後綴不一致

Service 使用: LayoutInfoViewModel
Model 定義: LayoutViewModel
→ 錯誤! Info 後綴遺失

❌ 錯誤模式 3: 前綴不一致

Service 使用: UserInfoModel
Model 定義: UserInfoViewModel
→ 錯誤! ViewModel 後綴遺失
```

#### **命名一致性檢查清單**:

```
🔴 生成任何 Service 或 Model 前必須確認:

□ 步驟 1: 確定功能的核心名稱
   例如: "版面配置" → Layout
   例如: "電子簽到" → ElectronicSign

□ 步驟 2: 確定 ViewModel 的完整名稱
   ✓ 使用功能名稱 + ViewModel
   ✓ 例如: LayoutViewModel (不要 LayoutInfoViewModel)
   ✓ 例如: ElectronicSignViewModel (不要 SignInViewModel)

□ 步驟 3: 所有檔案使用相同的名稱
   ✓ Interface: LayoutViewModel GetLayoutInfo();
   ✓ Implementation: public LayoutViewModel GetLayoutInfo()
   ✓ Model 定義: public class LayoutViewModel
   ✓ Controller: var model = _service.GetLayoutInfo(); // 返回 LayoutViewModel
   ✓ View: @model MyDashboardApp.Models.LayoutViewModel

□ 步驟 4: 交叉檢查所有引用
   → 搜尋專案中所有 LayoutViewModel 的使用
   → 確保沒有拼寫錯誤或變體
```

#### **建議的命名規範**:

```
✅ ViewModel 命名規範:

1. 功能相關 ViewModel: {FeatureName}ViewModel
   - ElectronicSignViewModel (電子簽到)
   - UserProfileViewModel (使用者資料)
   - OrderListViewModel (訂單列表)

2. 頁面相關 ViewModel: {PageName}ViewModel
   - DashboardViewModel (儀表板首頁)
   - LoginViewModel (登入頁)
   - ErrorViewModel (錯誤頁)

3. 資料相關 ViewModel: {DataName}ViewModel
   - LayoutViewModel (版面資料)
   - NavigationViewModel (導航資料)
   - StatisticsViewModel (統計資料)

❌ 避免的命名模式:

1. 過於具體的名稱: LayoutInfoViewModel → 使用 LayoutViewModel
2. 縮寫名稱: ElecSignVM → 使用 ElectronicSignViewModel
3. 混合風格: LayoutInfo_ViewModel → 使用 LayoutViewModel
4. 冗長名稱: LayoutPageInformationViewModel → 使用 LayoutViewModel
```

#### **真實案例對比**:

```
❌ 錯誤:
Services/ILayoutService.cs: LayoutInfoViewModel GetLayoutInfo();
Models/LayoutViewModel.cs: public class LayoutViewModel { ... }
→ 編譯錯誤: CS0246 找不到 LayoutInfoViewModel

✅ 正確修正 A (推薦):
Services/ILayoutService.cs: LayoutViewModel GetLayoutInfo();
Services/LayoutService.cs: public LayoutViewModel GetLayoutInfo()
Models/LayoutViewModel.cs: public class LayoutViewModel { ... }
→ 編譯成功

✅ 正確修正 B (如果需要 Info 後綴):
Services/ILayoutService.cs: LayoutInfoViewModel GetLayoutInfo();
Services/LayoutService.cs: public LayoutInfoViewModel GetLayoutInfo()
Models/LayoutInfoViewModel.cs: public class LayoutInfoViewModel { ... }
→ 編譯成功
```

#### **自動化檢查建議**:

```
DeveloperAgent 在生成後應執行:

1. 掃描所有 .cs 檔案,提取使用的類型名稱
2. 檢查每個類型是否有對應的定義檔案
3. 檢查類型名稱拼寫是否完全一致
4. 報告任何命名不一致的問題

範例日誌:
✅ ElectronicSignViewModel - 已定義且引用一致
✅ ClockInWayType - 已定義且引用一致
❌ LayoutInfoViewModel - 被引用但未定義
   → 建議: 將 LayoutViewModel 改名為 LayoutInfoViewModel
   → 或將 Service 中的 LayoutInfoViewModel 改為 LayoutViewModel
```

### Rule 1.5.9: 禁止發明不存在的類型名稱 (2025-11-02 新增)

**🔴 超高危險**: 使用不存在的類型會導致編譯錯誤!

**問題**: LLM 自動假設某些類型存在,但實際上沒有定義

**真實錯誤案例 (2025-11-02)**:
```
❌ 錯誤案例 1: 發明 DashboardViewModel

// Views/Dashboard/Index.cshtml
@model MyDashboardApp.Models.DashboardViewModel  // ← 使用了不存在的類型

// Models/ 資料夾
- ElectronicSignViewModel.cs ✓
- LayoutViewModel.cs ✓
- ErrorViewModel.cs ✓
- DashboardViewModel.cs ❌ 不存在!

結果: CS0234 錯誤 - 找不到類型 'DashboardViewModel'

❌ 錯誤案例 2: 發明 LayoutInfo

// Services/ILayoutService.cs
public interface ILayoutService
{
    LayoutInfo GetLayoutInfo();  // ← 使用了不存在的類型
}

// Models/ 資料夾
- LayoutViewModel.cs ✓ (定義了 LayoutViewModel)
- LayoutInfo.cs ❌ 不存在!

結果: CS0246 錯誤 - 找不到類型 'LayoutInfo'

❌ 錯誤案例 3: 發明 ElectronicSignPageViewModel

// Views/ElectronicSign/Index.cshtml
@model MyDashboardApp.Models.ElectronicSignPageViewModel  // ← 發明了新名稱

// Models/ 資料夾
- ElectronicSignViewModel.cs ✓
- ElectronicSignPageViewModel.cs ❌ 不存在!

結果: CS0234 錯誤 - 找不到類型 'ElectronicSignPageViewModel'
```

#### **禁止的類型發明模式**:

```
🔴 絕對禁止以下行為:

❌ 模式 1: 根據頁面名稱發明 ViewModel
   Dashboard 頁面 → 自動假設有 DashboardViewModel
   → 錯誤! 必須先定義才能使用

❌ 模式 2: 根據方法名稱發明回傳型別
   GetLayoutInfo() → 自動假設回傳 LayoutInfo
   → 錯誤! 應該使用已定義的 LayoutViewModel

❌ 模式 3: 為了區分用途添加後綴
   ElectronicSignViewModel → 發明 ElectronicSignPageViewModel
   → 錯誤! 一個功能只用一個 ViewModel

❌ 模式 4: 簡化類型名稱
   LayoutViewModel → 簡化為 LayoutInfo
   → 錯誤! 必須使用完整定義的類型名稱

❌ 模式 5: 自己發明中介類型
   ElectronicSignViewModel → 發明 ElectronicSignDto, ElectronicSignModel
   → 錯誤! 沒有要求就不要發明
```

#### **✅ 正確做法 - 先定義後使用**:

```
正確流程:

步驟 1: 確定需要的類型
   - 功能: 儀表板
   - 需要: DashboardViewModel

步驟 2: 生成類型定義
   → 創建 Models/DashboardViewModel.cs
   
   namespace MyDashboardApp.Models
   {
       public class DashboardViewModel
       {
           public string WelcomeMessage { get; set; } = string.Empty;
           public List<StatisticItem> Statistics { get; set; } = new();
           public List<FeatureCardItem> Features { get; set; } = new();
       }
   }

步驟 3: 在其他檔案中使用
   ✓ Controller: return View(new DashboardViewModel());
   ✓ View: @model MyDashboardApp.Models.DashboardViewModel

步驟 4: 確認一致性
   ✓ 所有地方都使用 DashboardViewModel
   ✓ 沒有人使用 Dashboard, DashboardView, DashboardPage 等變體
```

#### **類型定義與使用檢查清單**:

```
🔴 生成任何檔案前必須確認:

□ 步驟 1: 列出我要生成的所有檔案
   例如:
   - Controllers/DashboardController.cs
   - Views/Dashboard/Index.cshtml
   - Models/DashboardViewModel.cs

□ 步驟 2: 列出每個檔案會使用的類型
   DashboardController.cs:
   - 使用: DashboardViewModel
   
   Dashboard/Index.cshtml:
   - 使用: @model DashboardViewModel

□ 步驟 3: 確認每個使用的類型都有定義檔案
   ✓ DashboardViewModel → Models/DashboardViewModel.cs (會生成)
   ✓ ElectronicSignViewModel → Models/ElectronicSignViewModel.cs (會生成)
   ✓ LayoutViewModel → Models/LayoutViewModel.cs (會生成)

□ 步驟 4: 不要發明任何類型
   ❌ 不要假設某個類型已存在
   ❌ 不要簡化類型名稱 (LayoutInfo → LayoutViewModel)
   ❌ 不要添加後綴 (ViewModel → PageViewModel)
   ❌ 不要為了方便發明新類型

□ 步驟 5: Service 方法回傳型別必須明確定義
   ✓ LayoutViewModel GetLayoutInfo() → Models/LayoutViewModel.cs
   ❌ LayoutInfo GetLayoutInfo() → LayoutInfo 不存在!
```

#### **Service 介面特別規則**:

```
🔴 Service 回傳型別必須使用已定義的 ViewModel:

❌ 錯誤 - 發明回傳型別:
public interface ILayoutService
{
    LayoutInfo GetLayoutInfo();  // ← LayoutInfo 不存在!
}

✅ 正確 - 使用已定義的 ViewModel:
public interface ILayoutService
{
    LayoutViewModel GetLayoutInfo();  // ← 使用 Models/LayoutViewModel.cs
}

✅ 如果真的需要不同的回傳型別:
1. 先定義新類型:
   Models/LayoutInfo.cs:
   namespace MyDashboardApp.Models
   {
       public class LayoutInfo
       {
           public string Title { get; set; } = string.Empty;
           public string Description { get; set; } = string.Empty;
       }
   }

2. 然後再使用:
   Services/ILayoutService.cs:
   public interface ILayoutService
   {
       LayoutInfo GetLayoutInfo();  // ✓ 現在可以使用了
   }
```

#### **View 模型特別規則**:

```
🔴 View 的 @model 指令必須使用已定義的 ViewModel:

❌ 錯誤 - 發明 ViewModel:
@model MyDashboardApp.Models.DashboardViewModel  
// ← 但 Models/DashboardViewModel.cs 不存在!

✅ 正確 - 確保 ViewModel 已定義:
1. 檢查 Models 資料夾:
   - DashboardViewModel.cs ✓ 存在

2. 然後使用:
   @model MyDashboardApp.Models.DashboardViewModel  // ✓ 可以使用

❌ 錯誤 - 添加後綴:
@model MyDashboardApp.Models.ElectronicSignPageViewModel
// ← 發明了 PageViewModel,但只定義了 ElectronicSignViewModel

✅ 正確 - 使用實際定義的名稱:
@model MyDashboardApp.Models.ElectronicSignViewModel
// ← 使用實際存在的 ViewModel
```

#### **🔴🔴🔴 超級重要: View 與 Controller 的 Model 同步規則 (2025-11-02 新增)**

**問題**: View 要求 ViewModel,但 Controller 沒有傳遞!

**真實錯誤案例 (2025-11-02 Round 8)**:
```csharp
❌ 致命錯誤 - Controller 和 View 不同步:

// Controllers/DashboardController.cs
public class DashboardController : Controller
{
    public IActionResult Index()
    {
        return View();  // ← 沒有傳遞 Model
    }
}

// Views/Dashboard/Index.cshtml
@model MyDashboardApp.Models.DashboardViewModel  // ← 要求 Model!

// Models/ 資料夾
❌ DashboardViewModel.cs 不存在!

結果: CS0234 錯誤 - 找不到 DashboardViewModel
```

**🔴 強制規則 - Controller 和 View 必須同步**:

```
規則 1: Controller 不傳 Model → View 不能要求 Model

❌ 錯誤:
// Controller
return View();  // 沒傳 Model

// View
@model XXXViewModel  // 卻要求 Model

✅ 正確方案 A - 都不用 Model:
// Controller
return View();

// View
@{
    ViewData["Title"] = "Dashboard";
}
<h1>歡迎使用系統</h1>

✅ 正確方案 B - 都使用 Model:
// Controller
var model = new DashboardViewModel();
return View(model);

// View
@model MyDashboardApp.Models.DashboardViewModel
<h1>@Model.WelcomeMessage</h1>

// Models/DashboardViewModel.cs (必須存在!)
public class DashboardViewModel
{
    public string WelcomeMessage { get; set; } = "歡迎使用系統";
}
```

**規則 2: 如果功能簡單,不要強制使用 ViewModel**:

```
❌ 錯誤 - 簡單頁面也強制用 Model:

// Dashboard 只顯示功能卡片,沒有動態資料
@model MyDashboardApp.Models.DashboardViewModel  // 不需要!

✅ 正確 - 簡單頁面不用 Model:

@{
    ViewData["Title"] = "Dashboard";
}

<div class="container mt-4">
    <h1 class="mb-4"><i class="bi bi-speedometer2"></i> 系統儀表板</h1>
    
    <!-- 功能卡片 (靜態內容) -->
    <div class="row">
        <div class="col-md-4 mb-3">
            <div class="card h-100 shadow-sm">
                <div class="card-body text-center">
                    <i class="bi bi-clock fa-3x text-primary mb-3"></i>
                    <h5 class="card-title">電子簽到</h5>
                    <a asp-controller="ElectronicSign" asp-action="Index" class="btn btn-primary">
                        進入功能
                    </a>
                </div>
            </div>
        </div>
    </div>
</div>

// Controller 也簡化
public IActionResult Index()
{
    return View();  // ✓ 不傳 Model
}

// 不需要生成 DashboardViewModel.cs!
```

**規則 3: 只有需要動態資料時才使用 ViewModel**:

```
✅ 需要 ViewModel 的情況:

1. 表單輸入 (Create/Edit):
   @model ElectronicSignViewModel
   <form asp-action="Create" method="post">
       <input asp-for="EmployeeName" />
   </form>

2. 資料列表 (Index):
   @model List<ElectronicSignViewModel>
   @foreach (var item in Model) { ... }

3. 詳細資料 (Details):
   @model ElectronicSignViewModel
   <dl>
       <dt>員工姓名</dt>
       <dd>@Model.EmployeeName</dd>
   </dl>

4. 統計資料 (Dashboard with data):
   @model DashboardViewModel
   <p>今日簽到: @Model.TodayCount 人</p>

❌ 不需要 ViewModel 的情況:

1. 純靜態內容頁面 (Dashboard with static cards)
2. 簡單的歡迎頁面
3. 只有連結和按鈕的導航頁面
4. 錯誤頁面 (除非顯示錯誤詳情)
```

**🔴 Controller 和 View 生成檢查清單**:

```
生成 Controller 和 View 前必須確認:

□ 步驟 1: 這個頁面需要動態資料嗎?
   ✓ 是 → 使用 ViewModel
   ✓ 否 → 不使用 ViewModel

□ 步驟 2: 如果使用 ViewModel
   ✓ 生成 Models/XXXViewModel.cs
   ✓ Controller 中: return View(new XXXViewModel());
   ✓ View 中: @model XXXViewModel

□ 步驟 3: 如果不使用 ViewModel
   ✓ 不生成 Models/XXXViewModel.cs
   ✓ Controller 中: return View();
   ✓ View 中: 不要寫 @model 指令

□ 步驟 4: 確認同步
   ✓ Controller 傳 Model → View 有 @model
   ✓ Controller 不傳 Model → View 沒有 @model

□ 步驟 5: Dashboard 特別規則
   ✓ 如果只顯示功能卡片 → 不用 ViewModel
   ✓ 如果顯示統計資料 → 需要 ViewModel
```

#### **真實錯誤案例與修正**:

```
❌ 2025-11-02 實際錯誤:

1. Views/Dashboard/Index.cshtml:
   @model MyDashboardApp.Models.DashboardViewModel
   → 但 Models/DashboardViewModel.cs 不存在

2. Services/ILayoutService.cs:
   LayoutInfo GetLayoutInfo();
   → 但 Models/LayoutInfo.cs 不存在
   → 應該使用 LayoutViewModel

3. Views/ElectronicSign/Index.cshtml:
   @model MyDashboardApp.Models.ElectronicSignPageViewModel
   → 但 Models/ElectronicSignPageViewModel.cs 不存在
   → 應該使用 ElectronicSignViewModel

✅ 正確修正:

1. 生成 Models/DashboardViewModel.cs:
   public class DashboardViewModel { ... }

2. 修正 ILayoutService.cs:
   LayoutViewModel GetLayoutInfo();  // 使用已存在的 LayoutViewModel

3. 修正 ElectronicSign/Index.cshtml:
   @model MyDashboardApp.Models.ElectronicSignViewModel
```

#### **防止發明類型的強制措施**:

```
DeveloperAgent 在生成前必須執行:

1. 掃描所有要生成的檔案
2. 提取所有使用的類型名稱
3. 檢查每個類型是否在生成清單中
4. 如果不在清單中,報告錯誤並停止

範例日誌:
📋 要生成的檔案:
   - Controllers/DashboardController.cs
   - Views/Dashboard/Index.cshtml
   - Models/DashboardViewModel.cs

🔍 使用的類型:
   - DashboardViewModel (在 Controller 和 View 中使用)
   - ElectronicSignViewModel (在 View 中使用)
   - LayoutInfo (在 Service 中使用)

✅ 檢查結果:
   ✓ DashboardViewModel → Models/DashboardViewModel.cs (在生成清單中)
   ✓ ElectronicSignViewModel → Models/ElectronicSignViewModel.cs (在生成清單中)
   ❌ LayoutInfo → 不在生成清單中!
   
⚠️ 錯誤: LayoutInfo 被使用但未定義
   → 選項 1: 添加 Models/LayoutInfo.cs 到生成清單
   → 選項 2: 將 LayoutInfo 改為 LayoutViewModel
```

### Rule 1.5.10: 禁止在 Program.cs 中定義業務類別 (2025-11-05 新增)

**🔴🔴🔴 極高危險**: 在 Program.cs 中定義業務類別會導致 CS0101 重複定義錯誤!

**真實錯誤案例 (2025-11-05)**:
```
使用者報告:
「我自己找到問題並修改了 問題出在:
在 Program.cs 的最下面又宣告了一次 IElectronicSignService 與 ElectronicSignService，
而專案裡同時還有 Services\IElectronicSignService.cs、Services\ElectronicSignService.cs 兩個檔案
——結果同一個命名空間 MyDashboardApp.Services 裡出現 重複型別，因此噴出 CS0101。

修正方式（建議）:
把 Program.cs 裡的整段 namespace MyDashboardApp.Services { ... } 移除，
只保留註冊服務的程式碼。型別定義維持在 Services 資料夾的兩個檔案即可。」
```

**問題根因**: LLM 為了「確保命名空間可被解析」或「確保編譯通過」,在 Program.cs 底部重複定義了 Service 類別

**問題**: LLM 為了「確保命名空間可被解析」,在 Program.cs 底部定義 Service/Model 類別,但同時也在獨立檔案中定義了相同的類別!

**真實錯誤案例 (2025-11-02 Round 9)**:
```csharp
❌ 致命錯誤 - 重複定義:

// Program.cs (第 47-77 行)
var app = builder.Build();
app.Run();

// ❌ 錯誤: 在 Program.cs 中定義業務類別!
namespace MyDashboardApp.Services
{
    public interface IElectronicSignService
    {
        // 依需求加入方法簽章...
    }

    public class ElectronicSignService : IElectronicSignService
    {
        // 實作範例...
    }

    public interface ILayoutService { ... }
    public class LayoutService : ILayoutService { ... }
}

// Services/IElectronicSignService.cs
using System.Collections.Generic;
using MyDashboardApp.Models;

namespace MyDashboardApp.Services
{
    public interface IElectronicSignService  // ❌ CS0101 - 重複定義!
    {
        List<ClockInWayType> GetClockInWays();
        List<ClockInReasonType> GetClockInReasons();
        void SubmitSign(ElectronicSignViewModel model);
    }
}

// Services/ElectronicSignService.cs
namespace MyDashboardApp.Services
{
    public class ElectronicSignService : IElectronicSignService  // ❌ CS0101 - 重複定義!
    {
        // 完整實作...
    }
}

編譯結果:
❌ CS0101: 命名空間 'MyDashboardApp.Services' 已包含 'IElectronicSignService' 的定義
❌ CS0101: 命名空間 'MyDashboardApp.Services' 已包含 'ElectronicSignService' 的定義
❌ CS0101: 命名空間 'MyDashboardApp.Services' 已包含 'ILayoutService' 的定義
❌ CS0101: 命名空間 'MyDashboardApp.Services' 已包含 'LayoutService' 的定義
```

#### **禁止的 Program.cs 內容模式**:

```
🔴 絕對禁止在 Program.cs 中定義以下類型:

❌ 模式 1: 定義 Service 類別
namespace MyDashboardApp.Services
{
    public interface IXXXService { ... }
    public class XXXService : IXXXService { ... }
}

❌ 模式 2: 定義 Model/ViewModel
namespace MyDashboardApp.Models
{
    public class XXXViewModel { ... }
    public class XXXModel { ... }
}

❌ 模式 3: 定義 Controller
namespace MyDashboardApp.Controllers
{
    public class XXXController : Controller { ... }
}

❌ 模式 4: 任何業務邏輯類別
// 包括但不限於:
- Service 類別
- Repository 類別
- Helper 類別
- ViewModel 類別
- DTO 類別
- Enum 類別 (應該在 Models 資料夾)
```

#### **✅ Program.cs 的正確內容**:

```csharp
✅ Program.cs 應該只包含:

1. Using 指令:
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using MyDashboardApp.Services;  // ✓ 引用 Services 命名空間

2. WebApplicationBuilder 設定:
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

3. DI 容器註冊:
builder.Services.AddScoped<IElectronicSignService, ElectronicSignService>();
builder.Services.AddScoped<ILayoutService, LayoutService>();

4. Middleware 管線設定:
var app = builder.Build();
app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();
app.MapControllerRoute(...);
app.Run();

❌ 不應該包含:
- namespace 區塊 (除非是 partial Program 類別)
- interface/class 定義
- enum 定義
- 任何業務邏輯
```

#### **正確的檔案組織方式**:

```
✅ 正確做法 - 業務類別放在獨立檔案:

專案結構:
MyDashboardApp/
├── Program.cs              ← 只包含啟動設定和 DI 註冊
├── Controllers/
│   ├── DashboardController.cs
│   ├── ElectronicSignController.cs
│   └── LayoutController.cs
├── Services/
│   ├── IElectronicSignService.cs    ← Service 介面定義
│   ├── ElectronicSignService.cs     ← Service 實作
│   ├── ILayoutService.cs
│   └── LayoutService.cs
├── Models/
│   ├── ElectronicSignViewModel.cs   ← ViewModel 定義
│   ├── LayoutViewModel.cs
│   ├── ClockInWayType.cs            ← Enum 定義
│   └── ClockInReasonType.cs
└── Views/
    └── ...

每個類別都在自己的檔案中!
```

#### **為什麼不能在 Program.cs 中定義類別?**

```
原因 1: 重複定義錯誤
- Program.cs 中定義了 ElectronicSignService
- Services/ElectronicSignService.cs 也定義了 ElectronicSignService
- 編譯器: CS0101 錯誤 - 同一個命名空間中有兩個相同名稱的類別!

原因 2: 違反單一職責原則
- Program.cs 應該只負責應用程式啟動
- 業務邏輯應該在各自的檔案中
- 混在一起會導致維護困難

原因 3: 可讀性和可維護性
- 開發者期望在 Services 資料夾找到 Service 類別
- 如果類別藏在 Program.cs 中,會造成困惑
- 違反 ASP.NET Core 的慣例

原因 4: IntelliSense 和重構問題
- IDE 可能無法正確解析類別位置
- 重構工具可能無法正確處理
- 可能導致更多工具鏈問題
```

#### **🔴 檢查清單 - 生成 Program.cs 前必須確認**:

```
□ 步驟 1: 我是否在生成 Program.cs?
   → 如果是,檢查以下項目

□ 步驟 2: Program.cs 中是否包含 namespace 區塊?
   ✓ 沒有 → 正確
   ❌ 有 → 刪除!業務類別應該在獨立檔案

□ 步驟 3: Program.cs 中是否定義了 interface 或 class?
   ✓ 沒有 → 正確
   ❌ 有 → 刪除!移到對應的資料夾
     → Service → Services/XXXService.cs
     → Model → Models/XXXModel.cs
     → Controller → Controllers/XXXController.cs

□ 步驟 4: Program.cs 是否只包含啟動設定?
   ✓ 只有 using, builder, app 設定 → 正確
   ❌ 包含業務邏輯 → 錯誤!

□ 步驟 5: 所有業務類別是否都在獨立檔案?
   ✓ 每個類別都有自己的 .cs 檔案 → 正確
   ❌ 有類別藏在 Program.cs 中 → 錯誤!
```

#### **錯誤模式識別**:

```
🚨 如果你看到以下註解,表示 LLM 正在犯錯:

❌ 危險信號 1:
// 以下為缺少的服務介面與實作,放在同一檔案內以確保
// MyDashboardApp.Services 命名空間可被正確解析。
→ 這是錯誤的!不要把服務放在 Program.cs!

❌ 危險信號 2:
// 若專案中已有實作,請移除此區塊或改為使用實際的實作檔案。
→ 不應該有這種「臨時性」的類別定義!

❌ 危險信號 3:
namespace MyDashboardApp.Services
{
    public interface IXXXService { /* ... */ }
}
→ Program.cs 中出現 namespace 區塊 = 錯誤!

✅ 正確的做法:
- 在 Services/ 資料夾創建獨立的 .cs 檔案
- Program.cs 只用 using 引用命名空間
- 在 Program.cs 的 DI 註冊區使用這些類別
```

#### **自動修正建議**:

```
如果 LLM 已經在 Program.cs 中定義了業務類別:

步驟 1: 識別所有在 Program.cs 中定義的類別
   例如:
   - IElectronicSignService
   - ElectronicSignService
   - ILayoutService
   - LayoutService

步驟 2: 為每個類別創建獨立檔案
   Services/IElectronicSignService.cs:
   namespace MyDashboardApp.Services
   {
       public interface IElectronicSignService { ... }
   }

步驟 3: 從 Program.cs 刪除這些定義
   刪除整個 namespace 區塊

步驟 4: 確保 Program.cs 有正確的 using
   using MyDashboardApp.Services;

步驟 5: 驗證編譯成功
   dotnet build → 應該 0 錯誤
```

### Rule 1.5.11: Enum ViewModel 類型匹配與表單回應規則 (2025-11-03 Round 10 新增)

**🔴🔴🔴 極高危險**: Enum 類型不匹配會導致執行時期驗證錯誤和 JSON 回應顯示問題!

**問題 1**: ViewModel 使用 `int?` 接收 Enum 值,但 SelectList 傳遞的是 Enum 名稱字串

**真實錯誤案例 (2025-11-03 Round 10)**:
```csharp
❌ 錯誤案例 - 類型不匹配:

// Models/ElectronicSignViewModel.cs
public class ElectronicSignViewModel
{
    [Required]
    public int? ClockInWay { get; set; }        // ❌ 使用 int?
    
    [Required]
    public int? ClockInReason { get; set; }     // ❌ 使用 int?
    
    public SelectList? ClockInWays { get; set; }
    public SelectList? ClockInReasons { get; set; }
}

// Controllers/ElectronicSignController.cs
var model = new ElectronicSignViewModel
{
    ClockInWays = new SelectList(_signService.GetClockInWays()),
    ClockInReasons = new SelectList(_signService.GetClockInReasons())
};

// Service 返回 List<ClockInWayType> (Enum list)
// SelectList 沒有指定 valueField,預設使用 Enum.ToString()
// 結果: HTML 的 <option value="Normal">...</option>

// 當 POST 時:
// Form 傳遞: ClockInWay = "Normal" (字串)
// ViewModel 期望: int? (整數)
// Model Binding 失敗: "The value 'Normal' is not valid for 簽到方式"
```

**問題 2**: Controller 返回 `Json()` 但前端沒有 AJAX 處理

```csharp
❌ 錯誤案例 - JSON 直接顯示:

// Controllers/ElectronicSignController.cs
[HttpPost]
public IActionResult CheckData(ElectronicSignViewModel model)
{
    var description = $"簽到方式: {model.ClockInWay}...";
    return Json(new { status = "success", message = description });
    // ❌ 返回 JSON,但 Form 是傳統提交,不是 AJAX
}

// Views/ElectronicSign/Index.cshtml
<form asp-action="CheckData" method="post">
    <!-- 傳統表單提交,不是 AJAX -->
</form>

// 結果:
// 瀏覽器直接顯示 JSON 字串:
// {"status":"success","message":"簽到方式: 正常上班，原因: 準時..."}
// 而不是友善的成功訊息
```

#### **✅ 解決方案 1: ViewModel 使用 Enum 類型**

```csharp
✅ 正確做法 - 直接使用 Enum:

// Models/ElectronicSignViewModel.cs
public class ElectronicSignViewModel
{
    [Required]
    [Display(Name = "簽到方式")]
    public ClockInWayType? ClockInWay { get; set; }     // ✓ 使用 Enum 類型
    
    [Required]
    [Display(Name = "簽到原因")]
    public ClockInReasonType? ClockInReason { get; set; } // ✓ 使用 Enum 類型
    
    [Required]
    [Display(Name = "簽到時間")]
    public DateTime SignDateTime { get; set; } = DateTime.Now;
    
    [Display(Name = "備註")]
    public string? Remarks { get; set; }
    
    // 下拉選單
    public SelectList? ClockInWays { get; set; }
    public SelectList? ClockInReasons { get; set; }
}

// ASP.NET Core 的 Model Binding 會自動處理:
// 1. HTML: <option value="Normal">正常上班</option>
// 2. POST: ClockInWay = "Normal" (字串)
// 3. Binding: 自動轉換為 ClockInWayType.Normal (Enum)
// 4. 成功! ✓
```

#### **✅ 解決方案 2: 使用 TempData 和 RedirectToAction**

```csharp
✅ 正確做法 - 傳統表單重導向:

// Controllers/ElectronicSignController.cs
[HttpPost]
[ValidateAntiForgeryToken]
public IActionResult CheckData(ElectronicSignViewModel model)
{
    if (!ModelState.IsValid)
    {
        // 驗證失敗,重新載入下拉選單
        model.ClockInWays = new SelectList(_signService.GetClockInWays());
        model.ClockInReasons = new SelectList(_signService.GetClockInReasons());
        return View("Index", model);
    }
    
    // 儲存資料
    _signService.SubmitSign(model);
    
    // 產生成功訊息
    var description = $"簽到方式: {_signService.GetClockInWayName(model.ClockInWay!.Value)}，" +
                      $"原因: {_signService.GetClockInReasonName(model.ClockInReason!.Value)}，" +
                      $"時間: {model.SignDateTime:yyyy/MM/dd HH:mm}，" +
                      $"備註: {model.Remarks ?? "無"}";
    
    // ✓ 使用 TempData 傳遞訊息
    TempData["SuccessMessage"] = $"簽到成功! {description}";
    
    // ✓ 重導向到 Index
    return RedirectToAction("Index");
}

// GET: /ElectronicSign/Index
public IActionResult Index()
{
    var model = new ElectronicSignViewModel
    {
        ClockInWays = new SelectList(_signService.GetClockInWays()),
        ClockInReasons = new SelectList(_signService.GetClockInReasons())
    };
    return View(model);
}
```

#### **✅ 解決方案 3: View 顯示 TempData 訊息**

```razor
✅ 正確做法 - Bootstrap Alert 顯示:

@model MyDashboardApp.Models.ElectronicSignViewModel

@{
    ViewData["Title"] = "電子簽到";
}

<!-- ✓ 顯示成功訊息 -->
@if (TempData["SuccessMessage"] != null)
{
    <div class="alert alert-success alert-dismissible fade show" role="alert">
        <i class="bi bi-check-circle-fill"></i> @TempData["SuccessMessage"]
        <button type="button" class="btn-close" data-bs-dismiss="alert"></button>
    </div>
}

<h2 class="mb-4"><i class="bi bi-clock"></i> 電子簽到</h2>

<form asp-action="CheckData" method="post" class="row g-3">
    @Html.AntiForgeryToken()
    
    <!-- 表單欄位... -->
    
    <div class="col-12">
        <button type="submit" class="btn btn-primary">
            <i class="bi bi-check-circle"></i> 送出簽到
        </button>
    </div>
</form>
```

#### **✅ 解決方案 4: Service 必須實作完整方法**

```csharp
✅ 正確做法 - Service 完整實作:

// Services/IElectronicSignService.cs
public interface IElectronicSignService
{
    List<ClockInWayType> GetClockInWays();
    List<ClockInReasonType> GetClockInReasons();
    string GetClockInWayName(ClockInWayType way);
    string GetClockInReasonName(ClockInReasonType reason);
    void SubmitSign(ElectronicSignViewModel model);  // ✓ 必須定義
}

// Services/ElectronicSignService.cs
public class ElectronicSignService : IElectronicSignService
{
    // 儲存記錄
    private static readonly List<ElectronicSignViewModel> _records = new();
    
    public List<ClockInWayType> GetClockInWays()
    {
        return new List<ClockInWayType>
        {
            ClockInWayType.Normal,
            ClockInWayType.Overtime,
            ClockInWayType.Leave,
            ClockInWayType.BusinessTrip
        };
    }
    
    public List<ClockInReasonType> GetClockInReasons()
    {
        return new List<ClockInReasonType>
        {
            ClockInReasonType.OnTime,
            ClockInReasonType.Late,
            ClockInReasonType.EarlyLeave,
            ClockInReasonType.Sick,
            ClockInReasonType.Personal
        };
    }
    
    public string GetClockInWayName(ClockInWayType way)
    {
        return way switch
        {
            ClockInWayType.Normal => "正常上班",
            ClockInWayType.Overtime => "加班",
            ClockInWayType.Leave => "請假",
            ClockInWayType.BusinessTrip => "出差",
            _ => "未知"
        };
    }
    
    public string GetClockInReasonName(ClockInReasonType reason)
    {
        return reason switch
        {
            ClockInReasonType.OnTime => "準時",
            ClockInReasonType.Late => "遲到",
            ClockInReasonType.EarlyLeave => "早退",
            ClockInReasonType.Sick => "病假",
            ClockInReasonType.Personal => "事假",
            _ => "未知"
        };
    }
    
    // ✓ 實作 SubmitSign
    public void SubmitSign(ElectronicSignViewModel model)
    {
        var record = new ElectronicSignViewModel
        {
            ClockInWay = model.ClockInWay,
            ClockInReason = model.ClockInReason,
            SignDateTime = model.SignDateTime,
            Remarks = model.Remarks
        };
        _records.Add(record);
    }
}
```

#### **🔴 Enum ViewModel 檢查清單**:

```
生成包含 Enum 的 ViewModel 前必須確認:

□ 步驟 1: 確認 Enum 已定義
   ✓ Models/ClockInWayType.cs 存在
   ✓ Models/ClockInReasonType.cs 存在

□ 步驟 2: ViewModel 使用 Enum 類型
   ✓ public ClockInWayType? ClockInWay { get; set; }
   ❌ 不要用 public int? ClockInWay { get; set; }

□ 步驟 3: Controller 中訪問 Enum 值
   ✓ model.ClockInWay!.Value (如果是 nullable)
   ✓ model.ClockInWay (如果不是 nullable)
   ❌ 不要用 (ClockInWayType)model.ClockInWay (如果已經是 Enum 類型)

□ 步驟 4: Service 提供完整方法
   ✓ GetClockInWays() 返回 List<ClockInWayType>
   ✓ GetClockInWayName(ClockInWayType) 返回顯示名稱
   ✓ SubmitSign(model) 儲存資料
```

#### **🔴 表單回應處理檢查清單**:

```
生成表單 Controller 和 View 前必須確認:

□ 步驟 1: 確認表單提交方式
   → 傳統表單提交 (非 AJAX)
   → 使用 asp-action 和 method="post"

□ 步驟 2: Controller POST 處理
   ✓ 驗證失敗 → return View("Index", model)
   ✓ 驗證成功 → 儲存資料 → TempData → RedirectToAction
   ❌ 不要返回 Json() (會直接顯示 JSON 字串)

□ 步驟 3: View 顯示訊息
   ✓ 檢查 TempData["SuccessMessage"]
   ✓ 使用 Bootstrap Alert 顯示
   ✓ 包含關閉按鈕 (btn-close)

□ 步驟 4: PRG 模式 (Post-Redirect-Get)
   ✓ POST 處理後重導向到 GET
   ✓ 避免重複提交問題
   ✓ 使用 TempData 傳遞跨請求訊息
```

#### **禁止的錯誤模式**:

```
🔴 絕對禁止以下模式:

❌ 模式 1: ViewModel 用 int 接收 Enum
   public int? ClockInWay { get; set; }
   → 錯誤! 應該用 ClockInWayType?

❌ 模式 2: 傳統表單返回 Json
   [HttpPost]
   public IActionResult Submit(Model model)
   {
       return Json(new { success = true });  // ← 錯誤!
   }
   → 錯誤! 應該用 RedirectToAction

❌ 模式 3: POST 後直接返回 View (不重導向)
   [HttpPost]
   public IActionResult Submit(Model model)
   {
       ViewBag.Message = "成功";
       return View("Index", model);  // ← 錯誤! 會導致重複提交
   }
   → 錯誤! 應該用 TempData + RedirectToAction

❌ 模式 4: Service 缺少必要方法
   public interface IService
   {
       List<EnumType> GetEnums();
       // ❌ 缺少 GetEnumName(EnumType)
       // ❌ 缺少 SubmitData(Model)
   }
   → 錯誤! 必須提供完整的方法
```

#### **✅ 正確的完整流程**:

```
步驟 1: 定義 Enum
   Models/ClockInWayType.cs:
   public enum ClockInWayType { Normal = 0, Overtime = 1, ... }

步驟 2: ViewModel 使用 Enum 類型
   public ClockInWayType? ClockInWay { get; set; }

步驟 3: Service 提供完整方法
   List<ClockInWayType> GetClockInWays();
   string GetClockInWayName(ClockInWayType way);
   void SubmitSign(ElectronicSignViewModel model);

步驟 4: Controller GET 載入資料
   var model = new ElectronicSignViewModel
   {
       ClockInWays = new SelectList(_service.GetClockInWays())
   };
   return View(model);

步驟 5: Controller POST 處理
   if (!ModelState.IsValid)
       return View("Index", model);  // 驗證失敗
   
   _service.SubmitSign(model);
   TempData["SuccessMessage"] = "成功!";
   return RedirectToAction("Index");  // PRG 模式

步驟 6: View 顯示訊息
   @if (TempData["SuccessMessage"] != null)
   {
       <div class="alert alert-success">...</div>
   }
```

#### **真實錯誤與修正對比**:

```
❌ 2025-11-03 實際錯誤:

1. ViewModel 類型錯誤:
   public int? ClockInWay { get; set; }
   → Model Binding 失敗: "The value 'Normal' is not valid"

2. JSON 回應顯示:
   return Json(new { status = "success", message = "..." });
   → 瀏覽器直接顯示 JSON 字串

3. Service 缺少方法:
   interface 沒有定義 SubmitSign(model)
   → 編譯錯誤: CS1061 找不到 'SubmitSign'

✅ 正確修正:

1. ViewModel 改用 Enum:
   public ClockInWayType? ClockInWay { get; set; }
   → Model Binding 成功 ✓

2. 改用 TempData + Redirect:
   TempData["SuccessMessage"] = "成功!";
   return RedirectToAction("Index");
   → 顯示友善的 Bootstrap Alert ✓

3. Service 添加方法:
   void SubmitSign(ElectronicSignViewModel model);
   → 編譯成功,功能正常 ✓
```

#### **最終效果驗證**:

```
✅ 驗證步驟:

1. 編譯成功 (0 錯誤)
   dotnet build
   → 成功 ✓

2. 表單提交成功
   選擇簽到方式 → 選擇原因 → 送出
   → Model Binding 成功 ✓

3. 顯示成功訊息
   重導向回 Index 頁面
   → 顯示綠色 Alert: "簽到成功! 簽到方式: 正常上班，..." ✓

4. 無重複提交問題
   重新整理頁面不會重複提交表單
   → PRG 模式正常運作 ✓
```

---

### Rule 1.5.12: Service 回傳類型與 View Model 完全匹配規則 (2025-11-03 Round 11 新增)

**🔴🔴🔴 極高危險 - 類型不匹配導致執行時期錯誤 🔴🔴🔴**

**問題**: Service 回傳 `object` 或錯誤類型,但 View 期望具體的 ViewModel,導致執行時期 `InvalidOperationException`

**真實錯誤案例 (2025-11-03 Round 11)**:
```csharp
❌ 致命錯誤 - Service 和 View 類型不匹配:

// Services/ISalaryQueryService.cs
public interface ISalaryQueryService
{
    object GetSalaryData(string? beginDate, string? endDate);  // ❌ 回傳 object
}

// Services/SalaryQueryService.cs
public class SalaryQueryService : ISalaryQueryService
{
    public object GetSalaryData(string? beginDate, string? endDate)
    {
        return new object();  // ❌ 回傳空的 object
    }
}

// Controllers/SalaryQueryController.cs
public class SalaryQueryController : Controller
{
    public IActionResult Index(string? beginDate, string? endDate)
    {
        var model = _service.GetSalaryData(beginDate, endDate);
        return View(model);  // ❌ 傳遞 object 給 View
    }
}

// Views/SalaryQuery/Index.cshtml
@model List<MyDashboardApp.Models.SalaryQueryViewModel>  // ✓ 期望 List<ViewModel>

執行時期錯誤:
System.InvalidOperationException: The model item passed into the ViewDataDictionary 
is of type 'System.Object', but this ViewDataDictionary instance requires a model 
item of type 'System.Collections.Generic.List`1[MyDashboardApp.Models.SalaryQueryViewModel]'.
```

#### **禁止的 Service 回傳類型模式**:

```
🔴 絕對禁止以下 Service 回傳類型:

❌ 模式 1: 回傳 object (最常見錯誤)
public interface IXXXService
{
    object GetData();  // ❌ 禁止!
}

❌ 模式 2: 回傳 object 並 new object()
public class XXXService : IXXXService
{
    public object GetData()
    {
        return new object();  // ❌ 禁止!
    }
}

❌ 模式 3: TODO 註解但回傳 object
public object GetSalaryData(string? beginDate, string? endDate)
{
    // TODO: 依 beginDate / endDate 取得資料
    return new object();  // ❌ 即使有 TODO 也禁止!
}

❌ 模式 4: 回傳類型與 View Model 不匹配
// Service 回傳單一物件
public SalaryQueryViewModel GetSalaryData() { ... }

// View 期望集合
@model List<SalaryQueryViewModel>  // ❌ 類型不匹配!
```

#### **✅ 正確的 Service 回傳類型規則**:

```
規則: Service 回傳類型必須與 View @model 完全匹配

步驟 1: 確定 View 的 @model 類型
// Views/SalaryQuery/Index.cshtml
@model List<MyDashboardApp.Models.SalaryQueryViewModel>

步驟 2: Service 必須回傳相同類型
// Services/ISalaryQueryService.cs
public interface ISalaryQueryService
{
    List<SalaryQueryViewModel> GetSalaryData(string? beginDate, string? endDate);
}

// Services/SalaryQueryService.cs
public class SalaryQueryService : ISalaryQueryService
{
    public List<SalaryQueryViewModel> GetSalaryData(string? beginDate, string? endDate)
    {
        // TODO: 實際從資料庫取得資料
        return new List<SalaryQueryViewModel>();  // ✓ 至少回傳空集合
    }
}

步驟 3: Controller 透明傳遞
public IActionResult Index(string? beginDate, string? endDate)
{
    var model = _service.GetSalaryData(beginDate, endDate);
    return View(model);  // ✓ 類型匹配
}
```

#### **🔴 Service 回傳類型檢查清單**:

```
生成任何 Service 前必須確認:

□ 步驟 1: 找到對應的 View 檔案
   例如: Views/SalaryQuery/Index.cshtml

□ 步驟 2: 檢查 View 的 @model 指令
   例如: @model List<SalaryQueryViewModel>

□ 步驟 3: Service 介面使用相同類型
   ✓ Interface: List<SalaryQueryViewModel> GetSalaryData();
   ❌ Interface: object GetSalaryData();

□ 步驟 4: Service 實作回傳相同類型
   ✓ return new List<SalaryQueryViewModel>();
   ❌ return new object();

□ 步驟 5: 確認類型完全匹配
   ✓ Service 回傳 List<T> → View 使用 @model List<T>
   ✓ Service 回傳 T → View 使用 @model T
   ❌ Service 回傳 object → View 使用任何其他類型
```

---

### Rule 1.5.13: Service DI 註冊完整性規則 (2025-11-03 Round 11 新增)

**🔴🔴🔴 極高危險 - Service 未註冊導致執行時期錯誤 🔴🔴🔴**

**問題**: Service 介面和實作都已定義,但忘記在 `Program.cs` 註冊,導致 DI 容器無法解析

**真實錯誤案例 (2025-11-03 Round 11)**:
```csharp
❌ 致命錯誤 - Service 未註冊:

// Services/ISalaryQueryListService.cs (✓ 已定義)
public interface ISalaryQueryListService
{
    SalaryQueryListViewModel GetSalaryDetails(string employeeNo);
}

// Services/SalaryQueryListService.cs (✓ 已實作)
public class SalaryQueryListService : ISalaryQueryListService
{
    public SalaryQueryListViewModel GetSalaryDetails(string employeeNo) { ... }
}

// Program.cs (❌ 忘記註冊!)
builder.Services.AddScoped<ISalaryQueryService, SalaryQueryService>();  // ✓ 有
// ❌ 缺少: ISalaryQueryListService 註冊!

執行時期錯誤:
System.InvalidOperationException: Unable to resolve service for type 
'MyDashboardApp.Services.ISalaryQueryListService' while attempting to activate 
'MyDashboardApp.Controllers.SalaryQueryListController'.
```

#### **✅ 正確的 Service 註冊流程**:

```
// Program.cs (強制必須!)
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using MyDashboardApp.Services;  // ✓ 引用命名空間

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

// ✓ 註冊所有 Service
builder.Services.AddScoped<ISalaryQueryService, SalaryQueryService>();
builder.Services.AddScoped<ISalaryQueryListService, SalaryQueryListService>();  // ✓ 必須有!

var app = builder.Build();
app.Run();
```

#### **Service 註冊檢查清單**:

```
🔴 ConfigurationAgent 生成 Program.cs 時必須確認:

□ 步驟 1: 列出所有 Service 介面
   檢查 Services/ 資料夾中的所有 I*Service.cs 檔案

□ 步驟 2: 為每個介面找到實作類別
   ISalaryQueryService → SalaryQueryService
   ISalaryQueryListService → SalaryQueryListService

□ 步驟 3: 在 Program.cs 中註冊每一個
   builder.Services.AddScoped<ISalaryQueryService, SalaryQueryService>();
   builder.Services.AddScoped<ISalaryQueryListService, SalaryQueryListService>();

□ 步驟 4: 確認數量匹配
   Services 資料夾中的介面數量 = Program.cs 中的註冊數量
```

---

### Rule 1.5.14: View 資料夾結構完整性規則 (2025-11-03 Round 11 新增)

**🔴🔴🔴 極高危險 - View 檔案缺失導致 404 錯誤 🔴🔴🔴**

**問題**: Controller 已定義且註冊,但對應的 View 資料夾或檔案缺失

**真實錯誤案例 (2025-11-03 Round 11)**:
```csharp
❌ 致命錯誤 - View 檔案缺失:

// Controllers/SalaryQueryListController.cs (✓ 已存在)
public class SalaryQueryListController : Controller
{
    public IActionResult Index(string employeeNo)
    {
        return View(model);  // ← 嘗試回傳 View
    }
}

// Views/ 資料夾結構
Views/
├── Dashboard/
├── SalaryQuery/
└── Shared/

❌ 缺少: Views/SalaryQueryList/ 資料夾!
❌ 缺少: Views/SalaryQueryList/Index.cshtml!

執行時期錯誤:
System.InvalidOperationException: The view 'Index' was not found. 
The following locations were searched:
/Views/SalaryQueryList/Index.cshtml
/Views/Shared/Index.cshtml
```

#### **✅ 正確的 View 結構生成流程**:

```
規則: 每個 Controller 必須有對應的 View 資料夾

1. DashboardController → Views/Dashboard/
2. SalaryQueryController → Views/SalaryQuery/
3. SalaryQueryListController → Views/SalaryQueryList/  // ✓ 完整名稱!
4. ElectronicSignController → Views/ElectronicSign/

❌ 常見錯誤:
- SalaryQueryListController → Views/SalaryQuery/  // ❌ 少了 List!
```

#### **Controller 與 View 對應檢查清單**:

```
🔴 UIDesignerAgent 生成 View 前必須確認:

□ 步驟 1: 列出所有 Controller
   - DashboardController
   - SalaryQueryController
   - SalaryQueryListController

□ 步驟 2: 為每個 Controller 創建 View 資料夾
   Views/Dashboard/
   Views/SalaryQuery/
   Views/SalaryQueryList/  // ✓ 完整名稱

□ 步驟 3: 為每個 Action 創建 View 檔案
   SalaryQueryListController:
   - Index() → Views/SalaryQueryList/Index.cshtml
   - Details() → Views/SalaryQueryList/Details.cshtml

□ 步驟 4: 確認資料夾名稱拼寫正確
   ✓ 完全匹配 Controller 名稱 (移除 Controller 後綴)
```

---

## 2. 功能名稱精確匹配規則

### 🔴 適用階段: ArchitectAgent, DeveloperAgent

### 🔴🔴🔴 極為重要 - 絕對不可自己發明功能 🔴🔴🔴

**問題**: LLM 經常會參考範例程式碼或自己發明功能,導致生成不需要的程式碼!

### Rule 2.0: 只能使用功能清單中的功能

**🔴 強制規則**:
```
在生成任何 Controller/Service/Model 前:

1. 檢查功能清單: 這個功能是否在 Architecture.Features 中?
2. 如果沒有 → 絕對不要生成
3. 不要參考範例程式碼的功能 (範例只是格式參考!)
4. 不要自己添加「通用功能」或「管理功能」

範例場景:
- 功能清單只有「電子簽到功能」
  ✅ 生成: AttendanceController, AttendanceService, Attendance.cs
  ❌ 禁止: AdminController, PaymentService, CartController (清單沒有!)

- 功能清單有「電子簽到」和「薪資查詢」
  ✅ 生成: AttendanceController, SalaryController
  ❌ 禁止: DashboardController (清單沒有!)
```

### ❌ 常見錯誤 - 自己發明功能

**真實案例 (2025-10-30)**:
```
原始專案: 只有「電子簽到功能」

❌ LLM 錯誤生成了:
- AdminDashboardController
- PaymentService  
- CartController
- CheckoutViewModel

問題: 這些功能清單中都沒有!
原因: LLM 參考了範例程式碼或自己發明功能
結果: 編譯錯誤 (找不到 PaymentResult, AdminDashboardViewModel 等)
```

**功能名稱錯誤範例**:

| 中介文件功能名稱 | ❌ 錯誤改寫 | ✅ 正確使用 | 說明 |
|----------------|-----------|-----------|------|
| 電子簽到功能 | 電子簽章功能 | 電子簽到功能 | 簽到 (Check-in) ≠ 簽章 (Signature) |
| 薪資查詢功能 | 薪資管理功能 | 薪資查詢功能 | 查詢 (Query) ≠ 管理 (Management/CRUD) |
| 員工資料維護 | 員工資料查詢 | 員工資料維護 | 維護 (CRUD) ≠ 查詢 (Read-only) |
| 訂單查詢 | 訂單管理 | 訂單查詢 | 查詢功能只需 Index/Details |

### ✅ 正確做法

#### ArchitectAgent 規則:
```
🔴 在生成 "features" 陣列時:
1. 必須直接複製中介文件中的 FunctionalModule.Name
2. 不得擅自翻譯、改寫、簡化功能名稱
3. Description 必須忠實反映中介文件的內容
4. 每個中介文件的 FunctionalModule 都必須有對應的 feature
5. 不要新增中介文件中沒有的功能
6. 請專注在中介文件裡的"ClassSummary"欄位，裡面有對功能的詳細資訊
```

**檢查方法**:
```
輸出 JSON 前，逐一對照:
中介文件 FunctionalModule.Name → 您的 feature.name
"電子簽到功能" → "電子簽到功能" ✅
"薪資查詢" → "薪資管理" ❌ 錯誤！
```

#### DeveloperAgent 規則:
```
🔴 在實作功能前，必須:

1. 數一數功能清單有幾個功能 (例如: 只有 1 個「電子簽到」)
2. 確認每個功能的名稱和類型
3. 只生成這些功能的 Controller/Service/Model/View
4. 絕對不要生成:
   - 範例程式碼中的功能 (範例只是格式參考!)
   - 自己發明的「管理功能」或「儀表板」
   - 功能清單中沒有明確列出的任何功能

檢查清單:
□ 功能清單有幾個功能? ___
□ 我將生成哪些 Controller? ___
□ 這些 Controller 是否都在功能清單中? 是/否
□ 我有沒有生成額外的功能? 有/無

如果答案中有任何「否」或「有」→ 停止並重新檢查!
```

「電子簽到功能」:
  ✅ 理解為: Check-in/Attendance (出勤打卡)
  ✅ 實作: CheckInController, AttendanceRecord
  ❌ 不是: Digital Signature (電子簽章)

「薪資查詢功能」:
  ✅ 理解為: Read-only 查詢功能
  ✅ 實作: SalaryController (Index, Details)
  ❌ 不要實作: Create, Edit, Delete

「員工資料維護功能」:
  ✅ 理解為: Full CRUD 功能
  ✅ 實作: EmployeeController (Index, Create, Edit, Delete, Details)
  ❌ 不是: 只有查詢功能
```

---

### Rule 1.5.15: Controller 必須注入並使用對應的 Service (2025-11-03 Round 12 新增)

**🔴🔴🔴 極高危險 - Controller 空實作導致 View 顯示空資料 🔴🔴🔴**

**問題**: View 期望 Model,Controller 定義了 Service 注入,但 Action 方法沒有呼叫 Service 並傳遞資料給 View

**真實錯誤案例 (2025-11-03 Round 12)**:
```csharp
❌ 致命錯誤 - Controller 空實作:

// Views/Dashboard/Index.cshtml (✓ 期望 Model)
@model MyDashboardApp.Models.薪資查詢主頁面ViewModel

@if (Model?.FeatureCards != null && Model.FeatureCards.Any())
{
    // 顯示功能卡片
}
else
{
    <div class="alert alert-info">
        <i class="bi bi-info-circle"></i> 暫無功能卡片可顯示。  // ❌ 顯示這個!
    </div>
}

// Services/薪資查詢主頁面Service.cs (✓ Service 有資料)
public 薪資查詢主頁面ViewModel GetMainPageData()
{
    return new 薪資查詢主頁面ViewModel
    {
        Title = "薪資項目查詢",
        FeatureCards = new()
        {
            new FeatureCardItem
            {
                Title = "薪資資料查詢",  // ✓ 有資料!
                Controller = "SalaryQuery",
                Action = "Index"
            }
        }
    };
}

// Controllers/DashboardController.cs (❌ 沒有呼叫 Service!)
public class DashboardController : Controller
{
    public IActionResult Index()
    {
        return View();  // ❌ 沒傳 Model!
    }
}

結果:
- Model 是 null
- Model?.FeatureCards 是 null
- 顯示「暫無功能卡片可顯示」
- 明明 Service 有資料卻看不到!
```

#### **禁止的 Controller 實作模式**:

```
🔴 絕對禁止以下 Controller 實作:

❌ 模式 1: 定義了建構函式但沒有使用 Service
public class DashboardController : Controller
{
    private readonly I薪資查詢主頁面Service _service;  // ✓ 有注入
    
    public DashboardController(I薪資查詢主頁面Service service)
    {
        _service = service;  // ✓ 有接收
    }
    
    public IActionResult Index()
    {
        return View();  // ❌ 但沒有呼叫 _service!
    }
}

❌ 模式 2: View 期望 Model 但 Controller 不傳
// View 有 @model XXXViewModel
@model MyDashboardApp.Models.XXXViewModel

// Controller 卻 return View() 不傳資料
return View();  // ❌ 應該傳 Model!

❌ 模式 3: 有 Service 但回傳錯誤內容
public IActionResult Index()
{
    var model = new XXXViewModel();  // ❌ 自己 new 空物件
    return View(model);  // 應該呼叫 Service!
}

❌ 模式 4: 註解掉 Service 呼叫
public IActionResult Index()
{
    // var model = _service.GetData();
    // TODO: 實作資料查詢
    return View();  // ❌ 不要只寫 TODO!
}
```

#### **✅ 正確的 Controller 實作規則**:

```
規則: Controller 必須注入 Service → 呼叫 Service → 傳遞 Model 給 View

完整流程:

步驟 1: Service 提供資料
// Services/I薪資查詢主頁面Service.cs
public interface I薪資查詢主頁面Service
{
    薪資查詢主頁面ViewModel GetMainPageData();
}

// Services/薪資查詢主頁面Service.cs
public class 薪資查詢主頁面Service : I薪資查詢主頁面Service
{
    public 薪資查詢主頁面ViewModel GetMainPageData()
    {
        return new 薪資查詢主頁面ViewModel
        {
            Title = "薪資項目查詢",
            FeatureCards = new()
            {
                new FeatureCardItem { Title = "薪資資料查詢", ... }
            }
        };
    }
}

步驟 2: Controller 注入並呼叫 Service
// Controllers/DashboardController.cs
using Microsoft.AspNetCore.Mvc;
using MyDashboardApp.Services;

public class DashboardController : Controller
{
    private readonly I薪資查詢主頁面Service _mainPageService;
    
    public DashboardController(I薪資查詢主頁面Service mainPageService)
    {
        _mainPageService = mainPageService;  // ✓ 注入
    }
    
    public IActionResult Index()
    {
        var model = _mainPageService.GetMainPageData();  // ✓ 呼叫
        return View(model);  // ✓ 傳遞
    }
}

步驟 3: View 接收並顯示資料
@model MyDashboardApp.Models.薪資查詢主頁面ViewModel

@if (Model?.FeatureCards != null && Model.FeatureCards.Any())
{
    @foreach (var card in Model.FeatureCards)
    {
        <div class="card">
            <h5>@card.Title</h5>
            <a asp-controller="@card.Controller" asp-action="@card.Action">前往</a>
        </div>
    }
}

步驟 4: Program.cs 註冊 Service
builder.Services.AddScoped<I薪資查詢主頁面Service, 薪資查詢主頁面Service>();
```

#### **🔴 Controller 實作檢查清單**:

```
生成任何 Controller 前必須確認:

□ 步驟 1: 檢查 View 是否有 @model 指令
   Views/Dashboard/Index.cshtml:
   → @model 薪資查詢主頁面ViewModel ✓ 有

□ 步驟 2: Controller 必須注入對應的 Service
   ✓ 建構函式參數: I薪資查詢主頁面Service
   ✓ 私有欄位: private readonly I薪資查詢主頁面Service _service

□ 步驟 3: Action 方法必須呼叫 Service
   ✓ var model = _service.GetMainPageData();
   ❌ 不要只寫 return View();

□ 步驟 4: Action 方法必須傳遞 Model 給 View
   ✓ return View(model);
   ❌ 不要 return View() 不傳參數

□ 步驟 5: 確認 Service 方法存在
   → 檢查 IXXXService 介面是否定義了 GetXXXData() 方法
   → 檢查 XXXService 實作是否回傳資料
```

#### **Controller-Service-View 三方同步規則**:

```
🔴 三方必須完全同步:

1. View 有 @model → Controller 必須傳 Model → Service 必須提供資料

範例: Dashboard 顯示功能卡片

View (Views/Dashboard/Index.cshtml):
@model MyDashboardApp.Models.薪資查詢主頁面ViewModel
→ 期望接收 薪資查詢主頁面ViewModel

Controller (Controllers/DashboardController.cs):
public IActionResult Index()
{
    var model = _mainPageService.GetMainPageData();  // ✓ 呼叫 Service
    return View(model);  // ✓ 傳遞 Model
}

Service (Services/薪資查詢主頁面Service.cs):
public 薪資查詢主頁面ViewModel GetMainPageData()
{
    return new 薪資查詢主頁面ViewModel { ... };  // ✓ 提供資料
}

Program.cs:
builder.Services.AddScoped<I薪資查詢主頁面Service, 薪資查詢主頁面Service>();
→ ✓ 註冊 Service

2. View 沒有 @model → Controller 不需要傳 Model

View:
@{
    ViewData["Title"] = "簡單頁面";
}
<h1>歡迎</h1>
→ 沒有 @model 指令

Controller:
public IActionResult Index()
{
    return View();  // ✓ 不傳 Model
}
→ 不需要 Service
```

#### **常見錯誤場景與修正**:

```
場景 1: 忘記呼叫 Service

❌ 錯誤:
public class DashboardController : Controller
{
    private readonly I薪資查詢主頁面Service _service;
    
    public DashboardController(I薪資查詢主頁面Service service)
    {
        _service = service;
    }
    
    public IActionResult Index()
    {
        return View();  // ❌ _service 注入了卻不用!
    }
}

✅ 修正:
public IActionResult Index()
{
    var model = _service.GetMainPageData();  // ✓ 呼叫 Service
    return View(model);  // ✓ 傳遞資料
}

場景 2: Service 方法名稱不匹配

❌ 錯誤:
// Interface 定義
薪資查詢主頁面ViewModel GetMainPageData();

// Controller 呼叫
var model = _service.GetDashboardData();  // ❌ 方法名稱錯誤!

✅ 修正:
var model = _service.GetMainPageData();  // ✓ 使用正確方法名

場景 3: 自己 new 空物件而不呼叫 Service

❌ 錯誤:
public IActionResult Index()
{
    var model = new 薪資查詢主頁面ViewModel();  // ❌ 空物件,沒資料
    return View(model);
}

✅ 修正:
public IActionResult Index()
{
    var model = _service.GetMainPageData();  // ✓ 從 Service 取得資料
    return View(model);
}

場景 4: 沒有注入 Service 就想使用

❌ 錯誤:
public class DashboardController : Controller
{
    // ❌ 沒有建構函式,沒有注入 Service
    
    public IActionResult Index()
    {
        var model = _service.GetMainPageData();  // ❌ _service 不存在!
        return View(model);
    }
}

✅ 修正:
public class DashboardController : Controller
{
    private readonly I薪資查詢主頁面Service _service;  // ✓ 定義欄位
    
    public DashboardController(I薪資查詢主頁面Service service)  // ✓ 建構函式
    {
        _service = service;  // ✓ 注入
    }
    
    public IActionResult Index()
    {
        var model = _service.GetMainPageData();  // ✓ 可以使用
        return View(model);
    }
}
```

#### **自動化檢查建議**:

```
DeveloperAgent 生成 Controller 時必須執行:

1. 讀取對應的 View 檔案
   → 檢查是否有 @model 指令
   → 提取 Model 類型名稱: 薪資查詢主頁面ViewModel

2. 尋找對應的 Service
   → 搜尋 Services/ 資料夾
   → 找到: I薪資查詢主頁面Service, 薪資查詢主頁面Service

3. 確認 Service 有提供資料的方法
   → 檢查 Interface: GetMainPageData()
   → 檢查實作: return new 薪資查詢主頁面ViewModel { ... }

4. 生成 Controller
   → 建構函式注入 Service
   → Action 呼叫 Service
   → return View(model)

5. 驗證完整性
   ✓ View 有 @model
   ✓ Controller 注入 Service
   ✓ Controller 呼叫 Service
   ✓ Controller 傳遞 Model
   ✓ Service 回傳資料
   ✓ Program.cs 註冊 Service

範例日誌:
📋 Controller 生成分析:

View: Views/Dashboard/Index.cshtml
→ @model 薪資查詢主頁面ViewModel

Service: Services/I薪資查詢主頁面Service.cs
→ 方法: GetMainPageData()
→ 回傳: 薪資查詢主頁面ViewModel

生成 Controller:
✓ 注入: I薪資查詢主頁面Service _mainPageService
✓ 呼叫: _mainPageService.GetMainPageData()
✓ 傳遞: return View(model)

✅ 驗證通過: Controller-Service-View 三方同步
```

#### **真實錯誤案例與修正**:

```
❌ 2025-11-03 實際錯誤 (Round 12):

// Controllers/DashboardController.cs (生成的錯誤版本)
public class DashboardController : Controller
{
    public IActionResult Index()
    {
        return View();  // ❌ 沒有呼叫 Service
    }
}

// Views/Dashboard/Index.cshtml
@model MyDashboardApp.Models.薪資查詢主頁面ViewModel

@if (Model?.FeatureCards != null && Model.FeatureCards.Any())
{
    // 顯示卡片
}
else
{
    <div class="alert alert-info">暫無功能卡片可顯示。</div>  // ❌ 顯示這個
}

// Services/薪資查詢主頁面Service.cs
public 薪資查詢主頁面ViewModel GetMainPageData()
{
    return new 薪資查詢主頁面ViewModel
    {
        FeatureCards = new()
        {
            new FeatureCardItem { Title = "薪資資料查詢", ... }  // ✓ 有資料
        }
    };
}

結果:
- Model 是 null
- 顯示「暫無功能卡片可顯示」
- 使用者看不到任何功能入口!

✅ 修正後:

// Controllers/DashboardController.cs
using Microsoft.AspNetCore.Mvc;
using MyDashboardApp.Services;

public class DashboardController : Controller
{
    private readonly I薪資查詢主頁面Service _mainPageService;  // ✓ 注入
    
    public DashboardController(I薪資查詢主頁面Service mainPageService)
    {
        _mainPageService = mainPageService;
    }
    
    public IActionResult Index()
    {
        var model = _mainPageService.GetMainPageData();  // ✓ 呼叫
        return View(model);  // ✓ 傳遞
    }
}

// Program.cs (確認已註冊)
builder.Services.AddScoped<I薪資查詢主頁面Service, 薪資查詢主頁面Service>();

結果:
✓ Model 有資料
✓ 顯示功能卡片
✓ 使用者可以看到「薪資資料查詢」「薪資明細匯出」等入口
```

#### **防止空實作的強制措施**:

```
🔴 DeveloperAgent 強制執行:

1. Controller 生成前檢查
   → View 有 @model → Controller 必須呼叫 Service
   → View 沒有 @model → Controller 可以不用 Service

2. 禁止空實作
   ❌ 不允許只寫 return View() 當 View 期望 Model
   ❌ 不允許注入 Service 卻不使用
   ❌ 不允許只寫 TODO 註解

3. 強制完整實作
   ✓ 建構函式注入 Service
   ✓ 私有欄位儲存 Service
   ✓ Action 方法呼叫 Service
   ✓ return View(model) 傳遞資料

4. 生成驗證報告
   生成 ControllerImplementation.txt:
   「以下 Controller 已完整實作:」
   ✓ DashboardController
      - 注入: I薪資查詢主頁面Service
      - 呼叫: GetMainPageData()
      - 傳遞: return View(model)
   「完整性: 100% (0 個空實作)」
```

---

### Rule 1.5.16: ViewModel 引用的基礎類型必須同時定義 (2025-11-03 Round 13 新增)

**🔴🔴🔴 極高危險 - 引用未定義的類型導致編譯錯誤 🔴🔴🔴**

**問題**: ViewModel 中使用了 `List<FeatureCardItem>`,但沒有生成 `FeatureCardItem` 的定義檔案

**真實錯誤案例 (2025-11-03 Round 13)**:
```csharp
❌ 致命錯誤 - 缺少基礎類型定義:

// Models/薪資查詢主頁面ViewModel.cs (✓ 已生成)
using System.Collections.Generic;

namespace MyDashboardApp.Models
{
    public class 薪資查詢主頁面ViewModel
    {
        public string Title { get; set; } = string.Empty;
        public List<FeatureCardItem> FeatureCards { get; set; } = new();
        // ↑ 使用了 FeatureCardItem,但沒有定義檔案!
    }
}

// Models/ 資料夾結構
Models/
├── ErrorViewModel.cs ✓
├── 薪資查詢主頁面ViewModel.cs ✓
└── FeatureCardItem.cs ❌ 不存在!

編譯錯誤:
CS0246: 找不到類型或命名空間名稱 'FeatureCardItem' 
(是否遺漏了 using 指示詞或組件參考?)
```

#### **禁止的不完整類型引用模式**:

```
🔴 絕對禁止以下模式:

❌ 模式 1: ViewModel 引用未定義的類別
public class MainViewModel
{
    public List<FeatureCardItem> Cards { get; set; }  // ❌ FeatureCardItem 未定義
}

❌ 模式 2: Service 返回未定義的集合元素
public interface IMainService
{
    List<MenuItem> GetMenuItems();  // ❌ MenuItem 未定義
}

❌ 模式 3: 使用自定義類型但沒有生成定義
public class DashboardViewModel
{
    public StatisticData Statistics { get; set; }  // ❌ StatisticData 未定義
    public NavigationMenu Menu { get; set; }  // ❌ NavigationMenu 未定義
}

❌ 模式 4: 假設框架會自動提供類型
// 假設 FeatureCardItem 是內建類型
public List<FeatureCardItem> FeatureCards { get; set; }  // ❌ 不是內建類型!
```

#### **✅ 正確的類型定義流程**:

```
規則: 使用任何自定義類型前,必須先生成定義檔案

步驟 1: 分析 ViewModel 使用的所有類型
// Models/薪資查詢主頁面ViewModel.cs
public class 薪資查詢主頁面ViewModel
{
    public string Title { get; set; }  // ✓ string 是內建類型
    public List<FeatureCardItem> FeatureCards { get; set; }  // ← 需要定義 FeatureCardItem
}

步驟 2: 生成所有引用的自定義類型
// Models/FeatureCardItem.cs
namespace MyDashboardApp.Models
{
    public class FeatureCardItem
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string ColorClass { get; set; } = string.Empty;
    }
}

步驟 3: 驗證所有類型都已定義
✓ string → 內建類型
✓ List<T> → 內建泛型
✓ FeatureCardItem → Models/FeatureCardItem.cs 已生成

步驟 4: 編譯驗證
dotnet build → 0 錯誤
```

#### **🔴 類型依賴檢查清單**:

```
生成任何 ViewModel 前必須確認:

□ 步驟 1: 列出 ViewModel 使用的所有類型
   例如: 薪資查詢主頁面ViewModel
   - string (內建)
   - List<FeatureCardItem> (FeatureCardItem 需定義)

□ 步驟 2: 區分內建類型與自定義類型
   內建類型:
   ✓ string, int, decimal, DateTime, bool
   ✓ List<T>, Dictionary<K,V>, IEnumerable<T>
   
   自定義類型 (需要定義):
   ✓ FeatureCardItem
   ✓ MenuItem
   ✓ StatisticData

□ 步驟 3: 為每個自定義類型生成定義檔案
   ✓ Models/FeatureCardItem.cs
   ✓ Models/MenuItem.cs (如果有使用)
   ✓ Models/StatisticData.cs (如果有使用)

□ 步驟 4: 確認命名空間一致
   ✓ ViewModel 和引用的類型在同一個命名空間
   ✓ 或使用 using 指令引用

□ 步驟 5: 交叉驗證所有檔案
   → 掃描所有 .cs 檔案
   → 提取使用的類型名稱
   → 確認每個類型都有定義檔案
```

#### **常見基礎類型範例**:

```
✅ 常見需要定義的基礎類型:

1. 功能卡片類型:
   public class FeatureCardItem
   {
       public string Title { get; set; }
       public string Description { get; set; }
       public string Icon { get; set; }
       public string Controller { get; set; }
       public string Action { get; set; }
       public string ColorClass { get; set; }
   }

2. 選單項目類型:
   public class MenuItem
   {
       public string Name { get; set; }
       public string Icon { get; set; }
       public string Url { get; set; }
       public List<MenuItem>? SubItems { get; set; }
   }

3. 統計資料類型:
   public class StatisticItem
   {
       public string Label { get; set; }
       public int Value { get; set; }
       public string Icon { get; set; }
       public string ColorClass { get; set; }
   }

4. 分頁資料類型:
   public class PagedResult<T>
   {
       public List<T> Items { get; set; } = new();
       public int TotalCount { get; set; }
       public int PageIndex { get; set; }
       public int PageSize { get; set; }
   }
```

#### **自動化類型依賴分析**:

```
DeveloperAgent 生成 ViewModel 時必須執行:

1. 解析 ViewModel 的所有屬性類型
   薪資查詢主頁面ViewModel:
   - string Title → 內建 ✓
   - List<FeatureCardItem> FeatureCards → 需要 FeatureCardItem

2. 遞迴分析引用的類型
   FeatureCardItem:
   - string Title → 內建 ✓
   - string Description → 內建 ✓
   - string Icon → 內建 ✓
   - 無進一步依賴

3. 生成所有缺失的類型定義
   → 創建 Models/FeatureCardItem.cs

4. 驗證類型完整性
   掃描所有使用的類型 → 確認都有定義 → 報告結果

範例日誌:
📋 類型依賴分析:

ViewModel: 薪資查詢主頁面ViewModel
使用類型:
✓ string (內建)
✓ List<T> (內建)
⚠️ FeatureCardItem (需定義)

生成:
✓ Models/FeatureCardItem.cs

驗證:
✅ 所有類型都已定義
✅ 編譯成功
```

#### **真實錯誤與修正對比**:

```
❌ 2025-11-03 實際錯誤:

// 生成了 ViewModel 但缺少基礎類型
Models/
├── 薪資查詢主頁面ViewModel.cs ✓
└── FeatureCardItem.cs ❌ 缺失

編譯結果:
❌ CS0246: 找不到類型 'FeatureCardItem'

✅ 正確修正:

1. 生成 Models/FeatureCardItem.cs:
   namespace MyDashboardApp.Models
   {
       public class FeatureCardItem
       {
           public string Title { get; set; } = string.Empty;
           public string Description { get; set; } = string.Empty;
           public string Icon { get; set; } = string.Empty;
           public string Controller { get; set; } = string.Empty;
           public string Action { get; set; } = string.Empty;
           public string ColorClass { get; set; } = string.Empty;
       }
   }

2. ViewModel 可以正常使用:
   public List<FeatureCardItem> FeatureCards { get; set; } = new();

3. Service 可以正常使用:
   FeatureCards = new()
   {
       new FeatureCardItem { Title = "薪資資料查詢", ... }
   };

編譯結果:
✅ 0 錯誤,編譯成功
```

---

### Rule 1.5.17: Partial Class 必須完整實作所有屬性 (2025-11-03 Round 13 新增)

**🔴🔴🔴 極高危險 - Partial Class 空殼導致編譯錯誤 🔴🔴🔴**

**問題**: 生成了 `partial class` 但只有空殼,沒有實際屬性定義,導致其他檔案引用屬性時編譯錯誤

**真實錯誤案例 (2025-11-03 Round 13)**:
```csharp
❌ 致命錯誤 - Partial Class 空殼:

// Models/SalaryQueryList.cshtmlViewModel.cs (生成的錯誤版本)
using System;

namespace MyDashboardApp.Models
{
    // 只保留 partial 宣告，屬性已在 SalaryQueryListViewModel.cs 中定義
    public partial class SalaryQueryListViewModel
    {
        // 若未來需要在此檔案加入其他成員，可於此處實作
    }
}

// Models/ 資料夾結構
Models/
├── SalaryQueryList.cshtmlViewModel.cs ✓ (但是空的!)
└── SalaryQueryListViewModel.cs ❌ 不存在!

// Services/SalaryQueryListService.cs (使用 ViewModel)
public class SalaryQueryListService : ISalaryQueryListService
{
    private static readonly List<SalaryQueryListViewModel> _data = new()
    {
        new SalaryQueryListViewModel 
        { 
            EmployeeNo = "E001",  // ❌ CS0117: ViewModel 未包含 'EmployeeNo' 的定義
            SalaryYM = "2024/01",  // ❌ CS0117: ViewModel 未包含 'SalaryYM' 的定義
            Amount = 50000m  // ❌ CS0117: ViewModel 未包含 'Amount' 的定義
        }
    };
}

編譯錯誤:
CS0117: 'SalaryQueryListViewModel' 未包含 'EmployeeNo' 的定義
CS0117: 'SalaryQueryListViewModel' 未包含 'SalaryYM' 的定義
CS0117: 'SalaryQueryListViewModel' 未包含 'Amount' 的定義
```

#### **禁止的 Partial Class 模式**:

```
🔴 絕對禁止以下 Partial Class 用法:

❌ 模式 1: 空的 Partial Class (最常見錯誤)
public partial class SalaryQueryListViewModel
{
    // 空的,沒有任何屬性
}

❌ 模式 2: 註解說明屬性在另一個檔案,但該檔案不存在
// 只保留 partial 宣告，屬性已在 SalaryQueryListViewModel.cs 中定義
public partial class SalaryQueryListViewModel { }
// ← 但 SalaryQueryListViewModel.cs 不存在!

❌ 模式 3: 期待 LLM 稍後補充屬性
// 若未來需要在此檔案加入其他成員，可於此處實作
public partial class XXXViewModel { }
// ← 不要依賴「未來」,現在就必須完整!

❌ 模式 4: 兩個 Partial Class 檔案但都是空的
// File1.cs
public partial class XXXViewModel { }

// File2.cs  
public partial class XXXViewModel { }
// ← 兩個都空的,沒有任何屬性!
```

#### **✅ 正確的 Partial Class 或完整 Class**:

```
規則: 不要使用 Partial Class,除非有明確理由

✅ 方案 A: 使用完整的 Class (推薦)
// Models/SalaryQueryListViewModel.cs
using System;

namespace MyDashboardApp.Models
{
    public class SalaryQueryListViewModel
    {
        public string EmployeeNo { get; set; } = string.Empty;
        public string SalaryYM { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }
}

✅ 方案 B: 如果必須使用 Partial Class,所有部分必須有內容
// Models/SalaryQueryListViewModel.Part1.cs
namespace MyDashboardApp.Models
{
    public partial class SalaryQueryListViewModel
    {
        public string EmployeeNo { get; set; } = string.Empty;
        public string SalaryYM { get; set; } = string.Empty;
    }
}

// Models/SalaryQueryListViewModel.Part2.cs
namespace MyDashboardApp.Models
{
    public partial class SalaryQueryListViewModel
    {
        public decimal Amount { get; set; }
        public DateTime? CreatedDate { get; set; }
    }
}

❌ 錯誤:
// Models/SalaryQueryListViewModel.cs (空殼)
public partial class SalaryQueryListViewModel { }
// ← 禁止! 如果要用 partial,必須有屬性
```

#### **🔴 Partial Class 檢查清單**:

```
生成任何 Partial Class 前必須確認:

□ 步驟 1: 是否真的需要 Partial Class?
   ✓ 如果沒有特殊理由,使用完整 Class
   ❌ 不要為了「未來擴展」而用 partial

□ 步驟 2: 如果使用 Partial Class,確認所有部分都有內容
   ✓ 每個 partial 檔案都包含至少一個成員
   ❌ 不要有空的 partial class

□ 步驟 3: 確認屬性完整性
   → 列出所有需要的屬性 (從 Service 使用推斷)
   → 確認這些屬性在某個 partial 檔案中定義

□ 步驟 4: 檔案命名一致性
   ✓ SalaryQueryListViewModel.cs (主檔案)
   ✓ SalaryQueryListViewModel.Part2.cs (如果有第二部分)
   ❌ SalaryQueryList.cshtmlViewModel.cs (容易混淆)

□ 步驟 5: 驗證使用端
   → 檢查 Service 使用哪些屬性
   → 確認這些屬性都有定義
```

#### **真實錯誤與修正對比**:

```
❌ 2025-11-03 實際錯誤:

// Models/SalaryQueryList.cshtmlViewModel.cs (空殼)
public partial class SalaryQueryListViewModel
{
    // 只保留 partial 宣告，屬性已在 SalaryQueryListViewModel.cs 中定義
}

問題:
1. 檔案名稱奇怪 (SalaryQueryList.cshtmlViewModel.cs)
2. 內容是空的
3. 註解提到的 SalaryQueryListViewModel.cs 不存在
4. Service 無法使用屬性

✅ 正確修正:

// Models/SalaryQueryListViewModel.cs (完整 Class)
using System;

namespace MyDashboardApp.Models
{
    public class SalaryQueryListViewModel
    {
        public string EmployeeNo { get; set; } = string.Empty;
        public string SalaryYM { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }
}

// ✓ 或者如果原本檔名要保留,直接在裡面補齊屬性:
// Models/SalaryQueryList.cshtmlViewModel.cs
public partial class SalaryQueryListViewModel
{
    public string EmployeeNo { get; set; } = string.Empty;
    public string SalaryYM { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

編譯結果:
✅ 0 錯誤,Service 可以正常使用屬性
```

#### **何時使用 Partial Class 的指引**:

```
✅ 適合使用 Partial Class 的情況:

1. Entity Framework Code-First (自動生成 + 手動擴展)
   // User.cs (自動生成)
   public partial class User { ... }
   
   // User.Custom.cs (手動擴展)
   public partial class User
   {
       public string FullName => $"{FirstName} {LastName}";
   }

2. 設計器生成的程式碼 (WinForms, WPF)
   // Form1.Designer.cs (設計器生成)
   // Form1.cs (手動編輯)

3. 程式碼生成工具 + 人工修改
   // Product.Generated.cs (T4 Template)
   // Product.Extensions.cs (手動擴展)

❌ 不適合使用 Partial Class 的情況:

1. 簡單的 ViewModel (使用完整 Class)
2. DTO 物件 (使用完整 Class)
3. 沒有程式碼生成工具參與 (使用完整 Class)
4. 「為了未來擴展」的藉口 (使用完整 Class)

建議:
→ 如果不確定,就用完整 Class
→ Partial Class 只在有明確技術需求時使用
```

---

### Rule 1.5.18: 初始轉碼完整性三重驗證規則 (2025-11-03 Round 13 新增)

**🔴🔴🔴 超級重要 - 結合前面所有規則的最終檢查 🔴🔴🔴**

**目的**: 確保轉碼結果可以立即編譯和執行,無需手動修正

**這個規則整合了**:
- Rule 1.5.12: Service 回傳類型匹配
- Rule 1.5.13: Service DI 註冊完整
- Rule 1.5.14: View 資料夾結構完整
- Rule 1.5.15: Controller 必須注入 Service
- Rule 1.5.16: ViewModel 引用的基礎類型必須定義
- Rule 1.5.17: Partial Class 必須完整實作

#### **🔴🔴🔴 轉碼完成前的最終檢查清單**:

```
DeveloperAgent 完成所有程式碼生成後,必須執行以下三重驗證:

═══════════════════════════════════════════════════════════
第一重驗證: 類型完整性 (Type Completeness)
═══════════════════════════════════════════════════════════

□ 驗證 1.1: 所有 ViewModel 引用的類型都已定義
   方法: 掃描所有 Models/*.cs
   檢查: List<XXX>, Dictionary<K,V> 等泛型中的類型
   
   範例:
   ✓ List<FeatureCardItem> → Models/FeatureCardItem.cs 存在
   ✓ List<SalaryQueryViewModel> → Models/SalaryQueryViewModel.cs 存在
   ❌ List<MenuItem> → Models/MenuItem.cs 不存在! (錯誤)

□ 驗證 1.2: 所有 Partial Class 都有完整屬性
   方法: 搜尋 "public partial class"
   檢查: 每個 partial class 至少有一個屬性
   
   範例:
   ✓ public partial class XXXViewModel { public string Name ... } (有屬性)
   ❌ public partial class XXXViewModel { } (空的,錯誤!)

□ 驗證 1.3: 所有 Service 方法使用的類型都已定義
   方法: 掃描所有 Services/*.cs
   檢查: 方法參數和回傳值的類型
   
   範例:
   ✓ List<SalaryQueryViewModel> GetData() → SalaryQueryViewModel 已定義
   ❌ object GetData() → 禁止使用 object! (錯誤)

═══════════════════════════════════════════════════════════
第二重驗證: 依賴注入完整性 (DI Completeness)
═══════════════════════════════════════════════════════════

□ 驗證 2.1: 所有 Service 介面都已註冊
   方法: 列出 Services/I*Service.cs 所有介面
   檢查: Program.cs 中是否有對應的 AddScoped 註冊
   
   範例:
   Services/ISalaryQueryService.cs → 
   Program.cs 必須有: builder.Services.AddScoped<ISalaryQueryService, SalaryQueryService>();

□ 驗證 2.2: Controller 注入的 Service 都已註冊
   方法: 掃描所有 Controllers/*.cs 的建構函式
   檢查: 每個注入的 Service 在 Program.cs 中註冊
   
   範例:
   Controller: public DashboardController(I薪資查詢主頁面Service service)
   Program.cs: builder.Services.AddScoped<I薪資查詢主頁面Service, ...>(); ✓

□ 驗證 2.3: Controller 注入 Service 後必須使用
   方法: 檢查 Controller Action 是否呼叫 Service
   檢查: 不允許注入了但不使用
   
   範例:
   ✓ var model = _service.GetData(); return View(model); (有使用)
   ❌ return View(); (注入了卻不用,錯誤!)

═══════════════════════════════════════════════════════════
第三重驗證: Controller-Service-View 同步性 (CSV Sync)
═══════════════════════════════════════════════════════════

□ 驗證 3.1: Service 回傳類型與 View Model 匹配
   方法: 對比 Service 方法回傳類型和 View @model
   檢查: 類型必須完全一致
   
   範例:
   Service: List<SalaryQueryViewModel> GetData()
   View: @model List<MyDashboardApp.Models.SalaryQueryViewModel>
   → ✓ 匹配

   Service: object GetData()
   View: @model List<XXXViewModel>
   → ❌ 不匹配! (禁止)

□ 驗證 3.2: Controller 有對應的 View 資料夾和檔案
   方法: 列出所有 Controllers/*.cs
   檢查: Views/{ControllerName}/ 資料夾存在
   檢查: 每個 Action 都有對應的 .cshtml
   
   範例:
   DashboardController.Index() →
   Views/Dashboard/Index.cshtml 必須存在

□ 驗證 3.3: View 期望 Model 則 Controller 必須傳遞
   方法: 掃描所有 Views/**/*.cshtml
   檢查: 如果有 @model 指令,Controller 必須 return View(model)
   
   範例:
   View: @model XXXViewModel
   Controller: return View(model); ✓
   
   View: @model XXXViewModel  
   Controller: return View(); ❌ (沒傳 model,錯誤!)
```

#### **自動化驗證報告格式**:

```
轉碼完成後,DeveloperAgent 必須生成驗證報告:

═══════════════════════════════════════════════════════════
檔名: ValidationReport.txt
═══════════════════════════════════════════════════════════

【第一重驗證: 類型完整性】

✅ ViewModel 類型檢查:
   - 薪資查詢主頁面ViewModel
     → 使用: List<FeatureCardItem>
     → 定義: Models/FeatureCardItem.cs ✓

   - SalaryQueryListViewModel  
     → 使用: string, decimal (內建類型) ✓
     → Partial class: 已包含所有屬性 ✓

✅ Service 類型檢查:
   - ISalaryQueryService.GetSalaryData()
     → 回傳: List<SalaryQueryViewModel> ✓
     → 不是: object ✓

【第二重驗證: 依賴注入完整性】

✅ Service 註冊檢查:
   - ISalaryQueryService → ✓ 已註冊
   - ISalaryQueryListService → ✓ 已註冊
   - I薪資查詢主頁面Service → ✓ 已註冊

✅ Controller 注入檢查:
   - DashboardController
     → 注入: I薪資查詢主頁面Service ✓
     → 使用: _service.GetMainPageData() ✓
     → 傳遞: return View(model) ✓

【第三重驗證: Controller-Service-View 同步性】

✅ Controller-View 對應:
   - DashboardController.Index()
     → Views/Dashboard/Index.cshtml ✓
   
   - SalaryQueryController.Index()
     → Views/SalaryQuery/Index.cshtml ✓

✅ Service-View 類型匹配:
   - Service: List<SalaryQueryViewModel>
   - View: @model List<...SalaryQueryViewModel> ✓

═══════════════════════════════════════════════════════════
【驗證結果】
═══════════════════════════════════════════════════════════

✅ 第一重驗證: 通過 (0 錯誤)
✅ 第二重驗證: 通過 (0 錯誤)  
✅ 第三重驗證: 通過 (0 錯誤)

🎉 總結: 轉碼完整性驗證通過!
→ 可以直接編譯
→ 無需手動修正
→ 預期 0 編譯錯誤
```

#### **如果驗證失敗的處理流程**:

```
🔴 如果任何驗證失敗:

步驟 1: 停止輸出給使用者
步驟 2: 記錄所有錯誤
步驟 3: 自動修正 (如果可能)
步驟 4: 重新驗證
步驟 5: 如果還是失敗,報告詳細錯誤給使用者

範例錯誤報告:

❌ 驗證失敗報告:

【第一重驗證: 類型完整性】
❌ 錯誤 1: FeatureCardItem 未定義
   使用位置: Models/薪資查詢主頁面ViewModel.cs (第 8 行)
   預期檔案: Models/FeatureCardItem.cs
   狀態: 不存在

   建議修正:
   創建 Models/FeatureCardItem.cs:
   public class FeatureCardItem
   {
       public string Title { get; set; } = string.Empty;
       public string Description { get; set; } = string.Empty;
       public string Icon { get; set; } = string.Empty;
       public string Controller { get; set; } = string.Empty;
       public string Action { get; set; } = string.Empty;
       public string ColorClass { get; set; } = string.Empty;
   }

【第二重驗證: 依賴注入完整性】
❌ 錯誤 2: Service 未註冊
   Controller: DashboardController
   注入: I薪資查詢主頁面Service
   Program.cs: 缺少註冊

   建議修正:
   在 Program.cs 添加:
   builder.Services.AddScoped<I薪資查詢主頁面Service, 薪資查詢主頁面Service>();

═══════════════════════════════════════════════════════════
【驗證結果】
═══════════════════════════════════════════════════════════

❌ 第一重驗證: 失敗 (1 錯誤)
❌ 第二重驗證: 失敗 (1 錯誤)
✅ 第三重驗證: 通過 (0 錯誤)

⚠️ 總結: 轉碼不完整,需要修正
→ 無法直接編譯
→ 需要手動添加 2 個檔案
→ 預期編譯錯誤: 2 個
```

#### **整合到 DeveloperAgent 工作流程**:

```
DeveloperAgent 的最終工作流程:

步驟 1: 生成所有程式碼 (Controllers, Services, Models, Views)
步驟 2: 執行三重驗證
步驟 3: 如果有錯誤,自動修正
步驟 4: 重新驗證 (最多 3 次)
步驟 5: 輸出最終結果 + 驗證報告

強制規則:
❌ 不允許輸出不完整的轉碼結果
❌ 不允許期待使用者手動修正
✓ 必須通過三重驗證才能輸出
✓ 如果無法自動修正,必須詳細報告錯誤
```

---

## 3. 檔案清單強制規則

### 🚀🚀🚀 規格驅動開發核心 - 防止幻覺檔案 🚀🚀🚀

### 🔴 適用階段: ArchitectAgent (生成清單), DeveloperAgent (執行清單)

**核心概念**: ArchitectAgent 預先定義完整的檔案清單規格,DeveloperAgent 嚴格按照規格生成程式碼,不得增減。

### Rule 3.0: ArchitectAgent 必須生成完整檔案清單

**🔴 極為重要**: ArchitectAgent 在設計架構時,必須在 JSON 輸出中包含 `fileManifest` 欄位。

```json
{
  "projectName": "MyApp",
  "features": [
    {
      "name": "電子簽到功能",
      "type": "CRUD",
      "description": "員工簽到簽退管理"
    }
  ],
  "fileManifest": [
    {
      "path": "Controllers/AttendanceController.cs",
      "type": "Controller",
      "featureName": "電子簽到功能",
      "purpose": "處理簽到簽退請求",
      "required": true,
      "dependencies": ["Services/IAttendanceService.cs"]
    },
    {
      "path": "Services/IAttendanceService.cs",
      "type": "ServiceInterface",
      "featureName": "電子簽到功能",
      "purpose": "定義簽到服務介面",
      "required": true,
      "dependencies": []
    },
    {
      "path": "Services/AttendanceService.cs",
      "type": "Service",
      "featureName": "電子簽到功能",
      "purpose": "實作簽到業務邏輯",
      "required": true,
      "dependencies": ["Services/IAttendanceService.cs", "Models/AttendanceViewModel.cs"]
    },
    {
      "path": "Models/AttendanceViewModel.cs",
      "type": "ViewModel",
      "featureName": "電子簽到功能",
      "purpose": "簽到視圖模型",
      "required": true,
      "dependencies": []
    },
    {
      "path": "Views/Attendance/Index.cshtml",
      "type": "View",
      "featureName": "電子簽到功能",
      "purpose": "簽到列表頁面",
      "required": true,
      "dependencies": ["Models/AttendanceViewModel.cs"]
    }
  ]
}
```

**ArchitectAgent 檔案清單生成規則**:

1. **每個功能至少需要**:
   - 1 個 Controller (`Controllers/{{Feature}}Controller.cs`)
   - 1 個 ServiceInterface (`Services/I{{Feature}}Service.cs`)
   - 1 個 Service (`Services/{{Feature}}Service.cs`)
   - 1-3 個 ViewModel/Model
   - 1-5 個 View

2. **檔案類型標準**:
   - `Controller`: 所有 *Controller.cs
   - `ServiceInterface`: 所有 I*Service.cs
   - `Service`: 所有 *Service.cs 實作
   - `Model`: 資料模型
   - `ViewModel`: 視圖模型
   - `View`: 所有 .cshtml

3. **命名規則**:
   - Controller: `Controllers/{{FeatureName}}Controller.cs`
   - ServiceInterface: `Services/I{{FeatureName}}Service.cs`
   - Service: `Services/{{FeatureName}}Service.cs`
   - ViewModel: `Models/{{FeatureName}}ViewModel.cs`
   - View: `Views/{{ControllerName}}/{{ActionName}}.cshtml`

4. **禁止事項**:
   - ❌ 不要列出基礎專案檔案 (Program.cs, .csproj, _Layout.cshtml)
   - ❌ 不要列出範例程式碼中的檔案
   - ❌ 不要自己發明功能檔案

### Rule 3.1: DeveloperAgent 必須嚴格遵守檔案清單

**🔴 極為重要**: DeveloperAgent 在生成程式碼時,**只能**生成檔案清單中列出的檔案。

```
✅ 正確行為:
1. 讀取 architecture.fileManifest
2. 確認清單中有 5 個檔案
3. 生成這 5 個檔案,一個都不多,一個都不少
4. 每個檔案的路徑與清單完全一致

❌ 錯誤行為:
1. ❌ 生成檔案清單以外的檔案 (例如: AdminController, RoleManagementController)
2. ❌ 參考範例程式碼的功能 (例如: 看到範例有 PaymentController 就生成)
3. ❌ 自己發明「通用功能」(例如: LoggingService, CacheService)
4. ❌ 認為「這個功能應該需要」就自行添加
```

### Rule 3.2: 檔案清單檢查流程

**DeveloperAgent 生成前必須執行**:

```
□ 步驟 1: 我已讀取 architecture.fileManifest
□ 步驟 2: 我知道要生成 ___ 個檔案 (記錄數量)
□ 步驟 3: 我列出每個檔案的 Path 和 Type
□ 步驟 4: 我確認不會生成清單以外的檔案
□ 步驟 5: 我確認每個檔案都對應到正確的功能
□ 步驟 6: 開始生成程式碼
```

### Rule 3.3: 驗證報告

**系統會自動驗證生成結果**:

```
📊 檔案清單規格驗證報告:
   📋 規格要求檔案數: 5
   ✅ 實際生成檔案數: 7
   🎯 符合規格檔案數: 5
   ❌ 未授權檔案數: 2  ← 🔴 幻覺檔案!
   ⚠️ 遺漏必須檔案數: 0
   📈 規格符合度: 100%
```

**未授權檔案 (幻覺檔案) 範例**:
- `Controllers/AdminController.cs` (功能清單中沒有 Admin 功能)
- `Controllers/RoleManagementController.cs` (功能清單中沒有角色管理功能)
- `Services/PaymentService.cs` (功能清單中沒有支付功能)

### Rule 3.4: 真實錯誤案例

**錯誤案例 (2025-10-30)**:

```
功能清單只有:
1. 電子簽到功能

但 LLM 生成了:
✅ AttendanceController.cs (正確)
✅ AttendanceService.cs (正確)
❌ AdminController.cs (幻覺!)
❌ RoleManagementController.cs (幻覺!)
❌ PaymentController.cs (幻覺!)

原因: LLM 看到範例程式碼或自己想像需要這些功能
```

**正確做法**:

```
步驟 1: 讀取 fileManifest
[
  { "path": "Controllers/AttendanceController.cs", ... },
  { "path": "Services/IAttendanceService.cs", ... },
  { "path": "Services/AttendanceService.cs", ... },
  { "path": "Models/AttendanceViewModel.cs", ... },
  { "path": "Views/Attendance/Index.cshtml", ... }
]

步驟 2: 生成這 5 個檔案,不多也不少

結果: ✅ 規格符合度 100%
```

### Rule 3.5: 優先級規則

**規格驅動開發的優先級**:

```
檔案清單 (fileManifest) > 功能清單 (features) > 範例程式碼 > 自己的想像
```

- **最高優先**: 檔案清單中列出什麼,就生成什麼
- **參考用**: 功能清單用於理解業務邏輯,不用於決定檔案
- **禁止參考**: 範例程式碼只看格式,不看功能
- **絕對禁止**: 自己想像需要什麼功能

---

## 4. 語法正確性規則

### 🔴 適用階段: DeveloperAgent

### Rule 2.1: Nullable Reference Types (C# 8+)

**問題**: CS8618 - Non-nullable property must contain a non-null value

```csharp
❌ 錯誤寫法:
public class LoginViewModel
{
    public string Username { get; set; }  // CS8618
    public string Password { get; set; }  // CS8618
}

✅ 正確寫法 (選擇一種):
// 方法 1: 初始化為 string.Empty
public class LoginViewModel
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

// 方法 2: 使用可空型別
public class LoginViewModel
{
    public string? Username { get; set; }
    public string? Password { get; set; }
}
```

**規則**:
- ✅ 所有 string 屬性必須初始化或標記為可空 (?)
- ✅ 所有參考型別屬性必須初始化或標記為可空
- ✅ List 屬性初始化為 `= new();` 或 `= new List<T>();`

### Rule 2.2: Razor 視圖 Null Safety

**問題**: NullReferenceException 或 CS1061

```razor
❌ 錯誤寫法:
@Model.UserName
@Model.Items.Count
@foreach (var item in Model.Items)

✅ 正確寫法:
@(Model?.UserName ?? "訪客")
@(Model?.Items?.Count ?? 0)
@if (Model?.Items != null)
{
    @foreach (var item in Model.Items)
    {
        ...
    }
}
```

**規則**:
- ✅ 使用 null 條件運算子 `?.`
- ✅ 使用 null 聯合運算子 `??` 提供預設值
- ✅ foreach 前檢查集合不為 null
- ✅ 存取屬性前先檢查物件不為 null

### Rule 2.3: Controller Action 必須返回 View

**問題**: 空的 Controller Action 導致頁面沒有內容

```csharp
❌ 錯誤寫法:
public class HomeController : Controller
{
    public IActionResult Index()
    {
        // 空的，什麼都沒做
    }
}

✅ 正確寫法:
public class HomeController : Controller
{
    public IActionResult Index()
    {
        var model = new DashboardViewModel
        {
            Title = "首頁",
            // ... 其他屬性
        };
        return View(model);
    }
}
```

**規則**:
- ✅ 每個 GET Action 必須返回 `View()` 或 `View(model)`
- ✅ POST Action 成功時 Redirect，失敗時返回 `View(model)`
- ✅ 傳遞適當的 Model 給 View

---

## 5. 執行時期錯誤預防規則

### 🔴 適用階段: DeveloperAgent

### Rule 5.0: 命名空間一致性檢查 (2025-10-30 新增)

**問題**: ViewModel 放在 Models 命名空間,但程式碼引用 ViewModels 命名空間

**🔴 超高危險**: 會導致 CS0234/CS0246 錯誤,專案完全無法編譯!

#### **常見錯誤模式**:

```csharp
❌ 錯誤情況 1: 命名空間不一致

// Models/HomeViewModel.cs - ViewModel 放在 Models 命名空間
namespace ConvertedProject.Models
{
    public class HomeViewModel { }
}

// Controllers/HomeController.cs - 但引用 ViewModels 命名空間
using ConvertedProject.ViewModels;  // ❌ 不存在!

namespace ConvertedProject.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            var model = new HomeViewModel();  // ❌ CS0246: 找不到類型
            return View(model);
        }
    }
}

// Views/Home/Index.cshtml - Razor 也引用錯誤的命名空間
@model ConvertedProject.ViewModels.HomeViewModel  @* ❌ CS0234: 命名空間不存在 *@
```

**編譯錯誤**:
```
CS0234: 命名空間 'ConvertedProject' 中沒有類型或命名空間名稱 'ViewModels'
CS0246: 找不到類型或命名空間名稱 'HomeViewModel'
```

#### **✅ 修正方案 A: 統一使用 Models 命名空間**

```csharp
// Models/HomeViewModel.cs
namespace ConvertedProject.Models
{
    public class HomeViewModel { }
}

// Controllers/HomeController.cs
using ConvertedProject.Models;  // ✅ 正確

namespace ConvertedProject.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            var model = new HomeViewModel();  // ✅ 正確
            return View(model);
        }
    }
}

// Views/Home/Index.cshtml
@model ConvertedProject.Models.HomeViewModel  @* ✅ 正確 *@
```

#### **✅ 修正方案 B: 創建獨立的 ViewModels 資料夾**

```csharp
// ViewModels/HomeViewModel.cs - 創建獨立資料夾
namespace ConvertedProject.ViewModels
{
    public class HomeViewModel { }
}

// Controllers/HomeController.cs
using ConvertedProject.ViewModels;  // ✅ 正確

// Views/Home/Index.cshtml
@model ConvertedProject.ViewModels.HomeViewModel  @* ✅ 正確 *@
```

#### **🔴 強制檢查清單 (生成前必檢查)**:

```
□ 步驟 1: 檢查所有 ViewModel 類別定義的命名空間
  例如: HomeViewModel 在 namespace ConvertedProject.Models

□ 步驟 2: 檢查所有 using 指令是否匹配
  ✓ Controllers: using ConvertedProject.Models;
  ✓ Services: using ConvertedProject.Models;
  ✓ Views: @model ConvertedProject.Models.HomeViewModel

□ 步驟 3: 確認實體資料夾結構與命名空間一致
  ✓ Models/ 資料夾 → ConvertedProject.Models 命名空間
  ✓ ViewModels/ 資料夾 → ConvertedProject.ViewModels 命名空間

□ 步驟 4: 避免混用 Models 和 ViewModels 命名空間
  ❌ 禁止: 一半檔案用 Models,一半用 ViewModels
```

#### **最佳實踐 (推薦)**:

1. **選擇一種命名空間結構並全專案統一**:
   - 方案 A: 全部使用 `Models` 命名空間 (適合小專案)
   - 方案 B: 區分 `Models` 和 `ViewModels` (適合中大型專案)

2. **生成檔案時同步更新 using 指令**:
   - 創建 `HomeViewModel.cs` → 同時檢查所有引用它的檔案

3. **Razor View 必須完全匹配**:
   ```razor
   @* 命名空間必須與 ViewModel 實際定義完全一致 *@
   @model {DefaultNamespace}.{實際命名空間}.HomeViewModel
   ```

### Rule 5.1: 首頁必須有豐富內容

**問題**: 空的首頁或只有標題

```csharp
❌ 錯誤 - 空的首頁:
public IActionResult Index()
{
    return View();  // Controller 沒傳資料
}

// Views/Home/Index.cshtml
<h1>歡迎</h1>  // 只有標題，內容空洞

✅ 正確 - 豐富的首頁:
public IActionResult Index()
{
    var model = new DashboardViewModel
    {
        WelcomeMessage = "歡迎使用系統",
        Features = new List<FeatureCard>
        {
            new() { Title = "訂單管理", Icon = "fas fa-shopping-cart", Link = "/Order" },
            new() { Title = "用戶管理", Icon = "fas fa-users", Link = "/User" }
        },
        Statistics = new List<StatisticItem>
        {
            new() { Label = "總訂單", Value = "1,234", Icon = "fas fa-chart-line" },
            new() { Label = "活躍用戶", Value = "567", Icon = "fas fa-user-check" }
        }
    };
    return View(model);
}
```

**首頁必須包含**:
- ✅ 功能卡片 (根據功能清單生成,每個功能至少一張卡片)
- ✅ 統計數據 (至少 3-4 個統計項目)
- ✅ 最近活動 (至少 5 條示範記錄)
- ✅ 快速入口 (每個功能卡片都有「前往使用」按鈕)
- ✅ 視覺豐富 (使用 Bootstrap 卡片、圖示、色彩)

### Rule 5.1.0: 首頁統計數據 vs 功能按鈕 (2025-10-30 新增)

**問題**: HomeService 誤把功能按鈕當作統計數據生成!

**🔴 超高危險**: 首頁功能按鈕顯示成統計卡片,點擊無效!

#### **錯誤範例: 把按鈕混入統計數據**

```csharp
❌ 錯誤 - HomeService 生成了按鈕作為統計項目:

public Task<HomeViewModel> GetHomeViewModelAsync()
{
    var model = new HomeViewModel
    {
        WelcomeMessage = "歡迎使用企業入口網站",
        Statistics = new List<StatisticItem>
        {
            new StatisticItem { Label = "今日簽到", Value = "128" },
            new StatisticItem { Label = "本月出勤", Value = "3,452" },
            new StatisticItem { Label = "待處理請假", Value = "7" },
            new StatisticItem { Label = "簽到管理", Value = "" }  // ❌ 這是按鈕,不是統計!
        }
    };
    return Task.FromResult(model);
}
```

**結果**: 「簽到管理」顯示成第 4 個統計卡片,但裡面是空的,無法點擊!

#### **✅ 正確實作: 統計數據與功能按鈕分離**

**1. HomeViewModel 結構**:

```csharp
✅ 正確 - 分開定義統計和功能入口:

public class HomeViewModel
{
    public string? WelcomeMessage { get; set; }
    
    // 統計數據 (只包含數字/狀態)
    public List<StatisticItem>? Statistics { get; set; }
    
    // 功能入口 (包含按鈕資訊)
    public List<FeatureCardItem>? Features { get; set; }
}

public class StatisticItem
{
    public string? Label { get; set; }   // 例如: "今日簽到"
    public string? Value { get; set; }   // 例如: "128"
    public string? Icon { get; set; }    // 例如: "fas fa-users"
}

public class FeatureCardItem
{
    public string? Title { get; set; }        // 例如: "簽到管理"
    public string? Description { get; set; }  // 例如: "員工簽到簽退"
    public string? Icon { get; set; }         // 例如: "fas fa-sign-in-alt"
    public string? Controller { get; set; }   // 例如: "Attendance"
    public string? Action { get; set; }       // 例如: "Index"
    public string? ColorClass { get; set; }   // 例如: "primary"
}
```

**2. HomeService 正確實作**:

```csharp
✅ 正確 - 統計數據不包含功能按鈕:

public Task<HomeViewModel> GetHomeViewModelAsync()
{
    var model = new HomeViewModel
    {
        WelcomeMessage = "歡迎使用企業入口網站",
        
        // ✅ 統計數據: 只包含數字/狀態
        Statistics = new List<StatisticItem>
        {
            new StatisticItem 
            { 
                Label = "今日簽到", 
                Value = "128",
                Icon = "fas fa-user-check"
            },
            new StatisticItem 
            { 
                Label = "本月出勤", 
                Value = "3,452",
                Icon = "fas fa-calendar-alt"
            },
            new StatisticItem 
            { 
                Label = "待處理請假", 
                Value = "7",
                Icon = "fas fa-clock"
            }
        },
        
        // ✅ 功能入口: 獨立的功能卡片
        Features = new List<FeatureCardItem>
        {
            new FeatureCardItem
            {
                Title = "簽到管理",
                Description = "員工簽到簽退記錄",
                Icon = "fas fa-sign-in-alt",
                Controller = "Attendance",
                Action = "Index",
                ColorClass = "primary"
            },
            new FeatureCardItem
            {
                Title = "請假申請",
                Description = "線上請假審核",
                Icon = "fas fa-calendar-times",
                Controller = "Leave",
                Action = "Index",
                ColorClass = "info"
            }
        }
    };
    
    return Task.FromResult(model);
}
```

**3. Home/Index.cshtml 正確實作**:

```razor
✅ 正確 - 統計區塊與功能區塊分開:

@model HomeViewModel

<div class="container mt-4">
    <h1>@Model.WelcomeMessage</h1>
    
    <!-- 統計數據區塊 -->
    <div class="row mt-4">
        <h3 class="mb-3">統計概覽</h3>
        @if (Model?.Statistics != null)
        {
            foreach (var stat in Model.Statistics)
            {
                <div class="col-md-4 mb-3">
                    <div class="card shadow-sm">
                        <div class="card-body text-center">
                            <i class="@stat.Icon fa-3x text-primary mb-3"></i>
                            <h5 class="card-title">@stat.Label</h5>
                            <p class="display-4">@stat.Value</p>
                        </div>
                    </div>
                </div>
            }
        }
    </div>
    
    <!-- 功能入口區塊 (獨立,不在 Statistics 迴圈中) -->
    <div class="row mt-5">
        <h3 class="mb-3">快速功能</h3>
        @if (Model?.Features != null)
        {
            foreach (var feature in Model.Features)
            {
                <div class="col-md-6 col-lg-4 mb-4">
                    <div class="card h-100 shadow-sm">
                        <div class="card-body text-center">
                            <i class="@feature.Icon fa-4x text-@feature.ColorClass mb-3"></i>
                            <h4 class="card-title">@feature.Title</h4>
                            <p class="card-text">@feature.Description</p>
                            
                            <!-- ✅ 按鈕有實際功能 -->
                            <a asp-controller="@feature.Controller" 
                               asp-action="@feature.Action" 
                               class="btn btn-@feature.ColorClass btn-lg">
                                前往使用 <i class="fas fa-arrow-right"></i>
                            </a>
                        </div>
                    </div>
                </div>
            }
        }
    </div>
</div>
```

#### **檢查清單 (生成 HomeService 前必須確認)**

```
□ Statistics 列表只包含統計數據 (數字/狀態)
□ Statistics 的 Value 永遠不為空字串
□ 功能按鈕使用獨立的 Features 列表
□ Features 包含 Controller 和 Action 資訊
□ Home/Index.cshtml 分別渲染 Statistics 和 Features
□ 所有功能按鈕都有 asp-controller 和 asp-action
□ 統計卡片和功能卡片使用不同的佈局/樣式
□ 不會出現「Label 有值但 Value 為空」的統計項目
```

#### **關鍵原則**

1. **Statistics = 只看不點**: 只顯示數字/狀態,不包含互動元素
2. **Features = 可點擊操作**: 包含按鈕,必須有 Controller + Action
3. **永遠分開**: 統計數據和功能入口必須使用不同的資料結構和迴圈
4. **不要混淆**: 「簽到管理」是功能,不是統計;「今日簽到人數」才是統計

### Rule 5.1.2: 按鈕和連結必須有實際功能 (2025-10-30 新增)

**問題**: 按鈕只有文字和樣式,沒有任何功能

**🔴 超高危險**: 頁面看起來完整,但點擊任何按鈕都沒反應!

#### **常見錯誤: 按鈕沒有 href 或 onclick**

```razor
❌ 錯誤情況 1: 連結按鈕沒有 href

<!-- 只有樣式,沒有功能 -->
<a class="btn btn-primary">
    <i class="fas fa-sign-in-alt"></i> 簽到管理
</a>

<!-- 結果: 按鈕無法點擊,沒有任何反應 -->
```

```razor
❌ 錯誤情況 2: 表單按鈕沒有 type 或 action

<!-- 表單沒有 action -->
<form>
    <button class="btn btn-primary">登入</button>
</form>

<!-- 結果: 按下按鈕後沒有任何反應 -->
```

#### **✅ 正確實作: 每個按鈕都必須有功能**

**情況 A: 導航按鈕 (跳轉到其他頁面)**

```razor
✅ 正確 - 使用 asp-action 和 asp-controller

<!-- 首頁功能卡片的按鈕 -->
<a asp-controller="Attendance" asp-action="Index" class="btn btn-primary">
    <i class="fas fa-sign-in-alt"></i> 簽到管理
</a>

<!-- 或使用完整 URL -->
<a href="/Attendance/Index" class="btn btn-primary">
    <i class="fas fa-sign-in-alt"></i> 簽到管理
</a>

<!-- CRUD 頁面的新增按鈕 -->
<a asp-action="Create" class="btn btn-success">
    <i class="fas fa-plus"></i> 新增
</a>

<!-- 編輯按鈕 (需要傳遞 ID) -->
<a asp-action="Edit" asp-route-id="@item.Id" class="btn btn-warning btn-sm">
    <i class="fas fa-edit"></i> 編輯
</a>

<!-- 詳細資料按鈕 -->
<a asp-action="Details" asp-route-id="@item.Id" class="btn btn-info btn-sm">
    <i class="fas fa-eye"></i> 詳細
</a>
```

**情況 B: 表單提交按鈕**

```razor
✅ 正確 - 表單必須有 asp-action 和 method

<!-- 登入表單 -->
<form asp-controller="Auth" asp-action="Login" method="post">
    <div class="mb-3">
        <label asp-for="Username" class="form-label">使用者名稱</label>
        <input asp-for="Username" class="form-control" />
        <span asp-validation-for="Username" class="text-danger"></span>
    </div>
    
    <div class="mb-3">
        <label asp-for="Password" class="form-label">密碼</label>
        <input asp-for="Password" type="password" class="form-control" />
        <span asp-validation-for="Password" class="text-danger"></span>
    </div>
    
    <button type="submit" class="btn btn-primary w-100">
        <i class="fas fa-sign-in-alt"></i> 登入
    </button>
</form>

<!-- Create/Edit 表單 -->
<form asp-action="Create" method="post">
    <div asp-validation-summary="ModelOnly" class="text-danger"></div>
    
    <!-- 表單欄位 -->
    <div class="mb-3">
        <label asp-for="Name" class="form-label">名稱</label>
        <input asp-for="Name" class="form-control" />
        <span asp-validation-for="Name" class="text-danger"></span>
    </div>
    
    <div class="form-group">
        <button type="submit" class="btn btn-primary">
            <i class="fas fa-save"></i> 儲存
        </button>
        <a asp-action="Index" class="btn btn-secondary">
            <i class="fas fa-times"></i> 取消
        </a>
    </div>
</form>
```

**情況 C: 刪除按鈕 (需要確認)**

```razor
✅ 正確 - 使用 JavaScript 確認

<!-- 方案 1: 使用 form + onclick 確認 -->
<form asp-action="Delete" asp-route-id="@item.Id" method="post" 
      style="display: inline;"
      onsubmit="return confirm('確定要刪除這筆資料嗎?');">
    <button type="submit" class="btn btn-danger btn-sm">
        <i class="fas fa-trash"></i> 刪除
    </button>
</form>

<!-- 方案 2: 使用 a 標籤 + onclick -->
<a href="#" 
   onclick="if(confirm('確定要刪除嗎?')) { document.getElementById('deleteForm_@item.Id').submit(); } return false;"
   class="btn btn-danger btn-sm">
    <i class="fas fa-trash"></i> 刪除
</a>
<form id="deleteForm_@item.Id" 
      asp-action="Delete" 
      asp-route-id="@item.Id" 
      method="post" 
      style="display:none;">
</form>
```

**情況 D: 返回按鈕**

```razor
✅ 正確 - 返回到列表頁

<a asp-action="Index" class="btn btn-secondary">
    <i class="fas fa-arrow-left"></i> 返回列表
</a>

<!-- 或返回上一頁 -->
<a href="javascript:history.back()" class="btn btn-secondary">
    <i class="fas fa-arrow-left"></i> 返回
</a>
```

#### **🔴 強制檢查清單 (生成 View 前必檢查)**

```
每個 Razor View 生成前必須確認:

□ 所有 <a> 標籤都有 href 或 asp-action
  ✓ 導航按鈕: asp-controller 和 asp-action
  ✓ 編輯/詳細: asp-route-id="@item.Id"
  ✓ 返回按鈕: asp-action="Index"

□ 所有 <form> 標籤都有 asp-action 和 method
  ✓ 登入表單: asp-action="Login" method="post"
  ✓ Create/Edit: asp-action="Create" method="post"
  ✓ 刪除表單: asp-action="Delete" method="post"

□ 所有 <button> 標籤都有 type 屬性
  ✓ 提交按鈕: type="submit"
  ✓ 取消按鈕: 改用 <a> 標籤

□ 所有輸入欄位都有 asp-for 和驗證
  ✓ <input asp-for="Name" class="form-control" />
  ✓ <span asp-validation-for="Name" class="text-danger"></span>

□ 刪除按鈕都有確認提示
  ✓ onsubmit="return confirm('確定要刪除嗎?');"
```

#### **常見頁面的按鈕實作範例**

**首頁 (Home/Index.cshtml)**:

```razor
@model DashboardViewModel

<div class="container mt-4">
    <h1 class="mb-4">歡迎使用企業入口網站</h1>
    
    <!-- 功能卡片 - 每個都必須可點擊 -->
    <div class="row">
        @foreach(var feature in Model.Features)
        {
            <div class="col-md-4 mb-4">
                <div class="card h-100 shadow-sm">
                    <div class="card-body text-center">
                        <i class="@feature.Icon fa-3x text-primary mb-3"></i>
                        <h5 class="card-title">@feature.Title</h5>
                        <p class="card-text">@feature.Description</p>
                        
                        <!-- ✅ 按鈕必須有實際連結 -->
                        <a href="@feature.Link" class="btn btn-primary">
                            前往使用 <i class="fas fa-arrow-right"></i>
                        </a>
                    </div>
                </div>
            </div>
        }
    </div>
</div>
```

**列表頁 (Attendance/Index.cshtml)**:

```razor
@model List<AttendanceViewModel>

<div class="container mt-4">
    <div class="d-flex justify-content-between align-items-center mb-3">
        <h1>簽到管理</h1>
        <!-- ✅ 新增按鈕必須有 asp-action -->
        <a asp-action="Create" class="btn btn-success">
            <i class="fas fa-plus"></i> 新增簽到記錄
        </a>
    </div>
    
    <table class="table table-striped">
        <thead>
            <tr>
                <th>姓名</th>
                <th>簽到時間</th>
                <th>操作</th>
            </tr>
        </thead>
        <tbody>
            @foreach(var item in Model)
            {
                <tr>
                    <td>@item.UserName</td>
                    <td>@item.CheckInTime.ToString("yyyy-MM-dd HH:mm")</td>
                    <td>
                        <!-- ✅ 所有操作按鈕都必須有功能 -->
                        <a asp-action="Details" asp-route-id="@item.Id" 
                           class="btn btn-info btn-sm">
                            <i class="fas fa-eye"></i> 詳細
                        </a>
                        <a asp-action="Edit" asp-route-id="@item.Id" 
                           class="btn btn-warning btn-sm">
                            <i class="fas fa-edit"></i> 編輯
                        </a>
                        <form asp-action="Delete" asp-route-id="@item.Id" 
                              method="post" style="display:inline;"
                              onsubmit="return confirm('確定要刪除這筆記錄嗎?');">
                            <button type="submit" class="btn btn-danger btn-sm">
                                <i class="fas fa-trash"></i> 刪除
                            </button>
                        </form>
                    </td>
                </tr>
            }
        </tbody>
    </table>
</div>
```

#### **最佳實踐總結**

1. **導航按鈕**: 一律使用 `asp-action` 和 `asp-controller`
2. **表單提交**: 一律使用 `<form>` + `type="submit"` 按鈕
3. **刪除操作**: 一律使用 POST + JavaScript 確認
4. **返回按鈕**: 使用 `asp-action="Index"` 或 `javascript:history.back()`
5. **參數傳遞**: 使用 `asp-route-id="@item.Id"`

### Rule 5.2: 禁止使用 HttpContext.Session

**問題**: `Session has not been configured`

```csharp
❌ 絕對禁止:
public IActionResult Index()
{
    var userName = HttpContext.Session.GetString("User");
    ViewBag.UserName = userName;
    return View();
}

✅ 替代方案 (選擇一種):

// 方案 1: 使用固定文字
public IActionResult Index()
{
    ViewBag.WelcomeMessage = "歡迎使用系統！";
    return View();
}

// 方案 2: 使用 Service
private readonly IAuthService _authService;

public HomeController(IAuthService authService)
{
    _authService = authService;
}

public IActionResult Index()
{
    var currentUser = _authService.GetCurrentUser();
    ViewBag.UserName = currentUser?.Name ?? "訪客";
    return View();
}

// 方案 3: 直接在 Model 中設定
public IActionResult Index()
{
    var model = new HomeViewModel
    {
        UserName = "示範使用者"
    };
    return View(model);
}
```

**原因**:
- Session 需要額外的中介軟體配置 (`AddDistributedMemoryCache`, `AddSession`, `UseSession`)
- 基礎專案中未包含 Session 配置
- 使用 Session 會導致 100% 執行時期錯誤

### Rule 5.3: 必須包含 Error.cshtml

**問題**: ExceptionHandler 404 錯誤

```
❌ 缺少 Error.cshtml 會導致:
- 應用程式錯誤時找不到錯誤頁面
- ExceptionHandler middleware 返回 404

✅ 必須生成:
Views/Shared/Error.cshtml

最小範例:
@model ErrorViewModel
<h1>發生錯誤</h1>
<p>@Model.ErrorMessage</p>
```

**規則**:
- ✅ 必須生成 `Views/Shared/Error.cshtml`
- ✅ 必須有對應的 `ErrorViewModel`
- ✅ ErrorController 必須有 Error Action

### Rule 5.4: Interface 必須有 Implementation

**問題**: Unable to resolve service

```csharp
❌ 錯誤 - 只有 Interface:
public interface INavigationService
{
    List<MenuItem> GetMenuItems();
}
// 缺少 NavigationService.cs ← 導致 DI 失敗

✅ 正確 - Interface + Implementation:
// INavigationService.cs
public interface INavigationService
{
    List<MenuItem> GetMenuItems();
}

// NavigationService.cs
public class NavigationService : INavigationService
{
    public List<MenuItem> GetMenuItems()
    {
        return new List<MenuItem>
        {
            new MenuItem { Name = "首頁", Url = "/" },
            new MenuItem { Name = "關於", Url = "/Home/About" }
        };
    }
}
```

**規則**:
- ✅ 每個 `IXxxService` 介面必須有對應的 `XxxService` 實作
- ✅ Implementation 必須實作 Interface 的所有方法
- ✅ Implementation 必須是 public class

### Rule 5.5: Service 必須有示範資料

**問題**: Service 只有空方法或 TODO 註解

```csharp
❌ 錯誤 - 空的 Service:
public class OrderService : IOrderService
{
    public async Task<List<Order>> GetOrdersAsync()
    {
        // TODO: 實作
        return new List<Order>();
    }
}

✅ 正確 - 使用記憶體資料模擬:
public class OrderService : IOrderService
{
    // 使用靜態 List 模擬資料庫
    private static readonly List<Order> _orders = new();
    private static int _nextId = 1;

    public OrderService()
    {
        // 初始化示範資料
        if (!_orders.Any())
        {
            _orders.AddRange(new[]
            {
                new Order { Id = _nextId++, CustomerName = "張三", Total = 1500, CreatedAt = DateTime.Now.AddDays(-5) },
                new Order { Id = _nextId++, CustomerName = "李四", Total = 2300, CreatedAt = DateTime.Now.AddDays(-3) },
                new Order { Id = _nextId++, CustomerName = "王五", Total = 1800, CreatedAt = DateTime.Now.AddDays(-1) },
                new Order { Id = _nextId++, CustomerName = "趙六", Total = 3200, CreatedAt = DateTime.Now }
            });
        }
    }

    public async Task<List<Order>> GetOrdersAsync()
    {
        await Task.CompletedTask;
        return _orders.OrderByDescending(x => x.CreatedAt).ToList();
    }

    public async Task<Order?> GetOrderByIdAsync(int id)
    {
        await Task.CompletedTask;
        return _orders.FirstOrDefault(x => x.Id == id);
    }

    public async Task<OperationResult> CreateOrderAsync(CreateOrderDto dto)
    {
        await Task.CompletedTask;
        var order = new Order
        {
            Id = _nextId++,
            CustomerName = dto.CustomerName,
            Total = dto.Total,
            CreatedAt = DateTime.Now
        };
        _orders.Add(order);
        return OperationResult.Success("建立成功");
    }
}
```

**規則**:
- ✅ 使用靜態 `List<T>` 作為記憶體資料庫
- ✅ 初始化至少 3-5 筆示範資料
- ✅ 實作完整的 CRUD 方法 (Get, GetById, Create, Update, Delete)
- ✅ 使用 `_nextId++` 自動產生 ID
- ✅ 不要留下 TODO 註解

### Rule 5.6: CRUD 頁面必須完整

**問題**: 列表頁面只有標題,沒有搜尋、表格、分頁

```razor
❌ 錯誤 - 空的列表頁面:
<h1>訂單列表</h1>
<p>暫無資料</p>

✅ 正確 - 完整的列表頁面:
@model List<OrderViewModel>

<div class="container mt-4">
    <!-- 標題 + 新增按鈕 -->
    <div class="row mb-4">
        <div class="col-md-6">
            <h2><i class="fas fa-list me-2"></i>訂單管理</h2>
        </div>
        <div class="col-md-6 text-end">
            <a asp-action="Create" class="btn btn-success btn-lg rounded-pill">
                <i class="fas fa-plus me-2"></i>新增訂單
            </a>
        </div>
    </div>

    <!-- 搜尋列 -->
    <div class="card shadow-sm mb-4">
        <div class="card-body">
            <form method="get" class="row g-3">
                <div class="col-md-9">
                    <input type="text" name="keyword" class="form-control" 
                           placeholder="搜尋關鍵字..." value="@ViewBag.Keyword" />
                </div>
                <div class="col-md-3">
                    <button type="submit" class="btn btn-primary w-100">
                        <i class="fas fa-search me-2"></i>搜尋
                    </button>
                </div>
            </form>
        </div>
    </div>

    <!-- 資料表格 -->
    @if (Model != null && Model.Any())
    {
        <div class="card shadow-sm">
            <div class="card-body p-0">
                <table class="table table-hover mb-0">
                    <thead class="table-light">
                        <tr>
                            <th>訂單編號</th>
                            <th>客戶名稱</th>
                            <th>金額</th>
                            <th>建立時間</th>
                            <th class="text-center">操作</th>
                        </tr>
                    </thead>
                    <tbody>
                        @foreach (var order in Model)
                        {
                            <tr>
                                <td>@order.Id</td>
                                <td>@order.CustomerName</td>
                                <td>@order.Total.ToString("C")</td>
                                <td>@order.CreatedAt.ToString("yyyy/MM/dd")</td>
                                <td class="text-center">
                                    <a asp-action="Details" asp-route-id="@order.Id" 
                                       class="btn btn-sm btn-info">查看</a>
                                    <a asp-action="Edit" asp-route-id="@order.Id" 
                                       class="btn btn-sm btn-warning">編輯</a>
                                    <button onclick="if(confirm('確定刪除?')) location.href='@Url.Action("Delete", new { id = order.Id })'" 
                                            class="btn btn-sm btn-danger">刪除</button>
                                </td>
                            </tr>
                        }
                    </tbody>
                </table>
            </div>
        </div>

        <!-- 分頁 -->
        <nav class="mt-4">
            <ul class="pagination justify-content-center">
                <li class="page-item @(ViewBag.CurrentPage == 1 ? "disabled" : "")">
                    <a class="page-link" href="?page=@(ViewBag.CurrentPage - 1)">上一頁</a>
                </li>
                @for (int i = 1; i <= ViewBag.TotalPages; i++)
                {
                    <li class="page-item @(i == ViewBag.CurrentPage ? "active" : "")">
                        <a class="page-link" href="?page=@i">@i</a>
                    </li>
                }
                <li class="page-item @(ViewBag.CurrentPage == ViewBag.TotalPages ? "disabled" : "")">
                    <a class="page-link" href="?page=@(ViewBag.CurrentPage + 1)">下一頁</a>
                </li>
            </ul>
        </nav>
    }
    else
    {
        <div class="alert alert-info">
            <i class="fas fa-info-circle"></i> 目前沒有資料
        </div>
    }
</div>
```

**規則**:
- ✅ Index 頁面必須有: 標題、新增按鈕、搜尋列、資料表格、操作按鈕、分頁
- ✅ Create/Edit 頁面必須有: 完整表單、所有欄位、驗證、儲存/取消按鈕
- ✅ Details 頁面必須有: 所有欄位展示、編輯/返回按鈕
- ✅ Delete 使用 JavaScript confirm 確認
- ✅ 至少 3-5 筆示範資料

---

## 6. Service DI 註冊規則

### 🔴 適用階段: DeveloperAgent

### ⚠️ 真實錯誤案例 (2025-10-30)

```
❌ 錯誤: 生成了 INavigationService + NavigationService，但忘記輸出 service-registration
結果: System.InvalidOperationException: Unable to resolve service for type 
      'MyEnterpriseApp.Services.INavigationService' while attempting to activate 
      'MyEnterpriseApp.Controllers.HomeController'.

原因: HomeController 建構函數注入了 INavigationService:
      public HomeController(INavigationService navigationService) { ... }
      
      但是 Program.cs 中沒有註冊:
      builder.Services.AddScoped<INavigationService, NavigationService>(); ← 缺少這行

影響: 應用程式啟動後，訪問任何需要該 Service 的頁面都會崩潰
      ExceptionHandler 也會因為相同問題返回 404 錯誤

修正: 必須在生成所有檔案後，輸出 ```service-registration 區塊
```

### 🔴🔴🔴 極為重要 - 100% 導致執行失敗 🔴🔴🔴

**如果你生成了任何 Service (IXxxService + XxxService)，你必須:**

1. ✅ **在所有檔案輸出完畢後**，輸出 ````service-registration` 區塊
2. ✅ **列出所有生成的 Service** (不要遺漏任何一個)
3. ✅ **檢查每個 Controller 建構函數**，確保注入的 Service 都已列出

**這不是可選的，這是強制的！否則應用程式 100% 執行失敗！**

### Rule 4.1: 必須輸出 service-registration 區塊

**問題**: Controller 注入的 Service 未註冊導致 `Unable to resolve service`

```
❌ 錯誤 - 忘記輸出註冊:
生成了:
- IOrderService.cs ✅
- OrderService.cs ✅
- OrderController.cs (注入 IOrderService) ✅
但是: 沒有輸出 ```service-registration 區塊 ❌

結果: 執行時期錯誤 100%

✅ 正確 - 必須輸出:
在所有檔案輸出完畢後，輸出:

```service-registration
// 請將以下程式碼添加到 Program.cs 的 builder.Services 區塊中:
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<INavigationService, NavigationService>();
builder.Services.AddScoped<IAuthService, AuthService>();
```
```

### Rule 4.2: Service 註冊檢查清單

**在輸出 ```service-registration 前，請仔細檢查**:

```
🔴 強制檢查項目 (漏掉任何一項都會導致執行失敗):

- [ ] 我生成了 IXxxService.cs 和 XxxService.cs
      → 我必須在 ```service-registration 中添加 AddScoped<IXxxService, XxxService>()

- [ ] 任何 Controller 的建構函數注入了 Service
      → 我必須確保該 Service 已在 ```service-registration 中列出
      
      範例: HomeController(INavigationService nav, IAuthService auth)
      → 必須註冊: INavigationService 和 IAuthService

- [ ] 我生成了多個 Service
      → 我必須在 ```service-registration 中列出**所有** Service (一個都不能少)

- [ ] 我檢查了每個 Controller 的建構函數
      → 確保所有注入的 Service 都已列出

- [ ] 沒有生成任何 Service
      → 不需要輸出 ```service-registration 區塊
```

**真實案例提醒**:
```
❌ 生成了:
- INavigationService.cs ✅
- NavigationService.cs ✅  
- HomeController.cs (注入 INavigationService) ✅
- 忘記輸出 ```service-registration ❌

結果: Unable to resolve service for type 'INavigationService'
      應用程式無法啟動，所有頁面都崩潰

✅ 正確做法:
在所有檔案之後，必須輸出:

```service-registration
builder.Services.AddScoped<INavigationService, NavigationService>();
```
```

### Rule 4.3: Service 註冊格式

```csharp
✅ 正確格式:
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<INavigationService, NavigationService>();
builder.Services.AddTransient<IEmailService, EmailService>();
builder.Services.AddSingleton<IConfigService, ConfigService>();

❌ 錯誤格式:
Services.AddScoped<IOrderService, OrderService>();  // 缺少 builder.
AddScoped<IOrderService, OrderService>();  // 缺少 builder.Services.
builder.Services.AddScoped<IOrderService>();  // 缺少 Implementation
```

---

## 7. 範例程式碼使用規則

### 🔴 適用階段: DeveloperAgent

### Rule 5.1: 範例僅供參考格式

```
🔴🔴🔴 極為重要 🔴🔴🔴

Prompt 中的所有程式碼範例 (ItemController, ItemService, DashboardViewModel 等)
僅供參考格式和語法規範使用，絕對不是要您複製這些範例！

❌ 錯誤理解:
"Prompt 有 ItemController 範例，所以我要生成 ItemController.cs"

✅ 正確理解:
"Prompt 的 ItemController 範例教我如何寫 Controller"
"我應該根據功能清單生成對應的 Controller"
"功能清單有「訂單管理」→ 我生成 OrderController"
```

### Rule 5.2: 功能清單才是實作依據

**對照表**:

| 功能清單內容 | ✅ 應該生成 | ❌ 不要生成 |
|------------|----------|-----------|
| 訂單管理功能 | OrderController, OrderService | ItemController |
| 用戶管理功能 | UserController, UserService | ItemController |
| 產品管理功能 | ProductController, ProductService | ItemController |
| 報表功能 | ReportController, ReportService | DashboardController |

**規則**:
- ✅ 只實作功能清單中列出的功能
- ✅ 根據功能名稱決定 Controller/Service 名稱
- ❌ 不要複製範例中的 Item/Dashboard 相關程式碼
- ❌ 不要憑空創造功能清單中沒有的功能

---

## 8. UI 設計應用規則

### 🔴 適用階段: DeveloperAgent

### Rule 6.1: 必須完全遵循 UI 設計規格

**UI 設計包含**:
- `designSystem`: 配色、字體、間距、圓角、陰影
- `pages`: 每個頁面的詳細設計

**必須套用**:

```razor
❌ 錯誤 - 忽略 UI 設計:
<div class="card">
    <div class="card-header">
        <h3>登入</h3>
    </div>
</div>

✅ 正確 - 套用 UI 設計:
@* UI 設計指定: containerClass: "card shadow-lg rounded-3 border-0" *@
@* UI 設計指定: headerClass: "card-header bg-primary text-white text-center py-4" *@
@* UI 設計指定: icon: "fas fa-sign-in-alt" *@

<div class="card shadow-lg rounded-3 border-0">
    <div class="card-header bg-primary text-white text-center py-4">
        <h3><i class="fas fa-sign-in-alt me-2"></i>會員登入</h3>
    </div>
    <div class="card-body p-4">
        <!-- 表單內容 -->
    </div>
</div>
```

### Rule 6.2: UI 設計元素檢查清單

```
在生成 Razor 視圖前，檢查 UI 設計:

- [ ] 配色: 我使用了 designSystem.colors 中定義的顏色
- [ ] 按鈕: 我使用了設計中指定的 buttonClass (btn-primary, btn-lg, rounded-pill 等)
- [ ] 卡片: 我使用了設計中的 containerClass 和 cardClass
- [ ] 圖示: 我使用了設計中指定的 Font Awesome 圖示
- [ ] 間距: 我使用了設計中的 spacing (py-4, px-3, mb-3 等)
- [ ] 圓角: 我使用了設計中的 borderRadius (rounded-3, rounded-pill 等)
- [ ] 陰影: 我使用了設計中的 shadows (shadow-sm, shadow-lg 等)
```

### Rule 6.3: 響應式設計

```razor
✅ 必須使用 Bootstrap Grid:
<div class="container">
    <div class="row">
        <div class="col-12 col-md-6 col-lg-4">
            <!-- 內容 -->
        </div>
    </div>
</div>

❌ 不要使用固定寬度:
<div style="width: 800px;">
```

---

## 9. 完整性檢查清單

### 🔴 適用所有階段

### 輸出前檢查 (ArchitectAgent):

```
- [ ] features 陣列中的每個 name 都與中介文件的 FunctionalModule.Name 完全一致
- [ ] 沒有遺漏中介文件中的任何功能
- [ ] 沒有新增中介文件中沒有的功能
- [ ] 每個 feature 都有完整的 relatedControllers, relatedServices, relatedModels, relatedViews
- [ ] Description 忠實反映中介文件的內容
```

### 輸出前檢查 (DeveloperAgent):

```
語法正確性:
- [ ] 所有 Model 的 string 屬性都已初始化或標記為可空
- [ ] 所有 Razor 視圖都使用 ?. 和 ?? 進行 null 檢查
- [ ] 所有 Controller Action 都返回適當的 IActionResult

執行時期錯誤預防:
- [ ] 沒有使用 HttpContext.Session
- [ ] 已生成 Views/Shared/Error.cshtml
- [ ] 每個 Interface 都有對應的 Implementation

Service DI:
- [ ] 每個 Service 都有 Interface 和 Implementation
- [ ] 已輸出 ```service-registration 區塊列出所有 Service
- [ ] Controller 注入的 Service 都已在 ```service-registration 中列出

功能實作:
- [ ] 只實作功能清單中的功能
- [ ] 沒有複製範例程式碼 (Item, Dashboard 等)
- [ ] Controller/Service 名稱與功能清單對應

UI 設計:
- [ ] 已套用 UI 設計的配色、按鈕、卡片樣式
- [ ] 已使用設計中指定的 Font Awesome 圖示
- [ ] 已使用 Bootstrap Grid 實現響應式設計

📄 PDF 報表功能 (依功能清單決定):
- [ ] 檢查功能清單是否提到 PDF/下載/匯出/報表/列印
- [ ] 如果有提到: 建立 IPdfService 和 PdfService
- [ ] 如果有提到: Controller 注入 IPdfService
- [ ] 如果有提到: 加入 ExportPdf Action
- [ ] 如果有提到: View 加入下載按鈕
- [ ] 如果有提到: Program.cs 註冊 IPdfService
- [ ] 如果沒提到: 不需要生成 PDF 功能
```

---

## 10. 輸出格式規則

### 🔴 適用階段: DeveloperAgent

### Rule 9.1: aiagent-file 格式要求

**問題**: 檔案格式錯誤導致無法解析

```
❌ 錯誤格式:
```csharp
public class HomeController : Controller
{
    ...
}
```

✅ 正確格式:
```aiagent-file
Path: Controllers/HomeController.cs
Type: Controller
Description: 首頁控制器
Dependencies: Microsoft.AspNetCore.Mvc
---
using Microsoft.AspNetCore.Mvc;

namespace ProjectName.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
```
```

**規則**:
- ✅ 開始標記必須是 \`\`\`aiagent-file (不是 \`\`\`csharp 或 \`\`\`cs)
- ✅ 必須有 Path: 和 Type: 兩行 metadata
- ✅ 必須有 `---` 分隔線
- ✅ 必須有完整的程式碼內容
- ✅ 必須有 \`\`\` 結束標記

**有效的 Type 值**:
- Controller
- ServiceInterface
- ServiceImplementation
- Model
- ViewModel
- DTO
- View

### Rule 8.2: service-registration 區塊要求

**問題**: Service 未註冊導致 DI 失敗

```
❌ 錯誤 - 忘記輸出註冊:
生成了 IOrderService + OrderService
但沒有 ```service-registration 區塊
→ 執行時期 100% 錯誤

✅ 正確 - 必須輸出:
在所有檔案輸出完畢後:

```service-registration
// 請將以下程式碼添加到 Program.cs 的 builder.Services 區塊中:
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<INavigationService, NavigationService>();
builder.Services.AddScoped<IAuthService, AuthService>();
```
```

**規則**:
- ✅ 生成任何 Service 都必須輸出 \`\`\`service-registration 區塊
- ✅ 區塊必須在所有檔案之後
- ✅ 必須列出所有生成的 Service (Interface + Implementation)
- ✅ 格式: `builder.Services.AddScoped<IXxxService, XxxService>();`

### Rule 8.3: 輸出檢查清單

**在開始輸出前,請確認**:

```
- [ ] 我了解必須使用 ```aiagent-file 格式
- [ ] 我了解每個檔案都要有 Path: 和 Type:
- [ ] 我了解要有 --- 分隔線
- [ ] 我了解生成 Service 後必須輸出 ```service-registration
- [ ] 我不會輸出 Program.cs, .csproj, appsettings.json (已存在)
- [ ] 我不會輸出 _Layout.cshtml, _ViewStart.cshtml (已存在)
- [ ] 我會根據功能清單生成對應的檔案
- [ ] 我會在最後輸出 service-registration 區塊
```

---

## 📌 重要提醒

### 優先級排序

1. **🔴 最高優先級** - 功能名稱精確匹配 (否則實作錯功能)
2. **🔴 最高優先級** - Service DI 註冊 (否則 100% 執行失敗)
3. **🔴 最高優先級** - 禁止使用 Session (否則 100% 執行失敗)
4. **🟠 高優先級** - 語法正確性 (否則編譯失敗)
5. **🟠 高優先級** - Interface + Implementation (否則 DI 失敗)
6. **🟡 中優先級** - UI 設計應用 (影響美觀)
7. **🟡 中優先級** - 範例程式碼誤用 (影響功能正確性)

### 如果發生衝突

```
功能清單 > 範例程式碼
中介文件 > 自己的想像
UI 設計規格 > 自己的審美
```

---

## 11. PDF 報表生成規則

### 🔴 適用階段: DeveloperAgent (依功能清單決定)

### Rule 11.1: 依功能清單決定是否生成 PDF 功能

**觸發條件**: 功能清單中明確提到「PDF」、「下載」、「匯出」、「報表」、「列印」等關鍵字

**判斷流程**:
```
1. 讀取功能清單 (Feature List) 中的功能描述
2. 檢查是否包含: PDF、下載、匯出、報表、列印
3. 如果有 → 生成 PDF 下載功能
4. 如果沒有 → 不需要生成 PDF 功能
```

**適用模組**: 功能清單中提到 PDF/下載/匯出/報表 的模組

**必要檔案**:
```
Services/IPdfService.cs      - PDF 服務介面
Services/PdfService.cs       - PDF 服務實作 (使用 QuestPDF)
```

### Rule 11.2: 必要的 NuGet 套件

**在 .csproj 中必須加入**:
```xml
<PackageReference Include="QuestPDF" Version="2024.3.10" />
```

### Rule 11.3: IPdfService 介面規範

```csharp
using System.Collections.Generic;
using {{DefaultNamespace}}.Models;

namespace {{DefaultNamespace}}.Services
{
    public interface IPdfService
    {
        byte[] GenerateSalaryReportPdf(List<SalaryRecord> records, string? startDate, string? endDate);
        byte[] GenerateFormQueryReportPdf(List<FormQueryResultItem> records, string? startDate, string? endDate);
        // 根據模組需求擴展...
    }
}
```

### Rule 11.4: PdfService 必要實作

```csharp
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace {{DefaultNamespace}}.Services
{
    public class PdfService : IPdfService
    {
        public PdfService()
        {
            // 必須設定 QuestPDF 社群授權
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

                    // 頁首：標題、查詢期間、列印日期
                    page.Header().Element(c => ComposeHeader(c, "報表標題", startDate, endDate));

                    // 內容：資料表格
                    page.Content().Element(c => ComposeContent(c, records));

                    // 頁尾：頁碼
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
    }
}
```

### Rule 11.5: Controller 必須加入 ExportPdf Action

```csharp
[HttpPost]
public IActionResult ExportPdf()
{
    var recordsJson = TempData["QueryRecords"] as string;
    var startDate = TempData["StartDate"] as string;
    var endDate = TempData["EndDate"] as string;

    TempData.Keep("QueryRecords");
    TempData.Keep("StartDate");
    TempData.Keep("EndDate");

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

### Rule 11.6: View 必須加入下載按鈕

```razor
@if (Model?.Results != null && Model.Results.Any())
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

### Rule 11.7: Program.cs 必須註冊 IPdfService

```csharp
// 📄 註冊 PdfService (生成 PDF 報表)
builder.Services.AddScoped<IPdfService, PdfService>();
```

### Rule 11.8: PDF 報表必要元素

```
✅ 報表標題
✅ 查詢期間 (開始日期 ~ 結束日期)
✅ 列印日期時間
✅ 資料表格 (含表頭)
✅ 數值欄位靠右對齊
✅ 合計列 (若有數值欄位)
✅ 頁碼 (第 X 頁，共 Y 頁)
```

### 🔴 PDF 功能檢查清單 (僅當功能清單要求時適用)

**前提條件**: 功能清單中包含「PDF」、「下載」、「匯出」、「報表」、「列印」關鍵字

```
□ 確認功能清單中有提到 PDF/下載/匯出/報表 功能
□ .csproj 已加入 QuestPDF 套件引用
□ 已建立 Services/IPdfService.cs
□ 已建立 Services/PdfService.cs
□ PdfService 建構子設定 LicenseType.Community
□ Controller 注入 IPdfService
□ Controller 加入 ExportPdf Action
□ POST 查詢時將結果存入 TempData
□ View 加入「下載 PDF」按鈕
□ Program.cs 註冊 IPdfService
```

**詳細規範**: 請參考 [PDF_GENERATION_RULES.md](PDF_GENERATION_RULES.md)

---

## 🎯 總結

**記住這四個核心原則**:

1. **精確匹配**: 功能名稱必須與中介文件完全一致
2. **預防錯誤**: 避免所有會導致執行時期錯誤的寫法
3. **完整實作**: Interface + Implementation + DI 註冊 + UI 設計
4. **依功能清單決定**: PDF 下載功能只有在功能清單明確提到時才生成

**遵循這些規則，可以避免 90% 以上的常見錯誤！**
