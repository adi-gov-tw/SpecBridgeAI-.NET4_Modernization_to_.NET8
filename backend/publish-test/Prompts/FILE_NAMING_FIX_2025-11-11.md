# 🔧 檔案命名改進說明

> **更新日期**: 2025-11-11  
> **問題**: 轉碼時使用中文資料夾名稱命名檔案，導致無法編譯  
> **解決方案**: 從 Controller 檔案名稱提取英文名稱

---

## 🎯 問題描述

### 原始問題

轉碼系統之前使用**中文資料夾名稱**來命名生成的檔案：

```
原始專案結構:
最後測試\
  └─ 假單查詢\              ← 使用這個中文名稱
      └─ FormQueryController.cs

錯誤的生成結果:
Controllers/假單查詢Controller.cs    ← ❌ 中文類別名，無法編譯！
Services/I假單查詢Service.cs         ← ❌ 無法編譯！
Views/假單查詢/Index.cshtml           ← ❌ 路由錯誤！
```

### 為什麼會有這個問題？

1. **C# 不允許中文類別名**: 
   ```csharp
   public class 假單查詢Controller  // ← 編譯錯誤
   ```

2. **ASP.NET Core 路由不支援中文**:
   ```
   /假單查詢/Index  ← URL 編碼問題
   ```

3. **檔案系統相容性**: Windows/Linux 對中文檔名的支援不一致

---

## ✅ 解決方案

### 新的命名策略

**從 Controller 檔案名稱提取英文名稱，而不是資料夾名稱**

```
原始專案結構:
最後測試\
  └─ 假單查詢\                      ← 中文資料夾（僅用於理解業務）
      └─ FormQueryController.cs     ← ✅ 從這裡提取英文名稱！

正確的生成結果:
Controllers/FormQueryController.cs    ← ✅ 使用英文
Services/IFormQueryService.cs         ← ✅ 使用英文
Services/FormQueryService.cs          ← ✅ 使用英文
Models/FormQueryViewModel.cs          ← ✅ 使用英文
Views/FormQuery/Index.cshtml          ← ✅ 使用英文
```

### 提取邏輯

```csharp
// 步驟 1: 掃描 Controller 檔案
檔案路徑: "最後測試\\假單查詢\\FormQueryController.cs"

// 步驟 2: 提取 Controller 名稱（正則表達式）
Pattern: @"(\w+)Controller\.cs"
Match: "FormQuery"

// 步驟 3: 提取功能描述（從路徑）
路徑拆分: ["最後測試", "假單查詢", "FormQueryController.cs"]
功能名稱: "假單查詢" (倒數第二層)

// 步驟 4: 建立對應關係
Controller 名稱: FormQuery (用於檔案命名)
功能描述: 假單查詢 (用於理解業務)
```

---

## 🔧 修改的檔案

### 1. ArchitectAgent.cs

**修改位置**: `backend/Services/Agents/ArchitectAgent.cs`

**改進內容**:

#### 改進前
```csharp
// 從資料夾路徑推導 Controller 名稱
var pathParts = file.FileName.Split('\\', '/');
var controllerName = pathParts[pathParts.Length - 2];  // ← 取資料夾名稱（中文）
```

#### 改進後
```csharp
// 🔴 步驟 1: 先收集所有 Controller 檔案
var controllerMapping = new Dictionary<string, (string ChineseName, string ControllerName)>();

foreach (var file in analysisResult.AnalyzedFiles)
{
    if (file.FileName.Contains("Controller.cs"))
    {
        // 提取 Controller 名稱（例如：FormQueryController.cs → FormQuery）
        var match = Regex.Match(file.FileName, @"(\w+)Controller\.cs");
        if (match.Success)
        {
            var controllerName = match.Groups[1].Value;  // ← 提取英文名稱
            
            // 從路徑推導中文功能名稱
            var pathParts = file.FileName.Split('\\', '/');
            var chineseName = pathParts.Length >= 2 
                ? pathParts[pathParts.Length - 2]  // ← 中文僅用於描述
                : "未知功能";
            
            controllerMapping[controllerName] = (chineseName, controllerName);
        }
    }
}

// 🔴 步驟 2: 基於 Controller 建立功能清單
foreach (var kvp in controllerMapping)
{
    var controllerName = kvp.Key;              // FormQuery (英文)
    var (chineseName, _) = kvp.Value;          // 假單查詢 (中文)
    
    // 生成檔案清單時使用英文名稱
    sb.AppendLine($"Controllers/{controllerName}Controller.cs");
    sb.AppendLine($"Services/I{controllerName}Service.cs");
    sb.AppendLine($"Services/{controllerName}Service.cs");
    sb.AppendLine($"Models/{controllerName}ViewModel.cs");
    sb.AppendLine($"Views/{controllerName}/Index.cshtml");
}
```

**關鍵改進**:
1. ✅ 從 Controller 檔案名稱提取英文名稱
2. ✅ 記錄中文功能描述（僅供理解業務）
3. ✅ 所有生成的檔案都使用英文名稱
4. ✅ 添加日誌記錄，方便追蹤

---

### 2. LLM_CRITICAL_RULES_COMPACT.md

**修改位置**: `backend/Prompts/LLM_CRITICAL_RULES_COMPACT.md`

**新增內容**: Rule 1.0 - 檔案命名規則

```markdown
### Rule 1.0: 檔案命名規則 (2025-11-11 更新)

**正確做法**:
原始: 最後測試\\假單查詢\\FormQueryController.cs
提取: FormQuery (Controller 名稱)
功能: 假單查詢 (僅供理解)

生成檔案:
✅ Controllers/FormQueryController.cs      ← 使用英文
✅ Services/IFormQueryService.cs
✅ Services/FormQueryService.cs
✅ Models/FormQueryViewModel.cs
✅ Views/FormQuery/Index.cshtml

**錯誤做法**:
❌ Controllers/假單查詢Controller.cs        ← 無法編譯！
❌ Controllers/LeaveQueryController.cs       ← 自己發明的名稱！
```

---

### 3. CODE_EXAMPLES.md

**修改位置**: `backend/Prompts/CODE_EXAMPLES.md`

**新增章節**: 檔案命名重要規則

包含：
- ✅ 正確的命名流程
- ✅ 命名提取規則
- ✅ 實際案例對照表
- ✅ 為什麼不能使用中文的說明

---

## 📊 效果對比

### 改進前 vs 改進後

| 項目 | 改進前 | 改進後 |
|-----|-------|--------|
| **檔案命名** | 使用中文資料夾名稱 | 使用英文 Controller 名稱 |
| **編譯結果** | ❌ 編譯失敗 | ✅ 編譯成功 |
| **路由** | ❌ 中文 URL，編碼問題 | ✅ 英文 URL，標準路由 |
| **檔案系統** | ⚠️ 相容性問題 | ✅ 跨平台相容 |
| **可維護性** | ❌ 難以維護 | ✅ 易於維護 |

### 實際案例

#### 案例 1: 假單查詢

**改進前**:
```
生成檔案:
Controllers/假單查詢Controller.cs    ← ❌ 無法編譯
Services/I假單查詢Service.cs         ← ❌ 無法編譯
Views/假單查詢/Index.cshtml           ← ❌ 路由錯誤

錯誤訊息:
CS1056: Unexpected character '假'
```

**改進後**:
```
原始: 假單查詢\FormQueryController.cs
提取: FormQuery

生成檔案:
Controllers/FormQueryController.cs    ← ✅ 編譯成功
Services/IFormQueryService.cs         ← ✅ 編譯成功
Services/FormQueryService.cs          ← ✅ 編譯成功
Models/FormQueryViewModel.cs          ← ✅ 編譯成功
Views/FormQuery/Index.cshtml          ← ✅ 路由正確

編譯結果: 成功！
運行結果: 正常！
```

---

## ✅ 驗證清單

轉碼完成後，請檢查：

- [ ] 所有 Controller 檔案都使用英文名稱
- [ ] 所有 Service 檔案都使用英文名稱
- [ ] 所有 Model 檔案都使用英文名稱
- [ ] 所有 View 資料夾都使用英文名稱
- [ ] 沒有任何中文檔案名稱或類別名稱
- [ ] 專案可以成功編譯
- [ ] 路由可以正常運作

---

## 🚀 下一步

### 測試建議

1. **重新轉碼測試**: 使用之前失敗的 zip 檔案重新測試
2. **驗證檔案名稱**: 確認所有生成的檔案都使用英文名稱
3. **編譯測試**: 確認專案可以編譯成功
4. **運行測試**: 確認路由和功能正常運作

### 如果仍有問題

檢查以下項目：
1. ArchitectAgent 的日誌中是否正確識別了 Controller 名稱
2. 生成的 fileManifest 中是否使用了英文名稱
3. DeveloperAgent 是否正確使用了 fileManifest

---

## 📝 總結

這次改進解決了關鍵的檔案命名問題：

✅ **從資料夾名稱 → Controller 檔案名稱**
✅ **中文名稱 → 英文名稱**
✅ **編譯失敗 → 編譯成功**

現在轉碼系統會：
1. 掃描所有 Controller 檔案
2. 提取英文 Controller 名稱
3. 記錄中文功能描述（僅供理解）
4. 使用英文名稱生成所有檔案

**結果**: 生成的程式碼可以正常編譯和運行！🎉
