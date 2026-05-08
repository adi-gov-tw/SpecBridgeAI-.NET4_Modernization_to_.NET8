using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text.Json;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 文件分析服務 - 負責分析源代碼文件結構和內容
    /// </summary>
    public interface IFileAnalysisService
    {
        Task AnalyzeFileStructureAsync(ConversionJob job);
        Task FilterAndCheckConflictsAsync(ConversionJob job);
        Task LoadAuxiliaryFilesAsync(ConversionJob job);
        Task LoadAuxiliaryFilesFromTempAsync(ConversionJob job, ConversionFromTempRequest request);
        Task ExtractAndPrepareFilesAsync(ConversionJob job);
        Task<string> AnalyzeSystemArchitectureAsync(ConversionJob job);
    }

    public class FileAnalysisService : IFileAnalysisService
    {
        private readonly ILogger<FileAnalysisService> _logger;
        private readonly ILLMProviderService _llmProvider;

        public FileAnalysisService(ILogger<FileAnalysisService> logger, ILLMProviderService llmProvider)
        {
            _logger = logger;
            _llmProvider = llmProvider;
        }

        public async Task LoadAuxiliaryFilesFromTempAsync(ConversionJob job, ConversionFromTempRequest request)
        {
            _logger.LogInformation("🔄 從臨時資料夾載入輔助檔案...");

            if (request.SaDocument != null)
            {
                _logger.LogInformation("📄 載入 SA 文件: {FileName}", request.SaDocument.FileName);
                var saPath = Path.Combine(job.WorkingDirectory, "SA_Document.txt");
                using var saStream = new FileStream(saPath, FileMode.Create);
                await request.SaDocument.CopyToAsync(saStream);
                
                job.SaDocumentPath = saPath;
                _logger.LogInformation("✅ SA 文件已載入至: {Path}", saPath);
            }

            if (request.IntermediateJson != null)
            {
                _logger.LogInformation("📊 載入中介分析檔案: {FileName}", request.IntermediateJson.FileName);
                var intermediatePath = Path.Combine(job.WorkingDirectory, "intermediate", "analysis.json");
                Directory.CreateDirectory(Path.GetDirectoryName(intermediatePath)!);
                
                using var intermediateStream = new FileStream(intermediatePath, FileMode.Create);
                await request.IntermediateJson.CopyToAsync(intermediateStream);
                
                job.IntermediateAnalysisPath = intermediatePath;
                _logger.LogInformation("✅ 中介分析檔案已載入至: {Path}", intermediatePath);
            }
            
            // 🔧 載入 Huggingface 設定（如果存在）
            await LoadHuggingfaceConfigAsync(job, request.TempFolderPath);
        }
        
        /// <summary>
        /// 從臨時資料夾或分析結果資料夾載入 Huggingface 設定
        /// </summary>
        private async Task LoadHuggingfaceConfigAsync(ConversionJob job, string? sourcePath)
        {
            if (string.IsNullOrEmpty(sourcePath))
            {
                _logger.LogDebug("No source path provided for Huggingface config");
                return;
            }
            
            var huggingfaceConfigPath = Path.Combine(sourcePath, "huggingface-config.json");
            
            if (File.Exists(huggingfaceConfigPath))
            {
                try
                {
                    _logger.LogInformation("📝 載入 Huggingface 設定: {Path}", huggingfaceConfigPath);
                    var configContent = await File.ReadAllTextAsync(huggingfaceConfigPath);
                    var config = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(configContent);
                    
                    if (config.TryGetProperty("Model", out var modelElement))
                    {
                        job.HuggingfaceModel = modelElement.GetString();
                        _logger.LogInformation("✅ Huggingface Model 已設定: {Model}", job.HuggingfaceModel);
                    }
                    
                    if (config.TryGetProperty("ApiKey", out var apiKeyElement))
                    {
                        job.HuggingfaceApiKey = apiKeyElement.GetString();
                        _logger.LogInformation("✅ Huggingface API Key 已載入");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ 無法載入 Huggingface 設定，將使用預設 LLM 服務");
                }
            }
            else
            {
                _logger.LogDebug("Huggingface config not found at: {Path}", huggingfaceConfigPath);
            }
        }

        public async Task ExtractAndPrepareFilesAsync(ConversionJob job)
        {
            _logger.LogInformation("📂 開始提取和準備檔案...");

            var sourceDir = Path.Combine(job.WorkingDirectory, "source");
            
            // 添加調試信息
            _logger.LogInformation("🔍 檢查 source 目錄: {SourceDir}", sourceDir);
            _logger.LogInformation("🔍 目錄是否存在: {Exists}", Directory.Exists(sourceDir));
            
            if (!Directory.Exists(sourceDir))
            {
                _logger.LogWarning("⚠️ Source 目錄不存在，創建空目錄");
                Directory.CreateDirectory(sourceDir);
            }
            
            var extractedFiles = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
            _logger.LogInformation("🔍 找到 {Count} 個檔案在 source 目錄中", extractedFiles.Length);
            
            // 列出所有找到的檔案
            foreach (var file in extractedFiles)
            {
                _logger.LogInformation("📄 找到檔案: {FilePath}", Path.GetRelativePath(sourceDir, file));
            }

            job.ConvertedFiles.Clear();
            
            foreach (var filePath in extractedFiles)
            {
                if (ShouldSkipFile(filePath))
                {
                    _logger.LogDebug("⏭️ 跳過檔案: {FilePath}", filePath);
                    continue;
                }

                try
                {
                    var relativePath = Path.GetRelativePath(sourceDir, filePath);
                    var content = await File.ReadAllTextAsync(filePath);
                    
                    job.ConvertedFiles.Add(new ConvertedFile
                    {
                        OriginalPath = relativePath,
                        OriginalContent = content,
                        Language = DetermineLanguage(filePath)
                    });

                    _logger.LogDebug("📄 已載入檔案: {FilePath} ({Size} 字元)", relativePath, content.Length);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ 無法讀取檔案: {FilePath}", filePath);
                }
            }

            _logger.LogInformation("✅ 檔案準備完成，共 {Count} 個檔案", job.ConvertedFiles.Count);
        }

        public Task LoadAuxiliaryFilesAsync(ConversionJob job)
        {
            _logger.LogInformation("📚 開始載入輔助檔案...");

            var workingDir = job.WorkingDirectory;
            
            // 檢查 SA 文件
            var saFiles = Directory.GetFiles(workingDir, "*.txt", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(workingDir, "*.md", SearchOption.AllDirectories))
                .Where(f => f.Contains("SA", StringComparison.OrdinalIgnoreCase) || 
                           f.Contains("分析", StringComparison.OrdinalIgnoreCase) ||
                           f.Contains("analysis", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();

            if (saFiles != null)
            {
                job.SaDocumentPath = saFiles;
                _logger.LogInformation("📄 找到 SA 文件: {Path}", saFiles);
            }

            // 檢查中介分析檔案
            var intermediateDir = Path.Combine(workingDir, "intermediate");
            if (Directory.Exists(intermediateDir))
            {
                var analysisFile = Path.Combine(intermediateDir, "analysis.json");
                if (File.Exists(analysisFile))
                {
                    job.IntermediateAnalysisPath = analysisFile;
                    _logger.LogInformation("📊 找到中介分析檔案: {Path}", analysisFile);
                }
            }

            _logger.LogInformation("✅ 輔助檔案載入完成");

            return Task.CompletedTask;
        }

        public async Task AnalyzeFileStructureAsync(ConversionJob job)
        {
            _logger.LogInformation("🔍 開始分析檔案結構...");

            foreach (var file in job.ConvertedFiles)
            {
                try
                {
                    var analysis = await AnalyzeSingleFileAsync(file, job);
                    file.FileInfo = analysis;
                    
                    _logger.LogDebug("📊 已分析檔案: {FilePath}, 類型: {FileType}", 
                        file.OriginalPath, analysis?.FileType ?? "Unknown");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ 分析檔案失敗: {FilePath}", file.OriginalPath);
                }
            }

            // 保存分析結果
            await SaveAnalysisResultsAsync(job);
            
            _logger.LogInformation("✅ 檔案結構分析完成");
        }

        public async Task FilterAndCheckConflictsAsync(ConversionJob job)
        {
            _logger.LogInformation("🔧 開始篩選檔案並檢查衝突...");

            var validFiles = new List<ConvertedFile>();
            var skippedFiles = new List<string>();

            foreach (var file in job.ConvertedFiles)
            {
                if (ShouldSkipFileForConversion(file))
                {
                    skippedFiles.Add(file.OriginalPath);
                    _logger.LogDebug("⏭️ 跳過轉換: {FilePath}", file.OriginalPath);
                    continue;
                }

                validFiles.Add(file);
            }

            job.ConvertedFiles = validFiles;

            // 檢查檔案名稱衝突
            await CheckFileNameConflictsAsync(job);

            _logger.LogInformation("✅ 檔案篩選完成，有效檔案: {ValidCount}，跳過檔案: {SkippedCount}", 
                validFiles.Count, skippedFiles.Count);
        }

        public async Task<string> AnalyzeSystemArchitectureAsync(ConversionJob job)
        {
            try
            {
                _logger.LogInformation("🔍 開始系統架構分析...");

                var analysisPrompt = BuildSystemArchitectureAnalysisPrompt(job);
                
                _logger.LogDebug("系統架構分析提示詞長度: {Length} 字元", analysisPrompt.Length);

                var analysisResult = await _llmProvider.SendRequestAsync(analysisPrompt);
                
                if (string.IsNullOrEmpty(analysisResult))
                {
                    _logger.LogWarning("系統架構分析結果為空");
                    return "系統架構分析無法完成";
                }

                _logger.LogInformation("✅ 系統架構分析完成，結果長度: {Length} 字元", analysisResult.Length);
                return analysisResult;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 系統架構分析失敗");
                return $"系統架構分析失敗: 內部錯誤";
            }
        }

        private Task<FileAnalysisResult?> AnalyzeSingleFileAsync(ConvertedFile file, ConversionJob job)
        {
            // 基本檔案分析邏輯
            var fileExtension = Path.GetExtension(file.OriginalPath).ToLower();
            var fileName = Path.GetFileName(file.OriginalPath);
            
            var result = new FileAnalysisResult
            {
                FileName = fileName,
                FilePath = file.OriginalPath,
                FileType = DetermineFileType(file.OriginalPath, file.OriginalContent),
                Purpose = DeterminePurpose(file.OriginalPath, file.OriginalContent),
                Dependencies = ExtractDependencies(file.OriginalContent),
                Complexity = DetermineComplexityLevel(CalculateComplexity(file.OriginalContent)),
                ConversionPriority = DetermineConversionPriority(file.OriginalPath)
            };

            return Task.FromResult<FileAnalysisResult?>(result);
        }

        private async Task SaveAnalysisResultsAsync(ConversionJob job)
        {
            var intermediateDir = Path.Combine(job.WorkingDirectory, "intermediate");
            Directory.CreateDirectory(intermediateDir);

            var analysisData = job.ConvertedFiles.Select(f => new
            {
                FilePath = f.OriginalPath,
                FileInfo = f.FileInfo
            });

            var json = JsonSerializer.Serialize(analysisData, new JsonSerializerOptions 
            { 
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });

            var analysisPath = Path.Combine(intermediateDir, "file_analysis.json");
            await File.WriteAllTextAsync(analysisPath, json);

            _logger.LogInformation("💾 檔案分析結果已保存至: {Path}", analysisPath);
        }

        private Task CheckFileNameConflictsAsync(ConversionJob job)
        {
            var fileNames = new Dictionary<string, List<string>>();
            
            foreach (var file in job.ConvertedFiles)
            {
                var fileName = Path.GetFileName(file.OriginalPath).ToLower();
                if (!fileNames.ContainsKey(fileName))
                    fileNames[fileName] = new List<string>();
                
                fileNames[fileName].Add(file.OriginalPath);
            }

            var conflicts = fileNames.Where(kvp => kvp.Value.Count > 1).ToList();
            
            if (conflicts.Any())
            {
                _logger.LogWarning("⚠️ 檢測到檔案名稱衝突:");
                foreach (var conflict in conflicts)
                {
                    _logger.LogWarning("  檔案名稱 '{FileName}' 出現在: {Paths}", 
                        conflict.Key, string.Join(", ", conflict.Value));
                }
            }

            return Task.CompletedTask;
        }

        private bool ShouldSkipFile(string filePath)
        {
            var fileName = Path.GetFileName(filePath).ToLower();
            var extension = Path.GetExtension(filePath).ToLower();
            
            // 跳過系統檔案和不需要的檔案
            if (fileName.StartsWith(".") || 
                fileName.Contains("temp") || 
                fileName.Contains("cache") ||
                fileName.Contains("bin") ||
                fileName.Contains("obj"))
                return true;
            
            // 跳過二進制檔案和臨時檔案
            if (extension is ".dll" or ".exe" or ".pdb" or ".cache" or ".tmp" or ".zip")
                return true;
            
            // 跳過大部分配置檔案（除了關鍵的專案檔案）
            if (extension is ".config" or ".xml" && !fileName.Contains("web.config") && !fileName.Contains("app.config"))
                return true;
            
            return false;
        }

        private bool ShouldSkipFileForConversion(ConvertedFile file)
        {
            var extension = Path.GetExtension(file.OriginalPath).ToLower();
            var fileName = Path.GetFileName(file.OriginalPath).ToLower();
            
            // 跳過不需要轉換的檔案類型
            if (extension is ".dll" or ".exe" or ".pdb" or ".cache" or ".tmp" or ".zip")
                return true;
            
            // 跳過配置檔案（這些會在專案設定階段單獨處理）
            if (extension is ".config" or ".xml" or ".json" or ".settings")
            {
                _logger.LogDebug("⏭️ 跳過配置檔案: {FileName}", fileName);
                return true;
            }
            
            // 跳過其他系統檔案
            if (fileName.StartsWith(".") || fileName.Contains("temp") || fileName.Contains("cache"))
                return true;
            
            // 只轉換程式碼檔案
            if (extension is not (".cs" or ".aspx" or ".ascx" or ".csproj" or ".sln"))
            {
                _logger.LogDebug("⏭️ 跳過非程式碼檔案: {FileName} (類型: {Extension})", fileName, extension);
                return true;
            }
            
            return false;
        }

        private string DetermineLanguage(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            return extension switch
            {
                ".cs" => "csharp",
                ".aspx" => "aspx",
                ".ascx" => "ascx",
                ".config" => "xml",
                ".csproj" => "xml",
                ".sln" => "text",
                _ => "text"
            };
        }

        private string DetermineFileType(string filePath, string content)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            var fileName = Path.GetFileName(filePath);
            
            return extension switch
            {
                ".cs" when fileName.Contains(".designer.", StringComparison.OrdinalIgnoreCase) => "Designer",
                ".cs" when fileName.EndsWith(".aspx.cs") => "CodeBehind",
                ".cs" => "CSharp",
                ".aspx" => "WebForm",
                ".ascx" => "UserControl",
                ".config" => "Configuration",
                ".csproj" => "Project",
                ".sln" => "Solution",
                _ => "Other"
            };
        }

        private string DeterminePurpose(string filePath, string content)
        {
            var fileName = Path.GetFileName(filePath);
            
            if (fileName.Equals("Global.asax.cs", StringComparison.OrdinalIgnoreCase))
                return "應用程式啟動和全域事件處理";
            if (fileName.Equals("Web.config", StringComparison.OrdinalIgnoreCase))
                return "應用程式配置";
            if (fileName.EndsWith(".aspx.cs"))
                return "Web表單後端邏輯";
            if (fileName.EndsWith(".aspx"))
                return "Web表單使用者介面";
            
            return "一般程式碼檔案";
        }

        private List<string> ExtractDependencies(string content)
        {
            var dependencies = new List<string>();
            
            // 提取 using 語句
            var lines = content.Split('\n');
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("using ") && trimmed.EndsWith(";"))
                {
                    var usingNamespace = trimmed.Substring(6).TrimEnd(';').Trim();
                    dependencies.Add(usingNamespace);
                }
            }
            
            return dependencies.Distinct().ToList();
        }

        private int CalculateComplexity(string content)
        {
            // 簡單的複雜度計算
            var lines = content.Split('\n').Length;
            var methods = content.Split("public ").Length + content.Split("private ").Length;
            var classes = content.Split("class ").Length;
            
            return lines + methods * 2 + classes * 5;
        }

        private string DetermineComplexityLevel(int complexityScore)
        {
            return complexityScore switch
            {
                < 50 => "Low",
                < 150 => "Medium",
                _ => "High"
            };
        }

        private int DetermineConversionPriority(string filePath)
        {
            var fileName = Path.GetFileName(filePath);
            
            // 配置檔案和專案檔案優先
            if (fileName.EndsWith(".csproj") || fileName.EndsWith(".config"))
                return 1;
            
            // Global.asax 等啟動檔案次之
            if (fileName.Contains("Global") || fileName.Contains("Application"))
                return 2;
            
            // Web 表單
            if (fileName.EndsWith(".aspx") || fileName.EndsWith(".aspx.cs"))
                return 3;
            
            // 其他 C# 檔案
            if (fileName.EndsWith(".cs"))
                return 4;
            
            return 5;
        }

        private string BuildSystemArchitectureAnalysisPrompt(ConversionJob job)
        {
            // 這裡應該使用從原始 CodeConversionService 移動過來的邏輯
            return "系統架構分析提示詞..."; // 簡化版本
        }
    }
}
