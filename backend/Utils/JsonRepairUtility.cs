using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Utils
{
    public static class JsonRepairUtility
    {
        public static string RepairJson(string brokenJson)
        {
            if (string.IsNullOrWhiteSpace(brokenJson))
            {
                return GenerateDefaultAnalysis();
            }

            try
            {
                // 先嘗試直接解析
                JsonDocument.Parse(brokenJson);
                return brokenJson; // 如果成功就直接返回
            }
            catch
            {
                // 需要修復
            }

            // 清理基本格式
            var cleaned = CleanBasicFormat(brokenJson);

            // 嘗試修復不完整的 JSON
            var repaired = RepairIncompleteJson(cleaned);

            // 驗證修復結果
            try
            {
                JsonDocument.Parse(repaired);
                return repaired;
            }
            catch (JsonException)
            {
                // 🔐 安全性修正：不使用 Console.WriteLine 洩漏系統資訊
                // JSON 解析失敗，嘗試更激進的修復方式
                
                // 最後一次嘗試：使用更激進的方式
                var aggressivelyRepaired = AggressiveJsonRepair(cleaned);
                try
                {
                    JsonDocument.Parse(aggressivelyRepaired);
                    return aggressivelyRepaired;
                }
                catch
                {
                    // 如果還是失敗，返回預設分析
                    return GenerateDefaultAnalysis();
                }
            }
        }

        private static string CleanBasicFormat(string json)
        {
            // 先修復無效的跳脫字符（在處理其他格式之前）
            json = FixInvalidEscapeCharacters(json);
            
            // 移除多餘的空白字符
            json = System.Text.RegularExpressions.Regex.Replace(json, @"\r\n\s*\r\n\s*", "\r\n");
            json = System.Text.RegularExpressions.Regex.Replace(json, @"\s+", " ");
            json = json.Trim();

            // 確保以 { 開始
            var startIndex = json.IndexOf('{');
            if (startIndex > 0)
            {
                json = json.Substring(startIndex);
            }

            return json;
        }

        private static string FixInvalidEscapeCharacters(string json)
        {
            // JSON 中有效的跳脫字符只有: \" \\ \/ \b \f \n \r \t \uXXXX
            // 其他的 \x 都是無效的，需要將 \ 替換為 \\
            
            var sb = new StringBuilder();
            bool inString = false;
            
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                
                // 追蹤是否在字串內
                if (c == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inString = !inString;
                    sb.Append(c);
                    continue;
                }
                
                // 只在字串內處理跳脫字符
                if (inString && c == '\\' && i + 1 < json.Length)
                {
                    char next = json[i + 1];
                    
                    // 檢查是否是有效的跳脫字符
                    if (next == '"' || next == '\\' || next == '/' || 
                        next == 'b' || next == 'f' || next == 'n' || 
                        next == 'r' || next == 't' || next == 'u')
                    {
                        // 有效的跳脫字符，保持不變
                        sb.Append(c);
                    }
                    else
                    {
                        // 無效的跳脫字符，移除反斜線
                        // 例如: \_ 變成 _，\E 變成 E，\w 變成 w
                        // 跳過當前的 \，直接使用下一個字符
                        continue;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            
            return sb.ToString();
        }

        private static string RepairIncompleteJson(string json)
        {
            var sb = new StringBuilder(json);
            
            // 移除最後可能的不完整字符
            while (sb.Length > 0 && !IsValidEndCharacter(sb[sb.Length - 1]))
            {
                sb.Length--;
            }

            var workingJson = sb.ToString();

            // 統計括號
            int openBraces = 0, closeBraces = 0;
            int openBrackets = 0, closeBrackets = 0;
            bool inString = false;
            bool isEscaped = false;

            for (int i = 0; i < workingJson.Length; i++)
            {
                char c = workingJson[i];

                if (isEscaped)
                {
                    isEscaped = false;
                    continue;
                }

                if (c == '\\')
                {
                    isEscaped = true;
                    continue;
                }

                if (c == '"')
                {
                    inString = !inString;
                    continue;
                }

                if (!inString)
                {
                    switch (c)
                    {
                        case '{': openBraces++; break;
                        case '}': closeBraces++; break;
                        case '[': openBrackets++; break;
                        case ']': closeBrackets++; break;
                    }
                }
            }

            // 如果字符串還沒閉合，閉合它
            if (inString)
            {
                sb.Append('"');
            }

            // 閉合未完成的陣列
            var missingCloseBrackets = openBrackets - closeBrackets;
            for (int i = 0; i < missingCloseBrackets; i++)
            {
                sb.Append("]");
            }

            // 閉合未完成的物件
            var missingCloseBraces = openBraces - closeBraces;
            for (int i = 0; i < missingCloseBraces; i++)
            {
                sb.Append("}");
            }

            var result = sb.ToString();

            // 修復可能的語法錯誤
            result = FixCommonSyntaxErrors(result);

            return result;
        }

        private static string FixCommonSyntaxErrors(string json)
        {
            // 移除多餘的逗號（在 } 或 ] 前面）
            json = System.Text.RegularExpressions.Regex.Replace(json, @",(\s*[}\]])", "$1");
            
            // 修復缺少逗號的情況（簡單情況）
            json = System.Text.RegularExpressions.Regex.Replace(json, @"""(\s*)\{", "\",{", RegexOptions.Multiline);
            
            // 確保屬性名稱都有引號
            json = System.Text.RegularExpressions.Regex.Replace(json, @"(\w+)(\s*):(\s*)", "\"$1\":$3");

            return json;
        }

        private static bool IsValidEndCharacter(char c)
        {
            return c == '}' || c == ']' || c == '"' || char.IsLetterOrDigit(c) || c == ')';
        }

        private static string AggressiveJsonRepair(string json)
        {
            // 這個方法會嘗試更激進的修復策略
            var sb = new StringBuilder();
            bool inString = false;
            bool isEscaped = false;
            int openBraces = 0;
            int openBrackets = 0;
            char lastChar = ' ';

            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];

                // 處理轉義字符
                if (isEscaped)
                {
                    // 只添加有效的跳脫字符
                    if (c == '"' || c == '\\' || c == '/' || 
                        c == 'b' || c == 'f' || c == 'n' || 
                        c == 'r' || c == 't' || c == 'u')
                    {
                        sb.Append(c);
                    }
                    else if (inString)
                    {
                        // 無效的跳脫字符，移除反斜線，只保留字符本身
                        // 但我們已經添加了 \，所以需要移除它
                        sb.Length--; // 移除之前添加的 \
                        sb.Append(c); // 只添加字符本身
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    isEscaped = false;
                    lastChar = c;
                    continue;
                }

                if (c == '\\')
                {
                    isEscaped = true;
                    sb.Append(c);
                    lastChar = c;
                    continue;
                }

                // 處理字串
                if (c == '"')
                {
                    inString = !inString;
                    sb.Append(c);
                    lastChar = c;
                    continue;
                }

                if (!inString)
                {
                    // 統計括號
                    if (c == '{')
                    {
                        openBraces++;
                        sb.Append(c);
                    }
                    else if (c == '}')
                    {
                        if (openBraces > 0)
                        {
                            // 修復多餘的逗號
                            if (lastChar == ',')
                            {
                                sb.Length--; // 移除最後一個逗號
                            }
                            openBraces--;
                            sb.Append(c);
                        }
                    }
                    else if (c == '[')
                    {
                        openBrackets++;
                        sb.Append(c);
                    }
                    else if (c == ']')
                    {
                        if (openBrackets > 0)
                        {
                            // 修復多餘的逗號
                            if (lastChar == ',')
                            {
                                sb.Length--; // 移除最後一個逗號
                            }
                            openBrackets--;
                            sb.Append(c);
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                else
                {
                    sb.Append(c);
                }

                if (c != ' ' && c != '\t' && c != '\n' && c != '\r')
                {
                    lastChar = c;
                }
            }

            // 閉合未完成的字串
            if (inString)
            {
                sb.Append('"');
            }

            // 閉合未完成的括號
            for (int i = 0; i < openBrackets; i++)
            {
                sb.Append(']');
            }
            for (int i = 0; i < openBraces; i++)
            {
                sb.Append('}');
            }

            return sb.ToString();
        }

        private static string GenerateDefaultAnalysis()
        {
            return @"{
  ""FileName"": ""Unknown"",
  ""ArchitecturalRole"": ""分析失敗 - JSON 格式錯誤"",
  ""ClassSummary"": ""由於 AI 回應格式錯誤，無法完成分析。可能是檔案過於複雜或 AI 服務回應不完整。"",
  ""ClassDependencies"": [],
  ""Methods"": [],
  ""QualityAnalysis"": {
    ""Readability"": ""需要人工檢查"",
    ""Maintainability"": ""需要人工檢查"",
    ""Security"": ""需要人工檢查"",
    ""BestPractices"": ""需要人工檢查""
  },
  ""MigrationConsiderations"": {
    ""Complexity"": ""Unknown"",
    ""EstimatedEffort"": ""需要人工評估"",
    ""PotentialIssues"": [""AI 分析失敗，建議人工檢查""],
    ""Recommendations"": [""檢查檔案複雜度"", ""考慮簡化檔案結構"", ""人工審查程式碼品質""]
  }
}";
        }
    }
}
