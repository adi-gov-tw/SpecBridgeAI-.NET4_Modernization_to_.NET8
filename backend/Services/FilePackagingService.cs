using CodeUpdateAIBackEnd.Models;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 文件打包服務 - 負責打包轉換結果和生成報告
    /// </summary>
    public interface IFilePackagingService
    {
        Task PackageResultsAsync(ConversionJob job, Func<ConversionProgress, Task>? progressCallback = null);
        Task CreateConversionReportAsync(ConversionJob job, string outputDir);
        Task<byte[]> CreateZipFileAsync(string sourceDirectory, string fileName);
    }

    public class FilePackagingService : IFilePackagingService
    {
        private readonly ILogger<FilePackagingService> _logger;

        public FilePackagingService(ILogger<FilePackagingService> logger)
        {
            _logger = logger;
        }

        public async Task PackageResultsAsync(ConversionJob job, Func<ConversionProgress, Task>? progressCallback = null)
        {
            try
            {
                _logger.LogInformation("📦 開始打包轉換結果...");

                if (progressCallback != null)
                    await progressCallback(new ConversionProgress { Status = "packaging", Progress = 0, CurrentStep = "準備打包檔案" });

                var outputDir = Path.Combine(job.WorkingDirectory, "output");
                Directory.CreateDirectory(outputDir);

                // 🔍 確保輸出目錄存在並複製轉換後的檔案
                await CopyConvertedFilesToOutputAsync(job, outputDir);

                if (progressCallback != null)
                    await progressCallback(new ConversionProgress { Status = "packaging", Progress = 40, CurrentStep = "生成轉換報告" });

                // 📊 創建轉換報告
                await CreateConversionReportAsync(job, outputDir);

                if (progressCallback != null)
                    await progressCallback(new ConversionProgress { Status = "packaging", Progress = 70, CurrentStep = "創建 ZIP 檔案" });

                // 📦 創建 ZIP 檔案
                var zipFileName = $"Converted_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
                var zipData = await CreateZipFileAsync(outputDir, zipFileName);

                // 💾 保存 ZIP 檔案
                var zipPath = Path.Combine(job.WorkingDirectory, zipFileName);
                await File.WriteAllBytesAsync(zipPath, zipData);

                job.Progress.ResultFiles.Add(zipPath);

                if (progressCallback != null)
                    await progressCallback(new ConversionProgress { Status = "packaging", Progress = 100, CurrentStep = "打包完成" });

                _logger.LogInformation("✅ 結果打包完成: {ZipPath}", zipPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 打包結果失敗");
                throw new Exception("打包失敗: 請查看伺服器日誌");
            }
        }

        public async Task CreateConversionReportAsync(ConversionJob job, string outputDir)
        {
            try
            {
                _logger.LogInformation("📊 生成轉換報告...");

                var report = new StringBuilder();
                
                // 📋 報告標題
                report.AppendLine("# 程式碼轉換報告");
                report.AppendLine($"**轉換時間**: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                report.AppendLine($"**轉換任務 ID**: {job.Id}");
                report.AppendLine($"**目標框架**: .NET 8");
                report.AppendLine();

                // 📈 統計摘要
                var totalFiles = job.ConvertedFiles.Count;
                var successfulFiles = job.ConvertedFiles.Count(f => f.IsConverted);
                var failedFiles = totalFiles - successfulFiles;

                report.AppendLine("## 📈 轉換統計");
                report.AppendLine($"- **總檔案數**: {totalFiles}");
                report.AppendLine($"- **成功轉換**: {successfulFiles} ({(successfulFiles * 100.0 / totalFiles):F1}%)");
                report.AppendLine($"- **轉換失敗**: {failedFiles} ({(failedFiles * 100.0 / totalFiles):F1}%)");
                report.AppendLine();

                // ✅ 成功轉換的檔案
                if (successfulFiles > 0)
                {
                    report.AppendLine("## ✅ 成功轉換的檔案");
                    foreach (var file in job.ConvertedFiles.Where(f => f.IsConverted))
                    {
                        report.AppendLine($"- `{file.OriginalPath}` → `{file.ConvertedPath}`");
                    }
                    report.AppendLine();
                }

                // ❌ 轉換失敗的檔案
                if (failedFiles > 0)
                {
                    report.AppendLine("## ❌ 轉換失敗的檔案");
                    foreach (var file in job.ConvertedFiles.Where(f => !f.IsConverted))
                    {
                        report.AppendLine($"- `{file.OriginalPath}`");
                        if (!string.IsNullOrEmpty(file.Error))
                        {
                            report.AppendLine($"  - **錯誤**: {file.Error}");
                        }
                    }
                    report.AppendLine();
                }

                // 🏗️ 檔案結構變更
                report.AppendLine("## 🏗️ 檔案結構變更");
                report.AppendLine("以下是主要的檔案結構變更：");
                report.AppendLine();

                var structureChanges = GetStructureChanges(job);
                foreach (var change in structureChanges)
                {
                    report.AppendLine($"- {change}");
                }
                report.AppendLine();

                // 🔧 技術變更摘要
                report.AppendLine("## 🔧 技術變更摘要");
                report.AppendLine("### 框架升級");
                report.AppendLine("- 從 .NET Framework 升級至 **.NET 8**");
                report.AppendLine("- 採用現代化的 **SDK 樣式專案檔案**");
                report.AppendLine();

                report.AppendLine("### 架構變更");
                report.AppendLine("- **Web Forms → Razor Pages/MVC**: 將 Web Forms 轉換為現代的 ASP.NET Core");
                report.AppendLine("- **配置現代化**: Web.config → appsettings.json");
                report.AppendLine("- **依賴注入**: 採用內建的 DI 容器");
                report.AppendLine("- **中介軟體管道**: 使用 ASP.NET Core 中介軟體架構");
                report.AppendLine();

                // 🚀 部署建議
                report.AppendLine("## 🚀 部署建議");
                report.AppendLine("### 執行環境");
                report.AppendLine("- 需要 **.NET 8 Runtime**");
                report.AppendLine("- 支援 **Windows、Linux、macOS**");
                report.AppendLine();

                report.AppendLine("### 建置指令");
                report.AppendLine("```bash");
                report.AppendLine("dotnet restore");
                report.AppendLine("dotnet build");
                report.AppendLine("dotnet run");
                report.AppendLine("```");
                report.AppendLine();

                // ⚠️ 注意事項
                report.AppendLine("## ⚠️ 注意事項");
                if (failedFiles > 0)
                {
                    report.AppendLine("- 部分檔案轉換失敗，可能需要手動修正");
                }
                report.AppendLine("- 請檢查所有業務邏輯是否正確保留");
                report.AppendLine("- 建議進行完整的功能測試");
                report.AppendLine("- 檢查資料庫連接字串和相關配置");
                report.AppendLine();

                // 💡 後續步驟
                report.AppendLine("## 💡 建議的後續步驟");
                report.AppendLine("1. **編譯檢查**: 執行 `dotnet build` 確認專案可正常編譯");
                report.AppendLine("2. **功能測試**: 驗證所有業務功能正常運作");
                report.AppendLine("3. **效能調校**: 利用 .NET 8 的效能改進進行最佳化");
                report.AppendLine("4. **安全性審查**: 檢查新框架的安全性最佳實踐");
                report.AppendLine("5. **部署準備**: 準備 CI/CD 管道和部署腳本");

                // 💾 保存報告
                var reportPath = Path.Combine(outputDir, "轉換報告.md");
                await File.WriteAllTextAsync(reportPath, report.ToString(), Encoding.UTF8);

                // 同時生成 JSON 格式的詳細報告
                await CreateJsonReportAsync(job, outputDir);

                _logger.LogInformation("✅ 轉換報告已生成: {ReportPath}", reportPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 生成轉換報告失敗");
                throw new Exception("生成報告失敗: 請查看伺服器日誌");
            }
        }

        public async Task<byte[]> CreateZipFileAsync(string sourceDirectory, string fileName)
        {
            try
            {
                _logger.LogInformation("📦 創建 ZIP 檔案: {FileName}", fileName);

                using var memoryStream = new MemoryStream();
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    var files = Directory.GetFiles(sourceDirectory, "*", SearchOption.AllDirectories);
                    
                    foreach (var file in files)
                    {
                        var relativePath = Path.GetRelativePath(sourceDirectory, file);
                        var entry = archive.CreateEntry(relativePath);
                        
                        using var entryStream = entry.Open();
                        using var fileStream = File.OpenRead(file);
                        await fileStream.CopyToAsync(entryStream);
                        
                        _logger.LogDebug("📄 已添加檔案至 ZIP: {RelativePath}", relativePath);
                    }
                }

                var zipData = memoryStream.ToArray();
                _logger.LogInformation("✅ ZIP 檔案創建完成，大小: {Size:N0} bytes", zipData.Length);
                
                return zipData;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 創建 ZIP 檔案失敗: {FileName}", fileName);
                throw new Exception("創建 ZIP 失敗: 請查看伺服器日誌");
            }
        }

        private async Task CopyConvertedFilesToOutputAsync(ConversionJob job, string outputDir)
        {
            _logger.LogInformation("📂 複製轉換後的檔案到輸出目錄...");

            foreach (var file in job.ConvertedFiles.Where(f => f.IsConverted))
            {
                try
                {
                    if (string.IsNullOrEmpty(file.ConvertedPath) || string.IsNullOrEmpty(file.ConvertedContent))
                    {
                        _logger.LogWarning("⚠️ 跳過檔案（缺少轉換路徑或內容）: {OriginalPath}", file.OriginalPath);
                        continue;
                    }

                    // 🔧 正規化路徑，確保使用正確的路徑分隔符
                    var normalizedPath = file.ConvertedPath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    var outputFilePath = Path.Combine(outputDir, normalizedPath);
                    
                    // 📁 確保目錄存在
                    var directory = Path.GetDirectoryName(outputFilePath);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    // 📄 寫入檔案內容
                    await File.WriteAllTextAsync(outputFilePath, file.ConvertedContent, Encoding.UTF8);
                    
                    _logger.LogDebug("✅ 已複製檔案: {OriginalPath} → {OutputPath}", file.OriginalPath, normalizedPath);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ 複製檔案失敗: {OriginalPath}", file.OriginalPath);
                }
            }

            _logger.LogInformation("✅ 檔案複製完成");
        }

        private async Task CreateJsonReportAsync(ConversionJob job, string outputDir)
        {
            var jsonReport = new
            {
                ConversionId = job.Id,
                Timestamp = DateTime.Now,
                TargetFramework = ".NET 8",
                Statistics = new
                {
                    TotalFiles = job.ConvertedFiles.Count,
                    SuccessfulConversions = job.ConvertedFiles.Count(f => f.IsConverted),
                    FailedConversions = job.ConvertedFiles.Count(f => !f.IsConverted),
                    SuccessRate = job.ConvertedFiles.Count > 0 ? 
                        (double)job.ConvertedFiles.Count(f => f.IsConverted) / job.ConvertedFiles.Count * 100 : 0
                },
                Files = job.ConvertedFiles.Select(f => new
                {
                    OriginalPath = f.OriginalPath,
                    ConvertedPath = f.ConvertedPath,
                    Language = f.Language,
                    IsConverted = f.IsConverted,
                    Error = f.Error,
                    FileType = f.FileInfo?.FileType,
                    Purpose = f.FileInfo?.Purpose
                }).ToList(),
                Progress = job.Progress
            };

            var jsonPath = Path.Combine(outputDir, "conversion_report.json");
            var jsonOptions = new JsonSerializerOptions 
            { 
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            
            var jsonContent = JsonSerializer.Serialize(jsonReport, jsonOptions);
            await File.WriteAllTextAsync(jsonPath, jsonContent, Encoding.UTF8);
            
            _logger.LogInformation("✅ JSON 報告已生成: {JsonPath}", jsonPath);
        }

        private List<string> GetStructureChanges(ConversionJob job)
        {
            var changes = new List<string>();

            // 分析檔案類型變更
            var aspxFiles = job.ConvertedFiles.Where(f => f.OriginalPath.EndsWith(".aspx")).Count();
            var csprojFiles = job.ConvertedFiles.Where(f => f.OriginalPath.EndsWith(".csproj")).Count();
            var configFiles = job.ConvertedFiles.Where(f => f.OriginalPath.Contains("web.config", StringComparison.OrdinalIgnoreCase)).Count();

            if (aspxFiles > 0)
            {
                changes.Add($"**Web Forms → Razor Pages/MVC**: {aspxFiles} 個 .aspx 檔案轉換為現代 Web 介面");
            }

            if (csprojFiles > 0)
            {
                changes.Add($"**專案檔案現代化**: {csprojFiles} 個 .csproj 檔案更新為 SDK 格式");
            }

            if (configFiles > 0)
            {
                changes.Add($"**配置檔案轉換**: {configFiles} 個 Web.config 轉換為 appsettings.json");
            }

            changes.Add("**目錄結構**: 採用標準的 ASP.NET Core 目錄結構 (Controllers, Views, Models, wwwroot)");
            changes.Add("**啟動檔案**: Global.asax → Program.cs (使用 Minimal API)");

            return changes;
        }
    }
}
