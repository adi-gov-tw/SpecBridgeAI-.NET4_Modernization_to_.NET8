using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Prompts;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 提示詞生成服務 - 負責生成各種 LLM 提示詞
    /// </summary>
    public interface IPromptGenerationService
    {
        string BuildConversionPrompt(ConvertedFile file, ConversionJob job);
        string BuildErrorCorrectionPrompt(ConvertedFile file, string previousCode, List<string> errors, List<string> errorHistory, ConversionJob job);
        string BuildRuntimeErrorCorrectionPrompt(ConvertedFile file, string previousCode, List<string> runtimeErrors, List<string> errorHistory, ConversionJob job);
        string BuildCompleteRewritePrompt(ConvertedFile file, ConversionJob job);
        string BuildFileStructurePlanningPrompt(ConversionJob job);
        string BuildFunctionalRedesignPrompt(ConversionJob job); // 🆕 功能導向重新設計
        string BuildSystemArchitectureAnalysisPrompt(ConversionJob job);
        Task<string> RefreshPromptWithLatestAnalysisAsync(ConvertedFile file, ConversionJob job, List<string> errorHistory);
        string BuildRefreshedConversionPrompt(ConvertedFile file, ConversionJob job, string latestAnalysis, List<string> errorHistory);
        string GetSystemArchitectureGuidanceFromJob(ConversionJob job);
    }

    public class PromptGenerationService : IPromptGenerationService
    {
        private readonly ILogger<PromptGenerationService> _logger;
        private readonly IErrorAnalysisService _errorAnalysisService;
        private readonly PromptLoaderService _promptLoader;

        public PromptGenerationService(ILogger<PromptGenerationService> logger, IErrorAnalysisService errorAnalysisService, PromptLoaderService promptLoader)
        {
            _logger = logger;
            _errorAnalysisService = errorAnalysisService;
            _promptLoader = promptLoader;
        }

        public string BuildConversionPrompt(ConvertedFile file, ConversionJob job)
        {
            // 使用新的 Prompt 系統
            return CodeConversionPrompts.BuildConversionPrompt(file, job);
        }

        /// <summary>
        /// 建立錯誤修正提示詞 - 智能分析錯誤類型並提供精準修正策略
        /// </summary>
        public string BuildErrorCorrectionPrompt(ConvertedFile file, string previousCode, List<string> errors, List<string> errorHistory, ConversionJob job)
        {
            // 智能分析錯誤類型
            var errorAnalysis = _errorAnalysisService.AnalyzeErrorPatterns(errors, file.OriginalPath);
            var specificGuidance = _errorAnalysisService.GenerateSpecificErrorGuidance(errorAnalysis, file);
            
            var errorSummary = string.Join("\n", errors.Take(15));
            var historyText = errorHistory.Count > 1 ? 
                $"\n\n### 之前的錯誤歷史:\n{string.Join("\n", errorHistory.Take(errorHistory.Count - 1))}" : "";

            // 根據檔案類型判斷是否需要特殊處理
            var fileExtension = Path.GetExtension(file.OriginalPath).ToLower();
            var fileName = Path.GetFileName(file.OriginalPath);
            var isDesignerFile = file.OriginalPath.Contains(".designer.") || file.OriginalPath.Contains(".Designer.");
            var isCodeBehindFile = file.OriginalPath.EndsWith(".aspx.cs") || file.OriginalPath.EndsWith(".ascx.cs");
            var isWebFormFile = file.OriginalPath.EndsWith(".aspx") || file.OriginalPath.EndsWith(".ascx");
            var isProgramFile = fileName.Equals("Program.cs", StringComparison.OrdinalIgnoreCase);
            var isStartupFile = fileName.Equals("Startup.cs", StringComparison.OrdinalIgnoreCase);
            var isGlobalFile = fileName.Contains("Global", StringComparison.OrdinalIgnoreCase);

            return $@"
你是一個專業的 .NET 程式碼工程師，專精於.Net4及.Net8的程式，並且明確的了解有那些檔案是.Net4有但.Net8不支援的。基於智能錯誤分析，提供精準的修正策略。

### 🏗️ 系統架構理解指引
{GetSystemArchitectureGuidanceFromJob(job)}

### 📊 智能錯誤分析結果:
{errorAnalysis.Summary}

### 🎯 檔案類型識別:
- 檔案名稱: {fileName}
- 檔案類型: {fileExtension}
- Program.cs 檔案: {isProgramFile}
- Startup.cs 檔案: {isStartupFile}  
- Global 檔案: {isGlobalFile}
- Designer 檔案: {isDesignerFile}
- Code-Behind 檔案: {isCodeBehindFile}
- WebForm 檔案: {isWebFormFile}

### 原始檔案資訊:
- 檔案路徑: {file.OriginalPath}
- 原始內容:
```
{file.OriginalContent}
```

### 之前生成的程式碼 (有錯誤):
```
{previousCode}
```

### 🔍 編譯錯誤詳細分析:
{errorSummary}

{historyText}

### 🛠️ 精準修正策略:
{specificGuidance}

### ✅ 修正要求:
1. **基於錯誤類型採用對應策略** - 根據上述分析結果精準修正
2. **確保語法正確性** - 特別注意大括號、括號配對和語法結構
3. **使用 .NET 8 現代語法** - 採用最新的語言特性和最佳實踐
4. **完整的檔案內容** - 提供可編譯的完整程式碼
5. **符合檔案類型預期** - 確保內容與檔案類型匹配

### 輸出格式:
請輸出修正後的完整程式碼，用 ```csharp 和 ``` 包圍（如果是 C# 檔案）。

修正後的程式碼:
";
        }

        /// <summary>
        /// 建立運行時錯誤修正提示詞
        /// </summary>
        public string BuildRuntimeErrorCorrectionPrompt(ConvertedFile file, string previousCode, List<string> runtimeErrors, List<string> errorHistory, ConversionJob job)
        {
            var runtimeErrorSummary = string.Join("\n", runtimeErrors.Take(10));
            var historyText = errorHistory.Count > 1 ? 
                $"\n\n### 之前的錯誤歷史:\n{string.Join("\n", errorHistory.Take(errorHistory.Count - 1))}" : "";

            return $@"
你是一個專業的 .NET 程式碼轉換專家。編譯已經通過，但在執行時發現了運行時錯誤。

### 🏗️ 系統架構理解指引
{GetSystemArchitectureGuidanceFromJob(job)}

### 原始檔案資訊:
- 檔案路徑: {file.OriginalPath}
- 原始內容:
```
{file.OriginalContent}
```

### 當前程式碼 (編譯通過但有運行時錯誤):
```
{previousCode}
```

### 運行時錯誤分析:
{runtimeErrorSummary}

{historyText}

### 運行時錯誤修正策略:
1. **依賴注入問題** - 確保所有服務都正確註冊
2. **配置問題** - 檢查 appsettings.json 配置項
3. **路由問題** - 確保路由配置正確
4. **中介軟體順序** - 檢查 Program.cs 中的中介軟體順序
5. **資料庫連接** - 確保連接字串和 Entity Framework 配置正確
6. **缺少套件** - 確保所需的 NuGet 套件都已安裝
7. **權限問題** - 檢查檔案或資料庫存取權限
8. **初始化順序** - 確保服務初始化順序正確

### 修正要求:
1. **保持編譯通過** - 確保修正後依然能編譯
2. **修正運行時問題** - 針對具體的運行時錯誤進行修正
3. **使用 .NET 8 最佳實踐** - 確保符合現代 .NET 開發規範
4. **完整的程式碼** - 提供完整的修正後程式碼
5. **基於系統架構** - 確保修正符合整體系統架構

### 輸出格式:
請輸出修正運行時錯誤後的完整程式碼，用 ```csharp 和 ``` 包圍（如果是 C# 檔案）。

修正後的程式碼:
";
        }

        public string BuildCompleteRewritePrompt(ConvertedFile file, ConversionJob job)
        {
            var fileExtension = Path.GetExtension(file.OriginalPath).ToLower();
            var fileName = Path.GetFileName(file.OriginalPath);
            var isDesignerFile = file.OriginalPath.Contains(".designer.") || file.OriginalPath.Contains(".Designer.");
            var isCodeBehindFile = file.OriginalPath.EndsWith(".aspx.cs") || file.OriginalPath.EndsWith(".ascx.cs");
            var isWebFormFile = file.OriginalPath.EndsWith(".aspx") || file.OriginalPath.EndsWith(".ascx");
            var isConfigFile = fileExtension == ".config";
            var isXmlFile = fileExtension == ".xml";

            // 根據文件類型生成專門的轉換指導
            var conversionGuidance = GetConversionGuidanceByFileType(fileExtension, isWebFormFile, isCodeBehindFile, isConfigFile);

            return $@"
你是一個專業的 .NET 程式碼轉換專家。需要將以下檔案從舊版 .NET Framework 完全重新編寫為 .NET 8 版本。

### 🏗️ 系統架構理解指引
{GetSystemArchitectureGuidanceFromJob(job)}

### 📁 檔案基本資訊：
- 檔案名稱: {fileName}
- 檔案類型: {fileExtension}
- Designer 檔案: {isDesignerFile}
- Code-Behind 檔案: {isCodeBehindFile}
- WebForm 檔案: {isWebFormFile}
- 配置檔案: {isConfigFile}

### 📄 原始檔案內容：
```
{file.OriginalContent}
```

{conversionGuidance}

### 🎯 完全重寫要求：
1. **忽略之前的轉換結果** - 完全從零開始重新設計
2. **採用 .NET 8 MVC/Razor Pages 架構** - 不要產生任何 WebForms 檔案
3. **現代化設計模式** - 依賴注入、異步編程、配置管理等
4. **正確的檔案結構** - 確保內容符合 .NET 8 架構標準
5. **完整且可編譯** - 提供完整的程式碼，確保能夠編譯通過
6. **保持功能完整性** - 保留原始檔案的所有業務邏輯和功能

### ⚠️ 嚴格禁止事項：
- ❌ **絕對不要產生 .aspx 檔案** - .NET 8 不支援 WebForms
- ❌ **絕對不要產生 web.config** - 使用 appsettings.json 代替
- ❌ **絕對不要使用 <asp: 控制項** - 使用 HTML + Tag Helpers
- ❌ **絕對不要使用 Page_Load 事件** - 使用 Controller Actions 或 PageModel 方法

### ✅ 必須輸出的現代架構：
- ✅ **Controller + Views** (MVC 模式) 或 **PageModel + Pages** (Razor Pages)
- ✅ **appsettings.json** 配置檔案
- ✅ **Program.cs** 應用程式啟動配置
- ✅ **純 HTML + Razor 語法** 的 .cshtml 檔案

### 🚀 現代化要求：
- 使用 **頂層語句** (top-level statements) 適當的地方
- 採用 **record types** 和 **pattern matching** 
- 使用 **async/await** 非同步程式設計
- 實現適當的 **錯誤處理** 和 **日誌記錄**
- 遵循 **SOLID 原則** 和 **Clean Code** 實踐

### 📋 輸出格式：
請提供轉換後的完整程式碼，使用適當的程式碼區塊標記：
- C# 檔案用 ```csharp
- JSON 檔案用 ```json
- HTML/Razor 檔案用 ```html 或 ```razor

轉換後的程式碼：
";
        }

        public string BuildFileStructurePlanningPrompt(ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine(@"
你是一個資深的 .NET 架構師，需要為 Web Forms 到 .NET 8 的轉換項目制定完整的檔案結構計劃。

## 🎯 核心任務
基於提供的系統分析結果，設計一個現代化的 .NET 8 專案結構，確保：
1. **架構清晰** - 採用清晰的層次架構
2. **檔案組織合理** - 檔案按功能和類型組織
3. **.csproj 檔案位置正確** - 必須位於根目錄，這是最高優先級要求
4. **相依性管理** - 明確定義檔案間的依賴關係

## ⚠️ 重要約束條件
1. **.csproj 檔案必須位於根目錄** - 這是絕對要求，不可妥協
2. **避免深層巢狀** - 保持目錄結構簡潔
3. **遵循 .NET 8 約定** - 使用標準的資料夾結構
4. **確保可建置** - 所有檔案路徑必須正確
5. **只處理程式碼檔案** - 跳過 .config、.dll、.exe 等非程式碼檔案");

            // 添加檔案信息 - 只顯示程式碼檔案
            var codeFiles = job.ConvertedFiles
                .Where(f => !ShouldSkipFileInPlanning(f.OriginalPath))
                .ToList();
                
            if (codeFiles.Any())
            {
                prompt.AppendLine("\n## 📁 需要轉換的程式碼檔案:");
                foreach (var file in codeFiles.Take(20))
                {
                    prompt.AppendLine($"- {file.OriginalPath} ({file.Language})");
                }
                
                if (codeFiles.Count > 20)
                {
                    prompt.AppendLine($"... 共 {codeFiles.Count} 個程式碼檔案");
                }
            }

            // 添加系統架構指引
            prompt.AppendLine($@"

## 🏗️ 系統架構指引
{GetSystemArchitectureGuidanceFromJob(job)}

## 📋 輸出要求
請提供 JSON 格式的檔案結構計劃，**只包含程式碼檔案**（.cs, .aspx, .ascx, .csproj 等），跳過配置檔案和二進制檔案：

```json
{{
  ""projectName"": ""專案名稱"",
  ""rootDirectory"": ""."",
  ""targetFramework"": ""net8.0"",
  ""projectType"": ""AspNetCore"",
  ""files"": [
    {{
      ""originalPath"": ""原始檔案路徑"",
      ""targetPath"": ""目標檔案路徑"",
      ""fileType"": ""檔案類型"",
      ""priority"": 1,
      ""dependencies"": [""相依檔案列表""],
      ""conversionStrategy"": ""轉換策略說明""
    }}
  ],
  ""directories"": [
    {{
      ""path"": ""目錄路徑"",
      ""purpose"": ""目錄用途說明""
    }}
  ],
  ""specialInstructions"": [
    ""特殊指示1"",
    ""特殊指示2""
  ]
}}
```

## 🎯 特別強調
1. **.csproj 檔案必須在根目錄** - targetPath 必須是 ""ProjectName.csproj""
2. **Controllers 放在 Controllers/ 目錄**
3. **Views 放在 Views/ 目錄** 
4. **Models 放在 Models/ 目錄**
5. **wwwroot/ 放置靜態檔案**
6. **appsettings.json 在根目錄**
7. **Program.cs 在根目錄**

檔案結構計劃:");

            return prompt.ToString();
        }

        public string BuildSystemArchitectureAnalysisPrompt(ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine(@"
你是一個資深的 .NET 系統架構師。請通讀並分析以下資料，深入理解整個系統的架構、功能模組、依賴關係和設計模式。

## 分析任務
請仔細分析提供的中介文件和 SA 文件，理解系統的：
1. **整體架構模式** (MVC, Web Forms, 三層式架構等)
2. **核心業務功能** 和模組劃分
3. **數據流向** 和處理邏輯
4. **依賴關係** (資料庫、外部服務、第三方套件等)
5. **關鍵類別和介面** 的職責
6. **設計模式** 的使用情況

## 輸出要求
請提供結構化的分析結果，包含：
1. **系統概述** - 整體描述和主要功能
2. **架構分析** - 架構模式和層次結構
3. **業務模組** - 各功能模組及其職責
4. **數據模型** - 重要的實體和關係
5. **技術依賴** - 使用的技術棧和外部依賴
6. **轉換建議** - 轉為 .NET 8 時的重點考量");

            // 添加檔案信息
            if (job.ConvertedFiles.Any())
            {
                prompt.AppendLine("\n## 📁 專案檔案結構:");
                foreach (var file in job.ConvertedFiles.Take(30))
                {
                    prompt.AppendLine($"- {file.OriginalPath}");
                }
            }

            // 添加 SA 文件內容
            if (!string.IsNullOrEmpty(job.SaDocumentPath) && File.Exists(job.SaDocumentPath))
            {
                try
                {
                    var saContent = File.ReadAllText(job.SaDocumentPath);
                    prompt.AppendLine("\n## 📄 SA 分析文件:");
                    prompt.AppendLine(saContent.Length > 5000 ? saContent.Substring(0, 5000) + "..." : saContent);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read SA document at {Path}", job.SaDocumentPath);
                    prompt.AppendLine("\n## ⚠️ SA 文件讀取失敗: 請查看日誌");
                }
            }

            // 添加中介分析
            if (!string.IsNullOrEmpty(job.IntermediateAnalysisPath) && File.Exists(job.IntermediateAnalysisPath))
            {
                try
                {
                    var intermediateContent = File.ReadAllText(job.IntermediateAnalysisPath);
                    prompt.AppendLine("\n## 📊 中介分析結果:");
                    prompt.AppendLine(intermediateContent.Length > 3000 ? intermediateContent.Substring(0, 3000) + "..." : intermediateContent);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read intermediate analysis at {Path}", job.IntermediateAnalysisPath);
                    prompt.AppendLine("\n## ⚠️ 中介分析檔案讀取失敗: 請查看日誌");
                }
            }

            prompt.AppendLine(@"

**請特別識別和分析以下常見問題：**

### 1. Assembly 屬性問題
- 檢查是否有 AssemblyInfo.cs 檔案包含過時的 Assembly 屬性
- 識別需要移除的屬性：AssemblyTitle, AssemblyCompany, AssemblyProduct, AssemblyVersion 等
- 提供將這些屬性移至 .csproj 檔案的建議

### 2. 專案檔案格式
- 分析現有的 .csproj 檔案格式（舊格式 vs SDK 格式）
- 識別需要現代化的專案檔案

### 3. Web Forms 轉換
- 如果是 Web Forms 專案，分析轉換為 Razor Pages 或 MVC 的可行性
- 識別 .aspx 檔案和對應的 code-behind 檔案

### 4. 配置檔案
- 分析 web.config 或 app.config 需要轉換為 appsettings.json 的部分

### 5. 依賴套件
- 識別可能與 .NET 8 不相容的 NuGet 套件
- 建議替代方案或升級路徑

請提供詳細且結構化的分析結果，包含轉換風險評估和建議的轉換策略。");

            return prompt.ToString();
        }

        public async Task<string> RefreshPromptWithLatestAnalysisAsync(ConvertedFile file, ConversionJob job, List<string> errorHistory)
        {
            try
            {
                _logger.LogInformation("🔄 重新讀取中介文件以獲取最新分析結果");

                // 重新讀取分析結果
                var latestAnalysisResult = await ReadLatestAnalysisAsync(job);
                
                // 基於最新分析結果重新生成提示詞
                var refreshedPrompt = await BuildRefreshedConversionPromptAsync(file, job, latestAnalysisResult, errorHistory);
                
                _logger.LogInformation("✅ 已基於最新分析結果重新生成提示詞");
                return refreshedPrompt;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "重新讀取中介文件失敗，使用完全重寫策略");
                return BuildCompleteRewritePrompt(file, job);
            }
        }

        public string BuildRefreshedConversionPrompt(ConvertedFile file, ConversionJob job, string latestAnalysis, List<string> errorHistory)
        {
            var historyText = errorHistory.Count > 0 ? 
                $"\n\n### 之前的錯誤歷史:\n{string.Join("\n", errorHistory)}" : "";

            return $@"
你是一個專業的 .NET 程式碼轉換專家。經過多次嘗試後，需要基於最新的分析結果重新轉換此檔案。

### 🏗️ 系統架構理解指引
{GetSystemArchitectureGuidanceFromJob(job)}

### 最新分析結果:
{latestAnalysis}

### 原始檔案資訊:
- 檔案路徑: {file.OriginalPath}
- 原始內容:
```
{file.OriginalContent}
```

{historyText}

### 重新轉換策略:
基於最新的系統分析結果，請：

1. **重新理解檔案角色** - 根據最新分析確定此檔案在系統中的職責
2. **更新依賴關係** - 確保與其他轉換後的檔案相容
3. **採用新的架構模式** - 如果分析結果顯示了更好的架構模式
4. **修正之前的問題** - 避免重複之前遇到的錯誤
5. **完全重新設計** - 不要基於之前的轉換結果，從零開始

### 輸出要求:
1. 基於最新分析結果完全重新設計此檔案
2. 確保符合 .NET 8 最佳實踐
3. 考慮與其他檔案的依賴關係
4. 使用現代 C# 語法和模式
5. 確保編譯和運行時都無錯誤

### 輸出格式:
請輸出基於最新分析的全新程式碼，用 ```csharp 和 ``` 包圍（如果是 C# 檔案）。

重新設計的程式碼:
";
        }

        public async Task<string> BuildRefreshedConversionPromptAsync(ConvertedFile file, ConversionJob job, string latestAnalysis, List<string> errorHistory)
        {
            var historyText = errorHistory.Count > 0 ? 
                $"\n\n### 之前的錯誤歷史:\n{string.Join("\n", errorHistory)}" : "";

            return await _promptLoader.LoadPromptAsync(
                "RefreshedConversionPrompt",
                GetSystemArchitectureGuidanceFromJob(job),
                latestAnalysis,
                file.OriginalPath,
                file.OriginalContent,
                historyText);
        }

        public string GetSystemArchitectureGuidanceFromJob(ConversionJob job)
        {
            // 從工作中提取系統架構指引
            if (!string.IsNullOrEmpty(job.SystemArchitectureAnalysis))
            {
                return job.SystemArchitectureAnalysis;
            }

            // 如果沒有系統架構分析，提供預設指引
            return @"
基於專案結構分析，請遵循以下架構原則：
1. **採用 .NET 8 Minimal API 或 MVC 架構**
2. **使用依賴注入模式**
3. **配置管理使用 appsettings.json**
4. **遵循 SOLID 原則**
5. **使用異步編程模式**
6. **採用現代 C# 語法特性**
";
        }

        private async Task<string> ReadLatestAnalysisAsync(ConversionJob job)
        {
            try
            {
                var intermediateDir = Path.Combine(job.WorkingDirectory, "intermediate");
                var analysisFiles = new[]
                {
                    "file_analysis.json",
                    "system_analysis.txt",
                    "conversion_plan.txt",
                    "file_structure_plan.json"
                };

                var latestAnalysis = new StringBuilder();
                
                foreach (var fileName in analysisFiles)
                {
                    var filePath = Path.Combine(intermediateDir, fileName);
                    if (File.Exists(filePath))
                    {
                        var content = await File.ReadAllTextAsync(filePath);
                        latestAnalysis.AppendLine($"### {fileName}:");
                        latestAnalysis.AppendLine(content);
                        latestAnalysis.AppendLine();
                    }
                }

                return latestAnalysis.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "讀取最新分析結果失敗");
                return "無法讀取最新分析結果";
            }
        }

        /// <summary>
        /// 根據檔案類型生成專門的轉換指導
        /// </summary>
        private string GetConversionGuidanceByFileType(string fileExtension, bool isWebFormFile, bool isCodeBehindFile, bool isConfigFile)
        {
            return fileExtension.ToLower() switch
            {
                ".aspx" => GetWebFormConversionGuidance(),
                ".aspx.cs" => GetCodeBehindConversionGuidance(),
                ".config" => GetConfigFileConversionGuidance(),
                ".cs" when isCodeBehindFile => GetCodeBehindConversionGuidance(),
                ".cs" => GetCSharpFileConversionGuidance(),
                ".xml" => GetXmlFileConversionGuidance(),
                _ => GetGeneralConversionGuidance()
            };
        }

        private string GetWebFormConversionGuidance()
        {
            return @"
### 🌐 ASP.NET WebForms → .NET 8 MVC/Razor Pages 完全轉換策略

⚠️ **重要提醒**: .NET 8 不支援 WebForms！必須完全轉換為現代架構！

#### 核心轉換方法：
1. **檔案架構轉換**：
   - `.aspx` → `.cshtml` (Razor Views 或 Razor Pages)
   - `.aspx.cs` → `Controller` 或 `PageModel`
   - `web.config` → `appsettings.json` + `Program.cs`
   - **絕對不要產生 .aspx 檔案！**

2. **頁面轉換策略**：
   ```
   WebForms Page → MVC Controller + View
   或
   WebForms Page → Razor Pages (PageModel + .cshtml)
   ```

3. **控制項對應表**：
   ```
   <asp:Label> → <label> 或 @Html.Label
   <asp:TextBox> → <input> 或 @Html.TextBox
   <asp:Button> → <button type=""submit""> 或 <input type=""submit"">
   <asp:GridView> → HTML Table + LINQ 或使用第三方 Grid
   <asp:DropDownList> → <select> 或 @Html.DropDownList
   <form runat=""server""> → <form method=""post"">
   ```

4. **事件處理轉換**：
   ```csharp
   // WebForms (舊 - 不支援)
   protected void Page_Load(object sender, EventArgs e)
   
   // MVC Controller (新)
   public IActionResult Index()
   
   // Razor Pages (新)
   public async Task<IActionResult> OnGetAsync()
   ```

5. **ViewState 替代方案**：
   - 使用 **TempData** 處理跨請求狀態
   - 使用 **Session** 處理會話狀態
   - 使用 **Hidden Fields** 處理表單狀態
   - 使用 **JavaScript/AJAX** 處理客戶端狀態

#### 🎯 轉換輸出格式要求：

**如果轉換 Default.aspx**，輸出：
```csharp
// HomeController.cs
public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
    
    [HttpPost]
    public IActionResult Login()
    {
        return RedirectToAction(""Login"", ""Account"");
    }
}
```

```html
<!-- Views/Home/Index.cshtml -->
@{
    ViewData[""Title""] = ""Welcome to System"";
}

<div style=""text-align: center; margin-top: 50px;"">
    <h1>Welcome to System</h1>
    <p>Please press the below button to enter login page</p>
    <form method=""post"" asp-action=""Login"">
        <button type=""submit"" class=""btn btn-primary"">Login</button>
    </form>
</div>
```

**絕對不要輸出：**
- ❌ 任何 `.aspx` 檔案
- ❌ 任何 `<form runat=""server"">` 語法
- ❌ 任何 `<asp:` 控制項
- ❌ 任何 WebForms 特有語法";
        }

        private string GetCodeBehindConversionGuidance()
        {
            return @"
### 💻 Code-Behind → PageModel/Controller 轉換策略

#### 核心轉換方法：
1. **類別結構轉換**：
   - 繼承自 `Page` → 繼承自 `PageModel`
   - 移除 Web 控制項操作邏輯
   - 改用 Model Binding 和 Action Results

2. **生命週期方法對應**：
   ```csharp
   // WebForms (舊)
   protected void Page_Load(object sender, EventArgs e)
   
   // Razor Pages (新)
   public async Task<IActionResult> OnGetAsync()
   ```

3. **事件處理轉換**：
   ```csharp
   // WebForms (舊)
   protected void Button1_Click(object sender, EventArgs e)
   
   // Razor Pages (新)
   public async Task<IActionResult> OnPostAsync()
   ```

4. **依賴注入實現**：
   ```csharp
   public class LoginModel : PageModel
   {
       private readonly IUserService _userService;
       
       public LoginModel(IUserService userService)
       {
           _userService = userService;
       }
   }
   ```

5. **資料庫操作現代化**：
   - 使用 Entity Framework Core
   - 實現非同步操作 (async/await)
   - 使用正確的 Dispose 模式";
        }

        private string GetConfigFileConversionGuidance()
        {
            return @"
### ⚙️ Config 檔案 → .NET 8 現代配置轉換策略

⚠️ **重要提醒**: .NET 8 不支援 web.config！必須完全轉換為現代配置！

#### 核心轉換方法：
1. **Web.config → appsettings.json + Program.cs**：
   ```xml
   <!-- 舊的 Web.config (不支援) -->
   <appSettings>
     <add key=""ConnectionString"" value=""Server=..."" />
   </appSettings>
   
   <!-- 新的 appsettings.json -->
   {
     ""ConnectionStrings"": {
       ""DefaultConnection"": ""Server=...""
     }
   }
   ```

2. **系統設定轉換**：
   ```xml
   <!-- web.config (舊) -->
   <system.web>
     <compilation targetFramework=""4.8"" />
   </system.web>
   
   <!-- Program.cs (新) -->
   app.UseRouting();
   app.MapControllers();
   ```

3. **連接字串處理**：
   ```json
   {
     ""ConnectionStrings"": {
       ""DefaultConnection"": ""Server=localhost;Database=MyDb;Trusted_Connection=true;""
     },
     ""Logging"": {
       ""LogLevel"": {
         ""Default"": ""Information""
       }
     }
   }
   ```

4. **Program.cs 配置**：
   ```csharp
   var builder = WebApplication.CreateBuilder(args);
   
   builder.Services.AddControllersWithViews();
   builder.Services.AddDbContext<ApplicationDbContext>(options =>
       options.UseSqlServer(builder.Configuration.GetConnectionString(""DefaultConnection"")));
   
   var app = builder.Build();
   
   app.UseRouting();
   app.MapControllerRoute(
       name: ""default"",
       pattern: ""{controller=Home}/{action=Index}/{id?}"");
   
   app.Run();
   ```

#### 🎯 轉換輸出格式要求：

**正確輸出格式**：
```json
{
  ""ConnectionStrings"": {
    ""DefaultConnection"": ""your-connection-string""
  },
  ""Logging"": {
    ""LogLevel"": {
      ""Default"": ""Information""
    }
  }
}
```

**絕對不要輸出：**
- ❌ 任何 `web.config` 檔案
- ❌ 任何 `<configuration>` XML 結構
- ❌ 任何 `<system.web>` 設定
- ❌ 任何 WebForms 特有的配置

⚠️ **重要提醒**：輸出純 JSON 格式，不要產生 C# 程式碼！";
        }

        private string GetCSharpFileConversionGuidance()
        {
            return @"
### 🔧 C# 類別檔案現代化策略

#### 核心轉換要點：
1. **命名空間簡化**：
   - 使用檔案範圍命名空間 (C# 10+)
   - 移除不必要的 using 語句

2. **現代 C# 語法**：
   - 使用 record types 適當場合
   - 採用 pattern matching
   - 使用 nullable reference types

3. **依賴注入準備**：
   - 移除靜態依賴
   - 實現介面抽象
   - 設計可測試的架構

4. **非同步程式設計**：
   - 將同步方法轉為 async/await
   - 正確處理 ConfigureAwait
   - 使用 CancellationToken";
        }

        private string GetXmlFileConversionGuidance()
        {
            return @"
### 📄 XML 檔案處理策略

#### 檔案類型判斷：
1. **如果是設定檔** → 轉換為 appsettings.json
2. **如果是資料檔** → 考慮轉換為 JSON 或保持 XML
3. **如果是結構定義** → 轉換為 C# 類別或保持原樣

⚠️ **重要**：輸出對應的格式，不要產生 C# 程式碼！";
        }

        private string GetGeneralConversionGuidance()
        {
            return @"
### 🎯 一般檔案轉換策略

#### 基本原則：
1. **保持功能一致性** - 確保轉換後功能完全相同
2. **採用現代實踐** - 使用 .NET 8 最佳實踐
3. **確保可編譯性** - 轉換後必須能夠編譯通過
4. **增強可維護性** - 提升程式碼品質和可讀性";
        }

        /// <summary>
        /// 獲取專案命名空間 - 優先使用從原始專案提取的名稱，確保命名空間一致性
        /// </summary>
        private string GetProjectNamespace(ConversionJob job)
        {
            // 優先使用從原始專案提取的名稱
            if (!string.IsNullOrEmpty(job.ExtractedProjectName) &&
                job.ExtractedProjectName != ConversionUploadRequest.DefaultProjectName)
            {
                return job.ExtractedProjectName;
            }

            // 其次使用 Settings 中的 ProjectName
            if (!string.IsNullOrEmpty(job.Settings?.ProjectName))
            {
                return job.Settings.ProjectName;
            }

            // 最後使用預設值
            return ConversionUploadRequest.DefaultProjectName;
        }

        /// <summary>
        /// 🆕 功能導向重新設計 - 讓 LLM 基於功能分析完全重新設計 .NET 8 專案架構
        /// </summary>
        public string BuildFunctionalRedesignPrompt(ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine(@"
你是一個頂級的 .NET 8 架構師，負責將舊的 WebForms 專案**完全重新設計**為現代 .NET 8 應用程式。

## 🎯 **核心理念：功能導向重新設計**

**不要進行文件映射！** 忘記原始的文件結構，完全基於功能需求重新設計：

### 🔍 **你的任務**
1. **分析功能需求** - 理解原始專案要實現什麼功能
2. **設計最佳架構** - 用 .NET 8 最佳實踐重新設計
3. **創建現代化檔案結構** - 不受原始檔名限制
4. **確保功能完整** - 保持所有原有功能不變

### ✅ **核心要求**
- ✅ **功能等價性** - 新專案必須提供相同的業務功能
- ✅ **可編譯執行** - 必須是有效的 .NET 8 專案
- ✅ **現代架構** - 使用 ASP.NET Core MVC/Web API
- ✅ **最佳實踐** - 遵循 SOLID 原則和現代設計模式

### 🔧 **編譯要求 (重要)**
為確保代碼可以編譯，請遵循：
- 📦 **NuGet 套件**：只使用以下已包含的套件，不要引用不存在的套件
  - Microsoft.AspNetCore.Mvc (含 NewtonsoftJson), MediatR, AutoMapper, FluentValidation
  - Microsoft.EntityFrameworkCore, CsvHelper, Serilog, OData
  - Microsoft.AspNetCore.Identity, Swashbuckle (Swagger), HealthChecks
- 🚫 **Razor 語法警告**：在 .cshtml 檔案中絕對避免使用 C# 保留字作為變數名
  - ❌ 錯誤：`@namespace`, `@class`, `@using`, `@event` 
  - ✅ 正確：`@(namespaceName)`, `@(className)`, `@usingDirective`, `@eventName`
  - **關鍵**：任何 C# 保留字都必須用 `@()` 包裝或重新命名變數！
- ✅ **依賴注入**：正確註冊和使用 DI 容器中的服務
- ✅ **完整的 using 語句**：確保所有必要的 using 語句都包含
  - 例如：`using Microsoft.AspNetCore.Mvc.NewtonsoftJson;` for AddNewtonsoftJson
  - 例如：`using FluentValidation;` for AddValidatorsFromAssembly
  - 例如：`using Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore;` for AddDbContextCheck
- ✅ **語法完整性**：確保所有的 try-catch、if-else、大括號都配對完整");

            // 動態插入命名空間指引
            var projectNamespace = GetProjectNamespace(job);
            prompt.AppendLine($@"
- ✅ **命名空間**：使用 `{projectNamespace}` 作為根命名空間
  - Controllers: `{projectNamespace}.Controllers`
  - Models: `{projectNamespace}.Models`
  - Services: `{projectNamespace}.Services`
  - **重要**：所有 C# 檔案和 Razor 視圖都必須使用這個命名空間！

");

            prompt.Append(@"
### 🚫 **不要受限於**
- 🚫 原始檔案名稱 (例如：不用強制 Default.aspx → DefaultController)
- 🚫 原始目錄結構
- 🚫 舊的編程模式 (Page_Load, PostBack 等)
- 🚫 WebForms 特有的概念

### 🏗️ **設計自由度**
你可以完全自由地：
- 重新命名 Controllers (例如：HomeController, AuthController, ProductController)
- 設計合理的 View 結構
- 創建適當的 Models 和 Services
- 使用現代的依賴注入、中間件、配置等");

            // 添加原始專案分析 - 基於實際檔案分析結果
            prompt.AppendLine("\n## 📊 **原始專案實際功能分析**");
            
            // 讀取分析結果並提取實際功能
            var analysisResults = ExtractActualFunctionality(job);
            
            prompt.AppendLine("\n### 🎯 **實際發現的功能 (僅基於這些功能設計)**：");
            foreach (var function in analysisResults)
            {
                prompt.AppendLine($"- **{function.FunctionName}**: {function.Description}");
                if (function.Files.Any())
                {
                    prompt.AppendLine($"  - 來源檔案: {string.Join(", ", function.Files)}");
                }
            }
            
            prompt.AppendLine("\n⚠️ **重要約束**：只實現上述實際發現的功能，不要憑空添加額外功能！");
            
            var allFiles = job.ConvertedFiles.Where(f => !ShouldSkipFileInPlanning(f.OriginalPath)).ToList();
            var aspxFiles = allFiles.Where(f => f.OriginalPath.EndsWith(".aspx")).ToList();
            var codeBehindFiles = allFiles.Where(f => f.OriginalPath.EndsWith(".aspx.cs")).ToList();

            if (aspxFiles.Any())
            {
                prompt.AppendLine("\n### 🌐 **Web 頁面詳細分析**：");
                foreach (var file in aspxFiles.Take(10))
                {
                    prompt.AppendLine($"- {Path.GetFileName(file.OriginalPath)} - 需要分析其功能並重新設計");
                }
            }

            if (codeBehindFiles.Any())
            {
                prompt.AppendLine("\n### 🔧 **業務邏輯詳細分析**：");
                foreach (var file in codeBehindFiles.Take(10))
                {
                    prompt.AppendLine($"- {Path.GetFileName(file.OriginalPath)} - 需要轉換為 Controller 或 Service");
                }
            }

            prompt.AppendLine($@"

## 🎨 **設計範例思路** (僅供參考，請根據實際功能自由設計)

```
📁 MyModernApp/                    # 專案根目錄
├── 📄 MyModernApp.csproj         # .NET 8 專案檔
├── 📄 Program.cs                 # 應用程式入口點
├── 📄 appsettings.json          # 配置檔案
├── 📁 Controllers/              # MVC Controllers
│   ├── 📄 HomeController.cs     # 首頁功能
│   ├── 📄 AuthController.cs     # 認證功能
│   └── 📄 ApiController.cs      # API 端點
├── 📁 Views/                    # Razor Views
│   ├── 📁 Home/
│   │   ├── 📄 Index.cshtml
│   │   └── 📄 About.cshtml
│   ├── 📁 Auth/
│   │   ├── 📄 Login.cshtml
│   │   └── 📄 Register.cshtml
│   └── 📁 Shared/
│       ├── 📄 _Layout.cshtml
│       └── 📄 _ViewStart.cshtml
├── 📁 Models/                   # 數據模型
│   ├── 📄 User.cs
│   ├── 📄 Product.cs
│   └── 📄 ViewModels/
├── 📁 Services/                 # 業務邏輯服務
│   ├── 📄 IUserService.cs
│   ├── 📄 UserService.cs
│   └── 📄 DatabaseService.cs
└── 📁 wwwroot/                  # 靜態資源
    ├── 📁 css/
    ├── 📁 js/
    └── 📁 images/
```

## 📋 **輸出要求**

請分析原始專案的功能，然後提供一個**完全重新設計**的 .NET 8 專案結構規劃：

```json
{{
  ""redesignApproach"": ""functional"",
  ""projectName"": ""基於功能的專案名稱"",
  ""description"": ""專案功能描述"",
  ""targetFramework"": ""net8.0"",
  ""projectType"": ""AspNetCore"",
  ""functionalAreas"": [
    {{
      ""name"": ""功能區域名稱"",
      ""description"": ""功能描述"",
      ""originalFiles"": [""對應的原始檔案""],
      ""newImplementation"": ""新的實現方式描述""
    }}
  ],
  ""files"": [
    {{
      ""filePath"": ""Controllers/HomeController.cs"",
      ""fileType"": ""Controller"",
      ""purpose"": ""處理首頁相關功能"",
      ""originalSources"": [""對應的原始檔案列表""],
      ""functionalRequirements"": ""此檔案需要實現的具體功能""
    }}
  ],
  ""dependencies"": [
    ""Microsoft.AspNetCore.App"",
    ""其他需要的 NuGet 套件""
  ],
  ""architectureNotes"": ""架構設計說明和理由""
}}
```

**記住**：不要被原始檔案名稱限制，完全基於功能需求重新設計最佳的 .NET 8 架構！");

            return prompt.ToString();
        }

        private bool ShouldSkipFileInPlanning(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            var fileName = Path.GetFileName(filePath).ToLower();
            
            // 跳過不需要在規劃中考慮的檔案類型
            return extension is ".dll" or ".exe" or ".pdb" or ".cache" or ".tmp" or ".zip" or ".config" or ".xml" or ".settings"
                || fileName.StartsWith(".") 
                || fileName.Contains("temp") 
                || fileName.Contains("cache");
        }

        /// <summary>
        /// 從實際檔案分析結果中提取真正的功能需求
        /// </summary>
        private List<ActualFunction> ExtractActualFunctionality(ConversionJob job)
        {
            var functions = new List<ActualFunction>();
            
            foreach (var file in job.ConvertedFiles)
            {
                var fileName = Path.GetFileName(file.OriginalPath).ToLower();
                
                // 分析 Default.aspx - 主頁功能
                if (fileName.Contains("default.aspx") && !fileName.Contains(".cs"))
                {
                    functions.Add(new ActualFunction
                    {
                        FunctionName = "首頁/主畫面",
                        Description = "提供應用程式的入口點，通常包含歡迎訊息和導航連結",
                        Files = new[] { Path.GetFileName(file.OriginalPath) }
                    });
                }
                
                // 分析 Login.aspx - 登入功能
                if (fileName.Contains("login.aspx") && !fileName.Contains(".cs"))
                {
                    functions.Add(new ActualFunction
                    {
                        FunctionName = "使用者認證",
                        Description = "提供使用者登入功能，包含帳號密碼驗證",
                        Files = new[] { Path.GetFileName(file.OriginalPath) }
                    });
                }
                
                // 分析其他可能的功能頁面
                if (fileName.EndsWith(".aspx") && !fileName.Contains("default") && !fileName.Contains("login"))
                {
                    var baseName = Path.GetFileNameWithoutExtension(file.OriginalPath);
                    functions.Add(new ActualFunction
                    {
                        FunctionName = $"{baseName} 功能",
                        Description = $"基於 {baseName} 頁面的功能實現",
                        Files = new[] { Path.GetFileName(file.OriginalPath) }
                    });
                }
            }
            
            // 如果沒有發現特定功能，至少提供基本功能
            if (!functions.Any())
            {
                functions.Add(new ActualFunction
                {
                    FunctionName = "基本 Web 應用程式",
                    Description = "提供基本的 Web 應用程式架構和入口點",
                    Files = job.ConvertedFiles.Select(f => Path.GetFileName(f.OriginalPath)).Take(5).ToArray()
                });
            }
            
            return functions;
        }
    }
    
    /// <summary>
    /// 代表實際發現的應用程式功能
    /// </summary>
    public class ActualFunction
    {
        public string FunctionName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string[] Files { get; set; } = Array.Empty<string>();
    }
}
