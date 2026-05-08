using System.Text;
using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Utils
{
    public static class JsonCleanUpService
    {
        public static string ExtractAndCleanJson(string rawResponse)
        {
            if (string.IsNullOrWhiteSpace(rawResponse)) return string.Empty;

            rawResponse = rawResponse.Trim();

            // 移除 Markdown 代碼塊標記
            rawResponse = Regex.Replace(rawResponse, @"^```json\s*", "", RegexOptions.Multiline);
            rawResponse = Regex.Replace(rawResponse, @"^```\s*", "", RegexOptions.Multiline);
            rawResponse = Regex.Replace(rawResponse, @"```\s*$", "", RegexOptions.Multiline);
            
            // 移除可能的前導文字說明
            var jsonStartPatterns = new[] {
                @"(?i)here\s+is\s+the\s+json",
                @"(?i)here's\s+the\s+analysis",
                @"(?i)analysis\s+result",
                @"(?i)json\s+output",
                @"(?i)based\s+on",
                @"(?i)the\s+following"
            };
            
            foreach (var pattern in jsonStartPatterns)
            {
                var match = Regex.Match(rawResponse, pattern);
                if (match.Success)
                {
                    // 從匹配後的第一個 { 開始
                    var afterMatch = rawResponse.Substring(match.Index + match.Length);
                    var braceIndex = afterMatch.IndexOf('{');
                    if (braceIndex >= 0)
                    {
                        rawResponse = afterMatch.Substring(braceIndex);
                        break;
                    }
                }
            }

            // 提取 JSON 最外層括號
            int firstBrace = rawResponse.IndexOf('{');
            int lastBrace = rawResponse.LastIndexOf('}');

            if (firstBrace != -1 && lastBrace > firstBrace)
            {
                string jsonPart = rawResponse.Substring(firstBrace, lastBrace - firstBrace + 1);
                
                // 清理可能的控制字符
                jsonPart = Regex.Replace(jsonPart, @"[\x00-\x08\x0B\x0C\x0E-\x1F]", "");
                
                // 修復可能的轉義問題
                jsonPart = FixEscapeSequences(jsonPart);
                
                return jsonPart.Trim();
            }

            return string.Empty;
        }

        private static string FixEscapeSequences(string json)
        {
            // 修復常見的轉義問題
            var sb = new StringBuilder(json);
            
            // 替換不正確的反斜線（但保留正確的轉義序列）
            for (int i = 0; i < sb.Length - 1; i++)
            {
                if (sb[i] == '\\')
                {
                    char nextChar = sb[i + 1];
                    // 如果不是有效的轉義字符，移除反斜線
                    if (nextChar != '"' && nextChar != '\\' && 
                        nextChar != '/' && nextChar != 'b' && 
                        nextChar != 'f' && nextChar != 'n' && 
                        nextChar != 'r' && nextChar != 't' && 
                        nextChar != 'u')
                    {
                        sb.Remove(i, 1);
                    }
                }
            }
            
            return sb.ToString();
        }
    }
}
