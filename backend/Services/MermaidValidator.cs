using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    public class MermaidValidator(IOpenAiService? openAiService = null, PromptLoaderService? promptLoader = null)
    {
        private readonly IOpenAiService? _openAiService = openAiService;
        private readonly PromptLoaderService? _promptLoader = promptLoader;

        public class MermaidValidationResult
        {
            public string OriginalBlock { get; set; } = string.Empty;
            public string ErrorMessage { get; set; } = string.Empty;
            public bool IsValid => string.IsNullOrEmpty(ErrorMessage);
            public string? FixedBlock { get; set; }
        }

        /// <summary>
        /// 詳細的 Mermaid 檢查與修復結果
        /// </summary>
        public class MermaidCheckResult
        {
            public string ProcessedContent { get; set; } = string.Empty;
            public bool AnyFixAttempted { get; set; } = false;
            public bool AnyFixApplied { get; set; } = false;
            public int UnmatchedBlocksFixed { get; set; } = 0;
            public int CliBlocksFixed { get; set; } = 0;
            public List<string> FixDetails { get; set; } = new();
            public bool HasChanges => AnyFixApplied || ProcessedContent != OriginalContent;
            public string OriginalContent { get; set; } = string.Empty;
        }

        /// <summary>
        /// CLI 驗證結果
        /// </summary>
        public class CliValidationResult
        {
            public string ProcessedContent { get; set; } = string.Empty;
            public bool AnyFixApplied { get; set; } = false;
            public int FixedBlocksCount { get; set; } = 0;
            public List<string> FixDetails { get; set; } = new();
        }

        /// <summary>
        /// 主要入口方法：直接將整個 Markdown 傳給 GPT 檢查和修復
        /// 不需要提取 mermaid 區塊，讓 GPT 直接處理整個文件
        /// </summary>
        public async Task<string> CheckAndFixMermaidAsync(
            string markdownContent,
            ILogger? logger = null,
            MermaidValidationSettings? settings = null)
        {
            var result = await CheckAndFixMermaidDetailedAsync(markdownContent, logger, settings);
            return result.ProcessedContent;
        }

        /// <summary>
        /// 詳細版本的 Mermaid 檢查與修復方法，回傳完整的結果資訊
        /// </summary>
        public async Task<MermaidCheckResult> CheckAndFixMermaidDetailedAsync(
            string markdownContent,
            ILogger? logger = null,
            MermaidValidationSettings? settings = null)
        {
            var result = new MermaidCheckResult
            {
                OriginalContent = markdownContent,
                ProcessedContent = markdownContent
            };

            if (_openAiService == null)
            {
                logger?.LogWarning("IOpenAiService is not available, cannot perform Mermaid fix.");
                return result;
            }

            settings ??= new MermaidValidationSettings();

            if (!markdownContent.Contains("```mermaid"))
            {
                logger?.LogInformation("No Mermaid blocks found in content.");
                return result;
            }

            var currentContent = markdownContent;

            // 改用精確的起訖圍欄配對計數
            var (mermaidStartCount, mermaidCloseCount) = CountMermaidFencePairs(currentContent);
            bool skipUnmatchedCheck = (mermaidStartCount == mermaidCloseCount);

            if (skipUnmatchedCheck)
            {
                logger?.LogInformation(
                    "Mermaid fence counts balanced ({MermaidStart} starts, {MermaidClose} closes), skipping unmatched block detection.",
                    mermaidStartCount, mermaidCloseCount);
            }
            else
            {
                logger?.LogInformation(
                    "Mermaid fence counts unbalanced ({MermaidStart} starts, {MermaidClose} closes), performing unmatched block detection.",
                    mermaidStartCount, mermaidCloseCount);

                result.AnyFixAttempted = true;
                int fixedBlocksCount = 0;
                const int maxIterations = 10;
                int iteration = 0;
                while (iteration < maxIterations)
                {
                    iteration++;
                    if (!TryExtractUnmatchedMermaidBlock(currentContent, out var unmatchedBlock, out var blockStartIndex))
                    {
                        if (fixedBlocksCount > 0)
                        {
                            logger?.LogInformation("No more unmatched Mermaid blocks found after fixing {FixedCount} blocks.", fixedBlocksCount);
                        }
                        break;
                    }
                    logger?.LogInformation("Found unmatched Mermaid block (iteration {Iteration}), sending to GPT for fix...", iteration);
                    var fixedBlock = await FixUnmatchedMermaidBlockAsync(unmatchedBlock!, logger);
                    if (fixedBlock == unmatchedBlock)
                    {
                        logger?.LogWarning("GPT returned unchanged content for unmatched block (iteration {Iteration}), continuing with full document processing...", iteration);
                        break;
                    }
                    currentContent = ReplaceUnmatchedBlock(currentContent, blockStartIndex, unmatchedBlock!.Length, fixedBlock);
                    fixedBlocksCount++;
                    result.AnyFixApplied = true;
                    result.UnmatchedBlocksFixed++;
                    result.FixDetails.Add($"Fixed unmatched Mermaid block #{fixedBlocksCount} (iteration {iteration})");
                    logger?.LogInformation("Successfully replaced unmatched Mermaid block #{FixedCount} (iteration {Iteration}).", fixedBlocksCount, iteration);
                }
                if (iteration >= maxIterations)
                {
                    logger?.LogWarning("Reached maximum iterations ({MaxIterations}) while fixing unmatched Mermaid blocks.", maxIterations);
                }
            }

            if (settings.EnableCliValidation)
            {
                logger?.LogInformation("Running CLI validation on all Mermaid blocks...");
                var cliResult = await ValidateAndFixWithCliDetailedAsync(currentContent, settings, logger);
                currentContent = cliResult.ProcessedContent;
                
                if (cliResult.AnyFixApplied)
                {
                    result.AnyFixAttempted = true;
                    result.AnyFixApplied = true;
                    result.CliBlocksFixed = cliResult.FixedBlocksCount;
                    result.FixDetails.AddRange(cliResult.FixDetails);
                }
            }

            result.ProcessedContent = currentContent;
            logger?.LogInformation("Skipping final GPT pass. Returning current content.");
            return result;
        }

        /// <summary>
        /// 使用 Mermaid CLI 驗證並修復所有 Mermaid 區塊 - 詳細版本
        /// </summary>
        private async Task<CliValidationResult> ValidateAndFixWithCliDetailedAsync(string markdownContent, MermaidValidationSettings settings, ILogger? logger)
        {
            var result = new CliValidationResult
            {
                ProcessedContent = markdownContent
            };

            var mermaidBlocks = ExtractMermaidBlocks(markdownContent);
            if (!mermaidBlocks.Any())
            {
                return result;
            }

            logger?.LogInformation("Found {BlockCount} Mermaid blocks for CLI validation.", mermaidBlocks.Count);

            var currentContent = markdownContent;
            
            // 改為序列處理而非並行處理，避免替換衝突
            for (int i = 0; i < mermaidBlocks.Count; i++)
            {
                var originalBlock = mermaidBlocks[i];
                
                logger?.LogDebug("Validating Mermaid block #{BlockIndex}", i + 1);
                
                // 驗證單個區塊
                var validationResult = await ValidateWithMermaidCliAsync(originalBlock, settings, logger);

                if (!validationResult.IsValid && !string.IsNullOrEmpty(validationResult.ErrorMessage))
                {
                    logger?.LogWarning("Mermaid CLI validation failed for block #{BlockIndex}: {ErrorMessage}", i + 1, validationResult.ErrorMessage);

                    if (settings.EnableGptFix)
                    {
                        logger?.LogInformation("Sending invalid block #{BlockIndex} to GPT for fix with CLI error context...", i + 1);
                        var fixedBlock = await FixBlockWithCliErrorAsync(originalBlock, validationResult.ErrorMessage, logger);
                        
                        if (fixedBlock != originalBlock)
                        {
                            // 記錄修復前的內容
                            logger?.LogInformation("Before replace current content for block #{BlockIndex}", i + 1);

                            // 嘗試多種替換策略
                            var replacementMade = false;
                            
                            // 策略1: 精確匹配
                            var index = currentContent.IndexOf(originalBlock, StringComparison.Ordinal);
                            if (index != -1)
                            {
                                currentContent = string.Concat(currentContent.AsSpan(0, index), fixedBlock, currentContent.AsSpan(index + originalBlock.Length));
                                replacementMade = true;
                                logger?.LogInformation("Successfully replaced block #{BlockIndex} using exact match", i + 1);
                            }
                            else
                            {
                                // 策略2: 忽略空白符差異的匹配
                                var normalizedOriginal = NormalizeWhitespace(originalBlock);
                                var contentLines = currentContent.Split('\n');
                                
                                for (int lineStart = 0; lineStart < contentLines.Length; lineStart++)
                                {
                                    if (contentLines[lineStart].Trim() == "```mermaid")
                                    {
                                        // 找到可能的區塊開始
                                        var blockEnd = FindBlockEnd(contentLines, lineStart);
                                        if (blockEnd != -1)
                                        {
                                            var candidateBlock = string.Join("\n", contentLines.Skip(lineStart).Take(blockEnd - lineStart + 1));
                                            var normalizedCandidate = NormalizeWhitespace(candidateBlock);
                                            
                                            if (normalizedOriginal == normalizedCandidate)
                                            {
                                                // 找到匹配的區塊，進行替換
                                                var beforeLines = contentLines.Take(lineStart);
                                                var afterLines = contentLines.Skip(blockEnd + 1);
                                                var fixedLines = fixedBlock.Split('\n');
                                                
                                                currentContent = string.Join("\n", beforeLines.Concat(fixedLines).Concat(afterLines));
                                                replacementMade = true;
                                                logger?.LogInformation("Successfully replaced block #{BlockIndex} using normalized matching", i + 1);
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                            
                            if (replacementMade)
                            {
                                result.AnyFixApplied = true;
                                result.FixedBlocksCount++;
                                result.FixDetails.Add($"Fixed CLI validation error in block #{i + 1}: {validationResult.ErrorMessage}");
                                
                                logger?.LogInformation("Successfully fixed Mermaid block #{BlockIndex} using GPT with CLI error context.", i + 1);
                                
                                // 記錄修復後的內容
                                logger?.LogInformation("After replace current content for block #{BlockIndex}", i + 1);
                                
                                // 更新區塊列表以反映變更
                                mermaidBlocks = ExtractMermaidBlocks(currentContent);
                            }
                            else
                            {
                                logger?.LogWarning("Failed to find original block #{BlockIndex} in content for replacement. Block may have been modified.", i + 1);
                                logger?.LogDebug("Original block search: {OriginalBlock}", originalBlock.Length > 200 ? originalBlock.Substring(0, 200) + "..." : originalBlock);
                            }
                        }
                        else
                        {
                            logger?.LogDebug("GPT returned unchanged content for block #{BlockIndex}", i + 1);
                        }
                    }
                }
                else
                {
                    logger?.LogDebug("Mermaid CLI validation passed for block #{BlockIndex}.", i + 1);
                }
            }

            result.ProcessedContent = currentContent;
            return result;
        }

        /// <summary>
        /// 標準化空白符，用於比較時忽略格式差異
        /// </summary>
        private static string NormalizeWhitespace(string content)
        {
            if (string.IsNullOrEmpty(content))
                return string.Empty;
                
            return System.Text.RegularExpressions.Regex.Replace(content.Trim(), @"\s+", " ");
        }

        /// <summary>
        /// 找到 Mermaid 區塊的結束行號
        /// </summary>
        private static int FindBlockEnd(string[] lines, int startLine)
        {
            for (int i = startLine + 1; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "```")
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 使用 Mermaid CLI 驗證單個 Mermaid 區塊
        /// </summary>
        private async Task<MermaidValidationResult> ValidateSingleBlockWithCliAsync(string mermaidBlock, MermaidValidationSettings settings, ILogger? logger, SemaphoreSlim semaphore)
        {
            await semaphore.WaitAsync();
            try
            {
                return await ValidateWithMermaidCliAsync(mermaidBlock, settings, logger);
            }
            finally
            {
                semaphore.Release();
            }
        }

        /// <summary>
        /// 使用 Mermaid CLI 驗證語法
        /// </summary>
        private async Task<MermaidValidationResult> ValidateWithMermaidCliAsync(string mermaidBlock, MermaidValidationSettings settings, ILogger? logger)
        {
            var result = new MermaidValidationResult { OriginalBlock = mermaidBlock };

            try
            {
                // 提取純 Mermaid 語法（去除圍欄）
                var mermaidContent = ExtractMermaidContent(mermaidBlock);
                if (string.IsNullOrWhiteSpace(mermaidContent))
                {
                    result.ErrorMessage = "Empty Mermaid content";
                    return result;
                }

                // 檢查 CLI 是否可用
                var cliPath = FindMermaidCliExecutable();
                if (!IsCliAvailable(cliPath, logger))
                {
                    result.ErrorMessage = $"Mermaid CLI not available at: {cliPath}";
                    return result;
                }

                // 創建臨時檔案
                var tempDir = Path.GetTempPath();
                var tempFile = Path.Combine(tempDir, $"mermaid_temp_{Guid.NewGuid():N}.mmd");
                var outputFile = Path.Combine(tempDir, $"mermaid_output_{Guid.NewGuid():N}.svg");

                try
                {
                    // 使用 UTF-8 編碼寫入臨時檔案
                    await File.WriteAllTextAsync(tempFile, mermaidContent, new UTF8Encoding(false));

                    // 執行 Mermaid CLI
                    var processInfo = new ProcessStartInfo
                    {
                        FileName = cliPath,
                        Arguments = $"-i \"{tempFile}\" -o \"{outputFile}\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        // 設定正確的編碼
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };

                    // 設定環境變數以確保正確的編碼
                    processInfo.EnvironmentVariables["LANG"] = "en_US.UTF-8";
                    processInfo.EnvironmentVariables["LC_ALL"] = "en_US.UTF-8";

                    using var process = new Process { StartInfo = processInfo };
                    
                    // 添加更好的錯誤處理
                    try
                    {
                        process.Start();
                    }
                    catch (Exception startEx)
                    {
                        result.ErrorMessage = "Failed to start Mermaid CLI process: 請檢查 CLI 安裝";
                        logger?.LogWarning(startEx, "Failed to start Mermaid CLI at {CliPath}", cliPath);
                        return result;
                    }

                    var outputTask = process.StandardOutput.ReadToEndAsync();
                    var errorTask = process.StandardError.ReadToEndAsync();
                    
                    // 使用更精確的超時處理
                    var processTask = Task.Run(() => process.WaitForExit(settings.CliTimeoutSeconds * 1000));
                    var timeoutTask = Task.Delay(TimeSpan.FromSeconds(settings.CliTimeoutSeconds));
                    
                    var completed = await Task.WhenAny(processTask, timeoutTask);

                    if (completed == timeoutTask)
                    {
                        try
                        {
                            if (!process.HasExited)
                            {
                                process.Kill();
                                await Task.Delay(1000); // 等待程序完全終止
                            }
                        }
                        catch (Exception killEx)
                        {
                            logger?.LogWarning(killEx, "Failed to kill Mermaid CLI process");
                        }
                        result.ErrorMessage = $"CLI validation timeout after {settings.CliTimeoutSeconds} seconds";
                        return result;
                    }

                    var output = await outputTask;
                    var error = await errorTask;

                    // 確保程序已經結束
                    if (!process.HasExited)
                    {
                        process.WaitForExit(1000);
                    }

                    if (process.ExitCode != 0)
                    {
                        // 清理錯誤訊息中的控制字符和亂碼
                        var cleanError = CleanCliOutput(error);
                        result.ErrorMessage = !string.IsNullOrEmpty(cleanError) ? cleanError : "CLI validation failed";
                        
                        logger?.LogDebug("Mermaid CLI validation failed. Exit code: {ExitCode}, Error: {Error}", 
                            process.ExitCode, result.ErrorMessage);
                    }
                    else
                    {
                        logger?.LogDebug("Mermaid CLI validation passed.");
                    }
                }
                finally
                {
                    // 清理臨時檔案
                    try
                    {
                        if (File.Exists(tempFile)) File.Delete(tempFile);
                        if (File.Exists(outputFile)) File.Delete(outputFile);
                    }
                    catch (Exception ex)
                    {
                        logger?.LogWarning(ex, "Failed to clean up temporary files");
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error during CLI validation");
                result.ErrorMessage = "CLI validation error: 內部錯誤";
            }

            return result;
        }

        /// <summary>
        /// 檢查 CLI 是否可用
        /// </summary>
        private static bool IsCliAvailable(string cliPath, ILogger? logger)
        {
            try
            {
                // 首先檢查檔案是否存在且有效
                if (!IsValidExecutable(cliPath))
                {
                    logger?.LogWarning("Mermaid CLI executable not found or invalid at: {CliPath}", cliPath);
                    return false;
                }

                // 嘗試執行版本檢查命令
                var processInfo = new ProcessStartInfo
                {
                    FileName = cliPath,
                    Arguments = "--version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var process = new Process { StartInfo = processInfo };
                process.Start();
                
                var completed = process.WaitForExit(5000); // 5秒超時
                if (!completed)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch { }
                    logger?.LogWarning("Mermaid CLI version check timeout at: {CliPath}", cliPath);
                    return false;
                }

                if (process.ExitCode == 0)
                {
                    var output = process.StandardOutput.ReadToEnd();
                    logger?.LogDebug("Mermaid CLI available. Version: {Version}", output.Trim());
                    return true;
                }
                else
                {
                    var error = process.StandardError.ReadToEnd();
                    logger?.LogWarning("Mermaid CLI version check failed. Exit code: {ExitCode}, Error: {Error}", 
                        process.ExitCode, error);
                    return false;
                }
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Failed to check Mermaid CLI availability at: {CliPath}", cliPath);
                return false;
            }
        }

        /// <summary>
        /// 測試 Mermaid CLI 設定和可用性
        /// </summary>
        public static async Task<string> TestMermaidCliSetupAsync(ILogger? logger = null)
        {
            var results = new List<string>();
            
            results.Add("=== Mermaid CLI 設定測試 ===");
            
            // 1. 檢查可能的執行檔位置
            var possibleNames = new[] { "mmdc.cmd", "mmdc.exe", "mmdc" };
            results.Add("\n1. 搜尋 Mermaid CLI 執行檔:");
            
            foreach (var name in possibleNames)
            {
                var found = false;
                var pathDirectories = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? Array.Empty<string>();
                
                foreach (var dir in pathDirectories)
                {
                    try
                    {
                        var fullPath = Path.Combine(dir, name);
                        if (File.Exists(fullPath))
                        {
                            var isValid = IsValidExecutable(fullPath);
                            results.Add($"  ✓ {fullPath} (有效: {isValid})");
                            found = true;
                        }
                    }
                    catch { }
                }
                
                if (!found)
                {
                    results.Add($"  ✗ {name} 未在 PATH 中找到");
                }
            }
            
            // 2. 檢查常見安裝位置
            results.Add("\n2. 檢查常見安裝位置:");
            var commonPaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "mmdc.cmd"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "mmdc.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "mmdc.cmd"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "mmdc.exe")
            };
            
            foreach (var path in commonPaths)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        var isValid = IsValidExecutable(path);
                        results.Add($"  ✓ {path} (有效: {isValid})");
                    }
                    else
                    {
                        results.Add($"  ✗ {path}");
                    }
                }
                catch (Exception ex)
                {
                    logger?.LogDebug(ex, "Failed to check path: {Path}", path);
                    results.Add($"  ✗ {path} (檢查失敗)");
                }
            }
            
            // 3. 測試找到的 CLI
            results.Add("\n3. 測試 Mermaid CLI:");
            var cliPath = FindMermaidCliExecutable();
            results.Add($"  選擇的 CLI 路徑: {cliPath}");
            
            var isAvailable = IsCliAvailable(cliPath, logger);
            results.Add($"  CLI 可用性: {isAvailable}");
            
            if (isAvailable)
            {
                // 4. 執行簡單測試
                results.Add("\n4. 執行簡單驗證測試:");
                try
                {
                    var testContent = "graph TD\n    A[開始] --> B[結束]";
                    var validator = new MermaidValidator();
                    var testResult = await validator.ValidateWithMermaidCliAsync(
                        $"```mermaid\n{testContent}\n```", 
                        new MermaidValidationSettings(), 
                        logger);
                    
                    if (testResult.IsValid)
                    {
                        results.Add("  ✓ 測試驗證成功");
                    }
                    else
                    {
                        results.Add($"  ✗ 測試驗證失敗: {testResult.ErrorMessage}");
                    }
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "Test validation exception");
                    results.Add($"  ✗ 測試執行異常: 內部錯誤");
                }
            }
            
            // 5. 環境資訊
            results.Add("\n5. 環境資訊:");
            results.Add($"  作業系統: {Environment.OSVersion}");
            results.Add($"  PATH 變數包含 npm: {Environment.GetEnvironmentVariable("PATH")?.Contains("npm") == true}");
            
            var npmPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm");
            results.Add($"  npm 全域路徑存在: {Directory.Exists(npmPath)}");
            
            return string.Join("\n", results);
        }

        /// <summary>
        /// 清理 CLI 輸出中的控制字符和編碼問題
        /// </summary>
        private static string CleanCliOutput(string output)
        {
            if (string.IsNullOrEmpty(output))
                return string.Empty;

            var cleaned = output
                // 移除 ANSI 控制序列
                .Replace("\x1b[0m", "")
                .Replace("\x1b[31m", "")
                .Replace("\x1b[32m", "")
                .Replace("\x1b[33m", "")
                .Replace("\x1b[34m", "")
                .Replace("\x1b[35m", "")
                .Replace("\x1b[36m", "")
                .Replace("\x1b[37m", "")
                .Replace("\x1b[1m", "")
                .Replace("\x1b[22m", "")
                // 移除其他控制字符
                .Replace("\r", "")
                .Replace("\0", "")
                // 標準化換行
                .Replace("\n\n", "\n")
                .Trim();

            // 移除 ANSI 轉義序列的通用模式
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\x1b\[[0-9;]*[mK]", "");
            
            // 移除多餘的空白行
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\n\s*\n", "\n");

            return cleaned.Trim();
        }

        /// <summary>
        /// 尋找 Mermaid CLI 執行檔
        /// </summary>
        private static string FindMermaidCliExecutable()
        {
            var possibleNames = new[] { "mmdc.cmd", "mmdc.exe", "mmdc" };
            
            // 先檢查 PATH 環境變數中的常見位置
            var pathDirectories = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? Array.Empty<string>();
            
            foreach (var name in possibleNames)
            {
                // 直接在 PATH 中搜尋
                foreach (var dir in pathDirectories)
                {
                    try
                    {
                        var fullPath = Path.Combine(dir, name);
                        if (File.Exists(fullPath))
                        {
                            // 額外檢查檔案是否為有效的執行檔
                            if (IsValidExecutable(fullPath))
                            {
                                return fullPath;
                            }
                        }
                    }
                    catch
                    {
                        // 忽略無效路徑
                    }
                }
            }

            // 使用系統命令查找
            foreach (var name in possibleNames)
            {
                try
                {
                    var command = OperatingSystem.IsWindows() ? "where" : "which";
                    var processInfo = new ProcessStartInfo
                    {
                        FileName = command,
                        Arguments = name,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };

                    using var process = Process.Start(processInfo);
                    if (process != null)
                    {
                        var output = process.StandardOutput.ReadToEnd();
                        process.WaitForExit(5000); // 5秒超時
                        
                        if (process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
                        {
                            var paths = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                            foreach (var path in paths)
                            {
                                var trimmedPath = path.Trim();
                                if (File.Exists(trimmedPath) && IsValidExecutable(trimmedPath))
                                {
                                    return trimmedPath;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // 繼續嘗試下一個
                }
            }

            // 檢查常見的安裝位置，優先回檢查 .cmd 檔案
            var commonPaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "mmdc.cmd"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "mmdc.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "mmdc.cmd"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "mmdc.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "mmdc"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "mmdc"),
                "/usr/local/bin/mmdc",
                "/usr/bin/mmdc"
            };

            foreach (var path in commonPaths)
            {
                try
                {
                    if (File.Exists(path) && IsValidExecutable(path))
                    {
                        return path;
                    }
                }
                catch
                {
                    // 忽略權限或其他錯誤
                }
            }

            // 如果都找不到，在 Windows 優先回傳 .cmd，否則回傳基本名稱
            return OperatingSystem.IsWindows() ? "mmdc.cmd" : "mmdc";
        }

        /// <summary>
        /// 檢查檔案是否為有效的執行檔
        /// </summary>
        private static bool IsValidExecutable(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                    return false;

                var fileInfo = new FileInfo(filePath);
                
                // 檢查檔案大小，太小的檔案可能不是有效的執行檔
                if (fileInfo.Length == 0)
                    return false;

                // 在 Windows 上，檢查副檔名
                if (OperatingSystem.IsWindows())
                {
                    var extension = Path.GetExtension(filePath).ToLowerInvariant();
                    return extension == ".cmd" || extension == ".exe" || extension == ".bat";
                }
                
                // 在 Unix 系統上，檢查執行權限
                return true; // 簡化處理，假設存在的檔案都是有效的
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 提取 Markdown 中的所有 Mermaid 區塊
        /// </summary>
        private static List<string> ExtractMermaidBlocks(string markdownContent)
        {
            var blocks = new List<string>();
            var lines = markdownContent.Split('\n');
            var currentBlock = new StringBuilder();
            bool inMermaidBlock = false;

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();

                if (trimmedLine == "```mermaid")
                {
                    inMermaidBlock = true;
                    currentBlock.Clear();
                    currentBlock.AppendLine(line);
                }
                else if (trimmedLine == "```" && inMermaidBlock)
                {
                    currentBlock.AppendLine(line);
                    blocks.Add(currentBlock.ToString());
                    currentBlock.Clear();
                    inMermaidBlock = false;
                }
                else if (inMermaidBlock)
                {
                    currentBlock.AppendLine(line);
                }
            }

            return blocks;
        }

        /// <summary>
        /// 從 Mermaid 區塊中提取純內容（去除圍欄）
        /// </summary>
        private static string ExtractMermaidContent(string mermaidBlock)
        {
            var lines = mermaidBlock.Split('\n');
            var content = new StringBuilder();
            bool inContent = false;

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                
                if (trimmedLine == "```mermaid")
                {
                    inContent = true;
                }
                else if (trimmedLine == "```" && inContent)
                {
                    break;
                }
                else if (inContent)
                {
                    content.AppendLine(line);
                }
            }

            return content.ToString().Trim();
        }

        /// <summary>
        /// 使用 CLI 錯誤訊息來輔助 GPT 修復
        /// </summary>
        private async Task<string> FixBlockWithCliErrorAsync(string originalBlock, string cliError, ILogger? logger)
        {
            if (_promptLoader == null)
            {
                logger?.LogWarning("PromptLoaderService 未注入，無法使用 GPT 修復");
                return originalBlock;
            }

            var prompt = await _promptLoader.LoadPromptAsync("MermaidCliErrorFixPrompt", cliError, originalBlock);

            try
            {
                var response = await _openAiService!.GetAnalysisAsync([prompt], "./gpt-oss-120b");
                
                if (TryParseJsonResponse(response, out var fixedContent))
                {
                    return fixedContent ?? originalBlock;
                }
                
                logger?.LogWarning("Failed to parse GPT response for CLI error fix.");
                return originalBlock;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error calling GPT for CLI error fix.");
                return originalBlock;
            }
        }

        /// <summary>
        /// 擷取未封閉的 Mermaid 區塊
        /// </summary>
        private static bool TryExtractUnmatchedMermaidBlock(string markdownContent, out string? unmatchedBlock, out int startIndex)
        {
            unmatchedBlock = null;
            startIndex = -1;
            
            var lines = markdownContent.Replace("\r\n", "\n").Split('\n');
            bool inMermaid = false;
            int mermaidStartLine = -1;
            
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                
                if (line == "```mermaid")
                {
                    if (inMermaid)
                    {
                        // 前一個 mermaid 沒有結尾，提取從上一個開始到這一行前的內容
                        var endLine = i - 1;
                        unmatchedBlock = ExtractLinesRange(markdownContent, mermaidStartLine, endLine);
                        startIndex = GetLineStartIndex(markdownContent, mermaidStartLine);
                        return true;
                    }
                    inMermaid = true;
                    mermaidStartLine = i;
                }
                else if (line == "```" && inMermaid)
                {
                    inMermaid = false;
                    mermaidStartLine = -1;
                }
            }
            
            // 如果最後還在 mermaid 區塊中，提取到文件結尾
            if (inMermaid && mermaidStartLine >= 0)
            {
                unmatchedBlock = ExtractLinesRange(markdownContent, mermaidStartLine, lines.Length - 1);
                startIndex = GetLineStartIndex(markdownContent, mermaidStartLine);
                return true;
            }
            
            return false;
        }

        /// <summary>
        /// 擷取指定行範圍的內容
        /// </summary>
        private static string ExtractLinesRange(string content, int startLine, int endLine)
        {
            var lines = content.Replace("\r\n", "\n").Split('\n');
            var extractedLines = new List<string>();
            
            for (int i = startLine; i <= endLine && i < lines.Length; i++)
            {
                extractedLines.Add(lines[i]);
            }
            
            return string.Join("\r\n", extractedLines);
        }

        /// <summary>
        /// 取得指定行在原文中的起始位置
        /// </summary>
        private static int GetLineStartIndex(string content, int lineNumber)
        {
            var lines = content.Replace("\r\n", "\n").Split('\n');
            int index = 0;
            
            for (int i = 0; i < lineNumber && i < lines.Length; i++)
            {
                index += lines[i].Length + 2; // +2 for \r\n
            }
            
            return index;
        }

        /// <summary>
        /// 替換未封閉的區塊
        /// </summary>
        private static string ReplaceUnmatchedBlock(string originalContent, int startIndex, int length, string newBlock)
        {
            return originalContent.Substring(0, startIndex) + newBlock + originalContent.Substring(startIndex + length);
        }

        /// <summary>
        /// 專門修復未封閉的 Mermaid 區塊
        /// </summary>
        private async Task<string> FixUnmatchedMermaidBlockAsync(string unmatchedBlock, ILogger? logger)
        {
            if (_promptLoader == null)
            {
                logger?.LogWarning("PromptLoaderService 未注入，無法使用 GPT 修復");
                return unmatchedBlock;
            }

            var prompt = await _promptLoader.LoadPromptAsync("MermaidUnmatchedBlockFixPrompt", unmatchedBlock);

            try
            {
                var response = await _openAiService!.GetAnalysisAsync([prompt], "./gpt-oss-120b");
                
                if (TryParseJsonResponse(response, out var fixedContent))
                {
                    return fixedContent ?? unmatchedBlock;
                }
                
                logger?.LogWarning("Failed to parse GPT response for unmatched block fix.");
                return unmatchedBlock;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error calling GPT for unmatched block fix.");
                return unmatchedBlock;
            }
        }

        private static bool TryParseJsonResponse(string response, out string? fixedCode)
        {
            fixedCode = null;
            try
            {
                // 若模型錯誤地用 ```json/``` 包住 JSON，先剝除圍栏
                var trimmed = response?.Trim() ?? string.Empty;
                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    // 移除第一個圍栏行與最後一個 ```
                    var firstNewline = trimmed.IndexOf('\n');
                    var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
                    if (firstNewline >= 0 && lastFence > firstNewline)
                    {
                        trimmed = trimmed.Substring(firstNewline + 1, lastFence - firstNewline - 1).Trim();
                    }
                }

                var jsonResponse = JsonConvert.DeserializeObject<dynamic>(trimmed);
                fixedCode = jsonResponse?.content?.ToString()?.Trim();
                return !string.IsNullOrWhiteSpace(fixedCode);
            }
            catch
            {
                return false;
            }
        }

        // 新增：精確計算 mermaid 起訖圍欄
        private static (int start, int close) CountMermaidFencePairs(string text)
        {
            var lines = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            int start = 0, close = 0, depth = 0;

            foreach (var raw in lines)
            {
                var line = raw.Trim();
                // 起始：```mermaid 或 ```mermaid 後面可能有空白或參數
                if (line.StartsWith("```mermaid", StringComparison.OrdinalIgnoreCase))
                {
                    start++;
                    depth++;
                    continue;
                }

                // 結束：僅當前在 mermaid 區塊內且行等於 ``` 時才計作關閉
                if (depth > 0 && string.Equals(line, "```", StringComparison.Ordinal))
                {
                    close++;
                    depth--;
                }
            }

            return (start, close);
        }
    }
}