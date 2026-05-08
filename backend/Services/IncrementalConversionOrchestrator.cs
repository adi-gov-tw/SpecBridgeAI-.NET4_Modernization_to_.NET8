using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Collections.Concurrent;
using Newtonsoft.Json;
using Microsoft.Extensions.Configuration;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 漸進式轉換協調器實作
    /// </summary>
    public class IncrementalConversionOrchestrator : IIncrementalConversionOrchestrator
    {
        private readonly IMinimalProjectTemplateService _templateService;
        private readonly IFunctionalRequirementAnalyzer _requirementAnalyzer;
        private readonly IIncrementalProjectBuilder _projectBuilder;
        private readonly IEnhancedCompilationValidator _validator;
        private readonly ILogger<IncrementalConversionOrchestrator> _logger;
        private readonly IConfiguration _configuration;
        private readonly PathSecurityService _pathSecurityService;
        private readonly ILLMProviderService _llmProviderService;
        
        // 新增：存儲轉換結果的字典
        private static readonly ConcurrentDictionary<string, ConversionResult> _conversionResults = new();
        private static readonly ConcurrentDictionary<string, ConversionProgress> _conversionProgress = new();

        public IncrementalConversionOrchestrator(
            IMinimalProjectTemplateService templateService,
            IFunctionalRequirementAnalyzer requirementAnalyzer,
            IIncrementalProjectBuilder projectBuilder,
            IEnhancedCompilationValidator validator,
            ILogger<IncrementalConversionOrchestrator> logger,
            IConfiguration configuration,
            PathSecurityService pathSecurityService,
            ILLMProviderService llmProviderService)
        {
            _templateService = templateService;
            _requirementAnalyzer = requirementAnalyzer;
            _projectBuilder = projectBuilder;
            _validator = validator;
            _logger = logger;
            _configuration = configuration;
            _pathSecurityService = pathSecurityService;
            _llmProviderService = llmProviderService;
        }

        /// <summary>
        /// 核心轉換方法 - 使用漸進式策略
        /// </summary>
        public async Task<ConversionResult> ConvertWithIncrementalApproachAsync(
            ConversionUploadRequest request, 
            Func<ConversionProgress, Task> progressCallback)
        {
            try
            {
                _logger.LogInformation("🚀 啟動漸進式轉換流程");
                
                // 第一階段：建立最小可行環境 (MVP)
                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "建立最小可行環境",
                    Progress = 10,
                    Status = "正在創建基礎專案架構..."
                });

                var minimumViableProject = await _templateService.CreateMinimumViableProjectAsync(request);
                request.ProjectName = minimumViableProject.ProjectName;
                _logger.LogInformation("✅ 最小可行環境建立完成");

                // 第二階段：載入並分析中介檔案
                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "分析中介檔案",
                    Progress = 30,
                    Status = "正在載入和分析中介檔案..."
                });

                var intermediateContent = await LoadIntermediateJsonContentAsync(request);
                var functionalModules = await _requirementAnalyzer.ExtractFunctionalModulesAsync(intermediateContent);
                
                _logger.LogInformation("📊 成功提取 {Count} 個功能模組", functionalModules.Count);

                // 第三階段：漸進式建構
                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "漸進式功能添加",
                    Progress = 50,
                    Status = "開始漸進式添加功能模組..."
                });

                var result = await _projectBuilder.BuildIncrementallyAsync(
                    minimumViableProject, 
                    functionalModules, 
                    async progress =>
                    {
                        await progressCallback(new ConversionProgress
                        {
                            CurrentStep = $"添加功能: {progress.CurrentModule}",
                            Progress = 50 + (int)(progress.Progress * 0.4), // 50-90%
                            Status = progress.Message
                        });
                    });

                // 第四階段：最終驗證和優化
                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "最終驗證",
                    Progress = 90,
                    Status = "正在進行最終驗證和優化..."
                });

                var validatedResult = await _validator.ValidateAndOptimizeAsync(result);

                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "完成",
                    Progress = 100,
                    Status = "轉換完成！"
                });

                _logger.LogInformation("🎉 漸進式轉換完成，共生成 {FileCount} 個檔案", validatedResult.ResultFiles.Count);
                
                return validatedResult;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 漸進式轉換過程中發生錯誤");
                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "錯誤",
                    Progress = 0,
                    Status = "轉換失敗"
                });
                
                return new ConversionResult
                {
                    Success = false,
                    Error = "漸進式轉換失敗",
                    ResultFiles = new List<string>()
                };
            }
        }

        /// <summary>
        /// 載入中介 JSON 檔案內容
        /// </summary>
        private async Task<string> LoadIntermediateJsonContentAsync(ConversionUploadRequest request)
        {
            try
            {
                // 優先從暫存目錄讀取
                if (!string.IsNullOrEmpty(request.TempDirectory))
                {
                    var intermediateFiles = Directory.GetFiles(request.TempDirectory, "intermediate_*", SearchOption.TopDirectoryOnly);
                    if (intermediateFiles.Length > 0)
                    {
                        var content = await File.ReadAllTextAsync(intermediateFiles[0]);
                        _logger.LogInformation("📄 成功從檔案載入中介 JSON: {FilePath}", intermediateFiles[0]);
                        return content;
                    }
                }

                // 如果沒有找到檔案，嘗試從 IFormFile 直接讀取
                if (request.IntermediateJson != null && request.IntermediateJson.Length > 0)
                {
                    using var stream = request.IntermediateJson.OpenReadStream();
                    using var reader = new StreamReader(stream);
                    var content = await reader.ReadToEndAsync();
                    _logger.LogInformation("📄 成功從上傳檔案載入中介 JSON，大小: {Size} 字元", content.Length);
                    return content;
                }

                _logger.LogWarning("⚠️ 未找到中介 JSON 檔案，使用預設空物件");
                return "{}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 載入中介 JSON 檔案失敗");
                return "{}";
            }
        }

        #region ICodeConversionOrchestrator 實作

        public async Task<ConversionResult> ConvertAsync(
            ConversionUploadRequest request, 
            Func<ConversionProgress, Task> progressCallback)
        {
            // 預設使用漸進式方法
            return await ConvertWithIncrementalApproachAsync(request, progressCallback);
        }

        public async Task<ConversionResult> ConvertFilesAsync(
            List<IFormFile> files, 
            ConversionUploadRequest request, 
            Func<ConversionProgress, Task> progressCallback)
        {
            // 將檔案加入到請求中
            request.SourceFiles = files;
            return await ConvertWithIncrementalApproachAsync(request, progressCallback);
        }

        public async Task<ConversionResult> ConvertFilesWithFunctionalRedesignAsync(
            ConversionUploadRequest request, 
            Func<ConversionProgress, Task> progressCallback)
        {
            // 使用漸進式方法進行功能導向重新設計
            _logger.LogInformation("🎯 啟動功能導向漸進式轉換");
            
            var conversionId = request.ConversionId ?? Guid.NewGuid().ToString();
            
            // 包裝進度回調來同時儲存進度
            Func<ConversionProgress, Task> wrappedProgressCallback = async (progress) =>
            {
                progress.Status = progress.Status ?? "running";
                _conversionProgress.AddOrUpdate(conversionId, progress, (key, oldValue) => progress);
                await progressCallback(progress);
            };
            
            var result = await ConvertWithIncrementalApproachAsync(request, wrappedProgressCallback);
            
            // 儲存最終結果
            result.ConversionId = conversionId;
            _conversionResults.AddOrUpdate(conversionId, result, (key, oldValue) => result);
            
            // 更新最終進度狀態
            var finalProgress = new ConversionProgress
            {
                Status = result.Success ? "completed" : "failed",
                Progress = result.Success ? 100 : 0,
                CurrentStep = result.Success ? "轉換完成" : "轉換失敗",
                Error = result.Error,
                EndTime = DateTime.Now,
                ResultFiles = result.ResultFiles
            };
            _conversionProgress.AddOrUpdate(conversionId, finalProgress, (key, oldValue) => finalProgress);
            
            return result;
        }

        public async Task<ConversionResult> ContinueIterationAsync(
            ConversationIterationRequest request, 
            Func<ConversionProgress, Task> progressCallback)
        {
            _logger.LogInformation("🔄 繼續迭代轉換（漸進式方法）");
            
            // 🔄 取得迭代 ID（用於儲存結果）
            var iterationId = request.IterationId ?? Guid.NewGuid().ToString();
            
            // 🔄 如果有原始轉換 ID，嘗試找到原始轉換的輸出目錄作為基礎
            string? baseProjectDirectory = null;
            if (!string.IsNullOrEmpty(request.OriginalConversionId))
            {
                _logger.LogInformation("🔍 查找原始轉換結果: {OriginalConversionId}", request.OriginalConversionId);
                var originalResult = await GetConvertedFilesAsync(request.OriginalConversionId);
                if (originalResult != null && !string.IsNullOrEmpty(originalResult.OutputDirectory) && Directory.Exists(originalResult.OutputDirectory))
                {
                    baseProjectDirectory = originalResult.OutputDirectory;
                    _logger.LogInformation("✅ 找到原始轉換輸出目錄: {Directory}", baseProjectDirectory);
                }
                else
                {
                    _logger.LogWarning("⚠️ 找不到原始轉換結果，將從頭開始");
                }
            }
            
            // 🔄 如果有基礎目錄，執行針對性修正（不重新走完整轉換流程）
            if (!string.IsNullOrEmpty(baseProjectDirectory))
            {
                return await PerformTargetedIterationAsync(
                    iterationId,
                    baseProjectDirectory, 
                    request.UserMessage + "\n" + request.ModificationInstructions,
                    progressCallback);
            }
            
            // 沒有基礎目錄時才走完整轉換流程
            var uploadRequest = new ConversionUploadRequest
            {
                ConversionMethod = "functional",
                CustomInstructions = request.UserMessage + "\n" + request.ModificationInstructions,
                BaseProjectDirectory = baseProjectDirectory
            };

            return await ConvertWithIncrementalApproachAsync(uploadRequest, progressCallback);
        }

        /// <summary>
        /// 🔄 針對性迭代修正 - 基於報告直接修正程式碼
        /// </summary>
        private async Task<ConversionResult> PerformTargetedIterationAsync(
            string iterationId,
            string baseDirectory,
            string modificationInstructions,
            Func<ConversionProgress, Task> progressCallback)
        {
            try
            {
                _logger.LogInformation("🔄 開始針對性迭代修正: {IterationId}, 基礎目錄: {BaseDir}", iterationId, baseDirectory);
                
                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "準備迭代修正",
                    Progress = 10,
                    Status = "正在複製基礎專案..."
                });

                // 1. 複製基礎目錄到新的輸出目錄
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
                var outputDirectory = Path.Combine(
                    Path.GetDirectoryName(baseDirectory) ?? "",
                    $"Iteration_{timestamp}");
                
                if (Directory.Exists(outputDirectory))
                {
                    Directory.Delete(outputDirectory, true);
                }
                
                CopyDirectory(baseDirectory, outputDirectory);
                _logger.LogInformation("📁 基礎專案已複製到: {OutputDir}", outputDirectory);

                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "分析需要修正的檔案",
                    Progress = 20,
                    Status = "正在識別需要修正的檔案..."
                });

                // 2. 收集所有程式碼檔案
                var codeFiles = Directory.GetFiles(outputDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".cs") || f.EndsWith(".cshtml") || f.EndsWith(".razor"))
                    .Where(f => !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                    .ToList();

                _logger.LogInformation("📄 找到 {Count} 個程式碼檔案需要檢查", codeFiles.Count);

                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "執行 AI 修正",
                    Progress = 30,
                    Status = "正在根據報告修正程式碼..."
                });

                // 3. 建構修正 prompt
                var fixPrompt = BuildIterationFixPrompt(codeFiles, modificationInstructions);
                
                // 4. 呼叫 LLM 進行修正
                var llmResponse = await _llmProviderService.SendRequestAsync(fixPrompt);
                
                if (!string.IsNullOrEmpty(llmResponse))
                {
                    await progressCallback(new ConversionProgress
                    {
                        CurrentStep = "套用修正",
                        Progress = 70,
                        Status = "正在套用 AI 建議的修正..."
                    });

                    // 5. 解析並套用修正
                    await ApplyLlmFixesAsync(outputDirectory, llmResponse);
                }

                await progressCallback(new ConversionProgress
                {
                    CurrentStep = "完成",
                    Progress = 100,
                    Status = "迭代修正完成！"
                });

                // 6. 收集結果檔案
                var resultFiles = Directory.GetFiles(outputDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(f => !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                    .ToList();

                var result = new ConversionResult
                {
                    Success = true,
                    ConversionId = iterationId,  // 🔄 使用傳入的 iterationId
                    ProjectName = Path.GetFileName(baseDirectory),
                    OutputDirectory = outputDirectory,
                    ResultFiles = resultFiles
                };

                // 7. 儲存結果（使用 iterationId 作為 key）
                await StoreConversionResultAsync(iterationId, result);

                _logger.LogInformation("✅ 針對性迭代修正完成，IterationId: {IterationId}，共 {Count} 個檔案", iterationId, resultFiles.Count);
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 針對性迭代修正失敗");
                return new ConversionResult
                {
                    Success = false,
                    Error = "迭代修正失敗: " + ex.Message
                };
            }
        }

        /// <summary>
        /// 建構迭代修正 Prompt
        /// </summary>
        private string BuildIterationFixPrompt(List<string> codeFiles, string modificationInstructions)
        {
            var sb = new System.Text.StringBuilder();
            
            sb.AppendLine("# 程式碼迭代修正任務");
            sb.AppendLine();
            sb.AppendLine("## 修正要求");
            sb.AppendLine(modificationInstructions);
            sb.AppendLine();
            sb.AppendLine("## 現有程式碼檔案");
            sb.AppendLine();
            
            // 只包含關鍵檔案的內容（避免超過 token 限制）
            var importantFiles = codeFiles
                .Where(f => !f.Contains("jquery") && !f.Contains("bootstrap"))
                .Take(20)
                .ToList();

            foreach (var file in importantFiles)
            {
                try
                {
                    var content = File.ReadAllText(file);
                    var relativePath = Path.GetFileName(file);
                    
                    // 只包含前 200 行
                    var lines = content.Split('\n').Take(200);
                    var truncatedContent = string.Join("\n", lines);
                    
                    sb.AppendLine($"### {relativePath}");
                    sb.AppendLine("```csharp");
                    sb.AppendLine(truncatedContent);
                    sb.AppendLine("```");
                    sb.AppendLine();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "無法讀取檔案: {File}", file);
                }
            }

            sb.AppendLine("## 輸出格式");
            sb.AppendLine("請針對上述問題提供修正後的程式碼，格式如下：");
            sb.AppendLine("```");
            sb.AppendLine("===FILE: 檔案名稱.cs===");
            sb.AppendLine("修正後的完整程式碼");
            sb.AppendLine("===END FILE===");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("如果某個檔案不需要修正，請不要輸出該檔案。");

            return sb.ToString();
        }

        /// <summary>
        /// 套用 LLM 回應的修正
        /// </summary>
        private async Task ApplyLlmFixesAsync(string outputDirectory, string llmResponse)
        {
            try
            {
                // 解析 ===FILE: xxx=== 格式
                var filePattern = new System.Text.RegularExpressions.Regex(
                    @"===FILE:\s*(.+?)===\s*([\s\S]*?)===END FILE===",
                    System.Text.RegularExpressions.RegexOptions.Multiline);

                var matches = filePattern.Matches(llmResponse);
                _logger.LogInformation("📝 解析到 {Count} 個修正檔案", matches.Count);

                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    var fileName = match.Groups[1].Value.Trim();
                    var content = match.Groups[2].Value.Trim();

                    // 移除 markdown 程式碼區塊標記
                    content = System.Text.RegularExpressions.Regex.Replace(content, @"^```\w*\s*", "");
                    content = System.Text.RegularExpressions.Regex.Replace(content, @"\s*```$", "");

                    // 尋找匹配的檔案
                    var targetFile = Directory.GetFiles(outputDirectory, fileName, SearchOption.AllDirectories)
                        .FirstOrDefault();

                    if (targetFile != null)
                    {
                        _logger.LogInformation("✏️ 更新檔案: {File}", targetFile);
                        await File.WriteAllTextAsync(targetFile, content);
                    }
                    else
                    {
                        // 創建新檔案
                        var newFilePath = Path.Combine(outputDirectory, fileName);
                        var directory = Path.GetDirectoryName(newFilePath);
                        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                        {
                            Directory.CreateDirectory(directory);
                        }
                        _logger.LogInformation("➕ 創建新檔案: {File}", newFilePath);
                        await File.WriteAllTextAsync(newFilePath, content);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "套用 LLM 修正時發生錯誤");
            }
        }

        /// <summary>
        /// 複製目錄
        /// </summary>
        private void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);

            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                var dirName = Path.GetFileName(dir);
                if (dirName == "bin" || dirName == "obj") continue;
                CopyDirectory(dir, Path.Combine(destDir, dirName));
            }
        }

        public Task<ConversionProgress> GetProgressAsync(string jobId)
        {
            _logger.LogInformation("📊 獲取轉換進度: {JobId}", jobId);
            
            // 從字典中獲取實際進度
            if (_conversionProgress.TryGetValue(jobId, out var progress))
            {
                return Task.FromResult(progress);
            }
            
            // 🆕 檢查 metadata 文件，判斷轉換是否已完成
            try
            {
                var metadataDir = GetMetadataDirectory();
                var metadataPath = Path.Combine(metadataDir, $"{jobId}.json");
                
                if (File.Exists(metadataPath))
                {
                    _logger.LogInformation("✅ 找到已完成的轉換 metadata: {JobId}", jobId);
                    var completedProgress = new ConversionProgress
                    {
                        Status = "completed",
                        Progress = 100,
                        CurrentStep = "轉換已完成",
                        StartTime = DateTime.Now
                    };
                    return Task.FromResult(completedProgress);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ 檢查 metadata 時發生錯誤");
            }
            
            // 簡單實現，返回預設進度
            var defaultProgress = new ConversionProgress
            {
                Status = "not_found",
                Progress = 0,
                CurrentStep = "找不到轉換任務",
                StartTime = DateTime.Now
            };
            
            return Task.FromResult(defaultProgress);
        }

        /// <summary>
        /// 獲取轉換結果檔案
        /// </summary>
        public async Task<ConversionResult?> GetConvertedFilesAsync(string conversionId)
        {
            _logger.LogInformation("📁 獲取轉換結果: {ConversionId}", conversionId);
            
            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var conversionIdValidation = _pathSecurityService.ValidateFileName(conversionId);
            if (!conversionIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (GetConvertedFilesAsync): {Error}, conversionId: {ConversionId}", 
                    conversionIdValidation.ErrorMessage, conversionId);
                return null;
            }
            var safeConversionId = conversionIdValidation.SanitizedValue!;
            
            // 先從記憶體中查找
            if (_conversionResults.TryGetValue(conversionId, out var result))
            {
                _logger.LogInformation("✅ 從記憶體中找到轉換結果");
                return result;
            }
            
            // 🆕 從檔案系統中讀取
            try
            {
                var metadataDir = GetMetadataDirectory();
                
                // 🔐 使用安全的路徑組合
                var safeMetadataPathResult = _pathSecurityService.ValidateAndGetSafePath(metadataDir, $"{safeConversionId}.json");
                if (!safeMetadataPathResult.IsValid)
                {
                    _logger.LogWarning("🔐 無效的 metadata 路徑: {Error}", safeMetadataPathResult.ErrorMessage);
                    return null;
                }
                var metadataPath = safeMetadataPathResult.SafePath!;
                
                if (File.Exists(metadataPath))
                {
                    _logger.LogInformation("📂 從檔案系統讀取轉換結果: {Path}", metadataPath);
                    var json = await File.ReadAllTextAsync(metadataPath);
                    var restoredResult = JsonConvert.DeserializeObject<ConversionResult>(json);
                    
                    if (restoredResult != null)
                    {
                        // 恢復到記憶體中
                        _conversionResults.TryAdd(conversionId, restoredResult);
                        _logger.LogInformation("✅ 從持久化檔案恢復轉換結果，檔案數: {FileCount}", restoredResult.ResultFiles?.Count ?? 0);
                        return restoredResult;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ 無法從檔案系統讀取轉換結果");
            }
            
            _logger.LogWarning("⚠️ 找不到轉換結果: {ConversionId}", conversionId);
            return null;
        }

        /// <summary>
        /// 儲存轉換結果（供 MultiStage Pipeline 使用）
        /// </summary>
        public async Task StoreConversionResultAsync(string conversionId, ConversionResult result)
        {
            _logger.LogInformation("💾 儲存轉換結果: {ConversionId}", conversionId);
            
            // 🔐 安全性驗證：防止 Path Manipulation 攻擊
            var conversionIdValidation = _pathSecurityService.ValidateFileName(conversionId);
            if (!conversionIdValidation.IsValid)
            {
                _logger.LogWarning("🔐 Path Manipulation 攻擊被阻止 (StoreConversionResultAsync): {Error}, conversionId: {ConversionId}", 
                    conversionIdValidation.ErrorMessage, conversionId);
                throw new ArgumentException($"無效的 conversionId: {conversionIdValidation.ErrorMessage}");
            }
            var safeConversionId = conversionIdValidation.SanitizedValue!;
            
            result.ConversionId = conversionId;
            _conversionResults.AddOrUpdate(conversionId, result, (key, oldValue) => result);
            
            // 🆕 持久化到檔案系統
            try
            {
                var metadataDir = GetMetadataDirectory();
                Directory.CreateDirectory(metadataDir);
                
                // 🔐 使用安全的路徑組合
                var safeMetadataPathResult = _pathSecurityService.ValidateAndGetSafePath(metadataDir, $"{safeConversionId}.json");
                if (!safeMetadataPathResult.IsValid)
                {
                    _logger.LogWarning("🔐 無效的 metadata 路徑: {Error}", safeMetadataPathResult.ErrorMessage);
                    return;
                }
                var metadataPath = safeMetadataPathResult.SafePath!;
                
                var json = JsonConvert.SerializeObject(result, Formatting.Indented);
                await File.WriteAllTextAsync(metadataPath, json);
                
                _logger.LogInformation("💾 轉換結果已持久化到: {Path}", metadataPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ 無法持久化轉換結果元數據");
            }
            
            // 同時更新進度狀態
            var finalProgress = new ConversionProgress
            {
                Status = result.Success ? "completed" : "failed",
                Progress = result.Success ? 100 : 0,
                CurrentStep = result.Success ? "轉換完成" : "轉換失敗",
                Error = result.Error,
                EndTime = DateTime.Now,
                ResultFiles = result.ResultFiles
            };
            _conversionProgress.AddOrUpdate(conversionId, finalProgress, (key, oldValue) => finalProgress);
            
            _logger.LogInformation("✅ 轉換結果已儲存: {ConversionId}, 檔案數: {FileCount}", conversionId, result.ResultFiles?.Count ?? 0);
        }

        /// <summary>
        /// 取得轉換結果（供外部使用）
        /// </summary>
        public Task<ConversionResult?> GetConversionResultAsync(string conversionId)
        {
            return GetConvertedFilesAsync(conversionId);
        }

        #endregion

        #region 輔助方法

        /// <summary>
        /// 驗證請求參數
        /// </summary>
        private bool ValidateRequest(ConversionUploadRequest request)
        {
            if (request == null)
            {
                _logger.LogWarning("⚠️ 轉換請求為空");
                return false;
            }

            if (string.IsNullOrEmpty(request.TargetFramework))
            {
                _logger.LogWarning("⚠️ 目標框架未指定");
                return false;
            }

            return true;
        }

        /// <summary>
        /// 記錄轉換統計資訊
        /// </summary>
        private void LogConversionStatistics(ConversionResult result)
        {
            if (result.Success)
            {
                _logger.LogInformation("📊 轉換統計: 成功生成 {FileCount} 個檔案", 
                    result.ResultFiles.Count);
                
                var fileTypes = result.ResultFiles
                    .GroupBy(f => Path.GetExtension(f))
                    .ToDictionary(g => g.Key, g => g.Count());
                
                foreach (var type in fileTypes)
                {
                    _logger.LogInformation("   - {Extension}: {Count} 個檔案", 
                        type.Key, type.Value);
                }
            }
            else
            {
                _logger.LogError("❌ 轉換失敗: {Error}", result.Error);
            }
        }

        /// <summary>
        /// 取得元數據目錄路徑 - 智能處理相對路徑和絕對路徑
        /// </summary>
        private string GetMetadataDirectory()
        {
            var basePath = _configuration["FileStorageSettings:BasePath"];
            
            if (string.IsNullOrEmpty(basePath))
            {
                // 未配置,使用臨時目錄
                return Path.Combine(Path.GetTempPath(), "conversion-metadata");
            }
            
            // 處理絕對路徑 (如 /app/data) 或相對路徑 (如 var)
            string fullBasePath;
            if (Path.IsPathRooted(basePath))
            {
                fullBasePath = basePath;
            }
            else
            {
                // 相對路徑,相對於專案根目錄
                fullBasePath = Path.Combine(Directory.GetCurrentDirectory(), basePath);
            }
            
            return Path.Combine(fullBasePath, "conversion-metadata");
        }

        #endregion
    }

    /// <summary>
    /// 漸進式建構進度資訊
    /// </summary>
    public class IncrementalProgress
    {
        public string CurrentModule { get; set; } = string.Empty;
        public double Progress { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

