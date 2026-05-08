using Serilog.Core;
using Serilog.Events;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 Serilog 敏感資訊遮罩 Enricher
    /// 
    /// 安全功能：
    /// - 自動遮罩日誌中的敏感資訊
    /// - 包括：API Key、密碼、Token、LLM 提示詞、系統規格等
    /// - 在日誌寫入前進行過濾，確保敏感資訊不會洩漏到日誌檔案
    /// </summary>
    public class SensitiveDataMaskingEnricher : ILogEventEnricher
    {
        /// <summary>
        /// 需要遮罩的敏感屬性名稱
        /// </summary>
        private static readonly HashSet<string> SensitivePropertyNames = new(StringComparer.OrdinalIgnoreCase)
        {
            // API 相關
            "ApiKey", "api_key", "api-key", "Authorization", "Bearer", "Token",
            "Password", "Secret", "Credential", "PrivateKey",
            
            // LLM 相關
            "Prompt", "SystemPrompt", "SystemMessage", "Instruction",
            "RequestBody", "JsonContent", "Content",
            
            // 請求/回應
            "Request", "Response", "Body", "Headers"
        };

        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
        {
            // 遍歷所有屬性並遮罩敏感資訊
            var propertiesToUpdate = new List<(string Name, LogEventPropertyValue Value)>();

            foreach (var property in logEvent.Properties)
            {
                if (ShouldMask(property.Key))
                {
                    var maskedValue = MaskPropertyValue(property.Value);
                    propertiesToUpdate.Add((property.Key, maskedValue));
                }
                else if (property.Value is ScalarValue scalarValue && scalarValue.Value is string strValue)
                {
                    // 檢查字串內容是否包含敏感資訊
                    if (SensitiveDataMaskingService.ContainsLlmSensitiveInfo(strValue) ||
                        ContainsSensitivePatterns(strValue))
                    {
                        var maskedStr = SensitiveDataMaskingService.MaskAllSensitiveInfo(strValue);
                        propertiesToUpdate.Add((property.Key, new ScalarValue(maskedStr)));
                    }
                }
            }

            // 更新屬性
            foreach (var (name, value) in propertiesToUpdate)
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty(name, value));
            }

            // 遮罩訊息模板中的敏感資訊
            // 注意：Serilog 的 MessageTemplate 是不可變的，所以我們只能處理屬性
        }

        private static bool ShouldMask(string propertyName)
        {
            return SensitivePropertyNames.Contains(propertyName) ||
                   propertyName.Contains("Key", StringComparison.OrdinalIgnoreCase) ||
                   propertyName.Contains("Secret", StringComparison.OrdinalIgnoreCase) ||
                   propertyName.Contains("Password", StringComparison.OrdinalIgnoreCase) ||
                   propertyName.Contains("Token", StringComparison.OrdinalIgnoreCase) ||
                   propertyName.Contains("Prompt", StringComparison.OrdinalIgnoreCase) ||
                   propertyName.Contains("Instruction", StringComparison.OrdinalIgnoreCase);
        }

        private static LogEventPropertyValue MaskPropertyValue(LogEventPropertyValue value)
        {
            if (value is ScalarValue scalarValue)
            {
                if (scalarValue.Value is string strValue)
                {
                    // 對於敏感屬性，完全遮罩或使用通用遮罩
                    var masked = SensitiveDataMaskingService.MaskAllSensitiveInfo(strValue);
                    // 如果內容太長，進一步截斷
                    if (masked.Length > 100)
                    {
                        masked = masked.Substring(0, 50) + "...[CONTENT_TRUNCATED]..." + masked.Substring(masked.Length - 20);
                    }
                    return new ScalarValue(masked);
                }
                return new ScalarValue("[SENSITIVE_DATA_MASKED]");
            }
            
            if (value is SequenceValue sequenceValue)
            {
                var maskedElements = sequenceValue.Elements
                    .Select(MaskPropertyValue)
                    .ToArray();
                return new SequenceValue(maskedElements);
            }
            
            if (value is StructureValue structureValue)
            {
                var maskedProperties = structureValue.Properties
                    .Select(p => new LogEventProperty(p.Name, 
                        ShouldMask(p.Name) ? MaskPropertyValue(p.Value) : p.Value))
                    .ToArray();
                return new StructureValue(maskedProperties);
            }
            
            if (value is DictionaryValue dictionaryValue)
            {
                var maskedElements = dictionaryValue.Elements
                    .Select(kvp => new KeyValuePair<ScalarValue, LogEventPropertyValue>(
                        kvp.Key,
                        ShouldMask(kvp.Key.Value?.ToString() ?? "") ? MaskPropertyValue(kvp.Value) : kvp.Value))
                    .ToArray();
                return new DictionaryValue(maskedElements);
            }

            return new ScalarValue("[MASKED]");
        }

        private static bool ContainsSensitivePatterns(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;

            var lowerValue = value.ToLowerInvariant();
            
            // 🔐 檢查是否包含 URL 帶有 IP 地址（需要遮罩）
            if (ContainsIpAddressUrl(value))
                return true;
            
            // 檢查是否包含 API Key 模式
            if (lowerValue.Contains("api") && lowerValue.Contains("key"))
                return true;
            
            // 檢查是否包含 Bearer Token
            if (lowerValue.Contains("bearer"))
                return true;
            
            // 檢查是否包含系統提示詞
            if (lowerValue.Contains("system") && (lowerValue.Contains("prompt") || lowerValue.Contains("message")))
                return true;
            
            // 檢查是否包含角色指令（常見的 LLM prompt 開頭）
            if (lowerValue.Contains("you are a") || lowerValue.Contains("you are an") ||
                lowerValue.Contains("作為一個") || lowerValue.Contains("你是一個") ||
                lowerValue.Contains("as a ") || lowerValue.Contains("as an "))
                return true;
            
            // 檢查是否包含 messages 結構（OpenAI API 格式）
            if (lowerValue.Contains("\"messages\"") && lowerValue.Contains("\"role\""))
                return true;

            return false;
        }
        
        /// <summary>
        /// 🔐 檢查字串是否包含帶有 IP 地址的 URL
        /// </summary>
        private static bool ContainsIpAddressUrl(string value)
        {
            // 檢查是否包含 http:// 或 https:// 後跟 IP 地址模式
            if (value.Contains("http://") || value.Contains("https://"))
            {
                // 檢查是否包含 IP 地址模式 (不包括 localhost/127.0.0.1)
                var ipPattern = new System.Text.RegularExpressions.Regex(
                    @"https?://(?!localhost|127\.0\.0\.1)(\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})");
                return ipPattern.IsMatch(value);
            }
            return false;
        }
    }
}
