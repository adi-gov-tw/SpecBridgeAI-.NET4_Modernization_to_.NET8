using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 代碼轉換服務包裝器 - 現在作為 CodeConversionOrchestrator 的包裝器
    /// 保持向後兼容性，所有實際工作由協調器處理
    /// </summary>
    public class CodeConversionServiceWrapper : ICodeConversionService
    {
        private readonly ICodeConversionOrchestrator _orchestrator;
        private readonly ILogger<CodeConversionServiceWrapper> _logger;

        public CodeConversionServiceWrapper(
            ICodeConversionOrchestrator orchestrator,
            ILogger<CodeConversionServiceWrapper> logger)
        {
            _orchestrator = orchestrator;
            _logger = logger;
        }

        // 移除了標準映射轉換方法，只保留功能導向轉換

        public async Task StartConversationIterationAsync(string conversionId, ConversationIterationRequest request, Func<ConversionProgress, Task> progressCallback)
        {
            _logger.LogInformation("🔄 開始對話迭代，工作 ID: {ConversionId}", conversionId);
            
            try
            {
                var result = await _orchestrator.ContinueIterationAsync(request, progressCallback);
                _logger.LogInformation("✅ 對話迭代完成，工作 ID: {ConversionId}", conversionId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 對話迭代失敗，工作 ID: {ConversionId}", conversionId);
                throw;
            }
        }

        public async Task<ConversionProgress> GetProgressAsync(string conversionId)
        {
            return await _orchestrator.GetProgressAsync(conversionId);
        }



        // 額外的接口方法實現
        public async Task<ConversionProgress?> GetConversionStatusAsync(string conversionId)
        {
            var progress = await _orchestrator.GetProgressAsync(conversionId);
            return progress.Status != "not_found" ? progress : null;
        }

        public async Task<ConversionResult?> GetConvertedFilesAsync(string conversionId)
        {
            _logger.LogInformation("🔍 嘗試獲取轉換結果: {ConversionId}", conversionId);
            
            // 使用協調器來獲取轉換結果
            if (_orchestrator is IncrementalConversionOrchestrator incrementalOrchestrator)
            {
                var result = await incrementalOrchestrator.GetConvertedFilesAsync(conversionId);
                
                if (result != null)
                {
                    _logger.LogInformation("✅ 找到轉換結果: {ConversionId}, 成功: {Success}, 檔案數: {FileCount}", 
                        conversionId, result.Success, result.ResultFiles?.Count ?? 0);
                    
                    if (result.Success && result.ResultFiles is { Count: > 0 })
                    {
                        // 🔍 詳細記錄檔案路徑
                        _logger.LogInformation("📋 結果檔案列表:");
                        foreach (var file in result.ResultFiles.Take(10))
                        {
                            var exists = System.IO.File.Exists(file);
                            _logger.LogInformation("   {Status} {File}", exists ? "✅" : "❌", file);
                        }
                        
                        // 如果結果存在但沒有 FileData，需要生成 ZIP 檔案
                        if (result.FileData == null || result.FileData.Length == 0)
                        {
                            _logger.LogInformation("📦 生成 ZIP 檔案...");
                            result = await GenerateZipFromResultFiles(result);
                        }
                        else
                        {
                            _logger.LogInformation("✅ ZIP 檔案已存在，大小: {Size} bytes", result.FileData.Length);
                        }
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ 轉換結果無效或沒有檔案");
                    }
                }
                else
                {
                    _logger.LogWarning("❌ 找不到轉換結果: {ConversionId}", conversionId);
                }
                
                return result;
            }
            
            _logger.LogError("❌ Orchestrator 類型不正確");
            return null;
        }

        /// <summary>
        /// 🆕 使用功能導向重新設計方式進行代碼轉換
        /// </summary>
        public async Task ConvertCodeWithFunctionalRedesignAsync(ConversionUploadRequest request, Func<ConversionProgress, Task> progressCallback)
        {
            _logger.LogInformation("🎨 開始功能導向重新設計轉換");
            
            try
            {
                var result = await _orchestrator.ConvertFilesWithFunctionalRedesignAsync(request, progressCallback);
                _logger.LogInformation("✅ 功能導向重新設計轉換完成");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 功能導向重新設計轉換失敗");
                throw;
            }
        }

        public async Task DeleteConversionAsync(string conversionId)
        {
            // 這個方法需要協調器支援，目前是空實現
            await Task.CompletedTask;
            _logger.LogInformation("🗑️ 刪除轉換任務（未實現）: {ConversionId}", conversionId);
        }

        /// <summary>
        /// 從結果檔案列表生成 ZIP 檔案
        /// </summary>
        private async Task<ConversionResult> GenerateZipFromResultFiles(ConversionResult result)
        {
            try
            {
                // 去重複檔案路徑
                var uniqueFiles = result.ResultFiles
                    .Select(f => Path.GetFullPath(f))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                string? zipRootDirectory = null;
                try
                {
                    if (!string.IsNullOrWhiteSpace(result.OutputDirectory) && Directory.Exists(result.OutputDirectory))
                    {
                        zipRootDirectory = Path.GetFullPath(result.OutputDirectory);
                        _logger.LogInformation("📁 ZIP 根目錄設為輸出目錄: {ZipRoot}", zipRootDirectory);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "解析 ZIP 根目錄時發生例外: {OutputDirectory}", result.OutputDirectory);
                }

                _logger.LogInformation("📦 正在生成 ZIP 檔案，原始檔案數: {OriginalCount}，去重後: {UniqueCount}", 
                    result.ResultFiles.Count, uniqueFiles.Count);

                // 🔍 詳細記錄所有檔案路徑
                _logger.LogInformation("📋 準備打包的檔案列表:");
                foreach (var file in uniqueFiles.Take(15))
                {
                    var exists = System.IO.File.Exists(file);
                    _logger.LogInformation("   {Status} {File}", exists ? "✅" : "❌", file);
                }
                if (uniqueFiles.Count > 15)
                {
                    _logger.LogInformation("   ... 以及其他 {Count} 個檔案", uniqueFiles.Count - 15);
                }

                var addedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int existingFilesCount = 0;
                int missingFilesCount = 0;

                using (var memoryStream = new MemoryStream())
                {
                    using (var archive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, true))
                    {
                        // 遍歷去重後的檔案並添加到 ZIP，保持資料夾結構
                        foreach (var filePath in uniqueFiles)
                        {
                            try
                            {
                                // 獲取完整的相對路徑（包含資料夾結構）
                                var zipEntryPath = GetRelativePathForZipWithFolders(filePath, zipRootDirectory);
                                
                                // 避免重複的檔案路徑（在 ZIP 中）
                                if (addedEntries.Contains(zipEntryPath))
                                {
                                    _logger.LogWarning("⚠️ ZIP 中已存在同名檔案，跳過: {FilePath}", zipEntryPath);
                                    continue;
                                }
                                
                                if (System.IO.File.Exists(filePath))
                                {
                                    // 檔案存在，讀取實際內容
                                    existingFilesCount++;
                                    _logger.LogDebug("📄 添加實際檔案 ({Count}): {ZipPath}", existingFilesCount, zipEntryPath);
                                    var entry = archive.CreateEntry(zipEntryPath);
                                    using (var entryStream = entry.Open())
                                    using (var fileStream = System.IO.File.OpenRead(filePath))
                                    {
                                        await fileStream.CopyToAsync(entryStream);
                                    }
                                    addedEntries.Add(zipEntryPath);
                                }
                                else
                                {
                                    // ⚠️ 檔案不存在，記錄警告但仍創建條目
                                    missingFilesCount++;
                                    _logger.LogWarning("⚠️ 檔案不存在 ({Count}): {FilePath}", missingFilesCount, filePath);
                                    _logger.LogWarning("   → 將創建示例檔案: {ZipPath}", zipEntryPath);
                                    
                                    var entry = archive.CreateEntry(zipEntryPath);
                                    using (var entryStream = entry.Open())
                                    using (var writer = new StreamWriter(entryStream))
                                    {
                                        var fileName = Path.GetFileName(zipEntryPath);
                                        await writer.WriteLineAsync($"// ⚠️ 警告: 原始檔案不存在");
                                        await writer.WriteLineAsync($"// 生成的檔案: {fileName}");
                                        await writer.WriteLineAsync($"// 原始路徑: {filePath}");
                                        await writer.WriteLineAsync("// 這是由 CodeUpdateAI 生成的範例檔案");
                                        await writer.WriteLineAsync("// 實際內容需要通過完整的代碼生成流程添加");
                                        
                                        if (fileName.EndsWith(".cs"))
                                        {
                                            await writer.WriteLineAsync();
                                            await writer.WriteLineAsync("using System;");
                                            await writer.WriteLineAsync();
                                            await writer.WriteLineAsync($"namespace {ConversionUploadRequest.DefaultProjectName}");
                                            await writer.WriteLineAsync("{");
                                            var className = Path.GetFileNameWithoutExtension(fileName)
                                                .Replace("Controller", "")
                                                .Replace("Model", "")
                                                .Replace("Service", "");
                                            await writer.WriteLineAsync($"    public class {className}");
                                            await writer.WriteLineAsync("    {");
                                            await writer.WriteLineAsync("        // TODO: 實作具體功能");
                                            await writer.WriteLineAsync("    }");
                                            await writer.WriteLineAsync("}");
                                        }
                                        else if (fileName.EndsWith(".cshtml"))
                                        {
                                            await writer.WriteLineAsync("@page");
                                            await writer.WriteLineAsync("@model IndexModel");
                                            await writer.WriteLineAsync("@{");
                                            await writer.WriteLineAsync("    ViewData[\"Title\"] = \"Home page\";");
                                            await writer.WriteLineAsync("}");
                                            await writer.WriteLineAsync();
                                            await writer.WriteLineAsync("<div class=\"text-center\">");
                                            await writer.WriteLineAsync("    <h1 class=\"display-4\">Welcome</h1>");
                                            await writer.WriteLineAsync("    <p>這是由 CodeUpdateAI 生成的頁面範例</p>");
                                            await writer.WriteLineAsync("</div>");
                                        }
                                    }
                                    addedEntries.Add(zipEntryPath);
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "處理檔案時發生錯誤: {FilePath}", filePath);
                            }
                        }
                        
                        // 如果沒有檔案，創建一個說明檔案
                        if (!result.ResultFiles.Any())
                        {
                            var entry = archive.CreateEntry("README.txt");
                            using (var entryStream = entry.Open())
                            using (var writer = new StreamWriter(entryStream))
                            {
                                await writer.WriteLineAsync("CodeUpdateAI 轉換結果");
                                await writer.WriteLineAsync("==================");
                                await writer.WriteLineAsync();
                                await writer.WriteLineAsync("轉換 ID: " + result.ConversionId);
                                await writer.WriteLineAsync("轉換時間: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                                await writer.WriteLineAsync();
                                await writer.WriteLineAsync("注意：此次轉換沒有生成檔案，可能是因為:");
                                await writer.WriteLineAsync("1. 輸入檔案格式不受支援");
                                await writer.WriteLineAsync("2. 轉換過程中發生錯誤");  
                                await writer.WriteLineAsync("3. 轉換參數配置問題");
                                await writer.WriteLineAsync();
                                await writer.WriteLineAsync("請檢查轉換日誌以獲取更多資訊。");
                            }
                        }
                    }

                    result.FileData = memoryStream.ToArray();
                    result.FileName = $"converted_project_{result.ConversionId?.Substring(0, 8) ?? "unknown"}.zip";
                    result.ContentType = "application/zip";
                }

                // 📊 打包統計
                _logger.LogInformation("📊 ZIP 打包統計:");
                _logger.LogInformation("   ✅ 實際檔案: {ExistingCount} 個", existingFilesCount);
                _logger.LogInformation("   ⚠️ 缺少檔案: {MissingCount} 個", missingFilesCount);
                _logger.LogInformation("   📦 ZIP 中條目: {TotalEntries} 個", addedEntries.Count);
                _logger.LogInformation("   💾 ZIP 檔案大小: {Size:N0} bytes ({SizeMB:F2} MB)", result.FileData.Length, result.FileData.Length / 1024.0 / 1024.0);
                
                if (missingFilesCount > 0)
                {
                    _logger.LogWarning("⚠️ 有 {Count} 個檔案路徑不存在於檔案系統中，已創建示例檔案替代", missingFilesCount);
                    _logger.LogWarning("   → 請檢查 MinimalProjectTemplateService 是否正確寫入基礎檔案");
                    _logger.LogWarning("   → 請檢查 DeveloperAgent 是否正確保存生成的檔案");
                    _logger.LogWarning("   → 請檢查 tempDirectory 路徑是否正確");
                }
                
                _logger.LogInformation("✅ ZIP 檔案生成完成");
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 生成 ZIP 檔案失敗");
                
                // 創建一個包含錯誤信息的 ZIP 檔案
                using (var memoryStream = new MemoryStream())
                {
                    using (var archive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, true))
                    {
                        var entry = archive.CreateEntry("ERROR.txt");
                        using (var entryStream = entry.Open())
                        using (var writer = new StreamWriter(entryStream))
                        {
                            await writer.WriteLineAsync("生成 ZIP 檔案時發生錯誤");
                            await writer.WriteLineAsync("=====================");
                            await writer.WriteLineAsync();
                            await writer.WriteLineAsync("錯誤訊息: (已隱藏，請查看伺服器日誌)");
                            await writer.WriteLineAsync("錯誤時間: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                            await writer.WriteLineAsync();
                            await writer.WriteLineAsync("請聯繫系統管理員以獲取協助。");
                        }
                    }
                    result.FileData = memoryStream.ToArray();
                }
                
                result.FileName = $"error_{DateTime.Now:yyyyMMddHHmmss}.zip";
                return result;
            }
        }

        /// <summary>
        /// 尋找包含 .csproj 檔案的專案根目錄
        /// </summary>
        private string? FindProjectRoot(string filePath)
        {
            try
            {
                var directory = Path.GetDirectoryName(filePath);
                while (directory != null && !string.IsNullOrEmpty(directory))
                {
                    var csprojFiles = Directory.GetFiles(directory, "*.csproj");
                    if (csprojFiles.Length > 0)
                    {
                        return directory;
                    }
                    directory = Path.GetDirectoryName(directory);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "尋找專案根目錄時發生錯誤: {FilePath}", filePath);
            }
            
            return null;
        }

        /// <summary>
        /// 將整個專案目錄添加到 ZIP 檔案中
        /// </summary>
        private async Task AddProjectDirectoryToZip(System.IO.Compression.ZipArchive archive, string projectDirectory, string baseDirectoryName)
        {
            var files = Directory.GetFiles(projectDirectory, "*", SearchOption.AllDirectories);
            
            foreach (var file in files)
            {
                // 跳過不需要的檔案
                var relativePath = Path.GetRelativePath(projectDirectory, file);
                if (ShouldSkipFile(relativePath))
                {
                    continue;
                }
                
                var zipPath = Path.Combine(baseDirectoryName, relativePath).Replace('\\', '/');
                var entry = archive.CreateEntry(zipPath);
                
                using (var entryStream = entry.Open())
                using (var fileStream = System.IO.File.OpenRead(file))
                {
                    await fileStream.CopyToAsync(entryStream);
                }
            }
        }

        /// <summary>
        /// 判斷檔案是否應該跳過
        /// </summary>
        private bool ShouldSkipFile(string relativePath)
        {
            var skipPatterns = new[]
            {
                "bin/", "obj/", ".vs/", ".git/", 
                "node_modules/", "packages/",
                ".user", ".suo", ".cache"
            };

            return skipPatterns.Any(pattern => relativePath.Contains(pattern, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 獲取檔案在 ZIP 中的相對路徑
        /// </summary>
        private string GetRelativePathForZip(string filePath)
        {
            var fileName = Path.GetFileName(filePath);
            var directory = Path.GetDirectoryName(filePath);
            
            if (directory != null)
            {
                var parentDir = Path.GetFileName(directory);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    return $"{parentDir}/{fileName}";
                }
            }
            
            return fileName;
        }

        /// <summary>
        /// 獲取檔案在 ZIP 中的相對路徑，保持資料夾結構
        /// </summary>
        private static readonly string[] _knownZipFolderNames = new[]
        {
            "Controllers",
            "Models",
            "Pages",
            "Services",
            "Configuration",
            "Views",
            "wwwroot"
        };

        private string GetRelativePathForZipWithFolders(string filePath, string? zipRootDirectory)
        {
            var fileName = Path.GetFileName(filePath);

            try
            {
                var absolutePath = Path.GetFullPath(filePath);

                // 優先使用輸出目錄作為根目錄，生成穩定的相對路徑
                if (!string.IsNullOrWhiteSpace(zipRootDirectory))
                {
                    var absoluteRoot = Path.GetFullPath(zipRootDirectory);
                    if (absolutePath.StartsWith(absoluteRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        var relativePath = Path.GetRelativePath(absoluteRoot, absolutePath);
                        if (!string.IsNullOrWhiteSpace(relativePath) &&
                            relativePath != "." &&
                            !relativePath.StartsWith("..", StringComparison.Ordinal))
                        {
                            return NormalizeZipEntryPath(relativePath);
                        }
                    }
                }

                var directory = Path.GetDirectoryName(absolutePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    var segments = directory
                        .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)
                        .Where(segment => !segment.Contains(':'))
                        .ToArray();

                    var knownIndex = Array.FindLastIndex(
                        segments,
                        segment => _knownZipFolderNames.Contains(segment, StringComparer.OrdinalIgnoreCase));

                    if (knownIndex >= 0)
                    {
                        var relevant = segments.Skip(knownIndex).ToList();
                        relevant.Add(fileName);
                        return NormalizeZipEntryPath(Path.Combine(relevant.ToArray()));
                    }

                    var lastSegment = segments.LastOrDefault();
                    if (!string.IsNullOrEmpty(lastSegment))
                    {
                        return NormalizeZipEntryPath(Path.Combine(lastSegment, fileName));
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "取得 ZIP 內相對路徑時發生例外: {FilePath}", filePath);
            }

            return NormalizeZipEntryPath(fileName);
        }

        private static string NormalizeZipEntryPath(string path)
        {
            var sanitized = path.Replace('\\', '/').TrimStart('/');

            if (sanitized.Length > 1 && sanitized[1] == ':')
            {
                sanitized = sanitized.Substring(2).TrimStart('/');
            }

            while (sanitized.StartsWith("./", StringComparison.Ordinal))
            {
                sanitized = sanitized.Substring(2);
            }

            return string.IsNullOrWhiteSpace(sanitized) ? "generated-file" : sanitized;
        }

        /// <summary>
        /// 根據檔案名稱獲取分類路徑
        /// </summary>
        private string GetCategoryPathFromFileName(string fileName)
        {
            if (fileName.EndsWith("Controller.cs"))
                return "Controllers";
            else if (fileName.EndsWith("Model.cs") || fileName.EndsWith("ViewModel.cs"))
                return "Models";
            else if (fileName.EndsWith(".cshtml"))
                return "Pages";
            else if (fileName.EndsWith("Service.cs"))
                return "Services";
            else if (fileName.Contains("Configuration"))
                return "Configuration";
            else if (fileName.EndsWith(".cs"))
                return "Services";
            else
                return "GeneratedFiles";
        }

        /// <summary>
        /// 寫入預設的 C# 類別範例
        /// </summary>
        private async Task WriteDefaultCSharpClass(StreamWriter writer, string fileName)
        {
            await writer.WriteLineAsync();
            await writer.WriteLineAsync("using System;");
            await writer.WriteLineAsync();
            await writer.WriteLineAsync($"namespace ConvertedProject");
            await writer.WriteLineAsync("{");
            await writer.WriteLineAsync($"    public class {Path.GetFileNameWithoutExtension(fileName).Replace("Controller", "").Replace("Model", "").Replace("Service", "")}");
            await writer.WriteLineAsync("    {");
            await writer.WriteLineAsync("        // TODO: 實作具體功能");
            await writer.WriteLineAsync("        public string Example { get; set; } = string.Empty;");
            await writer.WriteLineAsync("    }");
            await writer.WriteLineAsync("}");
        }

        /// <summary>
        /// 寫入預設的 Razor 頁面範例
        /// </summary>
        private async Task WriteDefaultRazorPage(StreamWriter writer)
        {
            await writer.WriteLineAsync("@page");
            await writer.WriteLineAsync("@model IndexModel");
            await writer.WriteLineAsync("@{");
            await writer.WriteLineAsync("    ViewData[\"Title\"] = \"Home page\";");
            await writer.WriteLineAsync("}");
            await writer.WriteLineAsync();
            await writer.WriteLineAsync("<div class=\"text-center\">");
            await writer.WriteLineAsync("    <h1 class=\"display-4\">歡迎使用轉換後的應用程式</h1>");
            await writer.WriteLineAsync("    <p>這是由 CodeUpdateAI 生成的頁面範例</p>");
            await writer.WriteLineAsync("</div>");
        }
    }
}
