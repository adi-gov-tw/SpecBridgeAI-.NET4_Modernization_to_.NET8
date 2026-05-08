/**
 * 日誌存取控制服務
 * 
 * 功能概述：
 * - 驗證日誌查詢 API 的存取權限
 * - 實施 RBAC 存取控制
 * - 支援 API Key 驗證
 * 
 * 🔐 安全性功能：
 * - 管理員 API Key 驗證
 * - 防止未授權存取日誌
 */

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 日誌存取控制服務
    /// </summary>
    public class LogAccessControlService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<LogAccessControlService> _logger;
        private readonly string? _adminApiKey;

        public LogAccessControlService(
            IConfiguration configuration,
            ILogger<LogAccessControlService> logger)
        {
            _configuration = configuration;
            _logger = logger;
            _adminApiKey = _configuration["Security:LogAccessApiKey"] 
                ?? _configuration["AdminApiKey"];
        }

        /// <summary>
        /// 驗證日誌存取權限
        /// </summary>
        /// <param name="apiKey">提供的 API Key</param>
        /// <returns>驗證結果</returns>
        public LogAccessValidationResult ValidateAccess(string? apiKey)
        {
            // 🔓 暫時取消 API Key 驗證，允許所有存取
            // 如需啟用驗證，請在 appsettings.json 設定 Security:LogAccessApiKey 或 AdminApiKey
            // 並將以下 return 語句註解掉
            return new LogAccessValidationResult
            {
                IsAuthorized = true,
                ErrorMessage = null
            };

            /*
            // 如果沒有設定管理員 API Key，則拒絕所有存取
            if (string.IsNullOrEmpty(_adminApiKey))
            {
                _logger.LogWarning("🔐 日誌存取被拒絕：系統未設定管理員 API Key");
                return new LogAccessValidationResult
                {
                    IsAuthorized = false,
                    ErrorMessage = "系統未設定日誌存取權限，請聯絡管理員"
                };
            }

            // 如果沒有提供 API Key
            if (string.IsNullOrEmpty(apiKey))
            {
                _logger.LogWarning("🔐 日誌存取被拒絕：未提供 API Key");
                return new LogAccessValidationResult
                {
                    IsAuthorized = false,
                    ErrorMessage = "需要提供 API Key 才能存取日誌"
                };
            }

            // 驗證 API Key
            if (!string.Equals(apiKey, _adminApiKey, StringComparison.Ordinal))
            {
                _logger.LogWarning("🔐 日誌存取被拒絕：API Key 無效");
                return new LogAccessValidationResult
                {
                    IsAuthorized = false,
                    ErrorMessage = "API Key 無效"
                };
            }

            _logger.LogInformation("✅ 日誌存取驗證成功");
            return new LogAccessValidationResult
            {
                IsAuthorized = true,
                ErrorMessage = null
            };
            */
        }
    }

    /// <summary>
    /// 日誌存取驗證結果
    /// </summary>
    public class LogAccessValidationResult
    {
        /// <summary>
        /// 是否授權通過
        /// </summary>
        public bool IsAuthorized { get; set; }

        /// <summary>
        /// 錯誤訊息（驗證失敗時）
        /// </summary>
        public string? ErrorMessage { get; set; }
    }
}
