using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// LLM Prompt 規則服務
    /// 負責讀取和附加關鍵規則文檔到 Prompt 中
    /// </summary>
    public class LLMPromptRulesService
    {
        private readonly ILogger<LLMPromptRulesService> _logger;
        private readonly string _rulesFilePath;
        private readonly string _templatesFilePath;  // 🆕 通用程式碼模板
        private readonly string _issuesSolutionsFilePath;  // 🆕 常見問題與解決方案

        public LLMPromptRulesService(ILogger<LLMPromptRulesService> logger)
        {
            _logger = logger;
            
            // 規則檔案路徑 - 使用精簡版 (2025-11-05 優化)
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            _rulesFilePath = Path.Combine(baseDirectory, "Prompts", "LLM_CRITICAL_RULES_COMPACT.md");
            
            // 🆕 通用程式碼模板 (2025-11-11)
            _templatesFilePath = Path.Combine(baseDirectory, "Prompts", "GENERAL_CODE_TEMPLATES.md");
            
            // 🆕 常見問題與解決方案 (2025-11-27)
            _issuesSolutionsFilePath = Path.Combine(baseDirectory, "Prompts", "CODE_GENERATION_ISSUES_AND_SOLUTIONS.md");
        }

        /// <summary>
        /// 獲取完整的規則內容
        /// </summary>
        public string GetCriticalRules()
        {
            try
            {
                // 🔄 移除快取機制,每次都重新讀取 (方便開發階段修改規則)
                // 原因: 開發階段經常需要修改規則,快取會導致看不到最新內容
                if (!File.Exists(_rulesFilePath))
                {
                    _logger.LogWarning("⚠️ LLM 規則檔案不存在: {Path}", _rulesFilePath);
                    return string.Empty;
                }

                var rulesContent = File.ReadAllText(_rulesFilePath);
                _logger.LogInformation("✅ 已載入 LLM 關鍵規則文檔 (精簡版, {Length} 字元)", rulesContent.Length);
                
                return rulesContent;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 讀取 LLM 規則檔案失敗");
                return string.Empty;
            }
        }

        /// <summary>
        /// 獲取特定階段適用的規則
        /// </summary>
        /// <param name="stage">階段名稱: ArchitectAgent, BusinessAnalystAgent, UIDesignerAgent, DeveloperAgent</param>
        public string GetRulesForStage(string stage)
        {
            var fullRules = GetCriticalRules();
            
            if (string.IsNullOrEmpty(fullRules))
            {
                return string.Empty;
            }

            // 根據不同階段過濾相關規則
            switch (stage.ToLower())
            {
                case "architectagent":
                    return ExtractRelevantSections(fullRules, new[] 
                    { 
                        "1. 功能名稱精確匹配規則",
                        "7. 完整性檢查清單"
                    });
                
                case "businessanalystagent":
                    return ExtractRelevantSections(fullRules, new[] 
                    { 
                        "1. 功能名稱精確匹配規則",
                        "7. 完整性檢查清單"
                    });
                
                case "uidesigneragent":
                    return ExtractRelevantSections(fullRules, new[] 
                    { 
                        "6. UI 設計應用規則",
                        "7. 完整性檢查清單"
                    });
                
                case "developeragent":
                    // DeveloperAgent 需要所有規則
                    return fullRules;
                
                default:
                    return fullRules;
            }
        }

        /// <summary>
        /// 提取規則文檔中的特定章節
        /// </summary>
        private string ExtractRelevantSections(string fullRules, string[] sectionTitles)
        {
            try
            {
                var lines = fullRules.Split('\n');
                var relevantLines = new System.Collections.Generic.List<string>();
                
                // 添加文檔標題
                relevantLines.Add("# 🔴 LLM 程式碼生成關鍵規則 (CRITICAL RULES)");
                relevantLines.Add("");
                
                bool inRelevantSection = false;
                
                foreach (var line in lines)
                {
                    // 檢查是否是章節標題
                    if (line.StartsWith("## "))
                    {
                        var title = line.Substring(3).Trim();
                        
                        // 檢查是否是我們需要的章節
                        if (sectionTitles.Any(t => title.Contains(t)))
                        {
                            inRelevantSection = true;
                            relevantLines.Add(line);
                        }
                        else if (inRelevantSection)
                        {
                            // 遇到下一個二級標題，結束當前章節
                            inRelevantSection = false;
                        }
                    }
                    else if (inRelevantSection)
                    {
                        relevantLines.Add(line);
                    }
                }
                
                return string.Join("\n", relevantLines);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 提取規則章節失敗");
                return fullRules; // 失敗時返回完整規則
            }
        }

        /// <summary>
        /// 將規則附加到 Prompt 中
        /// </summary>
        /// <param name="originalPrompt">原始 Prompt</param>
        /// <param name="stage">階段名稱</param>
        /// <returns>附加規則後的 Prompt</returns>
        public string AppendRulesToPrompt(string originalPrompt, string stage)
        {
            var rules = GetRulesForStage(stage);
            
            if (string.IsNullOrEmpty(rules))
            {
                _logger.LogWarning("⚠️ 無法獲取 {Stage} 的規則，使用原始 Prompt", stage);
                return originalPrompt;
            }

            var enhancedPrompt = $@"{originalPrompt}

---

## 📋 關鍵規則文檔 (MUST READ)

**🔴 在開始工作之前，請仔細閱讀以下規則文檔：**

{rules}

---

**🔴 請確認您已理解並將嚴格遵守上述所有規則。**";

            _logger.LogInformation("✅ 已將規則文檔附加到 {Stage} 的 Prompt", stage);
            
            return enhancedPrompt;
        }
        
        /// <summary>
        /// 獲取通用程式碼模板 (2025-11-11 新增)
        /// </summary>
        public string GetCodeTemplates()
        {
            try
            {
                if (!File.Exists(_templatesFilePath))
                {
                    _logger.LogWarning("⚠️ 程式碼模板檔案不存在: {Path}", _templatesFilePath);
                    return string.Empty;
                }

                var templatesContent = File.ReadAllText(_templatesFilePath);
                _logger.LogInformation("✅ 已載入通用程式碼模板文檔 ({Length} 字元)", templatesContent.Length);
                
                return templatesContent;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 讀取程式碼模板檔案失敗");
                return string.Empty;
            }
        }
        
        /// <summary>
        /// 獲取常見問題與解決方案 (2025-11-27 新增)
        /// 用於在程式碼驗證失敗時提供參考
        /// </summary>
        public string GetIssuesAndSolutions()
        {
            try
            {
                if (!File.Exists(_issuesSolutionsFilePath))
                {
                    _logger.LogWarning("⚠️ 問題解決方案檔案不存在: {Path}", _issuesSolutionsFilePath);
                    return string.Empty;
                }

                var content = File.ReadAllText(_issuesSolutionsFilePath);
                _logger.LogInformation("✅ 已載入常見問題與解決方案文檔 ({Length} 字元)", content.Length);
                
                return content;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ 讀取問題解決方案檔案失敗");
                return string.Empty;
            }
        }
        
        /// <summary>
        /// 根據編譯錯誤代碼獲取相關解決方案 (2025-11-27 新增)
        /// </summary>
        /// <param name="errorCodes">錯誤代碼列表，如 CS0101, CS0246</param>
        public string GetSolutionsForErrors(string[] errorCodes)
        {
            var fullContent = GetIssuesAndSolutions();
            if (string.IsNullOrEmpty(fullContent))
            {
                return string.Empty;
            }

            var relevantSections = new System.Collections.Generic.List<string>();
            
            // 根據錯誤代碼提取相關章節
            foreach (var errorCode in errorCodes)
            {
                if (fullContent.Contains(errorCode))
                {
                    // 找到包含該錯誤代碼的章節
                    var sections = fullContent.Split(new[] { "## " }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var section in sections)
                    {
                        if (section.Contains(errorCode) && !relevantSections.Contains(section))
                        {
                            relevantSections.Add("## " + section);
                        }
                    }
                }
            }

            if (relevantSections.Count == 0)
            {
                _logger.LogInformation("未找到錯誤代碼 {ErrorCodes} 的相關解決方案", string.Join(", ", errorCodes));
                return string.Empty;
            }

            _logger.LogInformation("✅ 找到 {Count} 個相關問題解決方案", relevantSections.Count);
            return string.Join("\n\n", relevantSections);
        }
        
        /// <summary>
        /// 將規則和模板一起附加到 Prompt (2025-11-11 新增)
        /// </summary>
        public string AppendRulesAndTemplatesToPrompt(string originalPrompt, string stage)
        {
            var rules = GetRulesForStage(stage);
            var templates = stage.ToLower() == "developeragent" ? GetCodeTemplates() : string.Empty;
            
            if (string.IsNullOrEmpty(rules) && string.IsNullOrEmpty(templates))
            {
                _logger.LogWarning("⚠️ 無法獲取 {Stage} 的規則和模板，使用原始 Prompt", stage);
                return originalPrompt;
            }

            var sections = new System.Collections.Generic.List<string>();
            
            if (!string.IsNullOrEmpty(rules))
            {
                sections.Add($@"## 📋 關鍵規則文檔 (MUST READ)

**🔴 在開始工作之前，請仔細閱讀以下規則文檔：**

{rules}");
            }
            
            if (!string.IsNullOrEmpty(templates))
            {
                sections.Add($@"## 📋 通用程式碼模板 (CODE TEMPLATES)

**🔴 請參考以下成功範例的程式碼模板：**

{templates}");
            }

            var enhancedPrompt = $@"{originalPrompt}

---

{string.Join("\n\n---\n\n", sections)}

---

**🔴 請確認您已理解並將嚴格遵守上述所有規則和模板。**";

            _logger.LogInformation("✅ 已將規則文檔和模板附加到 {Stage} 的 Prompt", stage);
            
            return enhancedPrompt;
        }
    }
}
