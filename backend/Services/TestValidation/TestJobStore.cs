/**
 * 測試作業存儲服務
 * 
 * 功能概述：
 * - 作為 Singleton 服務管理所有測試作業的內存存儲
 * - 提供線程安全的作業增刪改查操作
 * - 解決 Scoped 服務無法跨請求共享數據的問題
 */

using System.Collections.Concurrent;
using CodeUpdateAI.Models;

namespace CodeUpdateAI.Services.TestValidation
{
    public interface ITestJobStore
    {
        void AddOrUpdate(string jobId, TestValidationJob job);
        TestValidationJob? Get(string jobId);
        bool TryGet(string jobId, out TestValidationJob? job);
        bool Remove(string jobId);
        IEnumerable<TestValidationJob> GetAll();
        void Clear();
        int Count { get; }
    }

    /// <summary>
    /// Singleton service that stores test jobs in memory across requests
    /// </summary>
    public class TestJobStore : ITestJobStore
    {
        private readonly ConcurrentDictionary<string, TestValidationJob> _testJobs;
        private readonly ILogger<TestJobStore> _logger;

        public TestJobStore(ILogger<TestJobStore> logger)
        {
            _logger = logger;
            _testJobs = new ConcurrentDictionary<string, TestValidationJob>();
        }

        /// <summary>
        /// 添加或更新測試作業
        /// </summary>
        public void AddOrUpdate(string jobId, TestValidationJob job)
        {
            _testJobs[jobId] = job;
            _logger.LogDebug("測試作業已存儲: {JobId}", jobId);
        }

        /// <summary>
        /// 獲取測試作業
        /// </summary>
        public TestValidationJob? Get(string jobId)
        {
            _testJobs.TryGetValue(jobId, out var job);
            return job;
        }

        /// <summary>
        /// 嘗試獲取測試作業
        /// </summary>
        public bool TryGet(string jobId, out TestValidationJob? job)
        {
            return _testJobs.TryGetValue(jobId, out job);
        }

        /// <summary>
        /// 刪除測試作業
        /// </summary>
        public bool Remove(string jobId)
        {
            var removed = _testJobs.TryRemove(jobId, out _);
            if (removed)
            {
                _logger.LogDebug("測試作業已刪除: {JobId}", jobId);
            }
            return removed;
        }

        /// <summary>
        /// 獲取所有測試作業
        /// </summary>
        public IEnumerable<TestValidationJob> GetAll()
        {
            return _testJobs.Values.ToList();
        }

        /// <summary>
        /// 清除所有測試作業
        /// </summary>
        public void Clear()
        {
            var count = _testJobs.Count;
            _testJobs.Clear();
            _logger.LogInformation("已清除所有測試作業，共 {Count} 個", count);
        }

        /// <summary>
        /// 獲取當前測試作業數量
        /// </summary>
        public int Count => _testJobs.Count;
    }
}


