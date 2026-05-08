using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    public class FunctionalRequirementAnalyzer : IFunctionalRequirementAnalyzer
    {
        private readonly ILogger<FunctionalRequirementAnalyzer> _logger;

        public FunctionalRequirementAnalyzer(ILogger<FunctionalRequirementAnalyzer> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// 創建功能需求分析計劃
        /// </summary>
        public async Task<ConversionPlan> CreateAnalysisPlanAsync(ConversionJob job)
        {
            _logger.LogInformation("🔍 開始創建功能需求分析計劃");

            try
            {
                var modules = await ExtractFunctionalModulesAsync(job.GetIntermediateAnalysisData());

                var plan = new ConversionPlan
                {
                    JobId = job.Id,
                    ProjectName = job.GetProjectName(),
                    TargetFramework = "net8.0",
                    OutputPath = job.GetOutputPath(),
                    FunctionalModules = modules,
                    ConversionStrategy = ConversionStrategy.FunctionalIncremental
                };

                // 模組優先級排序
                modules = await PrioritizeFunctionalModulesAsync(modules);

                // 識別必要依賴
                var dependencies = await IdentifyRequiredDependenciesAsync(modules);
                plan.RequiredDependencies = dependencies;

                plan.EstimatedComplexity = CalculateComplexity(modules);

                _logger.LogInformation("✅ 功能需求分析計劃創建完成，包含 {ModuleCount} 個功能模組", modules.Count);
                return plan;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 創建功能需求分析計劃失敗");
                return CreateFallbackPlan(job);
            }
        }

        /// <summary>
        /// 從分析 JSON 中提取功能模組 - 支援新的檔案分析格式
        /// </summary>
        public Task<List<FunctionalModule>> ExtractFunctionalModulesAsync(string analysisJson)
        {
            _logger.LogInformation("📋 從分析結果提取功能模組");

            var modules = new List<FunctionalModule>();

            try
            {
                // 檢查是否為空或預設值
                if (string.IsNullOrWhiteSpace(analysisJson) || analysisJson.Trim() == "{}")
                {
                    _logger.LogWarning("⚠️ 中介 JSON 為空，產生預設功能模組");
                    return Task.FromResult(GenerateDefaultFunctionalModules());
                }

                var analysisArray = JsonSerializer.Deserialize<JsonElement[]>(analysisJson);

                if (analysisArray == null)
                {
                    _logger.LogWarning("⚠️ JSON 解析失敗，產生預設功能模組");
                    return Task.FromResult(GenerateDefaultFunctionalModules());
                }

                _logger.LogInformation("📊 解析到 {FileCount} 個檔案的分析結果", analysisArray.Length);

                // 按照架構角色分組處理檔案
                var fileGroups = analysisArray.GroupBy(file =>
                {
                    if (file.TryGetProperty("ArchitecturalRole", out var role))
                    {
                        var roleText = role.GetString() ?? "";
                        
                        // 檢查是否為 UI 檔案 (包含 .aspx 檔案)
                        if (roleText.Contains("UI") || roleText.Contains("Web Form") || roleText.Contains("視圖頁面") || 
                            roleText.Contains("View") || roleText.Contains("ASP.NET Web Form"))
                            return "UI";
                        
                        // 檢查是否為 Code-Behind 檔案 (.aspx.cs)
                        else if (roleText.Contains("Code") || roleText.Contains("Behind") || roleText.Contains("事件") || 
                                roleText.Contains("表示層") || roleText.Contains("Presentation Layer"))
                            return "Controller";
                            
                        // 檢查是否為配置檔案
                        else if (roleText.Contains("組態") || roleText.Contains("設定") || roleText.Contains("config") || 
                                roleText.Contains("配置"))
                            return "Configuration";
                            
                        // 檢查是否為專案檔案
                        else if (roleText.Contains("解決方案") || roleText.Contains("專案") || roleText.Contains("Solution") || 
                                roleText.Contains("csproj") || roleText.Contains("sln"))
                            return "Project";
                    }
                    
                    // 如果無法從角色判斷，從檔案名稱判斷
                    if (file.TryGetProperty("FileName", out var fileName))
                    {
                        var fileNameStr = fileName.GetString() ?? "";
                        if (fileNameStr.EndsWith(".aspx"))
                            return "UI";
                        else if (fileNameStr.EndsWith(".aspx.cs"))
                            return "Controller";
                        else if (fileNameStr.Contains("Web.config") || fileNameStr.Contains("App.config"))
                            return "Configuration";
                        else if (fileNameStr.EndsWith(".csproj") || fileNameStr.EndsWith(".sln"))
                            return "Project";
                    }
                    
                    return "Other";
                });

                foreach (var group in fileGroups)
                {
                    var module = CreateFunctionalModuleFromGroup(group.Key, group.ToList());
                    if (module != null)
                    {
                        modules.Add(module);
                        _logger.LogInformation("✅ 建立功能模組: {ModuleName} ({FileCount} 個檔案)", 
                            module.Name, module.Files.Count);
                    }
                }

                // 如果沒有建立任何模組，產生預設模組
                if (modules.Count == 0)
                {
                    _logger.LogWarning("⚠️ 未能建立任何功能模組，產生預設模組");
                    return Task.FromResult(GenerateDefaultFunctionalModules());
                }

                return Task.FromResult(modules);
            }
            catch (JsonException jsonEx)
            {
                _logger.LogError(jsonEx, "❌ JSON 解析失敗");
                return Task.FromResult(GenerateDefaultFunctionalModules());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 提取功能模組失敗");
                return Task.FromResult(GenerateDefaultFunctionalModules());
            }
        }

        /// <summary>
        /// 從檔案分組創建功能模組
        /// </summary>
        private FunctionalModule? CreateFunctionalModuleFromGroup(string groupType, List<JsonElement> files)
        {
            if (!files.Any()) return null;

            var module = new FunctionalModule
            {
                Files = new List<string>(),
                Dependencies = new List<string>(),
                Complexity = 0.5, // 使用 double 0-1 範圍
                IsCore = false,
                ExecutionOrder = 0
            };

            // 根據分組類型設定模組屬性
            switch (groupType)
            {
                case "UI":
                    module.Name = "用戶介面模組";
                    module.Type = FunctionalModuleType.View;
                    module.Description = "處理用戶介面相關功能，包括頁面顯示、表單輸入等";
                    break;

                case "Controller":
                    module.Name = "業務邏輯模組";
                    module.Type = FunctionalModuleType.Controller;
                    module.Description = "處理業務邏輯，包括事件處理、資料驗證等";
                    module.IsCore = true;
                    break;

                case "Configuration":
                    module.Name = "配置管理模組";
                    module.Type = FunctionalModuleType.Configuration;
                    module.Description = "系統配置文件管理";
                    module.Complexity = 0.3; // 低複雜度
                    break;

                case "Project":
                    module.Name = "專案結構模組";
                    module.Type = FunctionalModuleType.Other;
                    module.Description = "專案檔案與解決方案結構";
                    module.Complexity = 0.3; // 低複雜度
                    break;

                default:
                    module.Name = "其他功能模組";
                    module.Type = FunctionalModuleType.Other;
                    module.Description = "其他支援性功能";
                    break;
            }

            // 收集檔案資訊
            foreach (var file in files)
            {
                if (file.TryGetProperty("FileName", out var fileName))
                {
                    var fileNameStr = fileName.GetString();
                    if (!string.IsNullOrEmpty(fileNameStr))
                    {
                        module.Files.Add(fileNameStr);
                    }
                }

                // 提取類別摘要來豐富描述
                if (file.TryGetProperty("ClassSummary", out var summary))
                {
                    var summaryText = summary.GetString();
                    if (!string.IsNullOrEmpty(summaryText) && summaryText != "無" && summaryText.Length > 5)
                    {
                        module.Description += $"\n- {summaryText}";
                    }
                }
            }

            return module;
        }

        /// <summary>
        /// 產生預設功能模組
        /// </summary>
        private List<FunctionalModule> GenerateDefaultFunctionalModules()
        {
            _logger.LogInformation("🔧 產生預設功能模組");

            return new List<FunctionalModule>
            {
                new FunctionalModule
                {
                    Name = "DataModel",
                    Type = FunctionalModuleType.Model,
                    Description = "基礎資料模型定義",
                    Files = new List<string> { "Models/BaseModel.cs" },
                    Dependencies = new List<string>(),
                    Complexity = 0.3, // 低複雜度
                    IsCore = true,
                    ExecutionOrder = 1
                }
            };
        }

        /// <summary>
        /// 功能模組優先級排序
        /// </summary>
        public Task<List<FunctionalModule>> PrioritizeFunctionalModulesAsync(List<FunctionalModule> modules)
        {
            _logger.LogInformation("📊 對功能模組進行優先級排序");

            var prioritized = modules.OrderBy(GetModulePriority).ThenBy(m => m.Name).ToList();

            // 設定執行順序
            for (int i = 0; i < prioritized.Count; i++)
            {
                prioritized[i].ExecutionOrder = i + 1;
            }

            _logger.LogInformation("✅ 優先級排序完成");
            return Task.FromResult(prioritized);
        }

        /// <summary>
        /// 獲取模組優先級
        /// </summary>
        private int GetModulePriority(FunctionalModule module)
        {
            return module.Type switch
            {
                FunctionalModuleType.Other => 1,
                FunctionalModuleType.Configuration => 2,
                FunctionalModuleType.Model => 3,
                FunctionalModuleType.Database => 4,
                FunctionalModuleType.Authentication => 5,
                FunctionalModuleType.Controller => 6,
                FunctionalModuleType.View => 7,
                _ => 8
            };
        }

        /// <summary>
        /// 識別所需依賴
        /// </summary>
        public Task<List<string>> IdentifyRequiredDependenciesAsync(List<FunctionalModule> modules)
        {
            _logger.LogInformation("🔍 識別所需的 NuGet 套件依賴");

            var dependencies = new HashSet<string>();

            // 基本套件
            dependencies.Add("Microsoft.AspNetCore.Mvc");

            // 根據功能模組添加特定依賴
            foreach (var module in modules)
            {
                switch (module.Type)
                {
                    case FunctionalModuleType.Database:
                        dependencies.Add("Microsoft.EntityFrameworkCore");
                        dependencies.Add("Microsoft.EntityFrameworkCore.SqlServer");
                        break;

                    case FunctionalModuleType.Authentication:
                        dependencies.Add("Microsoft.AspNetCore.Authentication");
                        dependencies.Add("Microsoft.AspNetCore.Identity");
                        break;

                    case FunctionalModuleType.View:
                        dependencies.Add("Microsoft.AspNetCore.Mvc.Razor");
                        break;
                }
            }

            _logger.LogInformation("✅ 識別到 {DependencyCount} 個依賴套件", dependencies.Count);
            return Task.FromResult(dependencies.ToList());
        }

        /// <summary>
        /// 計算整體複雜度
        /// </summary>
        private FunctionalComplexity CalculateComplexity(List<FunctionalModule> modules)
        {
            var totalComplexity = modules.Sum(m => m.Complexity);
            var avgComplexity = totalComplexity / modules.Count;

            return avgComplexity switch
            {
                <= 0.4 => FunctionalComplexity.Low,
                <= 0.7 => FunctionalComplexity.Medium,
                _ => FunctionalComplexity.High
            };
        }

        /// <summary>
        /// 創建備用計劃
        /// </summary>
        private ConversionPlan CreateFallbackPlan(ConversionJob job)
        {
            _logger.LogWarning("🚨 使用備用轉換計劃");

            return new ConversionPlan
            {
                JobId = job.Id,
                ProjectName = job.GetProjectName(),
                TargetFramework = "net8.0",
                OutputPath = job.GetOutputPath(),
                FunctionalModules = GenerateDefaultFunctionalModules(),
                RequiredDependencies = new List<string> { "Microsoft.AspNetCore.Mvc" },
                ConversionStrategy = ConversionStrategy.FunctionalIncremental,
                EstimatedComplexity = FunctionalComplexity.Medium
            };
        }
    }
}
