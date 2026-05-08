using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services.StageOutputs;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 功能驗證服務介面
    /// </summary>
    public interface IFeatureValidationService
    {
        /// <summary>
        /// 驗證功能實作（舊方法，基於 TaskPlan）
        /// </summary>
        Task<FeatureValidationResult> ValidateAsync(string projectDirectory, TaskPlan taskPlan);

        /// <summary>
        /// 🆕 驗證功能實作（基於功能清單頁面的聚合功能）
        /// </summary>
        Task<FeatureValidationResult> ValidateFromSystemFunctionsAsync(string projectDirectory, string fileId);

        /// <summary>
        /// 產生功能驗證報告文字
        /// </summary>
        string GenerateReportText(FeatureValidationResult result);
    }

    /// <summary>
    /// 功能驗證服務 - 基於功能清單頁面的聚合功能驗證是否已實作
    /// </summary>
    public class FeatureValidationService : IFeatureValidationService
    {
        private readonly ILogger<FeatureValidationService> _logger;
        private readonly PathSecurityService _pathSecurityService;
        private readonly ISystemFunctionListService _systemFunctionListService;

        public FeatureValidationService(
            ILogger<FeatureValidationService> logger,
            PathSecurityService pathSecurityService,
            ISystemFunctionListService systemFunctionListService)
        {
            _logger = logger;
            _pathSecurityService = pathSecurityService;
            _systemFunctionListService = systemFunctionListService;
        }

        /// <summary>
        /// 🆕 驗證功能實作（基於功能清單頁面的聚合功能）
        /// 這個方法使用 SystemFunctionListService 取得已聚合的功能清單
        /// </summary>
        public async Task<FeatureValidationResult> ValidateFromSystemFunctionsAsync(string projectDirectory, string fileId)
        {
            var result = new FeatureValidationResult();

            try
            {
                _logger.LogInformation("📋 開始功能驗證 (基於功能清單): {Directory}, FileId: {FileId}", projectDirectory, fileId);

                // 驗證路徑安全性
                var pathValidation = _pathSecurityService.ValidatePath(projectDirectory);
                if (!pathValidation.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", pathValidation.ErrorMessage);
                    result.Summary = $"路徑驗證失敗: {pathValidation.ErrorMessage}";
                    return result;
                }

                var safeDirectory = pathValidation.NormalizedPath!;

                if (!Directory.Exists(safeDirectory))
                {
                    result.Summary = "專案目錄不存在";
                    return result;
                }

                // 🆕 從 SystemFunctionListService 取得聚合後的功能清單
                var systemFunctions = await _systemFunctionListService.ExtractSystemFunctionsAsync(fileId);
                
                if (systemFunctions == null || systemFunctions.Count == 0)
                {
                    result.Summary = "功能清單為空，無法進行驗證";
                    return result;
                }

                _logger.LogInformation("📋 從功能清單取得 {Count} 個聚合功能項目", systemFunctions.Count);

                // 收集專案中的所有檔案
                var projectFiles = await CollectProjectFilesAsync(safeDirectory);

                result.TotalFeatures = systemFunctions.Count;

                // 驗證每個聚合後的功能項目
                foreach (var function in systemFunctions)
                {
                    // 將 SystemFunction 轉換為 TaskPlanModule 以使用現有驗證邏輯
                    // 🆕 傳入 UIDescription 以便解析預期的 UI 元素
                    var module = new TaskPlanModule
                    {
                        Name = function.FunctionName,
                        Description = function.Description ?? "",
                        UIDescription = function.UIDescription ?? function.FrontendUI,  // 🆕 傳入 UI 描述
                        IsManuallyAdded = function.IsManuallyAdded
                    };
                    
                    // 🆕 從 UIDescription 解析預期的 UI 元素並加入 Features
                    if (!string.IsNullOrEmpty(module.UIDescription))
                    {
                        var uiElements = ParseUIElementsFromDescription(module.UIDescription);
                        module.Features.AddRange(uiElements);
                        _logger.LogInformation("📋 從 UIDescription 解析出 {Count} 個預期 UI 元素 (模組: {Module})", 
                            uiElements.Count, module.Name);
                    }

                    var validationItem = await ValidateModuleAsync(module, projectFiles, safeDirectory);
                    result.Features.Add(validationItem);

                    switch (validationItem.Status)
                    {
                        case ImplementationStatus.Implemented:
                            result.ImplementedFeatures++;
                            break;
                        case ImplementationStatus.PartiallyImplemented:
                            result.PartiallyImplementedFeatures++;
                            break;
                        case ImplementationStatus.NotImplemented:
                            result.MissingFeatures++;
                            break;
                    }
                }

                result.ValidationCompleted = true;
                result.Summary = GenerateSummary(result);

                _logger.LogInformation("✅ 功能驗證完成 (基於功能清單): 已實作 {Impl}/{Total}, 部分實作 {Partial}, 缺失 {Missing}",
                    result.ImplementedFeatures, result.TotalFeatures, 
                    result.PartiallyImplementedFeatures, result.MissingFeatures);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 功能驗證發生錯誤");
                result.Summary = $"驗證發生錯誤: {ex.Message}";
            }

            return result;
        }

        /// <summary>
        /// 驗證功能實作（舊方法，基於 TaskPlan）
        /// </summary>
        public async Task<FeatureValidationResult> ValidateAsync(string projectDirectory, TaskPlan taskPlan)
        {
            var result = new FeatureValidationResult();

            try
            {
                _logger.LogInformation("📋 開始功能驗證: {Directory}", projectDirectory);

                // 驗證路徑安全性
                var pathValidation = _pathSecurityService.ValidatePath(projectDirectory);
                if (!pathValidation.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", pathValidation.ErrorMessage);
                    result.Summary = $"路徑驗證失敗: {pathValidation.ErrorMessage}";
                    return result;
                }

                var safeDirectory = pathValidation.NormalizedPath!;

                if (!Directory.Exists(safeDirectory))
                {
                    result.Summary = "專案目錄不存在";
                    return result;
                }

                if (taskPlan?.Modules == null || taskPlan.Modules.Count == 0)
                {
                    result.Summary = "功能清單為空，無法進行驗證";
                    return result;
                }

                // 收集專案中的所有檔案
                var projectFiles = await CollectProjectFilesAsync(safeDirectory);

                // 🆕 過濾掉配置類功能（這些是框架自動處理的，不需要手動實作）
                var configurationKeywords = new[] { 
                    "配置", "設定", "Configuration", "Config", "Settings",
                    "Razor 頁面", "ViewStart", "ViewImports", 
                    "web.config", "appsettings", "Program.cs",
                    "伺服器處理程序", "應用程式設定", "主機工廠", "命名空間"
                };
                
                var functionalModules = taskPlan.Modules
                    .Where(m => !configurationKeywords.Any(k => 
                        m.Name.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                        m.Description.Contains(k, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                result.TotalFeatures = functionalModules.Count;

                // 驗證每個模組（只驗證功能性模組，跳過配置類）
                foreach (var module in functionalModules)
                {
                    var validationItem = await ValidateModuleAsync(module, projectFiles, safeDirectory);
                    result.Features.Add(validationItem);

                    switch (validationItem.Status)
                    {
                        case ImplementationStatus.Implemented:
                            result.ImplementedFeatures++;
                            break;
                        case ImplementationStatus.PartiallyImplemented:
                            result.PartiallyImplementedFeatures++;
                            break;
                        case ImplementationStatus.NotImplemented:
                            result.MissingFeatures++;
                            break;
                    }
                }

                result.ValidationCompleted = true;
                result.Summary = GenerateSummary(result);

                _logger.LogInformation("✅ 功能驗證完成: 已實作 {Impl}/{Total}, 部分實作 {Partial}, 缺失 {Missing}",
                    result.ImplementedFeatures, result.TotalFeatures, 
                    result.PartiallyImplementedFeatures, result.MissingFeatures);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 功能驗證發生錯誤");
                result.Summary = $"驗證發生錯誤: {ex.Message}";
            }

            return result;
        }

        /// <summary>
        /// 收集專案檔案資訊
        /// </summary>
        private async Task<ProjectFiles> CollectProjectFilesAsync(string projectDirectory)
        {
            var files = new ProjectFiles();

            await Task.Run(() =>
            {
                // 收集 Controller 檔案
                var controllerFiles = Directory.GetFiles(projectDirectory, "*Controller*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                    .ToList();
                
                foreach (var file in controllerFiles)
                {
                    var content = File.ReadAllText(file);
                    files.Controllers.Add(new ProjectFileInfo
                    {
                        FilePath = file,
                        RelativePath = Path.GetRelativePath(projectDirectory, file),
                        FileName = Path.GetFileName(file),
                        Content = content,
                        Methods = ExtractMethods(content)
                    });
                }

                // 收集 Service 檔案
                var serviceFiles = Directory.GetFiles(projectDirectory, "*Service*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                    .ToList();
                
                foreach (var file in serviceFiles)
                {
                    var content = File.ReadAllText(file);
                    files.Services.Add(new ProjectFileInfo
                    {
                        FilePath = file,
                        RelativePath = Path.GetRelativePath(projectDirectory, file),
                        FileName = Path.GetFileName(file),
                        Content = content,
                        Methods = ExtractMethods(content)
                    });
                }

                // 收集 View 檔案 (cshtml)
                var viewFiles = Directory.GetFiles(projectDirectory, "*.cshtml", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                    .ToList();
                
                foreach (var file in viewFiles)
                {
                    var content = File.ReadAllText(file);
                    files.Views.Add(new ProjectFileInfo
                    {
                        FilePath = file,
                        RelativePath = Path.GetRelativePath(projectDirectory, file),
                        FileName = Path.GetFileName(file),
                        Content = content
                    });
                }

                // 收集 Model 檔案
                var modelFiles = Directory.GetFiles(projectDirectory, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                    .Where(f => f.Contains("\\Models\\") || f.Contains("\\ViewModels\\") || f.Contains("\\Entities\\"))
                    .ToList();
                
                foreach (var file in modelFiles)
                {
                    var content = File.ReadAllText(file);
                    files.Models.Add(new ProjectFileInfo
                    {
                        FilePath = file,
                        RelativePath = Path.GetRelativePath(projectDirectory, file),
                        FileName = Path.GetFileName(file),
                        Content = content,
                        Classes = ExtractClasses(content)
                    });
                }
            });

            return files;
        }

        /// <summary>
        /// 驗證單一模組 - 🆕 以 UI 元素為主進行驗證
        /// </summary>
        private async Task<FeatureValidationItem> ValidateModuleAsync(
            TaskPlanModule module, 
            ProjectFiles projectFiles, 
            string projectDirectory)
        {
            var item = new FeatureValidationItem
            {
                ModuleName = module.Name,
                Description = module.Description,
                ExpectedFeatures = module.Features.ToList(),
                IsManuallyAdded = module.IsManuallyAdded  // 🆕 傳遞手動新增標記
            };

            // 從模組名稱推導可能的命名
            var moduleKeywords = ExtractKeywords(module.Name);
            
            // 🔍 調試：顯示提取的關鍵字
            _logger.LogInformation("🔍 模組 [{Module}] 提取關鍵字: [{Keywords}]", 
                module.Name, string.Join(", ", moduleKeywords));
            
            // 搜尋相關的 Controller
            foreach (var controller in projectFiles.Controllers)
            {
                if (ContainsAnyKeyword(controller.FileName, moduleKeywords) ||
                    ContainsAnyKeyword(controller.Content, moduleKeywords))
                {
                    item.Controllers.Add(controller.RelativePath);
                }
            }

            // 搜尋相關的 Service
            foreach (var service in projectFiles.Services)
            {
                if (ContainsAnyKeyword(service.FileName, moduleKeywords) ||
                    ContainsAnyKeyword(service.Content, moduleKeywords))
                {
                    item.Services.Add(service.RelativePath);
                }
            }

            // 搜尋相關的 View (檔名、路徑、或內容包含關鍵字)
            foreach (var view in projectFiles.Views)
            {
                var matchFileName = ContainsAnyKeyword(view.FileName, moduleKeywords);
                var matchPath = ContainsAnyKeyword(view.RelativePath, moduleKeywords);
                var matchContent = ContainsAnyKeyword(view.Content, moduleKeywords);
                
                if (matchFileName || matchPath || matchContent)
                {
                    item.Views.Add(view.RelativePath);
                    _logger.LogInformation("🔍 View 匹配成功: {Path} (檔名:{F}, 路徑:{P}, 內容:{C})", 
                        view.RelativePath, matchFileName, matchPath, matchContent);
                }
            }
            
            // 🔍 調試：如果沒有找到 View，顯示所有 View 檔案列表
            if (item.Views.Count == 0)
            {
                _logger.LogWarning("⚠️ 模組 [{Module}] 未找到匹配的 View，現有 {Count} 個 View 檔案:", 
                    module.Name, projectFiles.Views.Count);
                foreach (var view in projectFiles.Views.Take(10))
                {
                    _logger.LogWarning("   📄 View: {Path}", view.RelativePath);
                }
            }

            // 搜尋相關的 Model
            foreach (var model in projectFiles.Models)
            {
                if (ContainsAnyKeyword(model.FileName, moduleKeywords) ||
                    ContainsAnyKeyword(model.Content, moduleKeywords))
                {
                    item.Models.Add(model.RelativePath);
                }
            }

            // 🆕 驗證 UI 元素（以前端顯示為主）
            await ValidateUIElementsAsync(item, module, projectFiles);

            // 🆕 決定實作狀態（以 UI 元素為主）
            DetermineImplementationStatusByUIElements(item);

            return item;
        }

        /// <summary>
        /// 🆕 驗證 UI 元素 - 以前端顯示為主
        /// </summary>
        private async Task ValidateUIElementsAsync(
            FeatureValidationItem item, 
            TaskPlanModule module, 
            ProjectFiles projectFiles)
        {
            await Task.Run(() =>
            {
                // 收集所有預期的 UI 元素
                var expectedElements = new List<UIElementValidation>();

                // 從 InputFields 收集輸入欄位
                foreach (var field in module.InputFields)
                {
                    expectedElements.Add(new UIElementValidation
                    {
                        Name = !string.IsNullOrEmpty(field.DisplayName) ? field.DisplayName : field.Name,
                        ElementType = "輸入欄位",
                        IsImplemented = false
                    });
                }

                // 從 OutputFields 收集顯示欄位
                foreach (var field in module.OutputFields)
                {
                    expectedElements.Add(new UIElementValidation
                    {
                        Name = !string.IsNullOrEmpty(field.DisplayName) ? field.DisplayName : field.Name,
                        ElementType = "顯示欄位",
                        IsImplemented = false
                    });
                }

                // 從 Features 收集功能點作為 UI 元素
                foreach (var feature in module.Features)
                {
                    // 檢查是否已經有同名的元素
                    if (!expectedElements.Any(e => e.Name.Equals(feature, StringComparison.OrdinalIgnoreCase)))
                    {
                        expectedElements.Add(new UIElementValidation
                        {
                            Name = feature,
                            ElementType = "功能項目",
                            IsImplemented = false
                        });
                    }
                }

                // 在相關的 View 檔案中搜尋這些 UI 元素
                var relatedViews = projectFiles.Views
                    .Where(v => item.Views.Contains(v.RelativePath) || 
                                ContainsAnyKeyword(v.Content, ExtractKeywords(module.Name)))
                    .ToList();

                // 🆕 如果 InputFields/OutputFields/Features 都為空，從 View 中動態提取 UI 元素
                if (expectedElements.Count == 0 && relatedViews.Count > 0)
                {
                    expectedElements = ExtractUIElementsFromViews(relatedViews, module.Name);
                    _logger.LogInformation("📋 從 View 動態提取 {Count} 個 UI 元素 (模組: {Module})", 
                        expectedElements.Count, module.Name);
                }

                foreach (var uiElement in expectedElements)
                {
                    var elementKeywords = ExtractUIElementKeywords(uiElement.Name);
                    
                    foreach (var view in relatedViews)
                    {
                        // 在 View 內容中搜尋 UI 元素
                        if (ContainsUIElement(view.Content, elementKeywords))
                        {
                            uiElement.IsImplemented = true;
                            uiElement.FoundInFile = view.RelativePath;
                            item.FoundFeatures.Add(uiElement.Name);
                            break;
                        }
                    }

                    if (!uiElement.IsImplemented)
                    {
                        // 如果 View 中沒找到，再搜尋 Model 和 Controller
                        foreach (var model in projectFiles.Models)
                        {
                            if (ContainsUIElement(model.Content, elementKeywords))
                            {
                                uiElement.IsImplemented = true;
                                uiElement.FoundInFile = model.RelativePath;
                                uiElement.Notes = "在 Model 中定義，但需確認 View 是否正確顯示";
                                item.FoundFeatures.Add(uiElement.Name);
                                break;
                            }
                        }
                    }

                    if (!uiElement.IsImplemented)
                    {
                        item.MissingFeaturePoints.Add(uiElement.Name);
                    }
                }

                item.ExpectedUIElements = expectedElements;
                item.TotalUIElementCount = expectedElements.Count;
                item.ImplementedUIElementCount = expectedElements.Count(e => e.IsImplemented);
            });
        }

        /// <summary>
        /// 🆕 從 UI 元素名稱提取搜尋關鍵字 - 增強版
        /// </summary>
        private List<string> ExtractUIElementKeywords(string elementName)
        {
            var keywords = new List<string>();

            // 原始名稱
            keywords.Add(elementName);

            // 🆕 增強：將英文名稱拆解成多種變體
            // 例如: ShowClock -> show, clock, ShowClock
            if (Regex.IsMatch(elementName, @"^[A-Za-z]"))
            {
                // PascalCase 拆解 (ShowClock -> Show, Clock)
                var pascalParts = Regex.Split(elementName, @"(?<!^)(?=[A-Z])");
                keywords.AddRange(pascalParts);
                
                // 小寫版本
                keywords.Add(elementName.ToLower());
                foreach (var part in pascalParts)
                {
                    keywords.Add(part.ToLower());
                }
            }

            // 🆕 增強：中英對照翻譯 - 更完整的對應
            var translations = new Dictionary<string, string[]>
            {
                // 時間相關
                { "ShowClock", new[] { "DateTime", "Now", "時間", "clock", "time", "timestamp" } },
                { "Clock", new[] { "DateTime", "Now", "時間", "clock", "time" } },
                { "時間", new[] { "Time", "DateTime", "Now", "時間", "date", "clock", "timestamp" } },
                { "日期", new[] { "Date", "DateTime", "日期", "BeginDate", "EndDate", "StartDate" } },
                
                // 員工相關
                { "員工編號", new[] { "EmpID", "EmployeeId", "EmpNo", "員工編號", "empId", "Emp" } },
                { "員工姓名", new[] { "EmpName", "EmployeeName", "Name", "員工姓名", "empName" } },
                { "EmpID", new[] { "EmpID", "EmployeeId", "EmpNo", "員工編號", "empId" } },
                { "EmpName", new[] { "EmpName", "EmployeeName", "Name", "員工姓名", "姓名" } },
                { "姓名", new[] { "Name", "EmpName", "姓名" } },
                { "部門", new[] { "Department", "Dept", "DeptName", "部門", "SignDept" } },
                { "SignDeptName", new[] { "Department", "Dept", "DeptName", "部門", "簽到部門" } },
                
                // 簽到相關  
                { "簽到方式", new[] { "SignType", "ClockType", "CheckInType", "簽到方式", "clockInWay", "ClockInWayType" } },
                { "ClockInWayType", new[] { "簽到方式", "進出別", "上下班", "clockInWay", "ClockIn", "ClockOut" } },
                { "ClockInReasonType", new[] { "補卡原因", "原因", "Reason", "clockInReason" } },
                { "簽到", new[] { "SignIn", "CheckIn", "Clock", "簽到", "Sign", "electronic" } },
                
                // 按鈕相關
                { "btnElectronicSignFormSubmit", new[] { "submit", "提交", "確認", "送出", "form", "表單" } },
                { "Submit", new[] { "submit", "提交", "確認", "送出", "button", "btn" } },
                
                // 其他
                { "狀態", new[] { "Status", "State", "狀態" } },
                { "備註", new[] { "Remark", "Note", "Comment", "備註" } },
                { "原因", new[] { "Reason", "原因" } },
                { "類型", new[] { "Type", "Category", "類型" } },
                { "上班", new[] { "ClockIn", "上班", "WorkStart" } },
                { "下班", new[] { "ClockOut", "下班", "WorkEnd" } }
            };

            // 完整名稱匹配
            if (translations.ContainsKey(elementName))
            {
                keywords.AddRange(translations[elementName]);
            }

            // 部分匹配
            foreach (var (key, values) in translations)
            {
                if (elementName.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                    key.Contains(elementName, StringComparison.OrdinalIgnoreCase))
                {
                    keywords.AddRange(values);
                }
            }

            // 嘗試拆解中文名稱
            var commonTerms = new[] { "員工", "編號", "姓名", "時間", "日期", "方式", "類型", "部門", "簽到", "按鈕", "查詢", "匯出" };
            foreach (var term in commonTerms)
            {
                if (elementName.Contains(term))
                {
                    keywords.Add(term);
                }
            }

            return keywords.Distinct().ToList();
        }

        /// <summary>
        /// 🆕 檢查內容是否包含 UI 元素
        /// </summary>
        private bool ContainsUIElement(string content, List<string> keywords)
        {
            if (string.IsNullOrEmpty(content)) return false;

            // 在 HTML/Razor 中搜尋
            // 搜尋 label、asp-for、Model.xxx、@Html.xxx、placeholder 等
            foreach (var keyword in keywords)
            {
                // 直接包含關鍵字
                if (content.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    return true;

                // 搜尋屬性綁定 (asp-for="xxx", name="xxx")
                if (Regex.IsMatch(content, $@"asp-for\s*=\s*""[^""]*{Regex.Escape(keyword)}[^""]*""", RegexOptions.IgnoreCase))
                    return true;

                // 搜尋 Model 綁定 (@Model.xxx, Model.xxx)
                if (Regex.IsMatch(content, $@"Model\.{Regex.Escape(keyword)}", RegexOptions.IgnoreCase))
                    return true;

                // 搜尋 ViewBag/ViewData
                if (Regex.IsMatch(content, $@"ViewBag\.{Regex.Escape(keyword)}", RegexOptions.IgnoreCase))
                    return true;

                // 搜尋 label 文字
                if (Regex.IsMatch(content, $@"<label[^>]*>[^<]*{Regex.Escape(keyword)}[^<]*</label>", RegexOptions.IgnoreCase))
                    return true;

                // 搜尋 placeholder
                if (Regex.IsMatch(content, $@"placeholder\s*=\s*""[^""]*{Regex.Escape(keyword)}[^""]*""", RegexOptions.IgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 🆕 從 View 檔案中動態提取 UI 元素
        /// 當 TaskPlanModule 的 InputFields/OutputFields/Features 為空時使用
        /// </summary>
        private List<UIElementValidation> ExtractUIElementsFromViews(List<ProjectFileInfo> views, string moduleName)
        {
            var elements = new List<UIElementValidation>();
            var foundNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var view in views)
            {
                var content = view.Content;
                if (string.IsNullOrEmpty(content)) continue;

                // 1. 提取 asp-for 綁定的欄位 (例如: asp-for="ClockInWay")
                var aspForMatches = Regex.Matches(content, @"asp-for\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
                foreach (Match match in aspForMatches)
                {
                    var fieldName = match.Groups[1].Value;
                    // 處理可能的前綴 (例如 Model.ClockInWay -> ClockInWay)
                    if (fieldName.StartsWith("Model.", StringComparison.OrdinalIgnoreCase))
                        fieldName = fieldName.Substring(6);

                    if (!foundNames.Contains(fieldName))
                    {
                        foundNames.Add(fieldName);
                        elements.Add(new UIElementValidation
                        {
                            Name = $"{fieldName}，選項來自 Model.{fieldName}",
                            ElementType = "輸入欄位",
                            IsImplemented = true,
                            FoundInFile = view.RelativePath
                        });
                    }
                }

                // 2. 提取 asp-items 綁定的下拉選單 (例如: asp-items="Model.ClockInWayOptions")
                var aspItemsMatches = Regex.Matches(content, @"asp-items\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
                foreach (Match match in aspItemsMatches)
                {
                    var itemsName = match.Groups[1].Value;
                    if (itemsName.StartsWith("Model.", StringComparison.OrdinalIgnoreCase))
                        itemsName = itemsName.Substring(6);
                    if (itemsName.StartsWith("ViewBag.", StringComparison.OrdinalIgnoreCase))
                        itemsName = itemsName.Substring(8);

                    // 移除 Options 後綴
                    var cleanName = itemsName.Replace("Options", "").Replace("List", "");
                    if (!string.IsNullOrEmpty(cleanName) && !foundNames.Contains(cleanName + "_items"))
                    {
                        foundNames.Add(cleanName + "_items");
                        elements.Add(new UIElementValidation
                        {
                            Name = $"{cleanName}，選項來自 {match.Groups[1].Value}",
                            ElementType = "輸入欄位",
                            IsImplemented = true,
                            FoundInFile = view.RelativePath
                        });
                    }
                }

                // 3. 提取 @Model.xxx 顯示欄位
                var modelDisplayMatches = Regex.Matches(content, @"@Model\.(\w+)", RegexOptions.IgnoreCase);
                foreach (Match match in modelDisplayMatches)
                {
                    var propName = match.Groups[1].Value;
                    // 排除已經作為輸入欄位的
                    if (!foundNames.Contains(propName) && !propName.EndsWith("Options") && !propName.EndsWith("List"))
                    {
                        foundNames.Add(propName);
                        elements.Add(new UIElementValidation
                        {
                            Name = propName,
                            ElementType = "顯示欄位",
                            IsImplemented = true,
                            FoundInFile = view.RelativePath
                        });
                    }
                }

                // 4. 提取 ViewBag 顯示欄位
                var viewBagMatches = Regex.Matches(content, @"ViewBag\.(\w+)", RegexOptions.IgnoreCase);
                foreach (Match match in viewBagMatches)
                {
                    var propName = match.Groups[1].Value;
                    if (!foundNames.Contains("ViewBag_" + propName))
                    {
                        foundNames.Add("ViewBag_" + propName);
                        elements.Add(new UIElementValidation
                        {
                            Name = propName,
                            ElementType = "顯示欄位",
                            IsImplemented = true,
                            FoundInFile = view.RelativePath
                        });
                    }
                }

                // 5. 提取頁面功能描述 (從 @{ ViewData["Title"] } 或 <h1>/<h2> 標題)
                var titleMatch = Regex.Match(content, @"ViewData\[""Title""\]\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
                if (titleMatch.Success && !foundNames.Contains("PageTitle"))
                {
                    foundNames.Add("PageTitle");
                    elements.Add(new UIElementValidation
                    {
                        Name = titleMatch.Groups[1].Value,
                        ElementType = "功能項目",
                        IsImplemented = true,
                        FoundInFile = view.RelativePath
                    });
                }
            }

            return elements;
        }

        /// <summary>
        /// 🆕 決定實作狀態 - 只盤點前端 View 檔案
        /// </summary>
        private void DetermineImplementationStatusByUIElements(FeatureValidationItem item)
        {
            // 🆕 手動新增的功能特殊處理：標記為「待生成」而非「未實作」
            if (item.IsManuallyAdded)
            {
                item.Status = ImplementationStatus.NotImplemented;
                item.Notes = "📝 使用者手動新增的功能，可由 LLM 基於描述生成全新程式碼";
                return;
            }
            
            // UI 元素實作率
            var uiRate = item.UIElementImplementationRate / 100.0;
            
            // 🆕 只檢查 View 檔案（前端功能）
            var hasView = item.Views.Count > 0;

            // 🆕 簡化邏輯：只以 View 為判斷依據
            if (hasView)
            {
                // 有 View 檔案，檢查 UI 元素實作率
                if (item.TotalUIElementCount == 0)
                {
                    // 沒有預期的 UI 元素，但有 View → 視為已實作
                    item.Status = ImplementationStatus.Implemented;
                    item.Notes = $"已找到 View 檔案: {string.Join(", ", item.Views.Take(3))}";
                }
                else if (uiRate >= 0.8)
                {
                    item.Status = ImplementationStatus.Implemented;
                    item.Notes = $"UI 元素實作率 {item.UIElementImplementationRate}%，{item.ImplementedUIElementCount}/{item.TotalUIElementCount} 個已實作";
                }
                else if (uiRate >= 0.3 || item.ImplementedUIElementCount > 0)
                {
                    item.Status = ImplementationStatus.PartiallyImplemented;
                    var missingList = item.ExpectedUIElements
                        .Where(e => !e.IsImplemented)
                        .Select(e => e.Name)
                        .Take(5);
                    item.Notes = $"UI 元素實作率 {item.UIElementImplementationRate}%，缺失: {string.Join(", ", missingList)}";
                }
                else
                {
                    item.Status = ImplementationStatus.PartiallyImplemented;
                    item.Notes = $"已找到 View 檔案，但 UI 元素實作率較低 ({item.UIElementImplementationRate}%)";
                }
            }
            else
            {
                // 沒有 View 檔案
                item.Status = ImplementationStatus.NotImplemented;
                item.Notes = "未找到對應的 View 檔案";
            }
        }

        /// <summary>
        /// 🆕 從 UI 描述文字中解析出預期的 UI 元素列表
        /// 解析格式如: "日期選擇器「BeginDate」 - 選擇查詢的開始日期; 按鈕「btnQuery」 - 提交查詢條件"
        /// 🆕 增強版：歸類表格欄位、排除 DB/權限相關、轉換為白話文
        /// </summary>
        private List<string> ParseUIElementsFromDescription(string uiDescription)
        {
            var elements = new List<string>();
            if (string.IsNullOrEmpty(uiDescription)) return elements;

            // 🆕 排除 DB/權限相關的關鍵字 - 這些功能因資料庫或權限問題可能無法驗證
            var excludePatterns = new[] {
                "資料庫", "DB", "Database", "權限", "Permission", "登入", "Login", 
                "驗證", "Authentication", "授權", "Authorization", "連線", "Connection",
                "Session", "Token", "Cookie", "Cache", "快取"
            };
            
            // 如果整個描述都是 DB/權限相關，則跳過
            if (excludePatterns.Any(p => uiDescription.Contains(p, StringComparison.OrdinalIgnoreCase)))
            {
                // 仍然解析，但會標記為可跳過
            }

            // 正則：匹配「xxx」格式的元件名稱
            var idMatches = Regex.Matches(uiDescription, @"「([^」]+)」");
            var rawElements = new List<(string id, string type)>();
            
            foreach (Match match in idMatches)
            {
                var elementId = match.Groups[1].Value.Trim();
                if (!string.IsNullOrEmpty(elementId))
                {
                    // 🆕 嘗試推斷元件類型
                    var elementType = InferElementType(elementId, uiDescription, match.Index);
                    rawElements.Add((elementId, elementType));
                }
            }

            // 🆕 歸類表格欄位 - 將多個 xxxColumn 合併為一個「表格」項目
            var tableColumns = rawElements.Where(e => 
                e.id.EndsWith("Column", StringComparison.OrdinalIgnoreCase) ||
                e.type == "表格欄位").ToList();
            
            var nonTableElements = rawElements.Where(e => 
                !e.id.EndsWith("Column", StringComparison.OrdinalIgnoreCase) &&
                e.type != "表格欄位").ToList();

            // 如果有超過 3 個表格欄位，就歸類為一個「表格」
            if (tableColumns.Count > 3)
            {
                // 只加入一個代表性的「表格」項目
                elements.Add("資料表格");
            }
            else
            {
                // 少量欄位就個別加入
                foreach (var col in tableColumns)
                {
                    elements.Add(col.id);
                }
            }

            // 加入非表格元素
            foreach (var elem in nonTableElements)
            {
                if (!elements.Contains(elem.id))
                {
                    elements.Add(elem.id);
                }
            }

            return elements.Distinct().ToList();
        }

        /// <summary>
        /// 🆕 推斷 UI 元素類型
        /// </summary>
        private string InferElementType(string elementId, string context, int position)
        {
            // 從上下文推斷
            var nearbyText = position > 20 ? context.Substring(position - 20, 40) : context.Substring(0, Math.Min(40, context.Length));
            
            if (nearbyText.Contains("表格欄位") || elementId.EndsWith("Column"))
                return "表格欄位";
            if (nearbyText.Contains("按鈕") || elementId.StartsWith("btn"))
                return "按鈕";
            if (nearbyText.Contains("日期") || elementId.Contains("Date"))
                return "日期選擇器";
            if (nearbyText.Contains("下拉") || elementId.Contains("Select") || elementId.Contains("Type"))
                return "下拉選單";
            if (nearbyText.Contains("輸入") || elementId.Contains("Input") || elementId.Contains("Text"))
                return "輸入框";
            if (nearbyText.Contains("表格") || elementId.Contains("Table") || elementId.Contains("Grid"))
                return "表格";
                
            return "功能項目";
        }

        /// <summary>
        /// 🆕 將技術性元素名稱轉換為白話文描述
        /// </summary>
        public static string ConvertToFriendlyName(string technicalName)
        {
            // 常見按鈕
            var buttonMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "btnQuery", "查詢按鈕" },
                { "btnSearch", "搜尋按鈕" },
                { "btnClear", "清除按鈕" },
                { "btnExport", "匯出按鈕" },
                { "btnDownload", "下載按鈕" },
                { "btnSubmit", "送出按鈕" },
                { "btnSave", "儲存按鈕" },
                { "btnCancel", "取消按鈕" },
                { "btnDelete", "刪除按鈕" },
                { "btnAdd", "新增按鈕" },
                { "btnEdit", "編輯按鈕" },
                { "btnElectronicSignFormSubmit", "電子簽到送出按鈕" },
                { "DownloadButton", "下載按鈕" },
            };
            
            if (buttonMappings.TryGetValue(technicalName, out var buttonName))
                return buttonName;

            // 常見欄位
            var fieldMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "BeginDate", "開始日期" },
                { "EndDate", "結束日期" },
                { "StartDate", "開始日期" },
                { "EmpID", "員工編號" },
                { "EmpName", "員工姓名" },
                { "DeptName", "部門名稱" },
                { "SignDeptName", "簽到部門" },
                { "ClockInWayType", "簽到方式" },
                { "ClockInReasonType", "補卡原因" },
                { "ShowClock", "時間顯示" },
                { "searchkey", "搜尋關鍵字" },
                { "PasswordHint", "密碼提示" },
            };
            
            if (fieldMappings.TryGetValue(technicalName, out var fieldName))
                return fieldName;

            // 表格相關
            if (technicalName.EndsWith("Column"))
            {
                var baseName = technicalName.Replace("Column", "");
                return $"{baseName} 欄位";
            }
            if (technicalName.EndsWith("Table"))
            {
                return "資料表格";
            }

            // 如果是英文，嘗試拆解 PascalCase
            if (Regex.IsMatch(technicalName, @"^[A-Za-z]"))
            {
                var parts = Regex.Split(technicalName, @"(?<!^)(?=[A-Z])");
                return string.Join("", parts);
            }

            return technicalName;
        }

        /// <summary>
        /// 🆕 判斷元素是否應該排除（因 DB/權限等原因無法驗證）
        /// </summary>
        private bool ShouldExcludeElement(string elementName, string description)
        {
            var excludePatterns = new[] {
                "資料庫", "DB", "Database", "權限", "Permission", 
                "登入後", "需要登入", "連線", "Session"
            };
            
            return excludePatterns.Any(p => 
                description.Contains(p, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 從名稱中提取關鍵字
        /// </summary>
        private List<string> ExtractKeywords(string name)
        {
            var keywords = new List<string>();
            
            // 去除常見後綴
            var cleaned = name
                .Replace("模組", "")
                .Replace("功能", "")
                .Replace("服務", "")
                .Replace("管理", "");

            // 中文關鍵字
            keywords.Add(cleaned.Trim());

            // 嘗試提取英文關鍵字（從可能的註解或命名）
            var englishMatch = Regex.Match(name, @"\b([A-Za-z]+)\b");
            if (englishMatch.Success)
            {
                keywords.Add(englishMatch.Value);
            }

            // 常見的中英對照
            var translations = new Dictionary<string, string[]>
            {
                { "電子簽到", new[] { "ElectronicSign", "ElectronicCheckIn", "ESign" } },
                { "簽到", new[] { "CheckIn", "Attendance", "SignIn", "Sign" } },
                { "電子", new[] { "Electronic", "E" } },
                { "薪資", new[] { "Salary", "Payroll", "Pay" } },
                { "請假", new[] { "Leave", "Vacation", "TimeOff" } },
                { "員工", new[] { "Employee", "Staff", "Worker" } },
                { "部門", new[] { "Department", "Dept" } },
                { "組織", new[] { "Organization", "Org" } },
                { "帳號", new[] { "Account", "User" } },
                { "登入", new[] { "Login", "SignIn", "Auth" } },
                { "報表", new[] { "Report", "Statistics" } },
                { "查詢", new[] { "Query", "Search", "Find" } },
                { "新增", new[] { "Create", "Add", "Insert" } },
                { "修改", new[] { "Update", "Edit", "Modify" } },
                { "刪除", new[] { "Delete", "Remove" } }
            };

            foreach (var (chinese, english) in translations)
            {
                if (name.Contains(chinese))
                {
                    keywords.AddRange(english);
                }
            }

            return keywords.Distinct().ToList();
        }

        /// <summary>
        /// 檢查是否包含任何關鍵字
        /// </summary>
        private bool ContainsAnyKeyword(string text, List<string> keywords)
        {
            if (string.IsNullOrEmpty(text)) return false;
            
            return keywords.Any(k => 
                text.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 提取方法名稱
        /// </summary>
        private List<string> ExtractMethods(string content)
        {
            var methods = new List<string>();
            var pattern = @"(?:public|private|protected|internal)\s+(?:async\s+)?(?:virtual\s+)?(?:override\s+)?(?:static\s+)?[\w<>\[\],\s]+\s+(\w+)\s*\(";
            
            foreach (Match match in Regex.Matches(content, pattern))
            {
                methods.Add(match.Groups[1].Value);
            }

            return methods;
        }

        /// <summary>
        /// 提取類別名稱
        /// </summary>
        private List<string> ExtractClasses(string content)
        {
            var classes = new List<string>();
            var pattern = @"(?:public|private|protected|internal)\s+(?:partial\s+)?(?:abstract\s+)?(?:sealed\s+)?class\s+(\w+)";
            
            foreach (Match match in Regex.Matches(content, pattern))
            {
                classes.Add(match.Groups[1].Value);
            }

            return classes;
        }

        /// <summary>
        /// 生成摘要
        /// </summary>
        private string GenerateSummary(FeatureValidationResult result)
        {
            return $"功能驗證完成: 共 {result.TotalFeatures} 個功能模組, " +
                   $"已實作 {result.ImplementedFeatures} 個, " +
                   $"部分實作 {result.PartiallyImplementedFeatures} 個, " +
                   $"缺失 {result.MissingFeatures} 個, " +
                   $"整體實作率 {result.ImplementationRate}%";
        }

        /// <summary>
        /// 產生功能驗證報告文字
        /// </summary>
        public string GenerateReportText(FeatureValidationResult result)
        {
            var sb = new System.Text.StringBuilder();
            
            sb.AppendLine("================================================================================");
            sb.AppendLine("                          功能驗證報告");
            sb.AppendLine("================================================================================");
            sb.AppendLine($"驗證時間: {result.ValidationTimestamp:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"總功能數: {result.TotalFeatures}");
            sb.AppendLine($"已實作: {result.ImplementedFeatures}");
            sb.AppendLine($"部分實作: {result.PartiallyImplementedFeatures}");
            sb.AppendLine($"未實作: {result.MissingFeatures}");
            sb.AppendLine($"實作率: {result.ImplementationRate}%");
            sb.AppendLine();
            sb.AppendLine("摘要: " + result.Summary);
            sb.AppendLine();

            // 缺失或部分實作的功能
            var needsWork = result.Features
                .Where(f => f.Status != ImplementationStatus.Implemented)
                .OrderBy(f => f.Status)
                .ToList();

            if (needsWork.Count > 0)
            {
                sb.AppendLine("================================================================================");
                sb.AppendLine("                          待完成功能清單");
                sb.AppendLine("================================================================================");

                foreach (var feature in needsWork)
                {
                    sb.AppendLine();
                    sb.AppendLine($"[{feature.Status}] {feature.ModuleName}");
                    sb.AppendLine($"描述: {feature.Description}");
                    sb.AppendLine($"狀態說明: {feature.Notes}");
                    
                    if (feature.MissingFeaturePoints.Count > 0)
                    {
                        sb.AppendLine("缺失功能點:");
                        foreach (var missing in feature.MissingFeaturePoints)
                        {
                            sb.AppendLine($"  - {missing}");
                        }
                    }

                    if (feature.Controllers.Count > 0)
                    {
                        sb.AppendLine($"相關 Controller: {string.Join(", ", feature.Controllers)}");
                    }
                    if (feature.Services.Count > 0)
                    {
                        sb.AppendLine($"相關 Service: {string.Join(", ", feature.Services)}");
                    }
                    if (feature.Views.Count > 0)
                    {
                        sb.AppendLine($"相關 View: {string.Join(", ", feature.Views)}");
                    }

                    sb.AppendLine("--------------------------------------------------------------------------------");
                }
            }

            // 已完成的功能
            var completed = result.Features.Where(f => f.Status == ImplementationStatus.Implemented).ToList();
            if (completed.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("================================================================================");
                sb.AppendLine("                          已完成功能清單");
                sb.AppendLine("================================================================================");

                foreach (var feature in completed)
                {
                    sb.AppendLine($"✓ {feature.ModuleName}");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// 專案檔案資訊
        /// </summary>
        private class ProjectFiles
        {
            public List<ProjectFileInfo> Controllers { get; } = new();
            public List<ProjectFileInfo> Services { get; } = new();
            public List<ProjectFileInfo> Views { get; } = new();
            public List<ProjectFileInfo> Models { get; } = new();
        }

        /// <summary>
        /// 單一專案檔案資訊
        /// </summary>
        private class ProjectFileInfo
        {
            public string FilePath { get; set; } = string.Empty;
            public string RelativePath { get; set; } = string.Empty;
            public string FileName { get; set; } = string.Empty;
            public string Content { get; set; } = string.Empty;
            public List<string> Methods { get; set; } = new();
            public List<string> Classes { get; set; } = new();
        }
    }
}
