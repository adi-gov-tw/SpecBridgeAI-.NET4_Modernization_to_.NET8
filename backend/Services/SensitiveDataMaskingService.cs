using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 🔐 敏感資訊遮罩服務
    /// 
    /// 安全功能：
    /// - 遮罩 API Key、密碼等敏感資訊
    /// - 遮罩 LLM 提示詞內容（滲透測試修復）
    /// - 遮罩內部檔案路徑（滲透測試修復）
    /// - 用於日誌輸出和 API 回應
    /// - 防止敏感資訊洩露
    /// </summary>
    public static class SensitiveDataMaskingService
    {
        // 🔐 敏感欄位名稱模式（不區分大小寫）
        private static readonly string[] SensitiveFieldPatterns = new[]
        {
            "apikey",
            "api_key",
            "api-key",
            "password",
            "passwd",
            "pwd",
            "secret",
            "token",
            "bearer",
            "authorization",
            "auth",
            "credential",
            "private",
            "key",
            "connectionstring",
            "connection_string"
        };

        // 🔐 滲透測試修復：需要遮罩的 LLM 相關敏感關鍵字
        private static readonly string[] LlmSensitiveKeywords = new[]
        {
            "你是一位",           // Prompt 開頭
            "你的任務是",         // Prompt 指令
            "請嚴格遵循",         // Prompt 規則
            "JSON 格式",          // Prompt 輸出格式
            "SystemFunctions",    // 內部結構
            "ArchitecturalRole",  // 內部結構
            "ClassSummary",       // 內部結構
            "QualityAnalysis",    // 內部結構
            "PageFunctions",      // 內部結構
            "完整請求 JSON",       // 請求內容
            "請求參數",            // 請求內容
            "Prompt 長度"          // Prompt 資訊
        };

        // 🔐 滲透測試修復：內部路徑模式
        private static readonly Regex InternalPathPattern = new(
            @"(?i)(c:\\|/app/|/home/|/var/|/usr/|\\Users\\|\\data\\|\\manifests\\|\\Prompts\\)[^\s\""'\]]*",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // 🔐 滲透測試修復：LLM Prompt 內容模式
        private static readonly Regex PromptContentPattern = new(
            @"(?i)(""content""\s*:\s*"")([^""]{100,})("")",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // 🔐 正則表達式模式用於識別敏感資訊
        private static readonly Regex ApiKeyPattern = new(
            @"(?i)(api[_-]?key|authorization|bearer|token|secret|password)\s*[:=]\s*[""']?([a-zA-Z0-9\-_\.]+)[""']?",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex BearerTokenPattern = new(
            @"(?i)bearer\s+([a-zA-Z0-9\-_\.]+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// 遮罩 API Key（保留前 4 個和後 4 個字元）
        /// </summary>
        public static string MaskApiKey(string? apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                return string.Empty;

            if (apiKey.Length <= 8)
                return new string('*', apiKey.Length);

            return $"{apiKey[..4]}{"*".PadRight(apiKey.Length - 8, '*')}{apiKey[^4..]}";
        }

        /// <summary>
        /// 完全遮罩敏感值
        /// </summary>
        public static string MaskCompletely(string? value, int visibleLength = 0)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            if (visibleLength <= 0)
                return new string('*', Math.Min(value.Length, 8));

            if (value.Length <= visibleLength * 2)
                return new string('*', value.Length);

            return $"{value[..visibleLength]}...{value[^visibleLength..]}";
        }

        /// <summary>
        /// 遮罩 URL 中的敏感參數
        /// </summary>
        public static string MaskUrlSensitiveParams(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            try
            {
                var uri = new Uri(url);
                if (string.IsNullOrEmpty(uri.Query))
                    return url;

                var query = uri.Query.TrimStart('?');
                var parameters = query.Split('&');
                var maskedParams = new List<string>();

                foreach (var param in parameters)
                {
                    var parts = param.Split('=', 2);
                    if (parts.Length == 2)
                    {
                        var key = parts[0].ToLowerInvariant();
                        if (SensitiveFieldPatterns.Any(p => key.Contains(p)))
                        {
                            maskedParams.Add($"{parts[0]}=****");
                        }
                        else
                        {
                            maskedParams.Add(param);
                        }
                    }
                    else
                    {
                        maskedParams.Add(param);
                    }
                }

                return $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}?{string.Join("&", maskedParams)}";
            }
            catch
            {
                return "***invalid-url***";
            }
        }

        /// <summary>
        /// 遮罩日誌訊息中的敏感資訊
        /// </summary>
        public static string MaskLogMessage(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return string.Empty;

            var result = message;

            // 遮罩 API Key 模式
            result = ApiKeyPattern.Replace(result, m =>
            {
                var prefix = m.Groups[1].Value;
                var value = m.Groups[2].Value;
                return $"{prefix}={MaskApiKey(value)}";
            });

            // 遮罩 Bearer Token
            result = BearerTokenPattern.Replace(result, m =>
            {
                var token = m.Groups[1].Value;
                return $"Bearer {MaskApiKey(token)}";
            });

            return result;
        }

        /// <summary>
        /// 遮罩 JSON 字串中的敏感欄位
        /// </summary>
        public static string MaskJsonSensitiveFields(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return string.Empty;

            var result = json;

            // 使用正則表達式遮罩 JSON 中的敏感欄位
            foreach (var pattern in SensitiveFieldPatterns)
            {
                var regex = new Regex(
                    $@"(""{pattern}""\s*:\s*""?)([^""]+)(""?)",
                    RegexOptions.IgnoreCase);

                result = regex.Replace(result, m =>
                {
                    var prefix = m.Groups[1].Value;
                    var value = m.Groups[2].Value;
                    var suffix = m.Groups[3].Value;
                    return $"{prefix}{MaskApiKey(value)}{suffix}";
                });
            }

            return result;
        }

        /// <summary>
        /// 遮罩字典中的敏感欄位
        /// </summary>
        public static Dictionary<string, object?> MaskDictionarySensitiveFields(Dictionary<string, object?> data)
        {
            var result = new Dictionary<string, object?>(data.Count);

            foreach (var kvp in data)
            {
                var key = kvp.Key.ToLowerInvariant();
                if (SensitiveFieldPatterns.Any(p => key.Contains(p)))
                {
                    result[kvp.Key] = kvp.Value is string strValue 
                        ? MaskApiKey(strValue) 
                        : "***";
                }
                else if (kvp.Value is Dictionary<string, object?> nestedDict)
                {
                    result[kvp.Key] = MaskDictionarySensitiveFields(nestedDict);
                }
                else
                {
                    result[kvp.Key] = kvp.Value;
                }
            }

            return result;
        }

        /// <summary>
        /// 遮罩 HTTP Header 中的敏感資訊
        /// </summary>
        public static Dictionary<string, string> MaskHeaders(IDictionary<string, string> headers)
        {
            var result = new Dictionary<string, string>();

            foreach (var header in headers)
            {
                var key = header.Key.ToLowerInvariant();
                if (key.Contains("authorization") || 
                    key.Contains("api-key") || 
                    key.Contains("x-api-key") ||
                    key.Contains("token"))
                {
                    result[header.Key] = MaskApiKey(header.Value);
                }
                else
                {
                    result[header.Key] = header.Value;
                }
            }

            return result;
        }

        /// <summary>
        /// 檢查字串是否可能是敏感資訊
        /// </summary>
        public static bool IsPotentiallySensitive(string fieldName)
        {
            if (string.IsNullOrWhiteSpace(fieldName))
                return false;

            var lowerFieldName = fieldName.ToLowerInvariant();
            return SensitiveFieldPatterns.Any(p => lowerFieldName.Contains(p));
        }

        /// <summary>
        /// 🔐 遮罩 URL（隱藏敏感部分）
        /// </summary>
        public static string MaskUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            try
            {
                var uri = new Uri(url);
                // 遮罩主機名稱的部分內容，保留協議和基本結構
                var host = uri.Host;
                var maskedHost = host.Length > 6 
                    ? $"{host[..3]}***{host[^3..]}" 
                    : "***";
                
                // 如果有敏感參數，也進行遮罩
                var maskedUrl = $"{uri.Scheme}://{maskedHost}{uri.AbsolutePath}";
                
                if (!string.IsNullOrEmpty(uri.Query))
                {
                    maskedUrl = MaskUrlSensitiveParams(url);
                    // 再次遮罩主機名稱
                    var tempUri = new Uri(maskedUrl);
                    maskedUrl = $"{tempUri.Scheme}://{maskedHost}{tempUri.AbsolutePath}";
                    if (!string.IsNullOrEmpty(tempUri.Query))
                    {
                        maskedUrl += tempUri.Query;
                    }
                }
                
                return maskedUrl;
            }
            catch
            {
                // 如果 URL 格式無效，返回部分遮罩的版本
                if (url.Length > 10)
                    return $"{url[..5]}***{url[^3..]}";
                return "***invalid-url***";
            }
        }

        /// <summary>
        /// 🔐 檢查文字是否包含 LLM 相關敏感資訊
        /// </summary>
        public static bool ContainsLlmSensitiveInfo(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            return LlmSensitiveKeywords.Any(keyword => 
                text.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 🔐 遮罩所有敏感資訊（包含 API Key、URL、LLM Prompt、內部路徑等）
        /// </summary>
        public static string MaskAllSensitiveInfo(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var result = text;

            // 1. 遮罩 API Key 模式
            result = ApiKeyPattern.Replace(result, m =>
            {
                var prefix = m.Groups[1].Value;
                var value = m.Groups[2].Value;
                return $"{prefix}={MaskApiKey(value)}";
            });

            // 2. 遮罩 Bearer Token
            result = BearerTokenPattern.Replace(result, m =>
            {
                var token = m.Groups[1].Value;
                return $"Bearer {MaskApiKey(token)}";
            });

            // 3. 遮罩內部檔案路徑
            result = InternalPathPattern.Replace(result, "[INTERNAL_PATH]");

            // 4. 遮罩 LLM Prompt 內容（長字串內容）
            result = PromptContentPattern.Replace(result, m =>
            {
                var prefix = m.Groups[1].Value;
                var content = m.Groups[2].Value;
                var suffix = m.Groups[3].Value;
                
                // 只保留前 50 個字元作為預覽
                var preview = content.Length > 50 
                    ? $"{content[..50]}...[CONTENT_MASKED]" 
                    : content;
                return $"{prefix}{preview}{suffix}";
            });

            // 5. 遮罩 LLM 敏感關鍵字相關內容
            foreach (var keyword in LlmSensitiveKeywords)
            {
                if (result.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    // 找到關鍵字後，遮罩該行或該區塊
                    var lines = result.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Contains(keyword, StringComparison.OrdinalIgnoreCase))
                        {
                            // 保留關鍵字但遮罩具體內容
                            var keywordIndex = lines[i].IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                            if (keywordIndex >= 0 && lines[i].Length > keywordIndex + keyword.Length + 20)
                            {
                                lines[i] = lines[i][..(keywordIndex + keyword.Length + 10)] + "[MASKED]";
                            }
                        }
                    }
                    result = string.Join('\n', lines);
                }
            }

            return result;
        }
    }
}
