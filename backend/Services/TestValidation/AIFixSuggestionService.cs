/**
 * AI 修復建議服務
 * 
 * 功能概述：
 * - 為編譯錯誤生成 AI 修復建議
 * - 提供詳細的修復步驟和範例程式碼
 * - 支援批量修復建議生成
 * - 整合 OpenAI/GPT-OSS API
 */

using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using CodeUpdateAI.Models;
using CodeUpdateAI.Interfaces.Service;

namespace CodeUpdateAI.Services.TestValidation
{
    public class AIFixSuggestionService : IAIFixSuggestionService
    {
        private readonly ILogger<AIFixSuggestionService> _logger;
        private readonly ConcurrentDictionary<string, AIFixSuggestion> _commonFixCache;

        // TODO: 整合 AI 服務 - 目前使用預定義模板
        public AIFixSuggestionService(ILogger<AIFixSuggestionService> logger)
        {
            _logger = logger;
            _commonFixCache = new ConcurrentDictionary<string, AIFixSuggestion>(InitializeCommonFixes());
        }

        /// <summary>
        /// 為編譯錯誤生成修復建議
        /// </summary>
        /// <param name="error">編譯錯誤</param>
        /// <returns>AI 修復建議</returns>
        public Task<AIFixSuggestion> GenerateFixSuggestionAsync(CompilationError error)
        {
            _logger.LogInformation("生成修復建議: {ErrorCode} - {Message}", error.ErrorCode, error.Message);

            try
            {
                // 1. 檢查快取中是否有常見修復
                var cacheKey = GenerateCacheKey(error);
                if (_commonFixCache.TryGetValue(cacheKey, out var cachedSuggestion))
                {
                    _logger.LogDebug("使用快取的修復建議: {CacheKey}", cacheKey);
                    return Task.FromResult(cachedSuggestion);
                }

                // 2. 使用預定義的修復建議（簡化版）
                // TODO: 整合真實 AI 服務
                var suggestion = CreateFallbackSuggestion(error);
                
                // 3. 快取常見的修復建議
                if (IsCommonError(error))
                {
                    _commonFixCache.TryAdd(cacheKey, suggestion);
                }

                return Task.FromResult(suggestion);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "生成修復建議失敗: {ErrorCode}", error.ErrorCode);
                return Task.FromResult(CreateFallbackSuggestion(error));
            }
        }

        /// <summary>
        /// 為 API 兼容性問題生成修復建議
        /// </summary>
        /// <param name="issue">API 兼容性問題</param>
        /// <returns>AI 修復建議</returns>
        public Task<AIFixSuggestion> GenerateApiFixSuggestionAsync(ApiCompatibilityIssue issue)
        {
            _logger.LogInformation("生成 API 修復建議: {ApiName}", issue.ApiName);

            // TODO: 整合真實 AI 服務
            // 暫時使用後備建議
            return Task.FromResult(CreateApiFallbackSuggestion(issue));
        }

        /// <summary>
        /// 批量生成修復建議
        /// </summary>
        /// <param name="errors">錯誤列表</param>
        /// <returns>修復建議列表</returns>
        public async Task<List<AIFixSuggestion>> GenerateBatchFixSuggestionsAsync(List<CompilationError> errors)
        {
            _logger.LogInformation("批量生成修復建議: {ErrorCount} 個錯誤", errors.Count);

            var tasks = errors.Select(async error =>
            {
                try
                {
                    return await GenerateFixSuggestionAsync(error);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "批量生成修復建議失敗: {ErrorCode}", error.ErrorCode);
                    return CreateFallbackSuggestion(error);
                }
            });

            var results = await Task.WhenAll(tasks);
            return results.ToList();
        }

        // TODO: 以下方法在整合 AI 服務後啟用
        // 暫時註解掉，使用預定義的修復建議

        /// <summary>
        /// 創建後備修復建議
        /// </summary>
        private AIFixSuggestion CreateFallbackSuggestion(CompilationError error)
        {
            var commonFixes = GetCommonFixesForError(error.ErrorCode);
            
            return new AIFixSuggestion
            {
                Explanation = commonFixes.Explanation,
                Steps = commonFixes.Steps,
                FixedCode = error.CodeSnippet,
                OriginalCode = error.CodeSnippet,
                Difficulty = "中等",
                EstimatedTimeMinutes = 20,
                Confidence = "低",
                RelatedDocumentation = new List<string>
                {
                    "https://docs.microsoft.com/en-us/dotnet/core/porting/",
                    "https://docs.microsoft.com/en-us/dotnet/core/compatibility/"
                }
            };
        }

        /// <summary>
        /// 創建 API 後備修復建議
        /// </summary>
        private AIFixSuggestion CreateApiFallbackSuggestion(ApiCompatibilityIssue issue)
        {
            return new AIFixSuggestion
            {
                Explanation = $"API {issue.ApiName} 在 .NET Core/.NET 8 中不可用",
                Steps = new List<string>
                {
                    $"使用 {issue.Alternative} 替代 {issue.ApiName}",
                    "更新命名空間引用",
                    "檢查功能兼容性"
                },
                FixedCode = $"// 替代方案: {issue.Alternative}",
                Difficulty = "中等",
                EstimatedTimeMinutes = 15,
                Confidence = "中",
                RelatedDocumentation = new List<string>
                {
                    "https://docs.microsoft.com/en-us/dotnet/core/porting/"
                }
            };
        }

        /// <summary>
        /// 初始化常見修復快取
        /// </summary>
        private Dictionary<string, AIFixSuggestion> InitializeCommonFixes()
        {
            return new Dictionary<string, AIFixSuggestion>
            {
                ["CS0246_HttpContext.Current"] = new AIFixSuggestion
                {
                    Explanation = ".NET Core 不支援 HttpContext.Current",
                    Steps = new List<string>
                    {
                        "在建構函數中注入 IHttpContextAccessor",
                        "在 Program.cs 中註冊服務",
                        "使用 _httpContextAccessor.HttpContext 替代"
                    },
                    FixedCode = @"private readonly IHttpContextAccessor _httpContextAccessor;
public HomeController(IHttpContextAccessor httpContextAccessor)
{
    _httpContextAccessor = httpContextAccessor;
}

public ActionResult Index()
{
    var context = _httpContextAccessor.HttpContext;
    return View();
}",
                    Difficulty = "中等",
                    EstimatedTimeMinutes = 10,
                    Confidence = "高",
                    RelatedDocumentation = new List<string>
                    {
                        "https://docs.microsoft.com/en-us/aspnet/core/fundamentals/http-context"
                    }
                },

                ["CS0246_System.Web"] = new AIFixSuggestion
                {
                    Explanation = "System.Web 命名空間在 .NET Core 中不可用",
                    Steps = new List<string>
                    {
                        "移除 System.Web 的 using 語句",
                        "使用對應的 ASP.NET Core API",
                        "更新相關的程式碼"
                    },
                    FixedCode = "// 移除: using System.Web;",
                    Difficulty = "簡單",
                    EstimatedTimeMinutes = 5,
                    Confidence = "高",
                    RelatedDocumentation = new List<string>
                    {
                        "https://docs.microsoft.com/en-us/aspnet/core/migration/proper-to-2x/"
                    }
                }
            };
        }

        /// <summary>
        /// 生成快取鍵
        /// </summary>
        private string GenerateCacheKey(CompilationError error)
        {
            return $"{error.ErrorCode}_{error.Message.Split(' ')[0]}";
        }

        /// <summary>
        /// 判斷是否為常見錯誤
        /// </summary>
        private bool IsCommonError(CompilationError error)
        {
            var commonErrorCodes = new[] { "CS0246", "CS0234", "CS0103", "CS0108" };
            return commonErrorCodes.Contains(error.ErrorCode);
        }

        /// <summary>
        /// 獲取常見錯誤的修復建議
        /// </summary>
        private AIFixSuggestion GetCommonFixesForError(string errorCode)
        {
            return errorCode switch
            {
                "CS0246" => new AIFixSuggestion
                {
                    Explanation = "找不到類型或命名空間名稱",
                    Steps = new List<string>
                    {
                        "檢查 using 語句是否正確",
                        "確認 NuGet 套件已安裝",
                        "檢查專案引用"
                    }
                },
                "CS0234" => new AIFixSuggestion
                {
                    Explanation = "命名空間中不存在類型或命名空間名稱",
                    Steps = new List<string>
                    {
                        "檢查命名空間名稱是否正確",
                        "確認檔案是否包含在專案中",
                        "檢查目標框架是否支援"
                    }
                },
                "CS0103" => new AIFixSuggestion
                {
                    Explanation = "當前上下文中不存在該名稱",
                    Steps = new List<string>
                    {
                        "檢查變數名稱拼寫",
                        "確認變數作用域",
                        "檢查是否有重複宣告"
                    }
                },
                _ => new AIFixSuggestion
                {
                    Explanation = "編譯錯誤需要手動檢查",
                    Steps = new List<string> { "檢查錯誤訊息", "查看相關文檔", "手動修復" }
                }
            };
        }
    }
}
