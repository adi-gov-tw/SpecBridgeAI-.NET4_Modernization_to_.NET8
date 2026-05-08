using System.Text.RegularExpressions;
using System.Web;

namespace CodeUpdateAIBackEnd.Utils
{
    /// <summary>
    /// 🔐 XSS 過濾器 - 防止跨站腳本攻擊
    /// 
    /// 滲透測試修正：
    /// - 對用戶輸入進行 HTML 編碼
    /// - 移除潛在的惡意腳本標籤
    /// - 驗證和清理 URL 輸入
    /// </summary>
    public static class XssSanitizer
    {
        /// <summary>
        /// 對字串進行 HTML 編碼，防止 XSS 攻擊
        /// </summary>
        public static string? HtmlEncode(string? input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            
            return HttpUtility.HtmlEncode(input);
        }
        
        /// <summary>
        /// 對 URL 進行安全處理
        /// - 驗證 URL 格式
        /// - 移除 javascript: 等危險協議
        /// - HTML 編碼特殊字符
        /// </summary>
        public static string? SanitizeUrl(string? url)
        {
            if (string.IsNullOrEmpty(url))
                return url;
            
            // 移除空白
            url = url.Trim();
            
            // 🔐 檢查危險的 URL 協議
            var dangerousProtocols = new[] { "javascript:", "vbscript:", "data:", "file:" };
            var lowerUrl = url.ToLowerInvariant();
            
            foreach (var protocol in dangerousProtocols)
            {
                if (lowerUrl.StartsWith(protocol))
                {
                    return null; // 拒絕危險 URL
                }
            }
            
            // 🔐 移除潛在的 XSS 攻擊向量
            url = RemoveXssPatterns(url);
            
            // 🔐 對特殊字符進行編碼（但保留 URL 有效字符）
            url = SanitizeForJson(url);
            
            return url;
        }
        
        /// <summary>
        /// 移除常見的 XSS 攻擊模式
        /// </summary>
        public static string RemoveXssPatterns(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            
            // 移除 <script> 標籤
            input = Regex.Replace(input, @"<script[^>]*>.*?</script>", "", 
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            
            // 移除事件處理器 (onclick, onerror, etc.)
            input = Regex.Replace(input, @"\s*on\w+\s*=\s*(['""])[^'""]*\1", "", 
                RegexOptions.IgnoreCase);
            
            // 移除 <iframe> 標籤
            input = Regex.Replace(input, @"<iframe[^>]*>.*?</iframe>", "", 
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            
            // 移除 <object> 和 <embed> 標籤
            input = Regex.Replace(input, @"<(object|embed)[^>]*>.*?</(object|embed)>", "", 
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            
            // 移除獨立的 < 和 > 符號（但保留 URL 編碼的）
            // 這會將 < 轉換為 &lt;，> 轉換為 &gt;
            input = input.Replace("<", "&lt;").Replace(">", "&gt;");
            
            return input;
        }
        
        /// <summary>
        /// 對 JSON 回應中的字串進行安全處理
        /// 用於 API 回應，防止反射型 XSS
        /// </summary>
        public static string? SanitizeForJson(string? input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            
            // 🔐 移除或編碼可能導致 JSON 解析問題的字符
            // 這些字符在 JSON 中可能被用於 XSS 攻擊
            
            // 替換單引號和雙引號為 HTML 實體
            input = input.Replace("\"", "&quot;");
            input = input.Replace("'", "&#39;");
            
            // 替換反斜線
            input = input.Replace("\\", "&#92;");
            
            return input;
        }
        
        /// <summary>
        /// 完整的輸入消毒（用於一般文字輸入）
        /// </summary>
        public static string? Sanitize(string? input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            
            // 先移除 XSS 模式
            input = RemoveXssPatterns(input);
            
            // 再進行 HTML 編碼
            input = HttpUtility.HtmlEncode(input);
            
            return input;
        }
        
        /// <summary>
        /// 驗證 URL 是否安全
        /// </summary>
        public static bool IsUrlSafe(string? url)
        {
            if (string.IsNullOrEmpty(url))
                return true; // 空值是安全的
            
            // 檢查危險協議
            var lowerUrl = url.ToLowerInvariant().Trim();
            var dangerousProtocols = new[] { "javascript:", "vbscript:", "data:", "file:" };
            
            foreach (var protocol in dangerousProtocols)
            {
                if (lowerUrl.StartsWith(protocol))
                    return false;
            }
            
            // 檢查是否包含 script 標籤
            if (Regex.IsMatch(url, @"<script", RegexOptions.IgnoreCase))
                return false;
            
            // 檢查是否包含事件處理器
            if (Regex.IsMatch(url, @"\s*on\w+\s*=", RegexOptions.IgnoreCase))
                return false;
            
            return true;
        }
    }
}
