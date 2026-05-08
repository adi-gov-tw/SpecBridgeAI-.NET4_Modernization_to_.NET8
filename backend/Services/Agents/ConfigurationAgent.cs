using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// 階段 4.5: 配置工程師 Agent
    /// 負責分析生成的程式碼，更新 Program.cs 和 .csproj，確保專案可以成功建置
    /// </summary>
    public class ConfigurationAgent
    {
        private readonly ILogger<ConfigurationAgent> _logger;

        public ConfigurationAgent(ILogger<ConfigurationAgent> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// 配置專案：分析程式碼並更新配置檔案
        /// </summary>
        public Task<ConversionResult> ConfigureProject(ConversionResult code)
        {
            _logger.LogInformation("⚙️ 階段 4.5: 配置工程師開始工作...");

            try
            {
                // 1. 分析生成的程式碼
                _logger.LogInformation("🔍 步驟 1: 分析生成的程式碼...");
                var analysis = AnalyzeGeneratedCode(code.OutputDirectory);

                // 1.5 🆕 合併 DeveloperAgent 提供的 Service 註冊資訊
                if (code.ServiceRegistrations != null && code.ServiceRegistrations.Count > 0)
                {
                    _logger.LogInformation("📝 DeveloperAgent 提供了 {Count} 個 Service 註冊", code.ServiceRegistrations.Count);
                    MergeServiceRegistrations(analysis, code.ServiceRegistrations);
                }

                // 1.6 🆕 檢測 Controller 和 View 注入的 Service 並驗證是否已註冊
                _logger.LogInformation("🔍 步驟 1.5: 檢測 Controller 和 View 注入的 Service...");
                var injectedServices = DetectInjectedServices(code.OutputDirectory);
                ValidateServiceRegistrations(analysis, injectedServices);

                // 2. 更新 .csproj 檔案
                _logger.LogInformation("📦 步驟 2: 更新 .csproj 添加必要的 NuGet 套件...");
                UpdateCsproj(code.OutputDirectory, analysis);

                // 3. 更新 Program.cs
                _logger.LogInformation("🚀 步驟 3: 更新 Program.cs 註冊服務...");
                UpdateProgramCs(code.OutputDirectory, analysis);

                // 4. 更新 appsettings.json
                _logger.LogInformation("⚙️ 步驟 4: 更新 appsettings.json 添加必要配置...");
                UpdateAppSettings(code.OutputDirectory, analysis);

                _logger.LogInformation("✅ 配置工程師完成！專案已配置完畢。");

                return Task.FromResult(code);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 配置專案時發生錯誤");
                throw;
            }
        }

        #region 分析程式碼

        /// <summary>
        /// 分析生成的程式碼，識別需要的套件和服務
        /// </summary>
        private CodeAnalysis AnalyzeGeneratedCode(string outputDirectory)
        {
            var analysis = new CodeAnalysis();

            // 掃描所有 C# 檔案
            var csFiles = Directory.GetFiles(outputDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                .ToList();

            foreach (var file in csFiles)
            {
                var content = File.ReadAllText(file);
                var fileName = Path.GetFileName(file);

                // 檢測需要的 NuGet 套件
                DetectRequiredPackages(content, analysis);

                // 檢測 Service 介面和實作
                if (file.Contains("\\Services\\"))
                {
                    DetectServices(content, fileName, analysis);
                }

                // 檢測是否需要資料庫
                DetectDatabaseUsage(content, analysis);
            }

            _logger.LogInformation($"📊 分析結果: {analysis.RequiredPackages.Count} 個套件, {analysis.Services.Count} 個服務");

            return analysis;
        }

        /// <summary>
        /// 檢測需要的 NuGet 套件
        /// </summary>
        private void DetectRequiredPackages(string content, CodeAnalysis analysis)
        {
            // JWT 相關
            if (content.Contains("JwtSecurityToken") || content.Contains("System.IdentityModel.Tokens"))
            {
                analysis.RequiredPackages.TryAdd("System.IdentityModel.Tokens.Jwt", "7.0.4");
                analysis.RequiredPackages.TryAdd("Microsoft.AspNetCore.Authentication.JwtBearer", "8.0.0");
            }

            // Entity Framework Core
            if (content.Contains("DbContext") || content.Contains("DbSet"))
            {
                analysis.RequiredPackages.TryAdd("Microsoft.EntityFrameworkCore", "8.0.0");
                analysis.RequiredPackages.TryAdd("Microsoft.EntityFrameworkCore.SqlServer", "8.0.0");
                analysis.RequiredPackages.TryAdd("Microsoft.EntityFrameworkCore.Tools", "8.0.0");
                analysis.NeedsDatabase = true;
            }

            // Identity
            if (content.Contains("IdentityUser") || content.Contains("UserManager") || content.Contains("SignInManager"))
            {
                analysis.RequiredPackages.TryAdd("Microsoft.AspNetCore.Identity.EntityFrameworkCore", "8.0.0");
            }

            // Swagger
            if (content.Contains("SwaggerDoc") || content.Contains("Swashbuckle"))
            {
                analysis.RequiredPackages.TryAdd("Swashbuckle.AspNetCore", "6.5.0");
            }

            // Newtonsoft.Json
            if (content.Contains("JsonConvert") || content.Contains("Newtonsoft.Json"))
            {
                analysis.RequiredPackages.TryAdd("Newtonsoft.Json", "13.0.3");
            }

            // 🆕 QuestPDF - PDF 生成套件（取代 iTextSharp、CrystalReports 等）
            if (content.Contains("QuestPDF") || content.Contains("using QuestPDF"))
            {
                analysis.RequiredPackages.TryAdd("QuestPDF", "2024.3.10");
                _logger.LogInformation("✅ 檢測到 QuestPDF 使用，自動加入 NuGet 套件");
            }

            // 🆕 iTextSharp 替代品檢測（舊版 PDF 套件通常會被轉換成 QuestPDF）
            if (content.Contains("iTextSharp") || content.Contains("iText") || 
                content.Contains("PdfWriter") || content.Contains("PdfDocument"))
            {
                // 如果發現舊版 iTextSharp 代碼，也加入 QuestPDF 作為替代
                if (!analysis.RequiredPackages.ContainsKey("QuestPDF"))
                {
                    analysis.RequiredPackages.TryAdd("QuestPDF", "2024.3.10");
                    _logger.LogInformation("✅ 檢測到 PDF 生成需求（iTextSharp 相關代碼），自動加入 QuestPDF 套件");
                }
            }
        }

        /// <summary>
        /// 檢測服務介面和實作
        /// </summary>
        private void DetectServices(string content, string fileName, CodeAnalysis analysis)
        {
            // 檢測介面
            var interfaceMatch = Regex.Match(content, @"public\s+interface\s+(I\w+Service)");
            if (interfaceMatch.Success)
            {
                var interfaceName = interfaceMatch.Groups[1].Value;
                analysis.Services.TryAdd(interfaceName, null);
            }

            // 檢測實作
            var classMatch = Regex.Match(content, @"public\s+class\s+(\w+Service)\s*:\s*(I\w+Service)");
            if (classMatch.Success)
            {
                var className = classMatch.Groups[1].Value;
                var interfaceName = classMatch.Groups[2].Value;
                analysis.Services[interfaceName] = className;
            }
        }

        /// <summary>
        /// 檢測是否需要資料庫
        /// </summary>
        private void DetectDatabaseUsage(string content, CodeAnalysis analysis)
        {
            if (content.Contains("DbContext") || content.Contains("DbSet") || 
                content.Contains("Entity Framework") || content.Contains("EF Core"))
            {
                analysis.NeedsDatabase = true;
            }
        }

        /// <summary>
        /// 🆕 合併 DeveloperAgent 提供的 Service 註冊資訊
        /// </summary>
        private void MergeServiceRegistrations(CodeAnalysis analysis, List<string> serviceRegistrations)
        {
            foreach (var registration in serviceRegistrations)
            {
                // 解析 "AddScoped<IOrderService, OrderService>()" 格式
                var pattern = @"Add\w+<([^,]+),\s*([^>]+)>";
                var match = Regex.Match(registration, pattern);
                
                if (match.Success)
                {
                    var interfaceName = match.Groups[1].Value.Trim();
                    var className = match.Groups[2].Value.Trim();
                    
                    // 如果已經存在則更新，否則添加
                    analysis.Services[interfaceName] = className;
                    _logger.LogDebug("   ✅ 合併註冊: {Interface} → {Class}", interfaceName, className);
                }
            }
        }

        /// <summary>
        /// 🆕 檢測 Controller 和 View 中注入的 Service
        /// </summary>
        private Dictionary<string, List<string>> DetectInjectedServices(string outputDirectory)
        {
            var injectedServices = new Dictionary<string, List<string>>();
            
            // 1. 檢測 Controller 建構函數注入
            var controllerFiles = Directory.GetFiles(outputDirectory, "*Controller.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                .ToList();
            
            foreach (var file in controllerFiles)
            {
                var content = File.ReadAllText(file);
                var fileName = Path.GetFileName(file);
                var services = new List<string>();
                
                // 檢測建構函數中的參數
                // 例如: public HomeController(INavigationService navigationService)
                var constructorPattern = @"public\s+\w+Controller\s*\((.*?)\)";
                var constructorMatch = Regex.Match(content, constructorPattern, RegexOptions.Singleline);
                
                if (constructorMatch.Success)
                {
                    var parameters = constructorMatch.Groups[1].Value;
                    
                    // 提取所有介面類型的參數
                    var paramPattern = @"(I\w+(?:Service|Repository))\s+\w+";
                    var paramMatches = Regex.Matches(parameters, paramPattern);
                    
                    foreach (Match paramMatch in paramMatches)
                    {
                        var serviceInterface = paramMatch.Groups[1].Value;
                        services.Add(serviceInterface);
                    }
                }
                
                if (services.Count > 0)
                {
                    injectedServices[fileName] = services;
                    _logger.LogDebug("   📋 {Controller} 注入: {Services}", fileName, string.Join(", ", services));
                }
            }
            
            // 2. 🆕 檢測 View 中的 @inject 指令
            var viewFiles = Directory.GetFiles(outputDirectory, "*.cshtml", SearchOption.AllDirectories)
                .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
                .ToList();
            
            foreach (var file in viewFiles)
            {
                var content = File.ReadAllText(file);
                var fileName = Path.GetFileName(file);
                var services = new List<string>();
                
                // 檢測 @inject 指令
                // 例如: @inject MyApp.Services.INavigationService NavigationService
                var injectPattern = @"@inject\s+([\w\.]+\.)?([I\w]+Service)\s+\w+";
                var injectMatches = Regex.Matches(content, injectPattern);
                
                foreach (Match match in injectMatches)
                {
                    var serviceInterface = match.Groups[2].Value;
                    services.Add(serviceInterface);
                }
                
                if (services.Count > 0)
                {
                    injectedServices[fileName] = services;
                    _logger.LogDebug("   📋 {View} 注入: {Services}", fileName, string.Join(", ", services));
                }
            }
            
            return injectedServices;
        }

        /// <summary>
        /// 🆕 驗證所有注入的 Service 是否都已註冊
        /// </summary>
        private void ValidateServiceRegistrations(CodeAnalysis analysis, Dictionary<string, List<string>> injectedServices)
        {
            var missingRegistrations = new List<string>();
            
            foreach (var kvp in injectedServices)
            {
                var controller = kvp.Key;
                var services = kvp.Value;
                
                foreach (var service in services)
                {
                    if (!analysis.Services.ContainsKey(service))
                    {
                        missingRegistrations.Add($"{service} (used in {controller})");
                        _logger.LogWarning("⚠️ {Controller} 注入了 {Service}，但未找到對應的實作類別", controller, service);
                    }
                    else if (analysis.Services[service] == null)
                    {
                        _logger.LogWarning("⚠️ {Service} 有介面但缺少實作類別", service);
                    }
                }
            }
            
            if (missingRegistrations.Count > 0)
            {
                _logger.LogWarning("🔴 發現 {Count} 個未註冊的 Service，將嘗試自動推斷實作類別", missingRegistrations.Count);
                
                // 嘗試自動推斷實作類別名稱
                foreach (var missing in missingRegistrations)
                {
                    var serviceName = missing.Split(' ')[0]; // 提取 IXxxService
                    if (serviceName.StartsWith("I") && serviceName.EndsWith("Service"))
                    {
                        var implName = serviceName.Substring(1); // 移除 "I" 前綴
                        analysis.Services[serviceName] = implName;
                        _logger.LogInformation("   ✅ 自動推斷: {Interface} → {Class}", serviceName, implName);
                    }
                }
            }
            else
            {
                _logger.LogInformation("✅ 所有注入的 Service 都已找到對應的實作類別");
            }
        }

        #endregion

        #region 更新配置檔案

        /// <summary>
        /// 更新 .csproj 檔案
        /// </summary>
        private void UpdateCsproj(string outputDirectory, CodeAnalysis analysis)
        {
            var csprojFile = Directory.GetFiles(outputDirectory, "*.csproj").FirstOrDefault();
            if (csprojFile == null)
            {
                _logger.LogWarning("⚠️ 找不到 .csproj 檔案");
                return;
            }

            var content = File.ReadAllText(csprojFile);

            // 檢查是否已有 ItemGroup
            if (!content.Contains("<ItemGroup>"))
            {
                // 在 </PropertyGroup> 後面添加 ItemGroup
                var insertPosition = content.IndexOf("</PropertyGroup>");
                if (insertPosition > 0)
                {
                    var packageReferences = new StringBuilder();
                    packageReferences.AppendLine();
                    packageReferences.AppendLine("  <ItemGroup>");

                    foreach (var package in analysis.RequiredPackages)
                    {
                        packageReferences.AppendLine($"    <PackageReference Include=\"{package.Key}\" Version=\"{package.Value}\" />");
                    }

                    packageReferences.AppendLine("  </ItemGroup>");

                    content = content.Insert(insertPosition + "</PropertyGroup>".Length, packageReferences.ToString());
                }
            }
            else
            {
                // 在現有的 ItemGroup 中添加缺少的套件
                var itemGroupEnd = content.IndexOf("</ItemGroup>");
                if (itemGroupEnd > 0)
                {
                    var packageReferences = new StringBuilder();

                    foreach (var package in analysis.RequiredPackages)
                    {
                        // 檢查套件是否已存在
                        if (!content.Contains($"Include=\"{package.Key}\""))
                        {
                            packageReferences.AppendLine($"    <PackageReference Include=\"{package.Key}\" Version=\"{package.Value}\" />");
                        }
                    }

                    if (packageReferences.Length > 0)
                    {
                        content = content.Insert(itemGroupEnd, packageReferences.ToString());
                    }
                }
            }

            File.WriteAllText(csprojFile, content);
            _logger.LogInformation($"✅ 已更新 .csproj，添加 {analysis.RequiredPackages.Count} 個套件");
        }

        /// <summary>
        /// 更新 Program.cs
        /// </summary>
        private void UpdateProgramCs(string outputDirectory, CodeAnalysis analysis)
        {
            var programFile = Path.Combine(outputDirectory, "Program.cs");
            if (!File.Exists(programFile))
            {
                _logger.LogWarning("⚠️ 找不到 Program.cs 檔案");
                return;
            }

            var content = File.ReadAllText(programFile);

            // 1. 添加必要的 using 語句
            var usings = new List<string>();
            
            if (analysis.RequiredPackages.ContainsKey("System.IdentityModel.Tokens.Jwt"))
            {
                usings.Add("using Microsoft.AspNetCore.Authentication.JwtBearer;");
                usings.Add("using Microsoft.IdentityModel.Tokens;");
                usings.Add("using System.Text;");
            }

            if (analysis.NeedsDatabase)
            {
                usings.Add("using Microsoft.EntityFrameworkCore;");
            }

            // 在第一個 var builder 之前插入 using
            if (usings.Any())
            {
                var builderIndex = content.IndexOf("var builder");
                if (builderIndex > 0)
                {
                    var usingBlock = string.Join("\n", usings.Distinct()) + "\n\n";
                    content = content.Insert(builderIndex, usingBlock);
                }
            }

            // 2. 註冊服務 (🔴 2025-11-07: 合併而非覆蓋已存在的註冊)
            
            // 2.1 檢查 Program.cs 中已存在的服務註冊
            var existingServices = new HashSet<string>();
            var serviceRegPattern = @"builder\.Services\.Add(?:Scoped|Singleton|Transient)<(I\w+Service),\s*(\w+Service)>\(\);";
            var existingMatches = Regex.Matches(content, serviceRegPattern);
            
            foreach (Match match in existingMatches)
            {
                var serviceInterface = match.Groups[1].Value;
                existingServices.Add(serviceInterface);
                _logger.LogDebug("   ✅ 保留已存在的註冊: {Service}", serviceInterface);
            }

            // 🔴 2025-11-07: 特別檢查 NavigationService 是否存在
            var hasNavigationService = existingServices.Contains("INavigationService");
            if (!hasNavigationService)
            {
                _logger.LogWarning("⚠️ 未找到 INavigationService 註冊，這是核心服務，將自動添加");
                
                // 檢查是否有 NavigationService 實作類別
                var navigationServiceFile = Path.Combine(outputDirectory, "Services", "NavigationService.cs");
                var navigationInterfaceFile = Path.Combine(outputDirectory, "Services", "INavigationService.cs");
                
                if (File.Exists(navigationServiceFile) || File.Exists(navigationInterfaceFile))
                {
                    // 確保 NavigationService 會被加入註冊清單
                    if (!analysis.Services.ContainsKey("INavigationService"))
                    {
                        analysis.Services["INavigationService"] = "NavigationService";
                        _logger.LogInformation("   🔧 自動添加 INavigationService -> NavigationService 到註冊清單");
                    }
                }
                else
                {
                    _logger.LogWarning("   ⚠️ Services/ 資料夾中找不到 NavigationService 檔案，但仍會嘗試註冊");
                    // 即使檔案不存在，也加入註冊（可能在基礎專案中）
                    if (!analysis.Services.ContainsKey("INavigationService"))
                    {
                        analysis.Services["INavigationService"] = "NavigationService";
                        _logger.LogInformation("   🔧 強制添加 INavigationService -> NavigationService 到註冊清單（假設基礎專案已有實作）");
                    }
                }
            }
            else
            {
                _logger.LogInformation("   ✅ INavigationService 已存在，無需添加");
            }

            // 2.2 只添加新的服務註冊（不覆蓋已存在的）
            var newServices = analysis.Services
                .Where(s => s.Value != null && !existingServices.Contains(s.Key))
                .ToList();

            if (newServices.Any())
            {
                _logger.LogInformation("📝 需要添加 {Count} 個新服務註冊", newServices.Count);
                
                var serviceRegistrations = new StringBuilder();
                
                // 2.3 尋找插入位置：最後一個服務註冊之後
                var lastServiceRegMatch = existingMatches.Cast<Match>().LastOrDefault();
                int insertPosition;
                
                if (lastServiceRegMatch != null)
                {
                    // 在最後一個服務註冊後面插入
                    insertPosition = lastServiceRegMatch.Index + lastServiceRegMatch.Length;
                    _logger.LogDebug("   📍 在已存在的服務註冊後插入（位置: {Position}）", insertPosition);
                }
                else
                {
                    // 沒有現有註冊，在 var app = builder.Build(); 之前插入
                    var appBuildIndex = content.IndexOf("var app = builder.Build();");
                    if (appBuildIndex > 0)
                    {
                        insertPosition = appBuildIndex;
                        serviceRegistrations.AppendLine("// 註冊應用程式服務");
                        _logger.LogDebug("   📍 在 var app = builder.Build(); 之前插入（位置: {Position}）", insertPosition);
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ 找不到插入位置，跳過服務註冊");
                        return;
                    }
                }

                // 2.4 生成新的服務註冊程式碼
                foreach (var service in newServices)
                {
                    serviceRegistrations.AppendLine($"builder.Services.AddScoped<{service.Key}, {service.Value}>();");
                    _logger.LogInformation("   ➕ 新增: {Interface} -> {Class}", service.Key, service.Value);
                }

                // 2.5 插入到正確位置
                content = content.Insert(insertPosition, "\n" + serviceRegistrations.ToString());
            }
            else
            {
                _logger.LogInformation("✅ 所有服務已註冊，無需添加");
            }

            // 3. 添加 JWT 認證配置（如果需要）
            if (analysis.RequiredPackages.ContainsKey("System.IdentityModel.Tokens.Jwt"))
            {
                var jwtConfig = new StringBuilder();
                jwtConfig.AppendLine();
                jwtConfig.AppendLine("// 配置 JWT 認證");
                jwtConfig.AppendLine("builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)");
                jwtConfig.AppendLine("    .AddJwtBearer(options =>");
                jwtConfig.AppendLine("    {");
                jwtConfig.AppendLine("        options.TokenValidationParameters = new TokenValidationParameters");
                jwtConfig.AppendLine("        {");
                jwtConfig.AppendLine("            ValidateIssuer = true,");
                jwtConfig.AppendLine("            ValidateAudience = true,");
                jwtConfig.AppendLine("            ValidateLifetime = true,");
                jwtConfig.AppendLine("            ValidateIssuerSigningKey = true,");
                jwtConfig.AppendLine("            ValidIssuer = builder.Configuration[\"Jwt:Issuer\"],");
                jwtConfig.AppendLine("            ValidAudience = builder.Configuration[\"Jwt:Audience\"],");
                jwtConfig.AppendLine("            IssuerSigningKey = new SymmetricSecurityKey(");
                jwtConfig.AppendLine("                Encoding.UTF8.GetBytes(builder.Configuration[\"Jwt:Key\"]))");
                jwtConfig.AppendLine("        };");
                jwtConfig.AppendLine("    });");
                
                var appBuildIndex = content.IndexOf("var app = builder.Build();");
                if (appBuildIndex > 0)
                {
                    content = content.Insert(appBuildIndex, jwtConfig.ToString());
                }
            }

            // 4. 添加 UseAuthentication (如果有 JWT)
            if (analysis.RequiredPackages.ContainsKey("System.IdentityModel.Tokens.Jwt"))
            {
                // 在 app.UseAuthorization(); 之前添加 app.UseAuthentication();
                if (content.Contains("app.UseAuthorization();") && !content.Contains("app.UseAuthentication();"))
                {
                    content = content.Replace("app.UseAuthorization();", "app.UseAuthentication();\napp.UseAuthorization();");
                }
            }

            File.WriteAllText(programFile, content);
            
            var totalServices = existingServices.Count + newServices.Count;
            _logger.LogInformation($"✅ 已更新 Program.cs，共有 {totalServices} 個服務（保留 {existingServices.Count} 個，新增 {newServices.Count} 個）");
        }

        /// <summary>
        /// 更新 appsettings.json
        /// </summary>
        private void UpdateAppSettings(string outputDirectory, CodeAnalysis analysis)
        {
            var appSettingsFile = Path.Combine(outputDirectory, "appsettings.json");
            if (!File.Exists(appSettingsFile))
            {
                _logger.LogWarning("⚠️ 找不到 appsettings.json 檔案");
                return;
            }

            var content = File.ReadAllText(appSettingsFile);

            // 添加 JWT 配置
            if (analysis.RequiredPackages.ContainsKey("System.IdentityModel.Tokens.Jwt"))
            {
                if (!content.Contains("\"Jwt\""))
                {
                    // 在最後一個 } 之前插入 JWT 配置
                    var lastBrace = content.LastIndexOf("}");
                    if (lastBrace > 0)
                    {
                        var jwtConfig = @",
  ""Jwt"": {
    ""Key"": ""YourSuperSecretKeyThatIsAtLeast32CharactersLong!"",
    ""Issuer"": ""YourApp"",
    ""Audience"": ""YourAppUsers"",
    ""ExpireMinutes"": 60
  }";
                        content = content.Insert(lastBrace, jwtConfig);
                    }
                }
            }

            // 添加資料庫連接字串
            if (analysis.NeedsDatabase)
            {
                if (!content.Contains("\"ConnectionStrings\""))
                {
                    var lastBrace = content.LastIndexOf("}");
                    if (lastBrace > 0)
                    {
                        var dbConfig = @",
  ""ConnectionStrings"": {
    ""DefaultConnection"": ""Server=(localdb)\\mssqllocaldb;Database=YourAppDb;Trusted_Connection=True;MultipleActiveResultSets=true""
  }";
                        content = content.Insert(lastBrace, dbConfig);
                    }
                }
            }

            File.WriteAllText(appSettingsFile, content);
            _logger.LogInformation("✅ 已更新 appsettings.json");
        }

        #endregion

        #region 內部類別

        /// <summary>
        /// 程式碼分析結果
        /// </summary>
        private class CodeAnalysis
        {
            public Dictionary<string, string> RequiredPackages { get; set; } = new();
            public Dictionary<string, string?> Services { get; set; } = new();  // Key: Interface, Value: Implementation
            public bool NeedsDatabase { get; set; }
        }

        #endregion
    }
}
