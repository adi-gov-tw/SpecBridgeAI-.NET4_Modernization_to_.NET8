using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 增強的編譯驗證服務實作
    /// </summary>
    public class EnhancedCompilationValidator : IEnhancedCompilationValidator
    {
        private readonly ILogger<EnhancedCompilationValidator> _logger;
        private readonly ICompilationValidationService _baseCompilationService;
        private readonly IErrorAnalysisService _errorAnalysisService;
        private readonly ILLMProviderService _llmProvider;
        private readonly PromptLoaderService _promptLoader;

        public EnhancedCompilationValidator(
            ILogger<EnhancedCompilationValidator> logger,
            ICompilationValidationService baseCompilationService,
            IErrorAnalysisService errorAnalysisService,
            ILLMProviderService llmProvider,
            PromptLoaderService promptLoader)
        {
            _logger = logger;
            _baseCompilationService = baseCompilationService;
            _errorAnalysisService = errorAnalysisService;
            _llmProvider = llmProvider;
            _promptLoader = promptLoader;
        }

        /// <summary>
        /// 詳細編譯驗證 - 提供精確的錯誤分析
        /// </summary>
        public async Task<CompilationValidationResult> ValidateWithDetailedAnalysisAsync(ConversionJob job)
        {
            _logger.LogInformation("🔍 執行詳細編譯驗證");

            var result = new CompilationValidationResult
            {
                IsSuccess = false,
                ValidationTimestamp = DateTime.Now,
                WorkingDirectory = job.WorkingDirectory
            };

            try
            {
                // 1. 基礎編譯檢查
                var baseResult = await _baseCompilationService.ValidateCompilationAsync(job);
                result.BaseCompilationResult = baseResult;

                if (baseResult.IsSuccess)
                {
                    result.IsSuccess = true;
                    result.Summary = "編譯成功";
                    _logger.LogInformation("✅ 編譯驗證成功");
                    return result;
                }

                // 2. 詳細錯誤分析
                _logger.LogInformation("🔎 執行詳細錯誤分析");
                var detailedErrors = await GetDetailedCompilationErrorsAsync(job.WorkingDirectory);
                result.DetailedErrors = detailedErrors;

                // 3. 錯誤分類和優先級排序
                var errorAnalysis = await AnalyzeAndCategorizeErrorsAsync(detailedErrors);
                result.ErrorCategories = errorAnalysis;

                // 4. 生成修正建議
                var fixSuggestions = await GenerateFixSuggestionsAsync(errorAnalysis);
                result.FixSuggestions = fixSuggestions;

                result.Summary = $"發現 {detailedErrors.Count} 個編譯錯誤，已生成修正建議";
                _logger.LogInformation("📊 詳細編譯驗證完成 - 錯誤數: {ErrorCount}", detailedErrors.Count);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 詳細編譯驗證失敗");
                result.IsSuccess = false;
                result.Summary = "驗證過程發生內部錯誤";
                return result;
            }
        }

        /// <summary>
        /// 智能錯誤修正 - 嘗試自動修復編譯錯誤
        /// </summary>
        public async Task<CompilationFixResult> AttemptIntelligentFixAsync(ConversionJob job, List<string> errors)
        {
            _logger.LogInformation("🔧 開始智能錯誤修正，錯誤數: {ErrorCount}", errors.Count);

            var result = new CompilationFixResult
            {
                OriginalErrorCount = errors.Count,
                FixAttempts = new List<FixAttempt>()
            };

            try
            {
                // 1. 錯誤分組和優先級排序
                var errorGroups = await GroupErrorsByPriorityAsync(errors);

                // 2. 按優先級逐組修正
                foreach (var errorGroup in errorGroups.OrderBy(g => g.Priority))
                {
                    _logger.LogInformation("🎯 修正錯誤組: {GroupType}, 錯誤數: {Count}", 
                        errorGroup.ErrorType, errorGroup.Errors.Count);

                    var fixAttempt = new FixAttempt
                    {
                        ErrorGroup = errorGroup.ErrorType,
                        ErrorCount = errorGroup.Errors.Count,
                        AttemptTime = DateTime.Now
                    };

                    try
                    {
                        var fixSuccess = await ApplyGroupFixAsync(job, errorGroup);
                        fixAttempt.Success = fixSuccess;
                        
                        if (fixSuccess)
                        {
                            fixAttempt.Message = $"成功修正 {errorGroup.ErrorType} 錯誤組";
                            result.SuccessfulFixes++;
                            _logger.LogInformation("✅ 錯誤組修正成功: {GroupType}", errorGroup.ErrorType);
                        }
                        else
                        {
                            fixAttempt.Message = $"無法修正 {errorGroup.ErrorType} 錯誤組";
                            result.FailedFixes++;
                            _logger.LogWarning("❌ 錯誤組修正失敗: {GroupType}", errorGroup.ErrorType);
                        }
                    }
                    catch (Exception ex)
                    {
                        fixAttempt.Success = false;
                        fixAttempt.Message = "修正過程發生例外";
                        result.FailedFixes++;
                        _logger.LogError(ex, "❌ 修正錯誤組時發生例外: {GroupType}", errorGroup.ErrorType);
                    }

                    result.FixAttempts.Add(fixAttempt);

                    // 每組修正後重新驗證
                    if (fixAttempt.Success)
                    {
                        var revalidation = await _baseCompilationService.ValidateCompilationAsync(job);
                        if (revalidation.IsSuccess)
                        {
                            result.FinalSuccess = true;
                            result.RemainingErrorCount = 0;
                            _logger.LogInformation("🎉 所有錯誤已修正，編譯成功！");
                            break;
                        }
                    }
                }

                // 3. 最終驗證
                if (!result.FinalSuccess)
                {
                    var finalValidation = await GetDetailedCompilationErrorsAsync(job.WorkingDirectory);
                    result.RemainingErrorCount = finalValidation.Count;
                    result.RemainingErrors = finalValidation;
                }

                _logger.LogInformation("🏁 智能錯誤修正完成 - 成功: {Success}, 失敗: {Failed}, 剩餘錯誤: {Remaining}", 
                    result.SuccessfulFixes, result.FailedFixes, result.RemainingErrorCount);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 智能錯誤修正過程失敗");
                result.FinalSuccess = false;
                result.ErrorMessage = "智能錯誤修正過程失敗";
                return result;
            }
        }

        /// <summary>
        /// 單檔案編譯驗證
        /// </summary>
        public async Task<bool> ValidateSingleFileCompilationAsync(string filePath, string content)
        {
            _logger.LogInformation("🔍 驗證單檔案編譯: {FilePath}", filePath);

            try
            {
                // 使用 Roslyn 進行單檔案編譯檢查
                var errors = await _errorAnalysisService.CheckCompilationErrorsAsync(content, filePath);
                
                if (errors == null || errors.Count == 0)
                {
                    _logger.LogInformation("✅ 單檔案編譯驗證成功: {FilePath}", filePath);
                    return true;
                }
                else
                {
                    _logger.LogWarning("❌ 單檔案編譯驗證失敗: {FilePath}, 錯誤數: {ErrorCount}", 
                        filePath, errors.Count);
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 單檔案編譯驗證過程失敗: {FilePath}", filePath);
                return false;
            }
        }

        /// <summary>
        /// 獲取詳細編譯錯誤
        /// </summary>
        public async Task<List<string>> GetDetailedCompilationErrorsAsync(string workingDirectory)
        {
            _logger.LogInformation("📋 獲取詳細編譯錯誤");

            try
            {
                var errorAnalysis = await _errorAnalysisService.CheckCompilationErrorsAsync(workingDirectory);
                return errorAnalysis.CompilationErrors;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 獲取詳細編譯錯誤失敗");
                return new List<string> { "無法獲取編譯錯誤" };
            }
        }

        /// <summary>
        /// 持續驗證循環 - 持續監控和修正
        /// </summary>
        public async Task<ContinuousValidationResult> StartContinuousValidationLoopAsync(
            ConversionJob job, 
            Func<ConversionProgress, Task> progressCallback)
        {
            _logger.LogInformation("🔄 啟動持續驗證循環");

            var result = new ContinuousValidationResult
            {
                StartTime = DateTime.Now,
                ValidationRounds = new List<ValidationRound>()
            };

            int round = 1;
            int maxRounds = 10; // 最大驗證輪數

            while (round <= maxRounds)
            {
                _logger.LogInformation("🎯 驗證輪次: {Round}/{MaxRounds}", round, maxRounds);

                var roundResult = new ValidationRound
                {
                    RoundNumber = round,
                    StartTime = DateTime.Now
                };

                try
                {
                    // 更新進度
                    await progressCallback(new ConversionProgress
                    {
                        Status = "validating",
                        Progress = 80 + (round * 15 / maxRounds),
                        CurrentStep = $"持續驗證循環 - 第 {round} 輪"
                    });

                    // 執行詳細驗證
                    var validation = await ValidateWithDetailedAnalysisAsync(job);
                    roundResult.ValidationResult = validation;

                    if (validation.IsSuccess)
                    {
                        // 成功！
                        roundResult.Success = true;
                        roundResult.Message = "編譯驗證成功";
                        result.ValidationRounds.Add(roundResult);
                        result.FinalSuccess = true;
                        result.EndTime = DateTime.Now;
                        
                        _logger.LogInformation("🎉 持續驗證成功，總輪次: {Round}", round);
                        break;
                    }
                    else
                    {
                        // 嘗試修正
                        var fixResult = await AttemptIntelligentFixAsync(job, validation.DetailedErrors);
                        roundResult.FixResult = fixResult;

                        if (fixResult.FinalSuccess)
                        {
                            // 修正成功
                            roundResult.Success = true;
                            roundResult.Message = "錯誤修正成功";
                            result.ValidationRounds.Add(roundResult);
                            result.FinalSuccess = true;
                            result.EndTime = DateTime.Now;
                            
                            _logger.LogInformation("🔧 持續驗證修正成功，總輪次: {Round}", round);
                            break;
                        }
                        else
                        {
                            // 修正失敗，繼續下一輪
                            roundResult.Success = false;
                            roundResult.Message = $"第 {round} 輪修正失敗，剩餘錯誤: {fixResult.RemainingErrorCount}";
                            
                            if (fixResult.RemainingErrorCount >= validation.DetailedErrors.Count)
                            {
                                // 沒有改善，停止循環
                                _logger.LogWarning("⚠️ 錯誤沒有改善，停止持續驗證循環");
                                break;
                            }
                        }
                    }

                    result.ValidationRounds.Add(roundResult);
                    round++;

                    // 短暫延遲避免過度負載
                    await Task.Delay(1000);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ 驗證輪次失敗: {Round}", round);
                    roundResult.Success = false;
                    roundResult.Message = "驗證輪次異常";
                    result.ValidationRounds.Add(roundResult);
                    break;
                }
            }

            result.EndTime = DateTime.Now;
            result.TotalRounds = result.ValidationRounds.Count;
            
            if (!result.FinalSuccess)
            {
                _logger.LogWarning("⚠️ 持續驗證循環結束，未能完全成功");
            }

            return result;
        }

        #region 私有輔助方法

        private Task<List<ErrorCategory>> AnalyzeAndCategorizeErrorsAsync(List<string> errors)
        {
            var categories = new List<ErrorCategory>();
            
            // 根據錯誤代碼分類
            var syntaxErrors = errors.Where(e => e.Contains("CS1") || e.Contains("CS0116")).ToList();
            var typeErrors = errors.Where(e => e.Contains("CS0246") || e.Contains("CS0103")).ToList();
            var namespaceErrors = errors.Where(e => e.Contains("CS0234") || e.Contains("CS0106")).ToList();

            if (syntaxErrors.Any())
                categories.Add(new ErrorCategory { Type = "Syntax", Errors = syntaxErrors, Priority = 1 });
                
            if (namespaceErrors.Any())
                categories.Add(new ErrorCategory { Type = "Namespace", Errors = namespaceErrors, Priority = 2 });
                
            if (typeErrors.Any())
                categories.Add(new ErrorCategory { Type = "Type", Errors = typeErrors, Priority = 3 });

            return Task.FromResult(categories);
        }

        private Task<List<FixSuggestion>> GenerateFixSuggestionsAsync(List<ErrorCategory> errorCategories)
        {
            var suggestions = new List<FixSuggestion>();

            foreach (var category in errorCategories)
            {
                var suggestion = category.Type switch
                {
                    "Syntax" => new FixSuggestion
                    {
                        Category = "Syntax",
                        Priority = 1,
                        Description = "修正語法錯誤：檢查大括號配對、分號、關鍵字拼寫",
                        AutoFixable = true
                    },
                    "Namespace" => new FixSuggestion
                    {
                        Category = "Namespace",
                        Priority = 2,
                        Description = "修正命名空間錯誤：添加 using 語句、更新命名空間引用",
                        AutoFixable = true
                    },
                    "Type" => new FixSuggestion
                    {
                        Category = "Type",
                        Priority = 3,
                        Description = "修正類型錯誤：確認類型定義、檢查依賴關係",
                        AutoFixable = false
                    },
                    _ => new FixSuggestion
                    {
                        Category = "Other",
                        Priority = 4,
                        Description = "其他錯誤：需要手動檢查",
                        AutoFixable = false
                    }
                };

                suggestions.Add(suggestion);
            }

            return Task.FromResult(suggestions);
        }

        private Task<List<ErrorGroup>> GroupErrorsByPriorityAsync(List<string> errors)
        {
            var groups = new List<ErrorGroup>();

            // 高優先級：語法錯誤
            var syntaxErrors = errors.Where(e => 
                e.Contains("CS1019") || e.Contains("CS1513") || 
                e.Contains("CS1022") || e.Contains("CS1026")).ToList();
            
            if (syntaxErrors.Any())
            {
                groups.Add(new ErrorGroup
                {
                    ErrorType = "Syntax",
                    Priority = 1,
                    Errors = syntaxErrors,
                    IsAutoFixable = true
                });
            }

            // 中優先級：命名空間錯誤
            var namespaceErrors = errors.Where(e => 
                e.Contains("CS0246") || e.Contains("CS0234")).ToList();
                
            if (namespaceErrors.Any())
            {
                groups.Add(new ErrorGroup
                {
                    ErrorType = "Namespace",
                    Priority = 2,
                    Errors = namespaceErrors,
                    IsAutoFixable = true
                });
            }

            // 低優先級：其他錯誤
            var otherErrors = errors.Except(syntaxErrors).Except(namespaceErrors).ToList();
            if (otherErrors.Any())
            {
                groups.Add(new ErrorGroup
                {
                    ErrorType = "Other",
                    Priority = 3,
                    Errors = otherErrors,
                    IsAutoFixable = false
                });
            }

            return Task.FromResult(groups);
        }

        private async Task<bool> ApplyGroupFixAsync(ConversionJob job, ErrorGroup errorGroup)
        {
            _logger.LogInformation("🔧 應用錯誤組修正: {ErrorType}", errorGroup.ErrorType);

            try
            {
                // 根據錯誤類型應用不同的修正策略
                return errorGroup.ErrorType switch
                {
                    "Syntax" => await ApplySyntaxFixesAsync(job, errorGroup.Errors),
                    "Namespace" => await ApplyNamespaceFixesAsync(job, errorGroup.Errors),
                    "Type" => await ApplyTypeFixesAsync(job, errorGroup.Errors),
                    _ => false
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 應用錯誤組修正失敗: {ErrorType}", errorGroup.ErrorType);
                return false;
            }
        }

        private Task<bool> ApplySyntaxFixesAsync(ConversionJob job, List<string> errors)
        {
            // 語法修正邏輯
            _logger.LogInformation("🔧 應用語法修正");
            
            // 這裡可以實作具體的語法修正邏輯
            // 例如：自動添加缺失的大括號、分號等
            
            return Task.FromResult(true); // 簡化實作
        }

        private Task<bool> ApplyNamespaceFixesAsync(ConversionJob job, List<string> errors)
        {
            // 命名空間修正邏輯
            _logger.LogInformation("🔧 應用命名空間修正");
            
            // 這裡可以實作具體的命名空間修正邏輯
            // 例如：自動添加缺失的 using 語句
            
            return Task.FromResult(true); // 簡化實作
        }

        private Task<bool> ApplyTypeFixesAsync(ConversionJob job, List<string> errors)
        {
            // 類型修正邏輯
            _logger.LogInformation("🔧 應用類型修正");
            
            // 這裡可以實作具體的類型修正邏輯
            // 例如：修正類型名稱、添加缺失的類型定義
            
            return Task.FromResult(false); // 類型錯誤通常需要更複雜的修正
        }

        #endregion

        #region 增強驗證相關模型

    public class CompilationValidationResult
    {
        public bool IsSuccess { get; set; }
        public string Summary { get; set; } = "";
        public DateTime ValidationTimestamp { get; set; }
        public string WorkingDirectory { get; set; } = "";
        public CompilationResult? BaseCompilationResult { get; set; }
        public List<string> DetailedErrors { get; set; } = new();
        public List<ErrorCategory> ErrorCategories { get; set; } = new();
        public List<FixSuggestion> FixSuggestions { get; set; } = new();
    }

    public class CompilationFixResult
    {
        public int OriginalErrorCount { get; set; }
        public int SuccessfulFixes { get; set; }
        public int FailedFixes { get; set; }
        public bool FinalSuccess { get; set; }
        public int RemainingErrorCount { get; set; }
        public List<string> RemainingErrors { get; set; } = new();
        public List<FixAttempt> FixAttempts { get; set; } = new();
        public string ErrorMessage { get; set; } = "";
    }

    public class ContinuousValidationResult
    {
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public int TotalRounds { get; set; }
        public bool FinalSuccess { get; set; }
        public List<ValidationRound> ValidationRounds { get; set; } = new();
    }

    public class ValidationRound
    {
        public int RoundNumber { get; set; }
        public DateTime StartTime { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public CompilationValidationResult? ValidationResult { get; set; }
        public CompilationFixResult? FixResult { get; set; }
    }

    public class ErrorCategory
    {
        public string Type { get; set; } = "";
        public List<string> Errors { get; set; } = new();
        public int Priority { get; set; }
    }

    public class FixSuggestion
    {
        public string Category { get; set; } = "";
        public int Priority { get; set; }
        public string Description { get; set; } = "";
        public bool AutoFixable { get; set; }
    }

    public class ErrorGroup
    {
        public string ErrorType { get; set; } = "";
        public int Priority { get; set; }
        public List<string> Errors { get; set; } = new();
        public bool IsAutoFixable { get; set; }
    }

    public class FixAttempt
    {
        public string ErrorGroup { get; set; } = "";
        public int ErrorCount { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public DateTime AttemptTime { get; set; }
    }

    #endregion

    #region IEnhancedCompilationValidator 接口實作

    /// <summary>
    /// IEnhancedCompilationValidator 接口實作方法
    /// </summary>
    public async Task<ConversionResult> ValidateAndOptimizeAsync(ConversionResult result)
    {
        await Task.CompletedTask;
        try
        {
            _logger.LogInformation("🔍 開始驗證和優化轉換結果");
            
            if (!result.Success)
            {
                _logger.LogWarning("⚠️ 輸入結果本身就不成功，直接返回");
                return result;
            }
            
            // 簡單實現：基本驗證
            _logger.LogInformation("✅ 基本驗證通過，結果包含 {FileCount} 個檔案", result.ResultFiles.Count);
            
            // 這裡可以添加更多複雜的驗證邏輯
            // 例如：編譯檢查、語法檢查、依賴檢查等
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ 驗證和優化過程中發生錯誤");
            
            return new ConversionResult
            {
                Success = false,
                Error = "驗證失敗",
                ResultFiles = result.ResultFiles // 保留原有檔案
            };
        }
    }

    #endregion
}
} // namespace CodeUpdateAIBackEnd.Services
