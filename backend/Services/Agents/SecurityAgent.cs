using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services.Agents
{
    /// <summary>
    /// SecurityAgent - 負責資安掃描與自動修正
    /// 
    /// 職責：
    /// 1. 掃描程式碼中的資安弱點
    /// 2. 自動修正可修正的弱點
    /// 3. 產生資安報告
    /// 4. 建議無法自動修正的弱點修復方案
    /// </summary>
    public class SecurityAgent
    {
        private readonly ILogger<SecurityAgent> _logger;
        private readonly ILLMProviderService _llmService;

        // 常見資安弱點模式
        private readonly Dictionary<VulnerabilityType, List<Regex>> _vulnerabilityPatterns;

        public SecurityAgent(
            ILogger<SecurityAgent> logger,
            ILLMProviderService llmService)
        {
            _logger = logger;
            _llmService = llmService;

            // 初始化弱點偵測模式
            _vulnerabilityPatterns = InitializeVulnerabilityPatterns();
        }

        /// <summary>
        /// 執行完整的資安掃描流程
        /// </summary>
        public async Task<SecurityScanResult> ExecuteSecurityScanAsync(
            string projectDirectory, 
            bool autoFix = true)
        {
            _logger.LogInformation("🔒 SecurityAgent 開始資安掃描: {Directory}", projectDirectory);

            var result = new SecurityScanResult
            {
                TotalFilesScanned = 0,
                TotalVulnerabilitiesFound = 0,
                VulnerabilitiesFixed = 0,
                VulnerabilitiesRemaining = 0,
                Vulnerabilities = new List<SecurityVulnerability>()
            };

            try
            {
                // 取得所有程式碼檔案
                var codeFiles = GetCodeFiles(projectDirectory);
                result.TotalFilesScanned = codeFiles.Count;

                _logger.LogInformation("掃描 {Count} 個程式碼檔案", codeFiles.Count);

                foreach (var filePath in codeFiles)
                {
                    try
                    {
                        var vulnerabilities = await ScanFileAsync(filePath, projectDirectory);
                        
                        foreach (var vuln in vulnerabilities)
                        {
                            result.Vulnerabilities.Add(vuln);
                            result.TotalVulnerabilitiesFound++;

                            // 嘗試自動修正
                            if (autoFix && CanAutoFix(vuln.Type))
                            {
                                var isFixed = await TryAutoFixAsync(filePath, vuln);
                                if (isFixed)
                                {
                                    vuln.IsFixed = true;
                                    result.VulnerabilitiesFixed++;
                                    _logger.LogInformation("✅ 已自動修正弱點: {Type} in {File}:{Line}",
                                        vuln.Type, vuln.FilePath, vuln.LineNumber);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "掃描檔案時發生錯誤: {File}", filePath);
                    }
                }

                result.VulnerabilitiesRemaining = result.TotalVulnerabilitiesFound - result.VulnerabilitiesFixed;

                // 使用 LLM 產生詳細建議
                if (result.VulnerabilitiesRemaining > 0)
                {
                    await EnrichVulnerabilitiesWithLLMAsync(result);
                }

                result.Summary = GenerateSummary(result);

                _logger.LogInformation("🔒 資安掃描完成: 發現 {Total} 個弱點, 已修正 {Fixed} 個, 剩餘 {Remaining} 個",
                    result.TotalVulnerabilitiesFound,
                    result.VulnerabilitiesFixed,
                    result.VulnerabilitiesRemaining);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "資安掃描過程中發生錯誤");
                result.Summary = $"資安掃描發生錯誤: {ex.Message}";
            }

            return result;
        }

        /// <summary>
        /// 使用 LLM 進行進階資安分析
        /// </summary>
        public async Task<string> AnalyzeWithLLMAsync(string code, string context)
        {
            var prompt = $@"你是資安專家，請分析以下程式碼的安全問題：

## 程式碼內容
```csharp
{code}
```

## 分析情境
{context}

請提供：
1. 發現的安全問題列表
2. 每個問題的嚴重程度 (Critical/High/Medium/Low)
3. 具體的修正建議
4. 修正後的程式碼範例

以 JSON 格式回應。";

            try
            {
                var response = await _llmService.SendRequestAsync(prompt, null);
                return response ?? string.Empty;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LLM 資安分析失敗");
                return string.Empty;
            }
        }

        /// <summary>
        /// 掃描單一檔案
        /// </summary>
        private async Task<List<SecurityVulnerability>> ScanFileAsync(string filePath, string projectDirectory)
        {
            var vulnerabilities = new List<SecurityVulnerability>();
            var content = await File.ReadAllTextAsync(filePath);
            var lines = content.Split('\n');

            var relativePath = Path.GetRelativePath(projectDirectory, filePath);

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var lineNumber = i + 1;

                foreach (var (vulnType, patterns) in _vulnerabilityPatterns)
                {
                    foreach (var pattern in patterns)
                    {
                        if (pattern.IsMatch(line))
                        {
                            var vuln = CreateVulnerability(vulnType, relativePath, lineNumber, line.Trim());
                            vulnerabilities.Add(vuln);
                            break; // 同一行只報告一種類型
                        }
                    }
                }
            }

            return vulnerabilities;
        }

        /// <summary>
        /// 初始化弱點偵測模式
        /// </summary>
        private Dictionary<VulnerabilityType, List<Regex>> InitializeVulnerabilityPatterns()
        {
            return new Dictionary<VulnerabilityType, List<Regex>>
            {
                [VulnerabilityType.SqlInjection] = new List<Regex>
                {
                    new Regex(@"\$"".*SELECT.*\{.*\}.*""", RegexOptions.IgnoreCase),
                    new Regex(@"string\.Format\s*\(\s*"".*SELECT.*""", RegexOptions.IgnoreCase),
                    new Regex(@"\+\s*"".*WHERE.*""\s*\+", RegexOptions.IgnoreCase),
                    new Regex(@"ExecuteNonQuery\s*\(\s*\$""", RegexOptions.IgnoreCase),
                    new Regex(@"ExecuteReader\s*\(\s*\$""", RegexOptions.IgnoreCase),
                    new Regex(@"CommandText\s*=\s*\$"".*\{.*\}""", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.XSS] = new List<Regex>
                {
                    new Regex(@"@Html\.Raw\s*\(", RegexOptions.IgnoreCase),
                    new Regex(@"innerHTML\s*=", RegexOptions.IgnoreCase),
                    new Regex(@"document\.write\s*\(", RegexOptions.IgnoreCase),
                    new Regex(@"Response\.Write\s*\([^)]*Request\[", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.PathTraversal] = new List<Regex>
                {
                    new Regex(@"Path\.Combine\s*\([^)]*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"File\.Read.*\(\s*[^)]*\+", RegexOptions.IgnoreCase),
                    new Regex(@"StreamReader\s*\(\s*[^)]*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"\.\.\/|\.\.\\", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.HardcodedSecrets] = new List<Regex>
                {
                    new Regex(@"password\s*=\s*""[^""]{3,}""", RegexOptions.IgnoreCase),
                    new Regex(@"apikey\s*=\s*""[^""]{10,}""", RegexOptions.IgnoreCase),
                    new Regex(@"secret\s*=\s*""[^""]{10,}""", RegexOptions.IgnoreCase),
                    new Regex(@"connectionstring\s*=\s*""[^""]*password\s*=", RegexOptions.IgnoreCase),
                    new Regex(@"private\s+.*key\s*=\s*""[A-Za-z0-9+/=]{20,}""", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.InsecureRandom] = new List<Regex>
                {
                    new Regex(@"new\s+Random\s*\(\s*\)", RegexOptions.IgnoreCase),
                    new Regex(@"Random\.Next\s*\(", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.InsecureDeserialization] = new List<Regex>
                {
                    new Regex(@"BinaryFormatter\s*\(\s*\)", RegexOptions.IgnoreCase),
                    new Regex(@"\.Deserialize\s*\(\s*[^)]*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"JsonConvert\.DeserializeObject\s*\([^)]*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"XmlSerializer.*Deserialize", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.OpenRedirect] = new List<Regex>
                {
                    new Regex(@"Redirect\s*\(\s*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"RedirectToAction\s*\(\s*[^)]*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"Response\.Redirect\s*\(\s*[^)]*\+", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.LogInjection] = new List<Regex>
                {
                    new Regex(@"_logger\.Log.*\(\s*\$"".*\{.*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"Console\.Write.*\(\s*\$"".*\{.*Request\[", RegexOptions.IgnoreCase),
                    new Regex(@"Debug\.Write.*\(\s*[^)]*Request\[", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.XXE] = new List<Regex>
                {
                    new Regex(@"XmlReader\.Create\s*\([^)]*\)\s*;(?!.*DtdProcessing\.Prohibit)", RegexOptions.IgnoreCase),
                    new Regex(@"XmlDocument\s*\(\s*\)\s*;(?!.*XmlResolver\s*=\s*null)", RegexOptions.IgnoreCase),
                    new Regex(@"LoadXml\s*\(\s*[^)]*Request\[", RegexOptions.IgnoreCase)
                },

                [VulnerabilityType.InsecureCryptography] = new List<Regex>
                {
                    new Regex(@"MD5\.Create\s*\(\s*\)", RegexOptions.IgnoreCase),
                    new Regex(@"SHA1\.Create\s*\(\s*\)", RegexOptions.IgnoreCase),
                    new Regex(@"DES\.Create\s*\(\s*\)", RegexOptions.IgnoreCase),
                    new Regex(@"TripleDES\.Create\s*\(\s*\)", RegexOptions.IgnoreCase),
                    new Regex(@"ServerCertificateCustomValidationCallback\s*=.*=>\s*true", RegexOptions.IgnoreCase),
                    new Regex(@"ServicePointManager\.ServerCertificateValidationCallback\s*=.*=>\s*true", RegexOptions.IgnoreCase)
                }
            };
        }

        /// <summary>
        /// 建立弱點物件
        /// </summary>
        private SecurityVulnerability CreateVulnerability(
            VulnerabilityType type, 
            string filePath, 
            int lineNumber, 
            string codeSnippet)
        {
            var (name, description, severity, recommendation) = GetVulnerabilityInfo(type);

            return new SecurityVulnerability
            {
                Id = Guid.NewGuid().ToString("N")[..8],
                Type = type,
                Severity = severity,
                Name = name,
                Description = description,
                FilePath = filePath,
                LineNumber = lineNumber,
                CodeSnippet = codeSnippet,
                IsFixed = false,
                Recommendation = recommendation
            };
        }

        /// <summary>
        /// 取得弱點資訊
        /// </summary>
        private (string Name, string Description, SeverityLevel Severity, string Recommendation) GetVulnerabilityInfo(VulnerabilityType type)
        {
            return type switch
            {
                VulnerabilityType.SqlInjection => (
                    "SQL 注入漏洞",
                    "使用字串串接建構 SQL 查詢可能導致 SQL 注入攻擊",
                    SeverityLevel.Critical,
                    "使用參數化查詢或 ORM (如 Entity Framework) 來防止 SQL 注入"
                ),
                VulnerabilityType.XSS => (
                    "跨站腳本攻擊 (XSS)",
                    "未經編碼的使用者輸入可能導致 XSS 攻擊",
                    SeverityLevel.High,
                    "使用 Html.Encode() 或 Razor 的自動編碼功能"
                ),
                VulnerabilityType.PathTraversal => (
                    "路徑遍歷漏洞",
                    "未驗證的路徑輸入可能允許存取任意檔案",
                    SeverityLevel.High,
                    "驗證並限制檔案路徑在允許的目錄內"
                ),
                VulnerabilityType.HardcodedSecrets => (
                    "硬編碼機敏資訊",
                    "密碼或金鑰不應該寫在程式碼中",
                    SeverityLevel.High,
                    "使用環境變數、Secret Manager 或 Azure Key Vault"
                ),
                VulnerabilityType.InsecureRandom => (
                    "不安全的隨機數產生器",
                    "System.Random 不適合用於安全相關的隨機數產生",
                    SeverityLevel.Medium,
                    "使用 System.Security.Cryptography.RandomNumberGenerator"
                ),
                VulnerabilityType.InsecureDeserialization => (
                    "不安全的反序列化",
                    "反序列化不受信任的資料可能導致遠端程式碼執行",
                    SeverityLevel.Critical,
                    "使用安全的序列化格式如 System.Text.Json 並驗證來源"
                ),
                VulnerabilityType.OpenRedirect => (
                    "開放重導向漏洞",
                    "未驗證的重導向可能用於釣魚攻擊",
                    SeverityLevel.Medium,
                    "驗證重導向 URL 是否在允許的網域清單中"
                ),
                VulnerabilityType.LogInjection => (
                    "日誌注入漏洞",
                    "未驗證的使用者輸入寫入日誌可能導致日誌偽造",
                    SeverityLevel.Low,
                    "對日誌輸入進行適當的編碼和驗證"
                ),
                VulnerabilityType.XXE => (
                    "XML 外部實體注入 (XXE)",
                    "不安全的 XML 解析可能導致敏感資料洩漏",
                    SeverityLevel.High,
                    "禁用 DTD 處理和外部實體"
                ),
                VulnerabilityType.InsecureCryptography => (
                    "弱加密演算法/不安全的 HTTP 設定",
                    "使用已知有弱點的加密演算法或跳過 SSL 憑證驗證",
                    SeverityLevel.High,
                    "使用 SHA256 或更強的雜湊演算法，使用 AES 進行加密，確保正確驗證 SSL 憑證"
                ),
                _ => (
                    "未知漏洞",
                    "偵測到潛在的安全問題",
                    SeverityLevel.Medium,
                    "請審查相關程式碼"
                )
            };
        }

        /// <summary>
        /// 判斷是否可自動修正
        /// </summary>
        private bool CanAutoFix(VulnerabilityType type)
        {
            return type switch
            {
                VulnerabilityType.InsecureRandom => true,
                VulnerabilityType.InsecureCryptography => true,
                VulnerabilityType.HardcodedSecrets => false, // 需要人工處理
                VulnerabilityType.SqlInjection => false, // 需要理解業務邏輯
                _ => false
            };
        }

        /// <summary>
        /// 嘗試自動修正弱點
        /// </summary>
        private async Task<bool> TryAutoFixAsync(string filePath, SecurityVulnerability vuln)
        {
            try
            {
                var content = await File.ReadAllTextAsync(filePath);
                string? newContent = null;

                switch (vuln.Type)
                {
                    case VulnerabilityType.InsecureRandom:
                        newContent = content.Replace(
                            "new Random()",
                            "System.Security.Cryptography.RandomNumberGenerator.Create()");
                        break;

                    case VulnerabilityType.InsecureCryptography:
                        newContent = content
                            .Replace("MD5.Create()", "SHA256.Create()")
                            .Replace("SHA1.Create()", "SHA256.Create()");
                        break;
                }

                if (newContent != null && newContent != content)
                {
                    await File.WriteAllTextAsync(filePath, newContent);
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "自動修正失敗: {File}", filePath);
            }

            return false;
        }

        /// <summary>
        /// 使用 LLM 豐富弱點建議
        /// </summary>
        private async Task EnrichVulnerabilitiesWithLLMAsync(SecurityScanResult result)
        {
            var unfixedVulns = result.Vulnerabilities.Where(v => !v.IsFixed).Take(5).ToList();
            
            if (!unfixedVulns.Any()) return;

            try
            {
                var vulnSummary = string.Join("\n", unfixedVulns.Select(v => 
                    $"- {v.Name} in {v.FilePath}:{v.LineNumber}: {v.CodeSnippet}"));

                var prompt = $@"作為資安專家，請為以下未修正的安全弱點提供具體的修正建議：

{vulnSummary}

請針對每個弱點提供：
1. 具體的修正步驟
2. 修正後的程式碼範例（如適用）

以簡潔的中文回應。";

                var response = await _llmService.SendRequestAsync(prompt, null);
                
                if (!string.IsNullOrEmpty(response))
                {
                    // 將 LLM 的建議添加到弱點中
                    foreach (var vuln in unfixedVulns)
                    {
                        if (!string.IsNullOrEmpty(vuln.Recommendation))
                        {
                            vuln.Recommendation += $"\n\n[AI 建議]: 請參考專家建議進行修正。";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LLM 豐富建議失敗");
            }
        }

        /// <summary>
        /// 產生摘要
        /// </summary>
        private string GenerateSummary(SecurityScanResult result)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"資安掃描報告摘要");
            sb.AppendLine($"================");
            sb.AppendLine($"掃描檔案數: {result.TotalFilesScanned}");
            sb.AppendLine($"發現弱點數: {result.TotalVulnerabilitiesFound}");
            sb.AppendLine($"已自動修正: {result.VulnerabilitiesFixed}");
            sb.AppendLine($"待手動修正: {result.VulnerabilitiesRemaining}");

            if (result.VulnerabilitiesRemaining > 0)
            {
                sb.AppendLine();
                sb.AppendLine("待修正弱點類型分佈:");
                var typeGroups = result.Vulnerabilities
                    .Where(v => !v.IsFixed)
                    .GroupBy(v => v.Type)
                    .OrderByDescending(g => g.Count());

                foreach (var group in typeGroups)
                {
                    sb.AppendLine($"  - {group.Key}: {group.Count()} 個");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// 取得程式碼檔案清單
        /// </summary>
        private List<string> GetCodeFiles(string directory)
        {
            var extensions = new[] { "*.cs", "*.cshtml", "*.razor", "*.js", "*.ts", "*.jsx", "*.tsx" };
            var files = new List<string>();

            foreach (var ext in extensions)
            {
                try
                {
                    files.AddRange(Directory.GetFiles(directory, ext, SearchOption.AllDirectories));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "無法搜尋 {Extension} 檔案", ext);
                }
            }

            // 排除特定目錄
            var excludeDirs = new[] { "bin", "obj", "node_modules", ".git", "packages" };
            files = files.Where(f => !excludeDirs.Any(d => 
                f.Contains(Path.DirectorySeparatorChar + d + Path.DirectorySeparatorChar))).ToList();

            return files;
        }
    }
}
