using System.Collections.Concurrent;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 管理轉換任務的取消令牌
    /// 
    /// 功能概述：
    /// - 為每個轉換任務創建和管理 CancellationTokenSource
    /// - 支援任務取消和資源清理
    /// - 線程安全的令牌管理
    /// 
    /// 使用場景：
    /// - 長時間運行的程式碼轉換任務
    /// - 用戶手動取消轉換
    /// - 系統超時自動取消
    /// </summary>
    public class CancellationTokenManager
    {
        private readonly ILogger<CancellationTokenManager> _logger;
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationTokens = new();

        public CancellationTokenManager(ILogger<CancellationTokenManager> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// 為指定的轉換任務創建取消令牌
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        /// <returns>取消令牌</returns>
        public CancellationToken CreateToken(string conversionId)
        {
            var cts = new CancellationTokenSource();
            
            if (_cancellationTokens.TryAdd(conversionId, cts))
            {
                _logger.LogInformation("✅ 為轉換任務創建取消令牌: {ConversionId}", conversionId);
                return cts.Token;
            }
            else
            {
                // 如果已存在，返回現有的令牌
                _logger.LogWarning("⚠️ 轉換任務已存在取消令牌: {ConversionId}", conversionId);
                cts.Dispose();
                return _cancellationTokens[conversionId].Token;
            }
        }

        /// <summary>
        /// 取消指定的轉換任務
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        /// <returns>是否成功取消</returns>
        public bool CancelConversion(string conversionId)
        {
            if (_cancellationTokens.TryRemove(conversionId, out var cts))
            {
                try
                {
                    if (!cts.IsCancellationRequested)
                    {
                        cts.Cancel();
                        _logger.LogInformation("🛑 已觸發取消令牌: {ConversionId}", conversionId);
                    }
                    cts.Dispose();
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "取消令牌時發生錯誤: {ConversionId}", conversionId);
                    cts.Dispose();
                    return false;
                }
            }
            
            _logger.LogWarning("⚠️ 找不到指定的取消令牌: {ConversionId}", conversionId);
            return false;
        }

        /// <summary>
        /// 清理指定轉換任務的取消令牌資源
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        public void CleanupToken(string conversionId)
        {
            if (_cancellationTokens.TryRemove(conversionId, out var cts))
            {
                try
                {
                    cts.Dispose();
                    _logger.LogInformation("🧹 已清理取消令牌: {ConversionId}", conversionId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "清理取消令牌時發生錯誤: {ConversionId}", conversionId);
                }
            }
        }

        /// <summary>
        /// 檢查指定的轉換任務是否已被取消
        /// </summary>
        /// <param name="conversionId">轉換任務 ID</param>
        /// <returns>是否已取消</returns>
        public bool IsCancelled(string conversionId)
        {
            if (_cancellationTokens.TryGetValue(conversionId, out var cts))
            {
                return cts.IsCancellationRequested;
            }
            return false;
        }

        /// <summary>
        /// 獲取當前活動的轉換任務數量
        /// </summary>
        public int GetActiveTaskCount()
        {
            return _cancellationTokens.Count;
        }

        /// <summary>
        /// 清理所有令牌（系統關閉時使用）
        /// </summary>
        public void CleanupAll()
        {
            _logger.LogInformation("🧹 開始清理所有取消令牌...");
            
            foreach (var kvp in _cancellationTokens)
            {
                try
                {
                    kvp.Value.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "清理令牌時發生錯誤: {ConversionId}", kvp.Key);
                }
            }
            
            _cancellationTokens.Clear();
            _logger.LogInformation("✅ 所有取消令牌已清理");
        }
    }
}

