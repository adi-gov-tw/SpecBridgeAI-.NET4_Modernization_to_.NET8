using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Builds the minimal ASP.NET Core project skeleton used as a starting point for conversions.
    /// </summary>
    public class MinimalProjectTemplateService : IMinimalProjectTemplateService
    {
        private readonly ILogger<MinimalProjectTemplateService> _logger;
        private readonly ICompilationValidationService _compilationValidationService;
        private readonly IConfiguration _configuration;

        public MinimalProjectTemplateService(
            ILogger<MinimalProjectTemplateService> logger,
            ICompilationValidationService compilationValidationService,
            IConfiguration configuration)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _compilationValidationService = compilationValidationService ?? throw new ArgumentNullException(nameof(compilationValidationService));
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        }

        /// <summary>
        /// Generates a minimal web project file that is guaranteed to compile.
        /// </summary>
        public async Task<string> GenerateMinimalCsprojAsync(ConversionJob job)
        {
            _logger.LogInformation("Generating minimal .csproj file.");

            var projectName = ExtractProjectNameFromJob(job);
            var targetFramework = NormalizeTargetFramework(job.TargetFramework ?? "net8.0");
            var requiredPackages = await AnalyzeRequiredPackagesAsync(job);

            var csprojContent = new StringBuilder();
            csprojContent.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk.Web\">");
            csprojContent.AppendLine();
            csprojContent.AppendLine("  <PropertyGroup>");
            csprojContent.AppendLine($"    <TargetFramework>{targetFramework}</TargetFramework>");
            csprojContent.AppendLine("    <Nullable>enable</Nullable>");
            csprojContent.AppendLine("    <ImplicitUsings>enable</ImplicitUsings>");
            csprojContent.AppendLine($"    <RootNamespace>{projectName}</RootNamespace>");
            csprojContent.AppendLine($"    <AssemblyName>{projectName}</AssemblyName>");
            csprojContent.AppendLine("    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>");
            csprojContent.AppendLine("  </PropertyGroup>");
            csprojContent.AppendLine();

            if (requiredPackages.Any())
            {
                csprojContent.AppendLine("  <ItemGroup>");
                foreach (var package in requiredPackages)
                {
                    csprojContent.AppendLine($"    <PackageReference Include=\"{package.Key}\" Version=\"{package.Value}\" />");
                }
                csprojContent.AppendLine("  </ItemGroup>");
                csprojContent.AppendLine();
            }

            csprojContent.AppendLine("</Project>");

            var content = csprojContent.ToString();
            _logger.LogInformation("Generated minimal .csproj with {PackageCount} package references.", requiredPackages.Count);

            return content;
        }

        /// <summary>
        /// Generates a minimal Program.cs that compiles for both controller and Razor scenarios.
        /// </summary>
        public async Task<string> GenerateMinimalProgramCsAsync(ConversionJob job)
        {
            _logger.LogInformation("Generating minimal Program.cs file.");

            var projectName = ExtractProjectNameFromJob(job);
            var hasControllers = await HasControllersAsync(job);
            var hasViews = await HasViewsAsync(job);

            var programContent = new StringBuilder();

            programContent.AppendLine("using Microsoft.AspNetCore.Builder;");
            programContent.AppendLine("using Microsoft.Extensions.DependencyInjection;");
            programContent.AppendLine("using Microsoft.Extensions.Hosting;");
            if (hasControllers)
            {
                programContent.AppendLine("using Microsoft.AspNetCore.Mvc;");
            }
            programContent.AppendLine();

            programContent.AppendLine("var builder = WebApplication.CreateBuilder(args);");
            programContent.AppendLine();

            if (hasControllers)
            {
                programContent.AppendLine("// Register MVC controllers when the source project contained controllers.");
                programContent.AppendLine("builder.Services.AddControllers();");
            }

            if (hasViews)
            {
                programContent.AppendLine("// Register Razor Pages support when the source project contained views.");
                programContent.AppendLine("builder.Services.AddRazorPages();");
            }

            programContent.AppendLine();
            programContent.AppendLine("var app = builder.Build();");
            programContent.AppendLine();

            programContent.AppendLine("// Minimal middleware pipeline for a functional template.");
            programContent.AppendLine("if (!app.Environment.IsDevelopment())");
            programContent.AppendLine("{");
            programContent.AppendLine("    app.UseExceptionHandler(\"/Error\");");
            programContent.AppendLine("    app.UseHsts();");
            programContent.AppendLine("    app.UseHttpsRedirection();");
            programContent.AppendLine("}");
            programContent.AppendLine("else");
            programContent.AppendLine("{");
            programContent.AppendLine("    app.UseDeveloperExceptionPage();");
            programContent.AppendLine("}");
            programContent.AppendLine();
            programContent.AppendLine("app.UseStaticFiles();");
            programContent.AppendLine("app.UseRouting();");
            programContent.AppendLine();

            if (hasControllers)
            {
                programContent.AppendLine("// Map controller routes when controllers are available.");
                programContent.AppendLine("app.MapControllers();");
            }

            if (hasViews)
            {
                programContent.AppendLine("// Map Razor Pages when views are available.");
                programContent.AppendLine("app.MapRazorPages();");
            }

            programContent.AppendLine();
            programContent.AppendLine("// Fallback route shown when no controller or Razor page handles the request.");
            programContent.AppendLine($"app.MapGet(\"/\", () => \"Welcome to {projectName} - .NET 8 Application\");");
            programContent.AppendLine();
            programContent.AppendLine("app.Run();");

            var content = programContent.ToString();
            _logger.LogInformation("Generated minimal Program.cs file.");

            return content;
        }

        /// <summary>
        /// Generates a minimal appsettings.json file.
        /// </summary>
        public Task<string> GenerateMinimalAppSettingsAsync(ConversionJob job)
        {
            _logger.LogInformation("Generating minimal appsettings.json file.");

            const string appSettings = @"{
  ""Logging"": {
    ""LogLevel"": {
      ""Default"": ""Information"",
      ""Microsoft.AspNetCore"": ""Warning""
    }
  },
  ""AllowedHosts"": ""*""
}";

            _logger.LogInformation("Generated minimal appsettings.json file.");
            return Task.FromResult(appSettings);
        }

        /// <summary>
        /// Validates that the generated minimal project compiles.
        /// </summary>
        public async Task<bool> ValidateMinimalProjectAsync(string workingDirectory)
        {
            _logger.LogInformation("Validating minimal project at {WorkingDirectory}.", workingDirectory);

            try
            {
                var csprojPath = Directory.EnumerateFiles(workingDirectory, "*.csproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
                var programPath = Path.Combine(workingDirectory, "Program.cs");
                var appSettingsPath = Path.Combine(workingDirectory, "appsettings.json");

                if (csprojPath is null)
                {
                    _logger.LogError("Could not locate the project file (*.csproj) under {WorkingDirectory}.", workingDirectory);
                    return false;
                }

                if (!File.Exists(programPath))
                {
                    _logger.LogError("Could not locate Program.cs at {Path}.", programPath);
                    return false;
                }

                if (!File.Exists(appSettingsPath))
                {
                    _logger.LogError("Could not locate appsettings.json at {Path}.", appSettingsPath);
                    return false;
                }

                _logger.LogInformation("All required files are present. Triggering compilation validation.");

                var tempJob = new ConversionJob
                {
                    WorkingDirectory = workingDirectory
                };

                var result = await _compilationValidationService.ValidateCompilationAsync(tempJob);

                if (result.IsSuccess)
                {
                    _logger.LogInformation("Minimal project compiled successfully.");
                    return true;
                }

                _logger.LogWarning("Compilation validation failed: {Errors}", string.Join(", ", result.Errors.Take(5)));

                foreach (var error in result.Errors.Take(3))
                {
                    _logger.LogWarning("Compilation error: {Error}", error);
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while validating the minimal project.");
                return false;
            }
        }

        /// <summary>
        /// Generates the list of directories that should be created for the minimal project.
        /// </summary>
        public async Task<List<string>> GenerateRequiredDirectoriesAsync(ConversionJob job)
        {
            _logger.LogInformation("Gathering required directories for minimal project.");

            var directories = new List<string>();

            if (await HasControllersAsync(job))
            {
                directories.Add("Controllers");
            }

            if (await HasModelsAsync(job))
            {
                directories.Add("Models");
            }

            if (await HasViewsAsync(job))
            {
                directories.Add("Views");
                directories.Add(Path.Combine("Views", "Shared"));
            }

            if (await HasServicesAsync(job))
            {
                directories.Add("Services");
            }

            directories.Add("wwwroot");
            directories.Add(Path.Combine("wwwroot", "css"));
            directories.Add(Path.Combine("wwwroot", "js"));

            _logger.LogInformation("Identified {DirectoryCount} required directories.", directories.Count);
            return directories;
        }

        private string ExtractProjectNameFromJob(ConversionJob job)
        {
            // 1. 優先使用從原始 .csproj 提取的專案名稱
            if (!string.IsNullOrEmpty(job.ExtractedProjectName) &&
                job.ExtractedProjectName != ConversionUploadRequest.DefaultProjectName)
            {
                _logger.LogInformation("使用從原始專案提取的名稱: {ProjectName}", job.ExtractedProjectName);
                return job.ExtractedProjectName;
            }

            // 2. 其次使用 Settings 中的 ProjectName（如果用戶指定）
            if (!string.IsNullOrEmpty(job.Settings?.ProjectName) &&
                job.Settings.ProjectName != ConversionUploadRequest.DefaultProjectName)
            {
                _logger.LogInformation("使用用戶指定的專案名稱: {ProjectName}", job.Settings.ProjectName);
                return job.Settings.ProjectName;
            }

            // 3. 再次使用 WorkingDirectory 名稱
            if (!string.IsNullOrEmpty(job.WorkingDirectory))
            {
                var dirName = new DirectoryInfo(job.WorkingDirectory).Name;
                if (!string.Equals(dirName, "output", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(dirName, "temp", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogInformation("使用工作目錄名稱: {ProjectName}", dirName);
                    return dirName;
                }
            }

            // 4. 從首個原始檔案路徑提取
            if (job.OriginalFiles?.Any() == true)
            {
                var firstFile = job.OriginalFiles.First();
                var pathParts = firstFile.OriginalPath.Split('\\', '/');
                if (pathParts.Length > 1)
                {
                    var extracted = pathParts[^2];
                    _logger.LogInformation("從檔案路徑提取專案名稱: {ProjectName}", extracted);
                    return extracted;
                }
            }

            // 5. 最後使用預設值
            _logger.LogInformation("使用預設專案名稱: {ProjectName}", ConversionUploadRequest.DefaultProjectName);
            return ConversionUploadRequest.DefaultProjectName;
        }

        private async Task<Dictionary<string, string>> AnalyzeRequiredPackagesAsync(ConversionJob job)
        {
            var packages = new Dictionary<string, string>();

            if (await HasEntityFrameworkAsync(job))
            {
                packages["Microsoft.EntityFrameworkCore"] = "8.0.0";
                packages["Microsoft.EntityFrameworkCore.SqlServer"] = "8.0.0";
            }

            if (await HasIdentityAsync(job))
            {
                packages["Microsoft.AspNetCore.Identity.EntityFrameworkCore"] = "8.0.0";
            }

            if (await HasFluentValidationAsync(job))
            {
                packages["FluentValidation"] = "11.8.1";
                packages["FluentValidation.AspNetCore"] = "11.8.1";
            }

            return packages;
        }

        private Task<bool> HasControllersAsync(ConversionJob job)
        {
            var hasControllers = job.OriginalFiles?.Any(f =>
                f.OriginalPath.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
                f.OriginalContent?.Contains("Controller", StringComparison.OrdinalIgnoreCase) == true) ?? false;

            return Task.FromResult(hasControllers);
        }

        private Task<bool> HasModelsAsync(ConversionJob job)
        {
            var hasModels = job.OriginalFiles?.Any(f =>
                f.OriginalPath.Contains("Model", StringComparison.OrdinalIgnoreCase) ||
                f.OriginalPath.Contains("Entity", StringComparison.OrdinalIgnoreCase)) ?? false;

            return Task.FromResult(hasModels);
        }

        private Task<bool> HasViewsAsync(ConversionJob job)
        {
            var hasViews = job.OriginalFiles?.Any(f =>
                f.OriginalPath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase) ||
                f.OriginalPath.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase) ||
                f.OriginalPath.Contains("View", StringComparison.OrdinalIgnoreCase)) ?? false;

            return Task.FromResult(hasViews);
        }

        private Task<bool> HasServicesAsync(ConversionJob job)
        {
            var hasServices = job.OriginalFiles?.Any(f =>
                f.OriginalPath.Contains("Service", StringComparison.OrdinalIgnoreCase) ||
                f.OriginalPath.Contains("Business", StringComparison.OrdinalIgnoreCase)) ?? false;

            return Task.FromResult(hasServices);
        }

        private Task<bool> HasEntityFrameworkAsync(ConversionJob job)
        {
            var hasEntityFramework = job.OriginalFiles?.Any(f =>
                f.OriginalContent?.Contains("EntityFramework", StringComparison.OrdinalIgnoreCase) == true ||
                f.OriginalContent?.Contains("DbContext", StringComparison.OrdinalIgnoreCase) == true ||
                f.OriginalContent?.Contains("DbSet", StringComparison.OrdinalIgnoreCase) == true) ?? false;

            return Task.FromResult(hasEntityFramework);
        }

        private Task<bool> HasIdentityAsync(ConversionJob job)
        {
            var hasIdentity = job.OriginalFiles?.Any(f =>
                f.OriginalContent?.Contains("Identity", StringComparison.OrdinalIgnoreCase) == true ||
                f.OriginalContent?.Contains("Authentication", StringComparison.OrdinalIgnoreCase) == true ||
                f.OriginalContent?.Contains("Login", StringComparison.OrdinalIgnoreCase) == true) ?? false;

            return Task.FromResult(hasIdentity);
        }

        private Task<bool> HasFluentValidationAsync(ConversionJob job)
        {
            var hasFluentValidation = job.OriginalFiles?.Any(f =>
                f.OriginalContent?.Contains("FluentValidation", StringComparison.OrdinalIgnoreCase) == true ||
                f.OriginalContent?.Contains("AbstractValidator", StringComparison.OrdinalIgnoreCase) == true ||
                f.OriginalContent?.Contains("RuleFor", StringComparison.OrdinalIgnoreCase) == true) ?? false;

            if (hasFluentValidation)
            {
                _logger.LogInformation("Detected FluentValidation usage in source files. Packages will be included.");
            }

            return Task.FromResult(hasFluentValidation);
        }

        private string NormalizeTargetFramework(string targetFramework)
        {
            if (string.IsNullOrWhiteSpace(targetFramework))
            {
                return "net8.0";
            }

            var normalized = targetFramework.Trim().ToLowerInvariant();

            return normalized switch
            {
                ".net 8" or ".net8" or "net 8" or ".net 8.0" or "net8" => "net8.0",
                ".net 7" or ".net7" or "net 7" or ".net 7.0" or "net7" => "net7.0",
                ".net 6" or ".net6" or "net 6" or ".net 6.0" or "net6" => "net6.0",
                ".net core 3.1" or "netcore3.1" or "core3.1" => "netcoreapp3.1",
                ".net framework 4.8" or "framework4.8" or "net48" => "net48",
                ".net framework 4.7.2" or "framework4.7.2" or "net472" => "net472",
                var framework when framework.StartsWith("net") && framework.Contains("8.0") => "net8.0",
                var framework when framework.StartsWith("net") && framework.Contains("7.0") => "net7.0",
                var framework when framework.StartsWith("net") && framework.Contains("6.0") => "net6.0",
                _ => "net8.0"
            };
        }

        /// <summary>
        /// Creates the minimal viable project artifacts used by the conversion pipeline.
        /// </summary>
        public async Task<ConversionResult> CreateMinimumViableProjectAsync(ConversionUploadRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            try
            {
                // 🔄 如果有基礎專案目錄（迭代修正），使用該目錄作為基礎
                if (!string.IsNullOrEmpty(request.BaseProjectDirectory) && Directory.Exists(request.BaseProjectDirectory))
                {
                    _logger.LogInformation("🔄 使用迭代基礎專案目錄: {BaseDir}", request.BaseProjectDirectory);
                    return await CreateProjectFromBaseDirectory(request);
                }
                
                _logger.LogInformation("🏗️ 複製 MyDashboardApp 作為基礎專案...");

                // 🆕 尋找 MyDashboardApp 資料夾
                var myDashboardPath = FindMyDashboardAppPath();
                
                if (myDashboardPath == null)
                {
                    _logger.LogWarning("⚠️ 找不到 MyDashboardApp 資料夾，使用最小專案模板");
                    return await CreateMinimalProjectTemplate(request);
                }

                _logger.LogInformation($"✅ 找到 MyDashboardApp: {myDashboardPath}");

                // 建立輸出目錄 - 使用配置的基礎路徑或 /tmp
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
                string outputDirectory;
                
                if (string.IsNullOrEmpty(request.OutputDirectory))
                {
                    outputDirectory = GetOutputDirectory($"MyDashboardApp_Extended_{timestamp}");
                }
                else
                {
                    outputDirectory = request.OutputDirectory;
                }

                if (Directory.Exists(outputDirectory))
                {
                    _logger.LogInformation("清理現有輸出目錄...");
                    Directory.Delete(outputDirectory, true);
                }

                Directory.CreateDirectory(outputDirectory);

                // 🆕 複製 MyDashboardApp 所有檔案
                _logger.LogInformation($"📁 複製 MyDashboardApp 到: {outputDirectory}");
                CopyDirectory(myDashboardPath, outputDirectory, excludeBinObj: true);

                // 收集所有已複製的檔案
                var copiedFiles = Directory.GetFiles(outputDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                    .ToList();

                _logger.LogInformation($"✅ MyDashboardApp 複製完成 - 總計 {copiedFiles.Count} 個檔案");

                return new ConversionResult
                {
                    Success = true,
                    ConversionId = Guid.NewGuid().ToString(),
                    ProjectName = "MyDashboardApp",  // 使用 MyDashboardApp 作為專案名稱
                    OutputDirectory = outputDirectory,
                    ResultFiles = copiedFiles
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to copy MyDashboardApp.");
                return new ConversionResult
                {
                    Success = false,
                    Error = "Failed to copy MyDashboardApp: 內部錯誤"
                };
            }
        }

        /// <summary>
        /// 🔄 從基礎目錄創建專案（用於迭代修正）
        /// </summary>
        private Task<ConversionResult> CreateProjectFromBaseDirectory(ConversionUploadRequest request)
        {
            try
            {
                var baseDir = request.BaseProjectDirectory!;
                _logger.LogInformation("🔄 從迭代基礎目錄創建專案: {BaseDir}", baseDir);

                // 建立新的輸出目錄
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
                string outputDirectory;
                
                if (string.IsNullOrEmpty(request.OutputDirectory))
                {
                    outputDirectory = GetOutputDirectory($"Iteration_{timestamp}");
                }
                else
                {
                    outputDirectory = request.OutputDirectory;
                }

                if (Directory.Exists(outputDirectory))
                {
                    _logger.LogInformation("清理現有輸出目錄...");
                    Directory.Delete(outputDirectory, true);
                }

                Directory.CreateDirectory(outputDirectory);

                // 複製基礎目錄的所有檔案
                _logger.LogInformation("📁 複製基礎專案到: {OutputDir}", outputDirectory);
                CopyDirectory(baseDir, outputDirectory, excludeBinObj: true);

                // 收集所有已複製的檔案
                var copiedFiles = Directory.GetFiles(outputDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                    .ToList();

                _logger.LogInformation("✅ 迭代基礎專案複製完成 - 總計 {Count} 個檔案", copiedFiles.Count);

                // 嘗試從目錄名稱推斷專案名稱
                var projectName = Path.GetFileName(baseDir);
                if (projectName.StartsWith("MyDashboardApp_Extended_"))
                {
                    projectName = "MyDashboardApp";
                }

                return Task.FromResult(new ConversionResult
                {
                    Success = true,
                    ConversionId = Guid.NewGuid().ToString(),
                    ProjectName = projectName,
                    OutputDirectory = outputDirectory,
                    ResultFiles = copiedFiles
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create project from base directory.");
                return Task.FromResult(new ConversionResult
                {
                    Success = false,
                    Error = "Failed to create project from base directory: 內部錯誤"
                });
            }
        }

        /// <summary>
        /// 尋找 MyDashboardApp 資料夾
        /// </summary>
        private string? FindMyDashboardAppPath()
        {
            var possiblePaths = new[]
            {
                // Docker 容器內的模板路徑 (優先檢查)
                "/app/templates/MyDashboardApp",
                
                // 相對於當前工作目錄
                Path.Combine(Directory.GetCurrentDirectory(), "..", "MyDashboardApp"),
                Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "MyDashboardApp"),
                
                // 硬編碼路徑(與 DeveloperAgent 中的一致)
                @"c:\Users\pinchenglin\Desktop\輩分\VibeCoding\MyDashboardApp",
                
                // 在 workspace 根目錄
                Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "MyDashboardApp")
            };

            foreach (var path in possiblePaths)
            {
                if (Directory.Exists(path))
                {
                    _logger.LogInformation($"找到 MyDashboardApp: {path}");
                    return Path.GetFullPath(path);
                }
            }

            return null;
        }

        /// <summary>
        /// 遞迴複製目錄
        /// </summary>
        private void CopyDirectory(string sourceDir, string destDir, bool excludeBinObj = true)
        {
            // 建立目標目錄
            Directory.CreateDirectory(destDir);

            // 複製檔案
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var fileName = Path.GetFileName(file);
                var destFile = Path.Combine(destDir, fileName);
                File.Copy(file, destFile, true);
            }

            // 遞迴複製子目錄
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                var dirName = Path.GetFileName(dir);
                
                // 🆕 排除 bin 和 obj 目錄
                if (excludeBinObj && (dirName.Equals("bin", StringComparison.OrdinalIgnoreCase) || 
                                      dirName.Equals("obj", StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogDebug($"跳過目錄: {dirName}");
                    continue;
                }

                var destSubDir = Path.Combine(destDir, dirName);
                CopyDirectory(dir, destSubDir, excludeBinObj);
            }
        }

        /// <summary>
        /// 降級方案：使用最小專案模板（當找不到 MyDashboardApp 時）
        /// </summary>
        private async Task<ConversionResult> CreateMinimalProjectTemplate(ConversionUploadRequest request)
        {
            _logger.LogInformation("Creating minimal viable project template.");

            var tempDirectory = GetOutputDirectory($"MinimalProject_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDirectory);

            var projectName = string.IsNullOrWhiteSpace(request.ProjectName)
                ? ConversionUploadRequest.DefaultProjectName
                : request.ProjectName;

            request.ProjectName = projectName;
            var targetFramework = NormalizeTargetFramework(request.TargetFramework);

            var csprojContent = await GenerateBasicCsprojContentAsync(projectName, targetFramework);
            await File.WriteAllTextAsync(Path.Combine(tempDirectory, $"{projectName}.csproj"), csprojContent);

            var slnContent = GenerateBasicSlnContent(projectName);
            await File.WriteAllTextAsync(Path.Combine(tempDirectory, $"{projectName}.sln"), slnContent);

            var programContent = GenerateBasicProgramContent(request.OutputFormat);
            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "Program.cs"), programContent);

            var appsettingsContent = GenerateBasicAppSettingsContent(projectName);
            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "appsettings.json"), appsettingsContent);

            var appsettingsDevelopmentContent = GenerateBasicAppSettingsDevelopmentContent();
            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "appsettings.Development.json"), appsettingsDevelopmentContent);

            Directory.CreateDirectory(Path.Combine(tempDirectory, "Controllers"));
            Directory.CreateDirectory(Path.Combine(tempDirectory, "Views", "Shared"));
            Directory.CreateDirectory(Path.Combine(tempDirectory, "Models"));
            Directory.CreateDirectory(Path.Combine(tempDirectory, "wwwroot", "css"));

            var layoutContent = GenerateBasicLayoutContent(projectName);
            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "Views", "Shared", "_Layout.cshtml"), layoutContent);

            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "Views", "Shared", "_ViewStart.cshtml"),
                $"@{{{Environment.NewLine}    Layout = \"_Layout\";{Environment.NewLine}}}");

            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "Views", "Shared", "_ViewImports.cshtml"),
                $"@using {projectName}{Environment.NewLine}@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers");

            await File.WriteAllTextAsync(Path.Combine(tempDirectory, "wwwroot", "css", "site.css"),
                $"/* CodeUpdateAI Generated Styles */{Environment.NewLine}body {{ font-family: Arial, sans-serif; }}");

            _logger.LogInformation("Minimal viable project created at {Directory}.", tempDirectory);

            return new ConversionResult
            {
                Success = true,
                ConversionId = Guid.NewGuid().ToString(),
                ProjectName = projectName,
                OutputDirectory = tempDirectory,
                ResultFiles = new List<string>
                {
                    Path.Combine(tempDirectory, $"{projectName}.sln"),
                    Path.Combine(tempDirectory, $"{projectName}.csproj"),
                    Path.Combine(tempDirectory, "Program.cs"),
                    Path.Combine(tempDirectory, "appsettings.json"),
                    Path.Combine(tempDirectory, "appsettings.Development.json"),
                    Path.Combine(tempDirectory, "Views", "Shared", "_Layout.cshtml"),
                    Path.Combine(tempDirectory, "Views", "Shared", "_ViewStart.cshtml"),
                    Path.Combine(tempDirectory, "Views", "Shared", "_ViewImports.cshtml"),
                    Path.Combine(tempDirectory, "wwwroot", "css", "site.css")
                }
            };
        }

        private async Task<string> GenerateBasicCsprojContentAsync(string projectName, string targetFramework)
        {
            var content = new StringBuilder();
            content.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk.Web\">");
            content.AppendLine();
            content.AppendLine("  <PropertyGroup>");
            content.AppendLine($"    <TargetFramework>{targetFramework}</TargetFramework>");
            content.AppendLine("    <Nullable>enable</Nullable>");
            content.AppendLine("    <ImplicitUsings>enable</ImplicitUsings>");
            content.AppendLine($"    <RootNamespace>{projectName}</RootNamespace>");
            content.AppendLine("  </PropertyGroup>");
            content.AppendLine();
            content.AppendLine("</Project>");

            return await Task.FromResult(content.ToString());
        }

        private string GenerateBasicProgramContent(string outputFormat)
        {
            // Default template supports both MVC controllers and Razor Pages.
            _ = outputFormat; // Placeholder until specific formats require different templates.
            return @"using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// Register additional services here as needed.
// builder.Services.AddScoped<IYourService, YourService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(""/Home/Error"");
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

// Configure default MVC route: 預設導向 Dashboard
app.MapControllerRoute(
    name: ""default"",
    pattern: ""{controller=Dashboard}/{action=Index}/{id?}"");

// Enable Razor Pages.
app.MapRazorPages();

app.Run();
";
        }

        private string GenerateBasicAppSettingsContent(string projectName)
        {
            var databaseName = $"{projectName}Db";

            return $@"{{
  ""Logging"": {{
    ""LogLevel"": {{
      ""Default"": ""Information"",
      ""Microsoft.AspNetCore"": ""Warning""
    }}
  }},
  ""AllowedHosts"": ""*"",
  ""ConnectionStrings"": {{
    ""DefaultConnection"": ""Server=(localdb)\\mssqllocaldb;Database={databaseName};Trusted_Connection=true;MultipleActiveResultSets=true""
  }}
}}";
        }

        private string GenerateBasicAppSettingsDevelopmentContent()
        {
            return @"{
  ""Logging"": {
    ""LogLevel"": {
      ""Default"": ""Debug"",
      ""System"": ""Information"",
      ""Microsoft"": ""Information""
    }
  }
}";
        }

        private string GenerateBasicSlnContent(string projectName)
        {
            return $@"Microsoft Visual Studio Solution File, Format Version 12.00
# Visual Studio Version 17
VisualStudioVersion = 17.7.34018.215
MinimumVisualStudioVersion = 10.0.40219.1
Project(""{{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}}"") = ""{projectName}"", ""{projectName}.csproj"", ""{{B1A2C3D4-E5F6-7890-ABCD-EF1234567890}}""
EndProject
Global
    GlobalSection(SolutionConfigurationPlatforms) = preSolution
        Debug|Any CPU = Debug|Any CPU
        Release|Any CPU = Release|Any CPU
    EndGlobalSection
    GlobalSection(ProjectConfigurationPlatforms) = postSolution
        {{B1A2C3D4-E5F6-7890-ABCD-EF1234567890}}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
        {{B1A2C3D4-E5F6-7890-ABCD-EF1234567890}}.Debug|Any CPU.Build.0 = Debug|Any CPU
        {{B1A2C3D4-E5F6-7890-ABCD-EF1234567890}}.Release|Any CPU.ActiveCfg = Release|Any CPU
        {{B1A2C3D4-E5F6-7890-ABCD-EF1234567890}}.Release|Any CPU.Build.0 = Release|Any CPU
    EndGlobalSection
EndGlobal";
        }

        private string GenerateBasicLayoutContent(string projectName)
        {
            return $@"@inject {projectName}.Services.INavigationService NavigationService
<!DOCTYPE html>
<html lang=""zh-TW"">
<head>
    <meta charset=""utf-8"" />
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
    <title>@ViewData[""Title""] - {projectName}</title>
    <link href=""https://cdn.jsdelivr.net/npm/bootstrap@5.3.0/dist/css/bootstrap.min.css"" rel=""stylesheet"" />
    <link rel=""stylesheet"" href=""~/css/site.css"" />
    <style>
        /* 側邊欄樣式 */
        .sidebar {{
            min-height: 100vh;
            width: 280px;
            background: linear-gradient(180deg, #667eea 0%, #764ba2 100%);
            color: white;
            padding: 0;
            position: fixed;
            left: 0;
            top: 0;
            overflow-y: auto;
        }}
        .sidebar-header {{
            padding: 1.5rem;
            background: rgba(0, 0, 0, 0.1);
            border-bottom: 1px solid rgba(255, 255, 255, 0.1);
        }}
        .sidebar-header h4 {{
            margin: 0;
            font-weight: 600;
        }}
        .sidebar-nav {{
            list-style: none;
            padding: 0;
            margin: 0;
        }}
        .sidebar-item {{
            border-bottom: 1px solid rgba(255, 255, 255, 0.1);
        }}
        .sidebar-link {{
            display: flex;
            align-items: center;
            padding: 1rem 1.5rem;
            color: white;
            text-decoration: none;
            transition: background 0.3s;
        }}
        .sidebar-link:hover {{
            background: rgba(255, 255, 255, 0.1);
            color: white;
        }}
        .sidebar-link.active {{
            background: rgba(255, 255, 255, 0.2);
            border-left: 4px solid #fff;
        }}
        .sidebar-icon {{
            font-size: 1.5rem;
            margin-right: 0.75rem;
        }}
        .sidebar-description {{
            padding: 0 1.5rem 1rem 1.5rem;
            font-size: 0.875rem;
            color: rgba(255, 255, 255, 0.7);
            margin: 0;
        }}
        .main-content {{
            margin-left: 280px;
            min-height: 100vh;
            display: flex;
            flex-direction: column;
        }}
        .main-header {{
            background: white;
            padding: 1rem 2rem;
            box-shadow: 0 2px 4px rgba(0,0,0,0.1);
        }}
        .content-wrapper {{
            flex: 1;
            padding: 2rem;
        }}
        .footer {{
            background: #f8f9fa;
            padding: 1rem 2rem;
            text-align: center;
        }}
    </style>
</head>
<body>
    <!-- 側邊欄 -->
    <nav class=""sidebar"">
        <div class=""sidebar-header"">
            <h4>{projectName}</h4>
        </div>
        <ul class=""sidebar-nav"">
            @{{
                var menuItems = NavigationService.GetMenuItems();
                var currentController = ViewContext.RouteData.Values[""controller""]?.ToString();
                
                foreach (var item in menuItems)
                {{
                    var isActive = item.Controller.Equals(currentController, StringComparison.OrdinalIgnoreCase);
                    var activeClass = isActive ? ""active"" : """";
                    
                    <li class=""sidebar-item"">
                        <a class=""sidebar-link @activeClass"" asp-controller=""@item.Controller"" asp-action=""@item.Action"">
                            <span class=""sidebar-icon"">@item.Icon</span>
                            <span>@item.Title</span>
                        </a>
                        @if (!string.IsNullOrEmpty(item.Description))
                        {{
                            <p class=""sidebar-description"">@item.Description</p>
                        }}
                    </li>
                }}
            }}
        </ul>
    </nav>
    
    <!-- 主要內容區 -->
    <div class=""main-content"">
        <header class=""main-header"">
            <h5 class=""mb-0"">@ViewData[""Title""]</h5>
        </header>
        
        <div class=""content-wrapper"">
            <main role=""main"">
                @RenderBody()
            </main>
        </div>
        
        <footer class=""footer"">
            &copy; 2025 - {projectName} - Generated by CodeUpdateAI
        </footer>
    </div>
    
    <script src=""https://cdn.jsdelivr.net/npm/bootstrap@5.3.0/dist/js/bootstrap.bundle.min.js""></script>
    @RenderSection(""Scripts"", required: false)
</body>
</html>";
        }

        /// <summary>
        /// 取得輸出目錄 - 智能處理相對路徑和絕對路徑
        /// </summary>
        private string GetOutputDirectory(string folderName)
        {
            var basePath = _configuration["FileStorageSettings:BasePath"];
            
            if (string.IsNullOrEmpty(basePath))
            {
                // 未配置,使用臨時目錄
                var tempPath = Path.Combine(Path.GetTempPath(), folderName);
                _logger.LogWarning($"⚠️ 未配置 FileStorageSettings:BasePath,使用臨時目錄: {tempPath}");
                return tempPath;
            }
            
            // 處理絕對路徑 (如 /app/data) 或相對路徑 (如 var)
            string fullBasePath;
            if (Path.IsPathRooted(basePath))
            {
                // 絕對路徑,直接使用
                fullBasePath = basePath;
                _logger.LogInformation($"📁 使用絕對路徑: {basePath}");
            }
            else
            {
                // 相對路徑,相對於專案根目錄
                var currentDirectory = Directory.GetCurrentDirectory();
                fullBasePath = Path.Combine(currentDirectory, basePath);
                _logger.LogInformation($"📁 使用相對路徑: {basePath} (完整路徑: {fullBasePath})");
            }
            
            // 在基礎路徑下建立 conversions 子目錄
            var conversionsPath = Path.Combine(fullBasePath, "conversions");
            Directory.CreateDirectory(conversionsPath);
            
            return Path.Combine(conversionsPath, folderName);
        }
    }
}
