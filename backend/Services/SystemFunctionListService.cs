using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    public class SystemFunctionListService : ISystemFunctionListService
    {
        private readonly string _basePath;
        private readonly ILogger<SystemFunctionListService> _logger;
        private readonly PathSecurityService _pathSecurityService;

        public SystemFunctionListService(
            IOptions<FileStorageSettings> fileStorageSettings,
            ILogger<SystemFunctionListService> logger,
            PathSecurityService pathSecurityService)
        {
            _basePath = fileStorageSettings.Value.BasePath;
            _logger = logger;
            _pathSecurityService = pathSecurityService;
        }

        /// <summary>
        /// 🔐 取得安全的 Manifest 目錄路徑
        /// </summary>
        private string GetSafeManifestPath(string fileId)
        {
            var fileIdValidation = _pathSecurityService.ValidateFileName(fileId);
            if (!fileIdValidation.IsValid)
            {
                throw new ArgumentException($"無效的 FileId: {fileIdValidation.ErrorMessage}");
            }

            var manifestBasePath = Path.Combine(_basePath, "CodeUpdateAIManifests");
            var safePathResult = _pathSecurityService.ValidateAndGetSafePath(manifestBasePath, fileIdValidation.SanitizedValue!);
            if (!safePathResult.IsValid)
            {
                throw new ArgumentException($"無效的路徑: {safePathResult.ErrorMessage}");
            }

            return safePathResult.SafePath!;
        }

        public async Task<List<SystemFunction>> ExtractSystemFunctionsAsync(string fileId)
        {
            try
            {
                // 🔐 使用安全的路徑取得方法
                var safeManifestFolder = GetSafeManifestPath(fileId);
                var analysisResultsPath = Path.Combine(safeManifestFolder, "analysis_results.json");
                
                if (!File.Exists(analysisResultsPath))
                {
                    _logger.LogWarning("Analysis results not found for fileId: {FileId}", fileId);
                    return new List<SystemFunction>();
                }

                var jsonContent = await File.ReadAllTextAsync(analysisResultsPath);
                
                // 🔐 使用不區分大小寫的 JSON 反序列化，確保 Input/Output 等欄位能正確映射
                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var analysisResults = JsonSerializer.Deserialize<List<FileAnalysisResult>>(jsonContent, jsonOptions);

                if (analysisResults == null)
                {
                    _logger.LogWarning("Failed to deserialize analysis results for fileId: {FileId}", fileId);
                    return new List<SystemFunction>();
                }

                // 🆕 第一階段：收集所有模組的 PageFunctions（用於跨檔案補充 FrontendUI）
                var modulePageFunctionsMap = new Dictionary<string, List<PageFunction>>(StringComparer.OrdinalIgnoreCase);
                foreach (var result in analysisResults)
                {
                    if (result.PageFunctions != null && result.PageFunctions.Any())
                    {
                        var moduleName = ExtractModuleNameFromPath(result.FilePath ?? result.FileName);
                        _logger.LogInformation("📱 發現 PageFunctions: 檔案={FileName}, 模組={Module}, UIElements數量={Count}", 
                            result.FileName, moduleName, result.PageFunctions.Sum(pf => pf.UIElements?.Count ?? 0));
                        
                        if (!string.IsNullOrWhiteSpace(moduleName))
                        {
                            if (!modulePageFunctionsMap.ContainsKey(moduleName))
                            {
                                modulePageFunctionsMap[moduleName] = new List<PageFunction>();
                            }
                            modulePageFunctionsMap[moduleName].AddRange(result.PageFunctions);
                        }
                    }
                }
                _logger.LogInformation("📱 收集到 {Count} 個模組的 PageFunctions: {Modules}", 
                    modulePageFunctionsMap.Count, string.Join(", ", modulePageFunctionsMap.Keys));

                // 🆕 第二階段：處理 SystemFunctions 並補充 FrontendUI
                var allSystemFunctions = new List<SystemFunction>();
                var functionIdSet = new HashSet<string>(); // 避免重複的功能
                var functionNameMap = new Dictionary<string, SystemFunction>(); // 🆕 用於智能合併相同功能名稱的項目

                foreach (var result in analysisResults)
                {
                    if (result.SystemFunctions != null && result.SystemFunctions.Any())
                    {
                        // 🆕 從檔案路徑提取模組名稱（第一層資料夾）
                        var moduleName = ExtractModuleNameFromPath(result.FilePath ?? result.FileName);
                        
                        foreach (var function in result.SystemFunctions)
                        {
                            // 🆕 使用檔案路徑的資料夾名稱覆蓋 LLM 生成的 Category
                            if (!string.IsNullOrWhiteSpace(moduleName))
                            {
                                function.Category = moduleName;
                            }
                            
                            // 補充相關頁面資訊
                            if (function.RelatedPages == null)
                            {
                                function.RelatedPages = new List<string>();
                            }
                            
                            if (!function.RelatedPages.Contains(result.FileName))
                            {
                                function.RelatedPages.Add(result.FileName);
                            }

                            // 🆕 判斷是否為「頁面相關」的功能，只有這類功能才需要 FrontendUI
                            var isPageRelatedFunction = IsPageRelatedFunction(result.FileName, function.FunctionName);
                            
                            // 🆕 優先從同一檔案的 PageFunctions.UIElements 生成 FrontendUI
                            // 檢查條件：空白、null、或預設佔位符文字
                            var needsUIGeneration = isPageRelatedFunction && (
                                string.IsNullOrWhiteSpace(function.FrontendUI) ||
                                function.FrontendUI == "（待補充前端UI元件說明）" ||
                                function.FrontendUI.Contains("待補充"));
                            
                            _logger.LogInformation("📱 處理 SystemFunction: {FunctionName}, 模組={Module}, 是否頁面相關={IsPage}, 需要生成UI={Needs}", 
                                function.FunctionName, moduleName, isPageRelatedFunction, needsUIGeneration);
                            
                            if (needsUIGeneration)
                            {
                                // 優先使用同一檔案的 PageFunctions
                                if (result.PageFunctions != null && result.PageFunctions.Any())
                                {
                                    var generatedUI = GenerateUIDescriptionFromPageFunctions(result.PageFunctions);
                                    if (!string.IsNullOrWhiteSpace(generatedUI))
                                    {
                                        function.FrontendUI = generatedUI;
                                        _logger.LogInformation("📱 ✅ 從同檔案 PageFunctions 生成 FrontendUI: {FunctionName}", function.FunctionName);
                                    }
                                }
                                
                                // 🆕 如果同一檔案沒有 PageFunctions，嘗試從同模組的 View 檔案取得
                                // 只有當來源是 Controller 時才跨檔案查找
                                if ((string.IsNullOrWhiteSpace(function.FrontendUI) || function.FrontendUI.Contains("待補充")) && 
                                    !string.IsNullOrWhiteSpace(moduleName) &&
                                    IsControllerFile(result.FileName))
                                {
                                    if (modulePageFunctionsMap.TryGetValue(moduleName, out var modulePageFunctions))
                                    {
                                        var generatedUI = GenerateUIDescriptionFromPageFunctions(modulePageFunctions);
                                        if (!string.IsNullOrWhiteSpace(generatedUI))
                                        {
                                            function.FrontendUI = generatedUI;
                                            _logger.LogInformation("📱 ✅ 從同模組 View 生成 FrontendUI: {FunctionName} (模組: {Module})", 
                                                function.FunctionName, moduleName);
                                        }
                                    }
                                }
                            }

                            // 🆕 只有頁面相關功能才設定預設值，配置類功能留空
                            if (isPageRelatedFunction && string.IsNullOrWhiteSpace(function.FrontendUI))
                            {
                                function.FrontendUI = "（待補充前端UI元件說明）";
                            }
                            if (string.IsNullOrWhiteSpace(function.BackendLogic))
                            {
                                function.BackendLogic = "（待補充後端系統功能說明）";
                            }

                            // 🆕 智能合併邏輯: 先檢查 FunctionId,再檢查 FunctionName
                            var existingByName = functionNameMap.TryGetValue(function.FunctionName, out var existing) ? existing : null;
                            var existingById = functionIdSet.Contains(function.FunctionId) 
                                ? allSystemFunctions.FirstOrDefault(f => f.FunctionId == function.FunctionId) 
                                : null;

                            if (existingById != null)
                            {
                                // 如果 FunctionId 已存在，合併資訊
                                MergeSystemFunctions(existingById, function);
                                _logger.LogDebug("合併功能 (依 ID): {FunctionName} ({FunctionId})", function.FunctionName, function.FunctionId);
                            }
                            else if (existingByName != null)
                            {
                                // 🆕 如果功能名稱相同但 ID 不同，視為同一功能的重複定義，進行智能合併
                                MergeSystemFunctions(existingByName, function);
                                _logger.LogInformation("🔀 偵測到重複功能定義並自動合併: {FunctionName} (ID1: {Id1}, ID2: {Id2})", 
                                    function.FunctionName, existingByName.FunctionId, function.FunctionId);
                            }
                            else
                            {
                                // 新功能，加入清單
                                allSystemFunctions.Add(function);
                                functionIdSet.Add(function.FunctionId);
                                functionNameMap[function.FunctionName] = function;
                            }
                        }
                    }
                }

                _logger.LogInformation("✅ 提取並合併 {Count} 個系統功能 (fileId: {FileId})", allSystemFunctions.Count, fileId);
                
                // 🆕 按模組聚合功能：一個模組只產生一個功能項目
                var aggregatedByModule = AggregateByModule(allSystemFunctions, analysisResults);
                _logger.LogInformation("✅ 按模組聚合後剩餘 {Count} 個模組功能 (fileId: {FileId})", aggregatedByModule.Count, fileId);
                
                return aggregatedByModule;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error extracting system functions for fileId: {FileId}", fileId);
                return new List<SystemFunction>();
            }
        }

        /// <summary>
        /// 🆕 按模組聚合功能：將同一模組的多個功能合併為一個
        /// 根據廠商需求，一個模組只產生一項，內容包含詳細的輸入/輸出說明
        /// </summary>
        private List<SystemFunction> AggregateByModule(List<SystemFunction> functions, List<FileAnalysisResult> analysisResults)
        {
            // 按模組分組
            var moduleGroups = functions.GroupBy(f => f.Category ?? "未分類");
            var aggregatedFunctions = new List<SystemFunction>();

            foreach (var group in moduleGroups)
            {
                var moduleName = group.Key;
                var moduleFunctions = group.ToList();

                // 收集該模組所有相關的分析結果
                var moduleAnalysisResults = analysisResults
                    .Where(r => ExtractModuleNameFromPath(r.FilePath ?? r.FileName) == moduleName)
                    .ToList();

                // 生成聚合的描述
                var descriptions = moduleFunctions
                    .Where(f => !string.IsNullOrWhiteSpace(f.Description))
                    .Select(f => f.Description)
                    .Distinct()
                    .ToList();
                var aggregatedDescription = descriptions.Count > 0 
                    ? string.Join("；", descriptions) 
                    : $"提供{moduleName}相關功能";

                // 🆕 生成詳細的輸入說明（從分析結果和 View 檔案提取）
                var inputDetails = GenerateDetailedInputDescription(moduleName, moduleFunctions, moduleAnalysisResults);
                
                // 🆕 生成詳細的輸出說明（從分析結果和 View 檔案提取）
                var outputDetails = GenerateDetailedOutputDescription(moduleName, moduleFunctions, moduleAnalysisResults);

                // 聚合前端UI元件描述
                var uiDescriptions = moduleFunctions
                    .Where(f => !string.IsNullOrWhiteSpace(f.FrontendUI) && !f.FrontendUI.Contains("待補充"))
                    .Select(f => f.FrontendUI!)
                    .Distinct()
                    .ToList();
                var aggregatedUI = uiDescriptions.Count > 0 
                    ? string.Join(" | ", uiDescriptions) 
                    : "";

                // 收集所有相關頁面
                var allRelatedPages = moduleFunctions
                    .SelectMany(f => f.RelatedPages ?? new List<string>())
                    .Distinct()
                    .ToList();

                // 建立聚合後的功能項目
                var aggregatedFunction = new SystemFunction
                {
                    FunctionId = $"MODULE_{moduleName.Replace(" ", "_").ToUpperInvariant()}",
                    FunctionName = moduleName,
                    Category = moduleName,
                    Description = aggregatedDescription,
                    BusinessValue = moduleFunctions.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f.BusinessValue))?.BusinessValue ?? "",
                    Input = inputDetails,
                    Output = outputDetails,
                    FrontendUI = aggregatedUI,
                    UIDescription = aggregatedUI,
                    RelatedPages = allRelatedPages,
                    Priority = moduleFunctions.Any(f => f.Priority == "高") ? "高" : 
                               moduleFunctions.Any(f => f.Priority == "中") ? "中" : "低",
                    ComplexityLevel = moduleFunctions.Any(f => f.ComplexityLevel == "複雜") ? "複雜" : 
                                      moduleFunctions.Any(f => f.ComplexityLevel == "中等") ? "中等" : "簡單",
                    IsManuallyAdded = moduleFunctions.Any(f => f.IsManuallyAdded)
                };

                aggregatedFunctions.Add(aggregatedFunction);
                _logger.LogInformation("📦 模組 [{Module}] 聚合了 {Count} 個功能", moduleName, moduleFunctions.Count);
            }

            return aggregatedFunctions;
        }

        /// <summary>
        /// 🆕 生成詳細的輸入說明（包含使用者輸入和系統隱含輸入）
        /// </summary>
        private string GenerateDetailedInputDescription(string moduleName, List<SystemFunction> functions, List<FileAnalysisResult> analysisResults)
        {
            var inputParts = new List<string>();
            var userInputs = new List<string>();
            var systemInputs = new List<string>();

            // 從現有功能收集輸入
            foreach (var func in functions)
            {
                if (!string.IsNullOrWhiteSpace(func.Input))
                {
                    userInputs.Add(func.Input);
                }
            }

            // 從分析結果中提取 View 檔案的表單元素
            foreach (var result in analysisResults)
            {
                if (result.PageFunctions != null)
                {
                    foreach (var pageFunc in result.PageFunctions)
                    {
                        if (pageFunc.UIElements != null)
                        {
                            foreach (var element in pageFunc.UIElements)
                            {
                                var elementType = element.ElementType?.ToLowerInvariant() ?? "";
                                // 輸入類型的元素
                                if (elementType.Contains("input") || elementType.Contains("textbox") ||
                                    elementType.Contains("dropdown") || elementType.Contains("select") ||
                                    elementType.Contains("date") || elementType.Contains("checkbox") ||
                                    elementType.Contains("radio") || elementType.Contains("textarea"))
                                {
                                    var desc = $"{element.ElementName}";
                                    if (!string.IsNullOrEmpty(element.Purpose))
                                    {
                                        desc += $"（{element.Purpose}）";
                                    }
                                    userInputs.Add(desc);
                                }
                            }
                        }
                    }
                }
            }

            // 系統隱含輸入（常見的登入資訊等）
            systemInputs.Add("登入者員工資訊（EmployeeNO、CompanyCode 等）");

            // 組合輸出
            if (userInputs.Count > 0)
            {
                inputParts.Add("【使用者輸入】\n• " + string.Join("\n• ", userInputs.Distinct()));
            }
            if (systemInputs.Count > 0)
            {
                inputParts.Add("【系統隱含輸入】\n• " + string.Join("\n• ", systemInputs.Distinct()));
            }

            return inputParts.Count > 0 ? string.Join("\n\n", inputParts) : "";
        }

        /// <summary>
        /// 🆕 生成詳細的輸出說明（包含頁面輸出和資料回傳）
        /// </summary>
        private string GenerateDetailedOutputDescription(string moduleName, List<SystemFunction> functions, List<FileAnalysisResult> analysisResults)
        {
            var outputParts = new List<string>();
            var pageOutputs = new List<string>();
            var dataOutputs = new List<string>();

            // 從現有功能收集輸出
            foreach (var func in functions)
            {
                if (!string.IsNullOrWhiteSpace(func.Output))
                {
                    pageOutputs.Add(func.Output);
                }
            }

            // 從分析結果中提取 View 檔案的顯示元素
            foreach (var result in analysisResults)
            {
                var fileName = result.FileName ?? "";
                var isViewFile = IsViewFile(fileName);
                
                if (isViewFile)
                {
                    pageOutputs.Add($"{moduleName}頁面：顯示{Path.GetFileNameWithoutExtension(fileName)}");
                }

                if (result.PageFunctions != null)
                {
                    foreach (var pageFunc in result.PageFunctions)
                    {
                        if (pageFunc.UIElements != null)
                        {
                            foreach (var element in pageFunc.UIElements)
                            {
                                var elementType = element.ElementType?.ToLowerInvariant() ?? "";
                                // 輸出/顯示類型的元素
                                if (elementType.Contains("table") || elementType.Contains("grid") ||
                                    elementType.Contains("label") || elementType.Contains("display") ||
                                    elementType.Contains("list") || elementType.Contains("panel") ||
                                    elementType.Contains("partial"))
                                {
                                    var desc = $"{element.ElementName}";
                                    if (!string.IsNullOrEmpty(element.Purpose))
                                    {
                                        desc += $"（{element.Purpose}）";
                                    }
                                    dataOutputs.Add(desc);
                                }
                            }
                        }
                    }
                }
            }

            // 組合輸出
            if (pageOutputs.Count > 0)
            {
                outputParts.Add("【頁面輸出】\n• " + string.Join("\n• ", pageOutputs.Distinct()));
            }
            if (dataOutputs.Count > 0)
            {
                outputParts.Add("【資料區塊】\n• " + string.Join("\n• ", dataOutputs.Distinct()));
            }

            return outputParts.Count > 0 ? string.Join("\n\n", outputParts) : "";
        }

        /// <summary>
        /// 智能合併兩個 SystemFunction 的資訊
        /// </summary>
        private void MergeSystemFunctions(SystemFunction existing, SystemFunction newFunc)
        {
            // 合併描述 (取較長且更完整的)
            if (!string.IsNullOrEmpty(newFunc.Description))
            {
                if (string.IsNullOrEmpty(existing.Description) || 
                    newFunc.Description.Length > existing.Description.Length)
                {
                    existing.Description = newFunc.Description;
                }
                else if (!existing.Description.Contains(newFunc.Description) && 
                         !newFunc.Description.Contains(existing.Description))
                {
                    // 如果兩個描述互不包含,合併它們
                    existing.Description = $"{existing.Description}; {newFunc.Description}";
                }
            }

            // 合併業務價值說明
            if (!string.IsNullOrEmpty(newFunc.BusinessValue))
            {
                if (string.IsNullOrEmpty(existing.BusinessValue) || 
                    newFunc.BusinessValue.Length > existing.BusinessValue.Length)
                {
                    existing.BusinessValue = newFunc.BusinessValue;
                }
            }

            // 🆕 智能合併 FrontendUI (不重複,用分號分隔)
            if (!string.IsNullOrEmpty(newFunc.FrontendUI))
            {
                if (string.IsNullOrEmpty(existing.FrontendUI))
                {
                    existing.FrontendUI = newFunc.FrontendUI;
                }
                else if (!existing.FrontendUI.Contains(newFunc.FrontendUI))
                {
                    existing.FrontendUI = $"{existing.FrontendUI}; {newFunc.FrontendUI}";
                }
            }

            // 🆕 智能合併 BackendLogic (同上)
            if (!string.IsNullOrEmpty(newFunc.BackendLogic))
            {
                if (string.IsNullOrEmpty(existing.BackendLogic))
                {
                    existing.BackendLogic = newFunc.BackendLogic;
                }
                else if (!existing.BackendLogic.Contains(newFunc.BackendLogic))
                {
                    existing.BackendLogic = $"{existing.BackendLogic}; {newFunc.BackendLogic}";
                }
            }

            // 合併使用者角色
            if (newFunc.UserRoles != null && newFunc.UserRoles.Any())
            {
                existing.UserRoles ??= new List<string>();
                foreach (var role in newFunc.UserRoles)
                {
                    if (!existing.UserRoles.Contains(role))
                    {
                        existing.UserRoles.Add(role);
                    }
                }
            }

            // 合併相關頁面
            if (newFunc.RelatedPages != null && newFunc.RelatedPages.Any())
            {
                existing.RelatedPages ??= new List<string>();
                foreach (var page in newFunc.RelatedPages)
                {
                    if (!existing.RelatedPages.Contains(page))
                    {
                        existing.RelatedPages.Add(page);
                    }
                }
            }

            // 優先級和複雜度：取較高的
            if (!string.IsNullOrEmpty(newFunc.Priority))
            {
                if (string.IsNullOrEmpty(existing.Priority))
                {
                    existing.Priority = newFunc.Priority;
                }
                else if (newFunc.Priority == "高" || 
                         (newFunc.Priority == "中" && existing.Priority == "低"))
                {
                    existing.Priority = newFunc.Priority;
                }
            }

            if (!string.IsNullOrEmpty(newFunc.ComplexityLevel))
            {
                if (string.IsNullOrEmpty(existing.ComplexityLevel))
                {
                    existing.ComplexityLevel = newFunc.ComplexityLevel;
                }
                else if (newFunc.ComplexityLevel == "複雜" || 
                         (newFunc.ComplexityLevel == "中等" && existing.ComplexityLevel == "簡單"))
                {
                    existing.ComplexityLevel = newFunc.ComplexityLevel;
                }
            }
        }

        /// <summary>
        /// 從 PageFunctions 的 UIElements 生成前端 UI 描述
        /// </summary>
        private string GenerateUIDescriptionFromPageFunctions(List<PageFunction> pageFunctions)
        {
            if (pageFunctions == null || !pageFunctions.Any())
                return string.Empty;

            var uiDescriptions = new List<string>();

            foreach (var pageFunc in pageFunctions)
            {
                if (pageFunc.UIElements != null && pageFunc.UIElements.Any())
                {
                    var elementDescriptions = new List<string>();
                    
                    foreach (var element in pageFunc.UIElements)
                    {
                        // 格式: [元件類型「元件名稱」- 用途說明]
                        var elementDesc = $"{element.ElementType}「{element.ElementName}」";
                        
                        if (!string.IsNullOrEmpty(element.Purpose))
                        {
                            elementDesc += $" - {element.Purpose}";
                        }
                        
                        elementDescriptions.Add(elementDesc);
                    }

                    if (elementDescriptions.Any())
                    {
                        var pageName = !string.IsNullOrEmpty(pageFunc.FunctionName) 
                            ? pageFunc.FunctionName 
                            : "頁面";
                        
                        uiDescriptions.Add($"{pageName}需要有: {string.Join("; ", elementDescriptions)}");
                    }
                }
            }

            return string.Join(" | ", uiDescriptions);
        }

        /// <summary>
        /// 🆕 判斷是否為「頁面相關」的功能
        /// 只有頁面相關的功能才需要生成 FrontendUI 描述
        /// </summary>
        private bool IsPageRelatedFunction(string fileName, string functionName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var lowerFileName = fileName.ToLowerInvariant();
            var lowerFunctionName = functionName?.ToLowerInvariant() ?? "";

            // 1. 來自 View 檔案 (.cshtml, .aspx, .html) → 一定是頁面相關
            if (IsViewFile(lowerFileName))
            {
                return true;
            }

            // 2. 來自 Controller 檔案，且功能名稱包含頁面相關關鍵字
            if (IsControllerFile(fileName))
            {
                var pageKeywords = new[] { "頁面", "顯示", "載入", "初始", "index", "view", "page", "display", "show", "render" };
                if (pageKeywords.Any(keyword => lowerFunctionName.Contains(keyword)))
                {
                    return true;
                }
            }

            // 3. 配置類檔案 (web.config, appsettings, etc.) → 不是頁面相關
            var configExtensions = new[] { ".config", ".json", ".xml", ".yaml", ".yml" };
            if (configExtensions.Any(ext => lowerFileName.EndsWith(ext)))
            {
                return false;
            }

            // 4. _ViewStart, _ViewImports 等共用檔案 → 不是頁面相關
            if (lowerFileName.Contains("_viewstart") || lowerFileName.Contains("_viewimports"))
            {
                return false;
            }

            return false;
        }

        /// <summary>
        /// 🆕 判斷是否為 View 檔案
        /// </summary>
        private bool IsViewFile(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var lowerFileName = fileName.ToLowerInvariant();
            var viewExtensions = new[] { ".cshtml", ".aspx", ".ascx", ".razor", ".html", ".htm" };
            
            // 排除共用版面配置檔案
            if (lowerFileName.Contains("_viewstart") || 
                lowerFileName.Contains("_viewimports") ||
                lowerFileName.Contains("_layout"))
            {
                return false;
            }

            return viewExtensions.Any(ext => lowerFileName.EndsWith(ext));
        }

        /// <summary>
        /// 🆕 判斷是否為 Controller 檔案
        /// </summary>
        private bool IsControllerFile(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var lowerFileName = fileName.ToLowerInvariant();
            return lowerFileName.Contains("controller") && lowerFileName.EndsWith(".cs");
        }

        /// <summary>
        /// 🆕 從檔案路徑提取模組名稱（第一層資料夾）
        /// 例如：「薪資查詢/SalaryQuery.aspx」→「薪資查詢」
        ///       「電子簽到/CheckIn.aspx.cs」→「電子簽到」
        /// </summary>
        private string ExtractModuleNameFromPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return "未分類";

            // 標準化路徑分隔符
            var normalizedPath = filePath.Replace('\\', '/').Trim('/');
            
            // 分割路徑
            var parts = normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            
            if (parts.Length == 0)
                return "未分類";
            
            // 如果只有一個部分（即檔案名稱），嘗試從檔案名稱推斷模組
            if (parts.Length == 1)
            {
                return InferModuleFromFileName(parts[0]);
            }
            
            // 取第一層資料夾作為模組名稱
            var moduleName = parts[0];
            
            // 過濾掉一些通用的資料夾名稱
            var genericFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "src", "source", "app", "pages", "views", "controllers", 
                "services", "models", "components", "lib", "utils",
                "aspx", "cshtml", "razor"
            };
            
            if (genericFolders.Contains(moduleName))
            {
                // 如果第一層是通用名稱，嘗試使用第二層
                if (parts.Length > 1 && !genericFolders.Contains(parts[1]))
                {
                    moduleName = parts[1];
                }
                else
                {
                    // 從檔案名稱推斷
                    return InferModuleFromFileName(parts[^1]);
                }
            }
            
            _logger.LogDebug("📁 從路徑 '{FilePath}' 提取模組名稱: '{ModuleName}'", filePath, moduleName);
            return moduleName;
        }

        /// <summary>
        /// 從檔案名稱推斷模組名稱
        /// </summary>
        private string InferModuleFromFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return "未分類";
            
            // 移除副檔名
            var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
            
            // 常見的模組關鍵字對應
            var moduleKeywords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Salary", "薪資查詢" },
                { "Pay", "薪資查詢" },
                { "Leave", "假單查詢" },
                { "Holiday", "假單查詢" },
                { "Vacation", "假單查詢" },
                { "CheckIn", "電子簽到" },
                { "SignIn", "電子簽到" },
                { "Attendance", "電子簽到" },
                { "Login", "登入" },
                { "Auth", "登入" },
                { "Report", "報表功能" },
                { "Export", "報表功能" }
            };
            
            foreach (var keyword in moduleKeywords)
            {
                if (nameWithoutExt.Contains(keyword.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return keyword.Value;
                }
            }
            
            return "未分類";
        }

        public string GenerateSystemFunctionListDocument(List<SystemFunction> systemFunctions)
        {
            var document = new StringBuilder();

            // 文件標題
            document.AppendLine("# 系統功能清單");
            document.AppendLine();
            document.AppendLine("本文件列出系統提供的所有功能，依據功能分類進行整理。");
            document.AppendLine();

            // 統計資訊
            document.AppendLine("## 功能統計");
            document.AppendLine($"- **總功能數量**: {systemFunctions.Count} 個");
            
            var categories = systemFunctions.GroupBy(f => f.Category);
            foreach (var category in categories.OrderBy(c => c.Key))
            {
                document.AppendLine($"- **{category.Key}**: {category.Count()} 個");
            }
            document.AppendLine();

            // 功能重要性統計
            var priorityGroups = systemFunctions.GroupBy(f => f.Priority ?? "未分類");
            document.AppendLine("## 功能重要性分布");
            foreach (var priority in priorityGroups.OrderBy(p => GetPriorityOrder(p.Key)))
            {
                document.AppendLine($"- **{priority.Key}**: {priority.Count()} 個");
            }
            document.AppendLine();

            // 按分類列出功能
            document.AppendLine("## 功能清單");
            document.AppendLine();

            foreach (var category in categories.OrderBy(c => c.Key))
            {
                document.AppendLine($"### {category.Key}");
                document.AppendLine();

                var functionsInCategory = category.OrderBy(f => f.FunctionId);
                
                foreach (var function in functionsInCategory)
                {
                    document.AppendLine($"#### {function.FunctionName} ({function.FunctionId})");
                    document.AppendLine();
                    document.AppendLine($"**功能描述**: {function.Description}");
                    document.AppendLine();
                    document.AppendLine($"**業務價值**: {function.BusinessValue}");
                    document.AppendLine();

                    if (function.UserRoles != null && function.UserRoles.Any())
                    {
                        document.AppendLine($"**適用角色**: {string.Join(", ", function.UserRoles)}");
                        document.AppendLine();
                    }

                    if (!string.IsNullOrEmpty(function.Priority))
                    {
                        document.AppendLine($"**重要性**: {function.Priority}");
                        document.AppendLine();
                    }

                    if (!string.IsNullOrEmpty(function.ComplexityLevel))
                    {
                        document.AppendLine($"**複雜度**: {function.ComplexityLevel}");
                        document.AppendLine();
                    }

                    if (function.RelatedPages != null && function.RelatedPages.Any())
                    {
                        document.AppendLine($"**相關頁面**:");
                        foreach (var page in function.RelatedPages)
                        {
                            document.AppendLine($"- `{page}`");
                        }
                        document.AppendLine();
                    }

                    document.AppendLine("---");
                    document.AppendLine();
                }
            }

            return document.ToString();
        }

        public async Task<string> GenerateAndSaveSystemFunctionListAsync(string fileId)
        {
            try
            {
                _logger.LogInformation("Starting system function list generation for fileId: {FileId}", fileId);

                // 提取系統功能
                var systemFunctions = await ExtractSystemFunctionsAsync(fileId);

                if (!systemFunctions.Any())
                {
                    _logger.LogWarning("No system functions found for fileId: {FileId}", fileId);
                    throw new InvalidOperationException("No system functions found to generate document");
                }

                // 生成文件內容
                var documentContent = GenerateSystemFunctionListDocument(systemFunctions);

                // 🔐 使用安全的路徑取得方法
                var outputFolder = GetSafeManifestPath(fileId);
                Directory.CreateDirectory(outputFolder);

                var documentPath = Path.Combine(outputFolder, "system_function_list.md");
                await File.WriteAllTextAsync(documentPath, documentContent);

                // 同時儲存 JSON 格式的系統功能清單
                var jsonPath = Path.Combine(outputFolder, "system_functions.json");
                var jsonContent = JsonSerializer.Serialize(systemFunctions, new JsonSerializerOptions 
                { 
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                });
                await File.WriteAllTextAsync(jsonPath, jsonContent);

                _logger.LogInformation("System function list generated successfully for fileId: {FileId}, saved to: {DocumentPath}", 
                    fileId, documentPath);

                return documentPath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating system function list for fileId: {FileId}", fileId);
                throw;
            }
        }

        public async Task<string> GenerateUIElementListDocumentAsync(string fileId)
        {
            try
            {
                // 🔐 使用安全的路徑取得方法
                var safeManifestFolder = GetSafeManifestPath(fileId);
                var analysisResultsPath = Path.Combine(safeManifestFolder, "analysis_results.json");
                
                if (!File.Exists(analysisResultsPath))
                {
                    _logger.LogWarning("Analysis results not found for fileId: {FileId}", fileId);
                    return "# UI 元素清單\n\n未找到分析結果檔案。";
                }

                var jsonContent = await File.ReadAllTextAsync(analysisResultsPath);
                
                // 🔐 使用不區分大小寫的 JSON 反序列化
                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var analysisResults = JsonSerializer.Deserialize<List<FileAnalysisResult>>(jsonContent, jsonOptions);

                if (analysisResults == null)
                {
                    _logger.LogWarning("Failed to deserialize analysis results for fileId: {FileId}", fileId);
                    return "# UI 元素清單\n\n無法解析分析結果。";
                }

                var document = new StringBuilder();

                // 文件標題和說明
                document.AppendLine("# UI 元素清單");
                document.AppendLine();
                document.AppendLine("本文件列出系統中所有 CSHTML 頁面的 UI 元素，包含元素類型、名稱和用途說明。");
                document.AppendLine();

                // 篩選出有 PageFunctions 的檔案（通常是 CSHTML 檔案）
                var cshtmlFiles = analysisResults
                    .Where(r => r.PageFunctions != null && r.PageFunctions.Any())
                    .OrderBy(r => r.FileName)
                    .ToList();

                if (!cshtmlFiles.Any())
                {
                    document.AppendLine("**注意**: 未找到包含 UI 元素的頁面檔案。");
                    return document.ToString();
                }

                // 統計資訊
                var totalUIElements = cshtmlFiles
                    .SelectMany(f => f.PageFunctions ?? new List<PageFunction>())
                    .SelectMany(pf => pf.UIElements ?? new List<UIElement>())
                    .Count();

                document.AppendLine("## 統計資訊");
                document.AppendLine($"- **頁面總數**: {cshtmlFiles.Count} 個");
                document.AppendLine($"- **UI 元素總數**: {totalUIElements} 個");
                document.AppendLine();

                // 元素類型統計
                var elementTypeStats = cshtmlFiles
                    .SelectMany(f => f.PageFunctions ?? new List<PageFunction>())
                    .SelectMany(pf => pf.UIElements ?? new List<UIElement>())
                    .GroupBy(ui => ui.ElementType)
                    .OrderByDescending(g => g.Count())
                    .ToList();

                if (elementTypeStats.Any())
                {
                    document.AppendLine("## 元素類型分布");
                    foreach (var typeGroup in elementTypeStats)
                    {
                        document.AppendLine($"- **{typeGroup.Key}**: {typeGroup.Count()} 個");
                    }
                    document.AppendLine();
                }

                // 按頁面列出 UI 元素
                document.AppendLine("## UI 元素詳細清單");
                document.AppendLine();

                foreach (var file in cshtmlFiles)
                {
                    var fileName = Path.GetFileNameWithoutExtension(file.FileName);
                    document.AppendLine($"### 📄 {fileName}");
                    document.AppendLine($"**檔案路徑**: `{file.FileName}`");
                    document.AppendLine();

                    if (!string.IsNullOrEmpty(file.ClassSummary))
                    {
                        document.AppendLine($"**頁面說明**: {file.ClassSummary}");
                        document.AppendLine();
                    }

                    var allUIElements = (file.PageFunctions ?? new List<PageFunction>())
                        .SelectMany(pf => pf.UIElements ?? new List<UIElement>())
                        .ToList();

                    if (allUIElements.Any())
                    {
                        document.AppendLine("#### UI 元素列表");
                        document.AppendLine();

                        // 按元素類型分組
                        var elementsByType = allUIElements
                            .GroupBy(ui => ui.ElementType)
                            .OrderBy(g => g.Key);

                        foreach (var typeGroup in elementsByType)
                        {
                            document.AppendLine($"**{typeGroup.Key}**");
                            document.AppendLine();

                            foreach (var element in typeGroup.OrderBy(e => e.ElementName))
                            {
                                document.AppendLine($"- **{element.ElementName}**");
                                document.AppendLine($"  - *用途*: {element.Purpose}");
                                document.AppendLine();
                            }
                        }
                    }
                    else
                    {
                        document.AppendLine("*此頁面未識別出 UI 元素。*");
                        document.AppendLine();
                    }

                    document.AppendLine("---");
                    document.AppendLine();
                }

                // 添加索引
                document.AppendLine("## 📚 UI 元素索引");
                document.AppendLine();
                document.AppendLine("### 按元素類型索引");

                foreach (var typeGroup in elementTypeStats)
                {
                    document.AppendLine($"#### {typeGroup.Key}");
                    
                    var elementsOfType = cshtmlFiles
                        .SelectMany(f => f.PageFunctions ?? new List<PageFunction>())
                        .SelectMany(pf => pf.UIElements ?? new List<UIElement>())
                        .Where(ui => ui.ElementType == typeGroup.Key)
                        .GroupBy(ui => ui.ElementName)
                        .OrderBy(g => g.Key);

                    foreach (var elementGroup in elementsOfType)
                    {
                        var firstElement = elementGroup.First();
                        var pages = elementGroup
                            .Select(e => cshtmlFiles.First(f => 
                                (f.PageFunctions ?? new List<PageFunction>()).Any(pf => 
                                    pf.UIElements != null && pf.UIElements.Contains(e)))
                                .FileName)
                            .Distinct()
                            .ToList();

                        document.AppendLine($"- **{elementGroup.Key}**: {firstElement.Purpose}");
                        document.AppendLine($"  - *出現頁面*: {string.Join(", ", pages.Select(p => Path.GetFileNameWithoutExtension(p)))}");
                        document.AppendLine();
                    }
                }

                _logger.LogInformation("Generated UI element list document for fileId: {FileId}", fileId);
                return document.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating UI element list document for fileId: {FileId}", fileId);
                return $"# UI 元素清單\n\n生成文件時發生內部錯誤";
            }
        }

        public async Task<string> GenerateAndSaveUIElementListAsync(string fileId)
        {
            try
            {
                _logger.LogInformation("Starting UI element list generation for fileId: {FileId}", fileId);

                // 生成 UI 元素清單文件內容
                var documentContent = await GenerateUIElementListDocumentAsync(fileId);

                // 🔐 使用安全的路徑取得方法
                var outputFolder = GetSafeManifestPath(fileId);
                Directory.CreateDirectory(outputFolder);

                var documentPath = Path.Combine(outputFolder, "ui_elements_list.md");
                await File.WriteAllTextAsync(documentPath, documentContent);

                _logger.LogInformation("UI element list generated successfully for fileId: {FileId}, saved to: {DocumentPath}", 
                    fileId, documentPath);

                return documentPath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating and saving UI element list for fileId: {FileId}", fileId);
                throw;
            }
        }

        private static int GetPriorityOrder(string priority)
        {
            return priority switch
            {
                "高" => 1,
                "中" => 2,
                "低" => 3,
                _ => 4
            };
        }

        public async Task UpdateSystemFunctionsAsync(string fileId, List<SystemFunction> functions)
        {
            try
            {
                _logger.LogInformation("Updating system functions for fileId: {FileId}", fileId);

                // 🔐 使用安全的路徑取得方法
                var safeManifestFolder = GetSafeManifestPath(fileId);
                var analysisResultsPath = Path.Combine(safeManifestFolder, "analysis_results.json");

                if (!File.Exists(analysisResultsPath))
                {
                    _logger.LogWarning("Analysis results file not found for fileId: {FileId}", fileId);
                    throw new FileNotFoundException($"Analysis results not found for fileId: {fileId}");
                }

                // 讀取現有的分析結果
                var jsonContent = await File.ReadAllTextAsync(analysisResultsPath);
                
                // 🔐 使用不區分大小寫的 JSON 反序列化
                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var analysisResults = JsonSerializer.Deserialize<List<FileAnalysisResult>>(jsonContent, jsonOptions);

                if (analysisResults == null)
                {
                    _logger.LogWarning("Failed to deserialize analysis results for fileId: {FileId}", fileId);
                    throw new InvalidOperationException("Failed to deserialize analysis results");
                }

                // 建立功能 ID 到檔案的映射
                var functionToFileMap = new Dictionary<string, string>();
                foreach (var result in analysisResults)
                {
                    if (result.SystemFunctions != null)
                    {
                        foreach (var func in result.SystemFunctions)
                        {
                            if (!functionToFileMap.ContainsKey(func.FunctionId))
                            {
                                functionToFileMap[func.FunctionId] = result.FileName;
                            }
                        }
                    }
                }

                // 清除所有檔案中的 SystemFunctions
                foreach (var result in analysisResults)
                {
                    result.SystemFunctions = new List<SystemFunction>();
                }

                // 將更新後的功能分配回對應的檔案
                foreach (var function in functions)
                {
                    if (functionToFileMap.TryGetValue(function.FunctionId, out var fileName))
                    {
                        var targetFile = analysisResults.FirstOrDefault(r => r.FileName == fileName);
                        if (targetFile != null)
                        {
                            targetFile.SystemFunctions!.Add(function);
                        }
                    }
                    else
                    {
                        // 如果是新增的功能，加到第一個檔案
                        if (analysisResults.Any())
                        {
                            analysisResults[0].SystemFunctions!.Add(function);
                        }
                    }
                }

                // 儲存更新後的分析結果
                var updatedJson = JsonSerializer.Serialize(analysisResults, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                });

                await File.WriteAllTextAsync(analysisResultsPath, updatedJson);
                _logger.LogInformation("Successfully updated system functions for fileId: {FileId}", fileId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating system functions for fileId: {FileId}", fileId);
                throw;
            }
        }

        public async Task<List<string>> GetErrorCodesAsync(string fileId)
        {
            try
            {
                // 🔐 使用安全的路徑取得方法
                var safeManifestFolder = GetSafeManifestPath(fileId);
                var errorCodesPath = Path.Combine(safeManifestFolder, "error_codes.json");

                if (!File.Exists(errorCodesPath))
                {
                    _logger.LogInformation("Error codes file not found for fileId: {FileId}, returning empty list", fileId);
                    return new List<string>();
                }

                var jsonContent = await File.ReadAllTextAsync(errorCodesPath);
                var errorCodes = JsonSerializer.Deserialize<List<string>>(jsonContent);

                return errorCodes ?? new List<string>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading error codes for fileId: {FileId}", fileId);
                return new List<string>();
            }
        }

        public async Task SaveErrorCodesAsync(string fileId, List<string> errorCodes)
        {
            try
            {
                _logger.LogInformation("Saving error codes for fileId: {FileId}", fileId);

                // 🔐 使用安全的路徑取得方法
                var outputFolder = GetSafeManifestPath(fileId);
                Directory.CreateDirectory(outputFolder);

                var errorCodesPath = Path.Combine(outputFolder, "error_codes.json");
                var jsonContent = JsonSerializer.Serialize(errorCodes, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                });

                await File.WriteAllTextAsync(errorCodesPath, jsonContent);
                _logger.LogInformation("Successfully saved {Count} error codes for fileId: {FileId}", errorCodes.Count, fileId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving error codes for fileId: {FileId}", fileId);
                throw;
            }
        }
    }
}
