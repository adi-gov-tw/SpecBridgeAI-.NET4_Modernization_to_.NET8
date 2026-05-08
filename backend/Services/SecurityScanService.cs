using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// 資安掃描服務介面
    /// </summary>
    public interface ISecurityScanService
    {
        /// <summary>
        /// 執行資安掃描
        /// </summary>
        Task<SecurityScanResult> ScanAsync(string projectDirectory, bool autoFix = true);

        /// <summary>
        /// 產生資安報告文字
        /// </summary>
        string GenerateReportText(SecurityScanResult result);
    }

    /// <summary>
    /// 資安掃描服務 - 掃描常見的安全弱點並嘗試自動修正
    /// </summary>
    public class SecurityScanService : ISecurityScanService
    {
        private readonly ILogger<SecurityScanService> _logger;
        private readonly PathSecurityService _pathSecurityService;

        public SecurityScanService(
            ILogger<SecurityScanService> logger,
            PathSecurityService pathSecurityService)
        {
            _logger = logger;
            _pathSecurityService = pathSecurityService;
        }

        /// <summary>
        /// 執行資安掃描
        /// </summary>
        public async Task<SecurityScanResult> ScanAsync(string projectDirectory, bool autoFix = true)
        {
            var result = new SecurityScanResult();
            
            try
            {
                _logger.LogInformation("🔒 開始資安掃描: {Directory}", projectDirectory);

                // 驗證路徑安全性
                var pathValidation = _pathSecurityService.ValidatePath(projectDirectory);
                if (!pathValidation.IsValid)
                {
                    _logger.LogWarning("🔐 路徑驗證失敗: {Error}", pathValidation.ErrorMessage);
                    result.Summary = $"路徑驗證失敗: {pathValidation.ErrorMessage}";
                    return result;
                }

                var safeDirectory = pathValidation.NormalizedPath!;

                if (!Directory.Exists(safeDirectory))
                {
                    result.Summary = "專案目錄不存在";
                    return result;
                }

                // 取得所有程式碼檔案（與 SecurityAgent 保持一致）
                var extensions = new[] { "*.cs", "*.cshtml", "*.razor", "*.js", "*.ts", "*.jsx", "*.tsx" };
                var allFiles = new List<string>();
                var excludeDirs = new[] { "bin", "obj", "node_modules", ".git", "packages" };
                
                foreach (var ext in extensions)
                {
                    try
                    {
                        var files = Directory.GetFiles(safeDirectory, ext, SearchOption.AllDirectories)
                            .Where(f => !excludeDirs.Any(d => 
                                f.Contains(Path.DirectorySeparatorChar + d + Path.DirectorySeparatorChar)))
                            .ToList();
                        allFiles.AddRange(files);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "無法搜尋 {Extension} 檔案", ext);
                    }
                }

                // 分類檔案
                var csFiles = allFiles.Where(f => f.EndsWith(".cs")).ToList();
                var razorFiles = allFiles.Where(f => f.EndsWith(".cshtml") || f.EndsWith(".razor")).ToList();

                result.TotalFilesScanned = allFiles.Count;
                _logger.LogInformation("📄 掃描 {Count} 個檔案", result.TotalFilesScanned);

                // 掃描各類弱點
                foreach (var file in csFiles)
                {
                    await ScanCSharpFileAsync(file, result, safeDirectory, autoFix);
                }

                foreach (var file in razorFiles)
                {
                    await ScanRazorFileAsync(file, result, safeDirectory, autoFix);
                }

                // 統計結果
                result.TotalVulnerabilitiesFound = result.Vulnerabilities.Count;
                result.VulnerabilitiesFixed = result.Vulnerabilities.Count(v => v.IsFixed);
                result.VulnerabilitiesRemaining = result.Vulnerabilities.Count(v => !v.IsFixed);
                result.ScanCompleted = true;

                // 生成摘要
                result.Summary = GenerateSummary(result);

                _logger.LogInformation("✅ 資安掃描完成: 發現 {Total} 個弱點, 修正 {Fixed} 個, 剩餘 {Remaining} 個",
                    result.TotalVulnerabilitiesFound, result.VulnerabilitiesFixed, result.VulnerabilitiesRemaining);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 資安掃描發生錯誤");
                result.Summary = $"掃描發生錯誤: {ex.Message}";
            }

            return result;
        }

        /// <summary>
        /// 掃描 C# 檔案
        /// </summary>
        private async Task ScanCSharpFileAsync(string filePath, SecurityScanResult result, string projectRoot, bool autoFix)
        {
            try
            {
                var content = await File.ReadAllTextAsync(filePath);
                var relativePath = Path.GetRelativePath(projectRoot, filePath);
                var lines = content.Split('\n');
                var modified = false;
                var newContent = content;

                // 1. SQL Injection 檢測
                var sqlPatterns = new[]
                {
                    (@"(""SELECT|""INSERT|""UPDATE|""DELETE|""DROP)\s+[^""]*""\s*\+\s*\w+", "字串拼接 SQL 查詢"),
                    (@"\.ExecuteSqlRaw\s*\([^)]*\+", "ExecuteSqlRaw 字串拼接"),
                    (@"\.FromSqlRaw\s*\([^)]*\+", "FromSqlRaw 字串拼接"),
                    (@"SqlCommand\s*\([^)]*\+", "SqlCommand 字串拼接"),
                    (@"\.CommandText\s*=\s*[^;]*\+\s*\w+", "CommandText 字串拼接")
                };

                foreach (var (pattern, desc) in sqlPatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern, RegexOptions.IgnoreCase))
                    {
                        var lineNumber = GetLineNumber(content, match.Index);
                        result.Vulnerabilities.Add(new SecurityVulnerability
                        {
                            Id = $"SQL-{result.Vulnerabilities.Count + 1}",
                            Type = VulnerabilityType.SqlInjection,
                            Severity = SeverityLevel.Critical,
                            Name = "SQL Injection",
                            Description = $"檢測到可能的 SQL 注入: {desc}",
                            FilePath = relativePath,
                            LineNumber = lineNumber,
                            CodeSnippet = GetCodeSnippet(lines, lineNumber),
                            IsFixed = false,
                            Recommendation = "使用參數化查詢或 Entity Framework LINQ 查詢代替字串拼接",
                            CweId = "CWE-89",
                            OwaspCategory = "A03:2021 – Injection"
                        });
                    }
                }

                // 2. XSS 檢測 (在 Controller 中)
                if (filePath.Contains("Controller"))
                {
                    var xssPatterns = new[]
                    {
                        (@"return\s+Content\s*\([^)]*\+", "Content 回傳未編碼內容"),
                        (@"Response\.Write\s*\([^)]*\+", "Response.Write 未編碼"),
                        (@"ViewBag\.\w+\s*=\s*[^;]*Request\[", "直接使用 Request 參數到 ViewBag")
                    };

                    foreach (var (pattern, desc) in xssPatterns)
                    {
                        foreach (Match match in Regex.Matches(content, pattern, RegexOptions.IgnoreCase))
                        {
                            var lineNumber = GetLineNumber(content, match.Index);
                            result.Vulnerabilities.Add(new SecurityVulnerability
                            {
                                Id = $"XSS-{result.Vulnerabilities.Count + 1}",
                                Type = VulnerabilityType.XSS,
                                Severity = SeverityLevel.High,
                                Name = "Cross-Site Scripting (XSS)",
                                Description = $"檢測到可能的 XSS: {desc}",
                                FilePath = relativePath,
                                LineNumber = lineNumber,
                                CodeSnippet = GetCodeSnippet(lines, lineNumber),
                                IsFixed = false,
                                Recommendation = "使用 HtmlEncoder.Encode() 或 Razor 的 @ 語法自動編碼",
                                CweId = "CWE-79",
                                OwaspCategory = "A03:2021 – Injection"
                            });
                        }
                    }
                }

                // 3. 硬編碼密碼/密鑰檢測
                var secretPatterns = new[]
                {
                    (@"[Pp]assword\s*=\s*""[^""]+""", "硬編碼密碼"),
                    (@"[Aa]pi[Kk]ey\s*=\s*""[^""]+""", "硬編碼 API Key"),
                    (@"[Ss]ecret\s*=\s*""[^""]+""", "硬編碼 Secret"),
                    (@"[Cc]onnection[Ss]tring\s*=\s*""[^""]*[Pp]assword=[^""]+""", "連線字串中的硬編碼密碼"),
                    (@"new\s+NetworkCredential\s*\([^)]*""[^""]+""[^)]*""[^""]+""", "NetworkCredential 硬編碼憑證")
                };

                foreach (var (pattern, desc) in secretPatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern))
                    {
                        // 排除設定檔範例
                        if (match.Value.Contains("your_password") || 
                            match.Value.Contains("YOUR_") ||
                            match.Value.Contains("xxx"))
                            continue;

                        var lineNumber = GetLineNumber(content, match.Index);
                        result.Vulnerabilities.Add(new SecurityVulnerability
                        {
                            Id = $"SECRET-{result.Vulnerabilities.Count + 1}",
                            Type = VulnerabilityType.HardcodedSecrets,
                            Severity = SeverityLevel.High,
                            Name = "Hardcoded Secrets",
                            Description = $"檢測到硬編碼敏感資訊: {desc}",
                            FilePath = relativePath,
                            LineNumber = lineNumber,
                            CodeSnippet = MaskSensitiveData(GetCodeSnippet(lines, lineNumber)),
                            IsFixed = false,
                            Recommendation = "使用環境變數、Azure Key Vault 或 User Secrets 儲存敏感資訊",
                            CweId = "CWE-798",
                            OwaspCategory = "A07:2021 – Identification and Authentication Failures"
                        });
                    }
                }

                // 4. Path Traversal 檢測
                var pathPatterns = new[]
                {
                    (@"Path\.Combine\s*\([^)]*Request\[", "Path.Combine 使用未驗證的使用者輸入"),
                    (@"File\.(Read|Write|Delete|Copy|Move)\w*\s*\([^)]*Request\[", "檔案操作使用未驗證的使用者輸入"),
                    (@"new\s+FileStream\s*\([^)]*Request\[", "FileStream 使用未驗證的使用者輸入"),
                    (@"Directory\.(Create|Delete|Move)\w*\s*\([^)]*Request\[", "目錄操作使用未驗證的使用者輸入")
                };

                foreach (var (pattern, desc) in pathPatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern, RegexOptions.IgnoreCase))
                    {
                        var lineNumber = GetLineNumber(content, match.Index);
                        result.Vulnerabilities.Add(new SecurityVulnerability
                        {
                            Id = $"PATH-{result.Vulnerabilities.Count + 1}",
                            Type = VulnerabilityType.PathTraversal,
                            Severity = SeverityLevel.High,
                            Name = "Path Traversal",
                            Description = $"檢測到可能的路徑遍歷: {desc}",
                            FilePath = relativePath,
                            LineNumber = lineNumber,
                            CodeSnippet = GetCodeSnippet(lines, lineNumber),
                            IsFixed = false,
                            Recommendation = "使用 PathSecurityService 驗證路徑，禁止 '..' 等特殊字元",
                            CweId = "CWE-22",
                            OwaspCategory = "A01:2021 – Broken Access Control"
                        });
                    }
                }

                // 5. 不安全的隨機數檢測
                var randomPatterns = new[]
                {
                    (@"new\s+Random\s*\(\s*\)", "使用 System.Random 可能不安全")
                };

                foreach (var (pattern, desc) in randomPatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern))
                    {
                        // 檢查上下文是否為安全相關
                        var lineNumber = GetLineNumber(content, match.Index);
                        var context = GetCodeSnippet(lines, lineNumber, 3);
                        if (context.Contains("Token") || context.Contains("Password") || 
                            context.Contains("Key") || context.Contains("Secret") ||
                            context.Contains("Crypto"))
                        {
                            result.Vulnerabilities.Add(new SecurityVulnerability
                            {
                                Id = $"RANDOM-{result.Vulnerabilities.Count + 1}",
                                Type = VulnerabilityType.InsecureRandom,
                                Severity = SeverityLevel.Medium,
                                Name = "Insecure Random",
                                Description = $"在安全相關操作中使用不安全的隨機數: {desc}",
                                FilePath = relativePath,
                                LineNumber = lineNumber,
                                CodeSnippet = GetCodeSnippet(lines, lineNumber),
                                IsFixed = false,
                                Recommendation = "使用 RandomNumberGenerator 或 RNGCryptoServiceProvider",
                                CweId = "CWE-330",
                                OwaspCategory = "A02:2021 – Cryptographic Failures"
                            });
                        }
                    }
                }

                // 6. 不安全的反序列化檢測
                var deserializePatterns = new[]
                {
                    (@"BinaryFormatter\s*\(\s*\)", "使用不安全的 BinaryFormatter"),
                    (@"JsonConvert\.DeserializeObject\s*<\s*dynamic\s*>", "反序列化為 dynamic 類型"),
                    (@"XmlSerializer\s*\([^)]*typeof\s*\(\s*object\s*\)", "XmlSerializer 使用 object 類型")
                };

                foreach (var (pattern, desc) in deserializePatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern))
                    {
                        var lineNumber = GetLineNumber(content, match.Index);
                        var vuln = new SecurityVulnerability
                        {
                            Id = $"DESERIAL-{result.Vulnerabilities.Count + 1}",
                            Type = VulnerabilityType.InsecureDeserialization,
                            Severity = SeverityLevel.Critical,
                            Name = "Insecure Deserialization",
                            Description = $"檢測到不安全的反序列化: {desc}",
                            FilePath = relativePath,
                            LineNumber = lineNumber,
                            CodeSnippet = GetCodeSnippet(lines, lineNumber),
                            CweId = "CWE-502",
                            OwaspCategory = "A08:2021 – Software and Data Integrity Failures"
                        };

                        // 嘗試自動修正 BinaryFormatter
                        if (autoFix && pattern.Contains("BinaryFormatter"))
                        {
                            var oldLine = lines[lineNumber - 1];
                            var newLine = "// ⚠️ BinaryFormatter 已被標記為不安全，請改用 System.Text.Json 或其他安全的序列化方式";
                            newContent = newContent.Replace(oldLine, $"{newLine}\n// {oldLine}");
                            vuln.IsFixed = true;
                            vuln.FixedCodeSnippet = newLine;
                            modified = true;
                        }
                        else
                        {
                            vuln.Recommendation = "使用 System.Text.Json 或指定明確類型的序列化";
                        }

                        result.Vulnerabilities.Add(vuln);
                    }
                }

                // 7. 開放重定向檢測
                var redirectPatterns = new[]
                {
                    (@"Redirect\s*\(\s*Request\[", "使用未驗證的重定向 URL"),
                    (@"RedirectToAction\s*\([^)]*Request\[", "RedirectToAction 使用未驗證輸入"),
                    (@"Response\.Redirect\s*\([^)]*\+", "Response.Redirect 字串拼接")
                };

                foreach (var (pattern, desc) in redirectPatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern, RegexOptions.IgnoreCase))
                    {
                        var lineNumber = GetLineNumber(content, match.Index);
                        result.Vulnerabilities.Add(new SecurityVulnerability
                        {
                            Id = $"REDIRECT-{result.Vulnerabilities.Count + 1}",
                            Type = VulnerabilityType.OpenRedirect,
                            Severity = SeverityLevel.Medium,
                            Name = "Open Redirect",
                            Description = $"檢測到可能的開放重定向: {desc}",
                            FilePath = relativePath,
                            LineNumber = lineNumber,
                            CodeSnippet = GetCodeSnippet(lines, lineNumber),
                            IsFixed = false,
                            Recommendation = "使用 LocalRedirect() 或驗證 URL 是否為本站網址",
                            CweId = "CWE-601",
                            OwaspCategory = "A01:2021 – Broken Access Control"
                        });
                    }
                }

                // 8. 日誌注入檢測
                var logPatterns = new[]
                {
                    (@"_logger\.(Log|Info|Warn|Error|Debug)\w*\s*\([^)]*\+\s*\w+", "日誌使用字串拼接"),
                    (@"Console\.Write\w*\s*\([^)]*\+\s*Request\[", "Console 輸出未過濾的使用者輸入")
                };

                foreach (var (pattern, desc) in logPatterns)
                {
                    foreach (Match match in Regex.Matches(content, pattern, RegexOptions.IgnoreCase))
                    {
                        var lineNumber = GetLineNumber(content, match.Index);
                        result.Vulnerabilities.Add(new SecurityVulnerability
                        {
                            Id = $"LOG-{result.Vulnerabilities.Count + 1}",
                            Type = VulnerabilityType.LogInjection,
                            Severity = SeverityLevel.Low,
                            Name = "Log Injection",
                            Description = $"檢測到可能的日誌注入: {desc}",
                            FilePath = relativePath,
                            LineNumber = lineNumber,
                            CodeSnippet = GetCodeSnippet(lines, lineNumber),
                            IsFixed = false,
                            Recommendation = "使用結構化日誌格式 _logger.LogInformation(\"{Message}\", variable)",
                            CweId = "CWE-117",
                            OwaspCategory = "A09:2021 – Security Logging and Monitoring Failures"
                        });
                    }
                }

                // 儲存修正後的檔案
                if (modified && autoFix)
                {
                    await File.WriteAllTextAsync(filePath, newContent);
                    _logger.LogInformation("📝 已修正檔案: {File}", relativePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "掃描檔案失敗: {File}", filePath);
            }
        }

        /// <summary>
        /// 掃描 Razor 檔案
        /// </summary>
        private async Task ScanRazorFileAsync(string filePath, SecurityScanResult result, string projectRoot, bool autoFix)
        {
            try
            {
                var content = await File.ReadAllTextAsync(filePath);
                var relativePath = Path.GetRelativePath(projectRoot, filePath);
                var lines = content.Split('\n');

                // 1. XSS 檢測 - Html.Raw 使用
                var htmlRawPattern = @"@Html\.Raw\s*\(";
                foreach (Match match in Regex.Matches(content, htmlRawPattern))
                {
                    var lineNumber = GetLineNumber(content, match.Index);
                    result.Vulnerabilities.Add(new SecurityVulnerability
                    {
                        Id = $"XSS-RAZOR-{result.Vulnerabilities.Count + 1}",
                        Type = VulnerabilityType.XSS,
                        Severity = SeverityLevel.Medium,
                        Name = "Potential XSS (Html.Raw)",
                        Description = "Html.Raw() 不會進行 HTML 編碼，可能導致 XSS",
                        FilePath = relativePath,
                        LineNumber = lineNumber,
                        CodeSnippet = GetCodeSnippet(lines, lineNumber),
                        IsFixed = false,
                        Recommendation = "確保傳入 Html.Raw() 的內容已經過安全驗證，或使用 @ 語法自動編碼",
                        CweId = "CWE-79",
                        OwaspCategory = "A03:2021 – Injection"
                    });
                }

                // 2. JavaScript 內聯程式碼中的未編碼變數
                var jsPattern = @"<script[^>]*>[\s\S]*?@(?!Html\.Raw)(\w+)[\s\S]*?</script>";
                foreach (Match match in Regex.Matches(content, jsPattern, RegexOptions.IgnoreCase))
                {
                    var lineNumber = GetLineNumber(content, match.Index);
                    result.Vulnerabilities.Add(new SecurityVulnerability
                    {
                        Id = $"XSS-JS-{result.Vulnerabilities.Count + 1}",
                        Type = VulnerabilityType.XSS,
                        Severity = SeverityLevel.Medium,
                        Name = "Potential XSS (JavaScript Context)",
                        Description = "在 JavaScript 區塊中使用 Razor 變數可能導致 XSS",
                        FilePath = relativePath,
                        LineNumber = lineNumber,
                        CodeSnippet = GetCodeSnippet(lines, lineNumber),
                        IsFixed = false,
                        Recommendation = "使用 @Json.Serialize() 或 JavaScriptEncoder 編碼資料",
                        CweId = "CWE-79",
                        OwaspCategory = "A03:2021 – Injection"
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "掃描 Razor 檔案失敗: {File}", filePath);
            }
        }

        /// <summary>
        /// 取得行號
        /// </summary>
        private int GetLineNumber(string content, int index)
        {
            return content.Substring(0, index).Count(c => c == '\n') + 1;
        }

        /// <summary>
        /// 取得程式碼片段
        /// </summary>
        private string GetCodeSnippet(string[] lines, int lineNumber, int context = 1)
        {
            if (lineNumber < 1 || lineNumber > lines.Length)
                return string.Empty;

            var start = Math.Max(0, lineNumber - 1 - context);
            var end = Math.Min(lines.Length, lineNumber + context);
            
            return string.Join("\n", lines.Skip(start).Take(end - start));
        }

        /// <summary>
        /// 遮蔽敏感資料
        /// </summary>
        private string MaskSensitiveData(string code)
        {
            // 遮蔽密碼和密鑰值
            return Regex.Replace(code, @"""[^""]{8,}""", "\"***MASKED***\"");
        }

        /// <summary>
        /// 生成摘要
        /// </summary>
        private string GenerateSummary(SecurityScanResult result)
        {
            var criticalCount = result.Vulnerabilities.Count(v => v.Severity == SeverityLevel.Critical);
            var highCount = result.Vulnerabilities.Count(v => v.Severity == SeverityLevel.High);
            var mediumCount = result.Vulnerabilities.Count(v => v.Severity == SeverityLevel.Medium);
            var lowCount = result.Vulnerabilities.Count(v => v.Severity == SeverityLevel.Low);

            return $"掃描完成: 共發現 {result.TotalVulnerabilitiesFound} 個弱點 " +
                   $"(嚴重: {criticalCount}, 高: {highCount}, 中: {mediumCount}, 低: {lowCount}), " +
                   $"已自動修正 {result.VulnerabilitiesFixed} 個, 剩餘 {result.VulnerabilitiesRemaining} 個需手動處理";
        }

        /// <summary>
        /// 產生資安報告文字
        /// </summary>
        public string GenerateReportText(SecurityScanResult result)
        {
            var sb = new System.Text.StringBuilder();
            
            sb.AppendLine("================================================================================");
            sb.AppendLine("                          資安掃描報告");
            sb.AppendLine("================================================================================");
            sb.AppendLine($"掃描時間: {result.ScanTimestamp:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"掃描檔案數: {result.TotalFilesScanned}");
            sb.AppendLine($"發現弱點數: {result.TotalVulnerabilitiesFound}");
            sb.AppendLine($"已修正: {result.VulnerabilitiesFixed}");
            sb.AppendLine($"待修正: {result.VulnerabilitiesRemaining}");
            sb.AppendLine();
            sb.AppendLine("摘要: " + result.Summary);
            sb.AppendLine();

            if (result.VulnerabilitiesRemaining > 0)
            {
                sb.AppendLine("================================================================================");
                sb.AppendLine("                          待修正弱點清單");
                sb.AppendLine("================================================================================");

                foreach (var vuln in result.Vulnerabilities.Where(v => !v.IsFixed).OrderByDescending(v => v.Severity))
                {
                    sb.AppendLine();
                    sb.AppendLine($"[{vuln.Severity}] {vuln.Id}: {vuln.Name}");
                    sb.AppendLine($"類型: {vuln.Type}");
                    sb.AppendLine($"檔案: {vuln.FilePath}:{vuln.LineNumber}");
                    sb.AppendLine($"說明: {vuln.Description}");
                    sb.AppendLine($"CWE: {vuln.CweId ?? "N/A"}");
                    sb.AppendLine($"OWASP: {vuln.OwaspCategory ?? "N/A"}");
                    sb.AppendLine($"程式碼:");
                    sb.AppendLine($"  {vuln.CodeSnippet.Replace("\n", "\n  ")}");
                    sb.AppendLine($"建議: {vuln.Recommendation}");
                    sb.AppendLine("--------------------------------------------------------------------------------");
                }
            }

            if (result.VulnerabilitiesFixed > 0)
            {
                sb.AppendLine();
                sb.AppendLine("================================================================================");
                sb.AppendLine("                          已修正弱點清單");
                sb.AppendLine("================================================================================");

                foreach (var vuln in result.Vulnerabilities.Where(v => v.IsFixed))
                {
                    sb.AppendLine();
                    sb.AppendLine($"[已修正] {vuln.Id}: {vuln.Name}");
                    sb.AppendLine($"檔案: {vuln.FilePath}:{vuln.LineNumber}");
                    sb.AppendLine($"原程式碼:");
                    sb.AppendLine($"  {vuln.CodeSnippet.Replace("\n", "\n  ")}");
                    sb.AppendLine($"修正為:");
                    sb.AppendLine($"  {vuln.FixedCodeSnippet?.Replace("\n", "\n  ") ?? "N/A"}");
                    sb.AppendLine("--------------------------------------------------------------------------------");
                }
            }

            return sb.ToString();
        }
    }
}
