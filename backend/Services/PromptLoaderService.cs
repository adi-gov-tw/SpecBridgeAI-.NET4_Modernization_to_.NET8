using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Prompt 檔案載入服務 - 集中管理所有 AI 對話的 prompt 模板
    /// </summary>
    public class PromptLoaderService
    {
        private readonly ILogger<PromptLoaderService> _logger;
        private readonly string _promptsBasePath;
        private readonly Dictionary<string, string> _promptCache = new();

        public PromptLoaderService(ILogger<PromptLoaderService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _promptsBasePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Prompts");
            
            if (!Directory.Exists(_promptsBasePath))
            {
                _logger.LogWarning($"Prompts 資料夾不存在: {_promptsBasePath}");
            }
        }

        /// <summary>
        /// 載入指定的 prompt 模板
        /// </summary>
        /// <param name="promptName">prompt 檔案名稱（不含副檔名）</param>
        /// <returns>prompt 內容</returns>
        public async Task<string> LoadPromptAsync(string promptName)
        {
            try
            {
                // 檢查快取
                if (_promptCache.ContainsKey(promptName))
                {
                    return _promptCache[promptName];
                }

                var promptPath = Path.Combine(_promptsBasePath, $"{promptName}.txt");
                
                if (!File.Exists(promptPath))
                {
                    _logger.LogError($"Prompt 檔案不存在: {promptPath}");
                    throw new FileNotFoundException($"找不到 prompt 檔案: {promptName}");
                }

                var content = await File.ReadAllTextAsync(promptPath, Encoding.UTF8);
                
                // 快取 prompt 內容
                _promptCache[promptName] = content;
                
                _logger.LogInformation($"✅ 成功載入 prompt: {promptName}");
                return content;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"載入 prompt 失敗: {promptName}");
                throw;
            }
        }

        /// <summary>
        /// 載入 prompt 並填入參數
        /// </summary>
        /// <param name="promptName">prompt 檔案名稱</param>
        /// <param name="parameters">要替換的參數</param>
        /// <returns>填入參數後的 prompt</returns>
        public async Task<string> LoadPromptAsync(string promptName, params object[] parameters)
        {
            var template = await LoadPromptAsync(promptName);
            
            try
            {
                return string.Format(template, parameters);
            }
            catch (FormatException ex)
            {
                _logger.LogError(ex, $"格式化 prompt 失敗: {promptName}, 參數數量: {parameters.Length}");
                throw new ArgumentException($"Prompt 格式化失敗，請檢查參數數量和格式: {promptName}", ex);
            }
        }

        /// <summary>
        /// 清除 prompt 快取
        /// </summary>
        public void ClearCache()
        {
            _promptCache.Clear();
            _logger.LogInformation("✅ Prompt 快取已清除");
        }

        /// <summary>
        /// 重新載入指定的 prompt（跳過快取）
        /// </summary>
        public async Task<string> ReloadPromptAsync(string promptName)
        {
            // 移除快取
            _promptCache.Remove(promptName);
            
            // 重新載入
            return await LoadPromptAsync(promptName);
        }

        /// <summary>
        /// 列出所有可用的 prompt 檔案
        /// </summary>
        public List<string> ListAvailablePrompts()
        {
            try
            {
                if (!Directory.Exists(_promptsBasePath))
                {
                    return new List<string>();
                }

                return Directory.GetFiles(_promptsBasePath, "*.txt")
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(name => !string.IsNullOrEmpty(name))
                    .ToList()!;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "列出 prompt 檔案失敗");
                return new List<string>();
            }
        }
    }
}
