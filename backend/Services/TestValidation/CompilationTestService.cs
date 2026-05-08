/**
 * 編譯測試服務
 * 
 * 功能概述：
 * - 執行 dotnet restore 和 dotnet build
 * - 解析編譯錯誤和警告
 * - 提取程式碼片段
 * - 提供詳細的錯誤資訊
 */

using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using CodeUpdateAI.Models;
using CodeUpdateAI.Interfaces.Service;

namespace CodeUpdateAI.Services.TestValidation
{
    public class CompilationTestService
    {
        private readonly ILogger<CompilationTestService> _logger;
        private readonly IAIFixSuggestionService _aiFixSuggestionService;
        private readonly ProjectPreparationService _projectPreparationService;

        public CompilationTestService(
            ILogger<CompilationTestService> logger,
            IAIFixSuggestionService aiFixSuggestionService,
            ProjectPreparationService projectPreparationService)
        {
            _logger = logger;
            _aiFixSuggestionService = aiFixSuggestionService;
            _projectPreparationService = projectPreparationService;
        }

        /// <summary>
        /// 執行編譯測試
        /// </summary>
        /// <param name="projectPath">專案路徑</param>
        /// <returns>編譯測試結果</returns>
        public async Task<CompilationResult> CompileProjectAsync(string projectPath)
        {
            _logger.LogInformation("開始編譯測試: {ProjectPath}", projectPath);

            var result = new CompilationResult
            {
                Success = false,
                Errors = new List<CompilationError>(),
                Warnings = new List<CompilationWarning>(),
                CompilationTime = TimeSpan.Zero
            };

                var projectName = await _projectPreparationService.DetectProjectNameAsync(projectPath);
                await _projectPreparationService.PrepareProjectAsync(projectPath, projectName);

            var stopwatch = Stopwatch.StartNew();

            try
            {
                // 1. 執行 dotnet restore
                var restoreResult = await ExecuteDotNetCommandAsync(projectPath, "restore");
                if (!restoreResult.Success)
                {
                    var restoreOutput = CombineProcessOutput(restoreResult);
                    var restoreLog = string.IsNullOrWhiteSpace(restoreOutput) ? "(no output captured)" : restoreOutput;
                    _logger.LogWarning("dotnet restore 失敗:\n{Error}", restoreLog);
                    result.Errors.Add(new CompilationError
                    {
                        File = "Package Restore",
                        Line = 0,
                        Column = 0,
                        ErrorCode = "RESTORE_FAILED",
                        Message = "套件還原失敗",
                        CodeSnippet = restoreOutput,
                        Severity = ErrorSeverity.Critical
                    });
                }

                // 2. 執行 dotnet build
                var buildResult = await ExecuteDotNetCommandAsync(projectPath, "build --no-restore");
                result.BuildOutput = buildResult.StandardOutput;

                // 3. 解析編譯輸出
                var parsedErrors = await ParseBuildOutputAsync(buildResult.StandardOutput, buildResult.ErrorOutput);
                result.Errors.AddRange(parsedErrors.Errors);
                result.Warnings.AddRange(parsedErrors.Warnings);

                if (!buildResult.Success)
                {
                    var buildOutput = CombineProcessOutput(buildResult);
                    var buildLog = string.IsNullOrWhiteSpace(buildOutput) ? "(no output captured)" : buildOutput;
                    _logger.LogWarning("dotnet build 失敗:\n{Error}", buildLog);

                    if (parsedErrors.Errors.Count == 0)
                    {
                        result.Errors.Add(new CompilationError
                        {
                            File = "dotnet build",
                            Line = 0,
                            Column = 0,
                            ErrorCode = "BUILD_FAILED",
                            Message = $"編譯失敗 (退出碼: {buildResult.ExitCode})",
                            CodeSnippet = buildOutput,
                            Severity = ErrorSeverity.Critical
                        });
                    }
                }

                // 4. 為每個錯誤生成 AI 修復建議
                foreach (var error in result.Errors)
                {
                    try
                    {
                        error.FixSuggestion = await _aiFixSuggestionService.GenerateFixSuggestionAsync(error);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "生成 AI 修復建議失敗: {ErrorCode}", error.ErrorCode);
                        error.FixSuggestion = new AIFixSuggestion
                        {
                            Explanation = "無法生成修復建議",
                            Steps = new List<string> { "請手動檢查錯誤" },
                            FixedCode = error.CodeSnippet,
                            Difficulty = "未知",
                            Confidence = "低"
                        };
                    }
                }

                // 5. 計算統計資訊
                result.TotalErrorCount = result.Errors.Count;
                result.TotalWarningCount = result.Warnings.Count;
                result.Success = result.TotalErrorCount == 0;

                stopwatch.Stop();
                result.CompilationTime = stopwatch.Elapsed;

                _logger.LogInformation("編譯測試完成: {ErrorCount} 錯誤, {WarningCount} 警告, 耗時 {Elapsed}ms", 
                    result.TotalErrorCount, result.TotalWarningCount, result.CompilationTime.TotalMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "編譯測試失敗");
                result.Errors.Add(new CompilationError
                {
                    File = projectPath,
                    Line = 0,
                    Column = 0,
                    ErrorCode = "COMPILATION_FAILED",
                    Message = "編譯過程失敗",
                    CodeSnippet = "編譯錯誤，請查看日誌",
                    Severity = ErrorSeverity.Critical
                });
            }

            return result;
        }

        /// <summary>
        /// 執行 dotnet 命令
        /// </summary>
        private async Task<ProcessResult> ExecuteDotNetCommandAsync(string workingDirectory, string arguments)
        {
            var result = new ProcessResult();

            try
            {
                var processInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = new Process { StartInfo = processInfo };
                
                _logger.LogDebug("執行命令: dotnet {Arguments} 在目錄 {WorkingDirectory}", arguments, workingDirectory);
                
                process.Start();
                
                // 讀取輸出
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                
                await Task.WhenAll(outputTask, errorTask);
                await process.WaitForExitAsync();
                
                result.StandardOutput = await outputTask;
                result.ErrorOutput = await errorTask;
                result.ExitCode = process.ExitCode;
                result.Success = process.ExitCode == 0;

                var stdoutPreview = TruncateForLog(result.StandardOutput);
                var stderrPreview = TruncateForLog(result.ErrorOutput);
                var logTemplate = $"命令執行完成: ExitCode={{ExitCode}}, Success={{Success}}{Environment.NewLine}StdOut: {{StdOut}}{Environment.NewLine}StdErr: {{StdErr}}";
                _logger.LogDebug(logTemplate, result.ExitCode, result.Success, stdoutPreview, stderrPreview);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "執行 dotnet 命令失敗: {Arguments}", arguments);
                result.ErrorOutput = "執行 dotnet 命令失敗，請查看日誌";
                result.Success = false;
            }

            return result;
        }

        /// <summary>
        /// 解析編譯輸出
        /// </summary>
        private async Task<BuildOutputParseResult> ParseBuildOutputAsync(string standardOutput, string errorOutput)
        {
            var result = new BuildOutputParseResult
            {
                Errors = new List<CompilationError>(),
                Warnings = new List<CompilationWarning>()
            };

            // 解析標準輸出中的錯誤和警告
            await ParseBuildStreamAsync(standardOutput, result);
            
            // 解析錯誤輸出
            await ParseBuildStreamAsync(errorOutput, result);

            return result;
        }

        /// <summary>
        /// 解析編譯串流
        /// </summary>
        private async Task ParseBuildStreamAsync(string output, BuildOutputParseResult result)
        {
            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var line in lines)
            {
                // 解析錯誤格式: file(line,column): error CS1234: message
                var errorMatch = Regex.Match(line, @"^(.+)\((\d+),(\d+)\):\s+(error|warning)\s+([A-Z0-9]+):\s*(.+)$");
                
                if (errorMatch.Success)
                {
                    var file = errorMatch.Groups[1].Value.Trim();
                    var lineNumber = int.Parse(errorMatch.Groups[2].Value);
                    var column = int.Parse(errorMatch.Groups[3].Value);
                    var level = errorMatch.Groups[4].Value;
                    var code = errorMatch.Groups[5].Value;
                    var message = errorMatch.Groups[6].Value;

                    if (level == "error")
                    {
                        result.Errors.Add(new CompilationError
                        {
                            File = NormalizeFilePath(file),
                            Line = lineNumber,
                            Column = column,
                            ErrorCode = code,
                            Message = message,
                            CodeSnippet = await ExtractCodeSnippetAsync(file, lineNumber),
                            Severity = DetermineErrorSeverity(code, message)
                        });
                    }
                    else if (level == "warning")
                    {
                        result.Warnings.Add(new CompilationWarning
                        {
                            File = NormalizeFilePath(file),
                            Line = lineNumber,
                            Column = column,
                            WarningCode = code,
                            Message = message,
                            CodeSnippet = await ExtractCodeSnippetAsync(file, lineNumber),
                            Severity = DetermineWarningSeverity(code, message)
                        });
                    }
                }
            }
        }

        /// <summary>
        /// 標準化檔案路徑
        /// </summary>
        private string NormalizeFilePath(string filePath)
        {
            // 移除絕對路徑前綴，只保留相對路徑
            var normalizedPath = filePath.Replace("\\", "/");
            
            // 如果路徑包含多個目錄層級，只保留最後幾層
            var parts = normalizedPath.Split('/');
            if (parts.Length > 3)
            {
                return string.Join("/", parts.Skip(parts.Length - 3));
            }
            
            return normalizedPath;
        }

        /// <summary>
        /// 提取程式碼片段
        /// </summary>
        private async Task<string> ExtractCodeSnippetAsync(string filePath, int lineNumber)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return "檔案不存在";
                }

                var lines = await File.ReadAllLinesAsync(filePath);
                var startLine = Math.Max(0, lineNumber - 3); // 前 3 行
                var endLine = Math.Min(lines.Length - 1, lineNumber + 2); // 後 2 行

                var snippet = new List<string>();
                for (int i = startLine; i <= endLine; i++)
                {
                    var lineContent = lines[i];
                    var lineNum = i + 1;
                    var marker = lineNum == lineNumber ? " ❌" : "   ";
                    snippet.Add($"{lineNum,3}{marker} | {lineContent}");
                }

                return string.Join("\n", snippet);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "提取程式碼片段失敗: {FilePath}:{LineNumber}", filePath, lineNumber);
                return "無法提取程式碼片段";
            }
        }

        /// <summary>
        /// 判斷錯誤嚴重程度
        /// </summary>
        private ErrorSeverity DetermineErrorSeverity(string errorCode, string message)
        {
            // 根據錯誤碼和訊息判斷嚴重程度
            var criticalCodes = new[] { "CS0246", "CS0234", "CS0103" }; // 找不到類型、命名空間、成員
            var highCodes = new[] { "CS0108", "CS0115", "CS0535" }; // 重複成員、抽象成員、缺少成員
            
            if (criticalCodes.Contains(errorCode))
                return ErrorSeverity.Critical;
            
            if (highCodes.Contains(errorCode))
                return ErrorSeverity.High;
            
            if (message.Contains("已過時") || message.Contains("obsolete"))
                return ErrorSeverity.Medium;
            
            return ErrorSeverity.Medium;
        }

        /// <summary>
        /// 判斷警告嚴重程度
        /// </summary>
        private ErrorSeverity DetermineWarningSeverity(string warningCode, string message)
        {
            var highWarnings = new[] { "CS0219", "CS0168" }; // 未使用的變數
            
            if (highWarnings.Contains(warningCode))
                return ErrorSeverity.Medium;
            
            return ErrorSeverity.Low;
        }

        private static string CombineProcessOutput(ProcessResult? processResult)
        {
            if (processResult == null)
            {
                return string.Empty;
            }

            var segments = new List<string>();

            if (!string.IsNullOrWhiteSpace(processResult.StandardOutput))
            {
                segments.Add(processResult.StandardOutput);
            }

            if (!string.IsNullOrWhiteSpace(processResult.ErrorOutput))
            {
                segments.Add(processResult.ErrorOutput);
            }

            return string.Join(Environment.NewLine, segments).Trim();
        }

        private static string TruncateForLog(string? text, int maxLength = 500)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return text.Length <= maxLength ? text : text[..maxLength];
        }
    }

    /// <summary>
    /// 程序執行結果
    /// </summary>
    internal class ProcessResult
    {
        public string StandardOutput { get; set; } = string.Empty;
        public string ErrorOutput { get; set; } = string.Empty;
        public int ExitCode { get; set; }
        public bool Success { get; set; }
    }

    /// <summary>
    /// 編譯輸出解析結果
    /// </summary>
    internal class BuildOutputParseResult
    {
        public List<CompilationError> Errors { get; set; } = new();
        public List<CompilationWarning> Warnings { get; set; } = new();
    }
}
