using System.Text;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Prompts
{
    /// <summary>
    /// 迭代修正專用的 Prompt 管理器
    /// 處理程式碼修正、錯誤修復、功能增強等迭代需求
    /// </summary>
    public static class IterationPrompts
    {
        #region 分析階段 Prompts

        /// <summary>
        /// 需求分析 Prompt - 分析使用者的修正需求
        /// </summary>
        public static string BuildRequirementAnalysisPrompt(ConversionIterateRequest request)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 程式碼修正需求分析");
            prompt.AppendLine();
            prompt.AppendLine("作為專業的程式碼分析師，請仔細分析以下修正需求並提供結構化的分析報告。");
            prompt.AppendLine();
            
            // 使用者需求
            prompt.AppendLine("## 使用者需求");
            prompt.AppendLine($"```");
            prompt.AppendLine(request.UserMessage);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            // 錯誤資訊
            if (!string.IsNullOrEmpty(request.PreviousErrors))
            {
                prompt.AppendLine("## 錯誤訊息");
                prompt.AppendLine("```");
                prompt.AppendLine(request.PreviousErrors);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }
            
            // 建置輸出
            if (!string.IsNullOrEmpty(request.BuildOutput))
            {
                prompt.AppendLine("## 建置輸出");
                prompt.AppendLine("```");
                prompt.AppendLine(request.BuildOutput);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }
            
            // 對話歷史
            if (!string.IsNullOrEmpty(request.ConversationHistory))
            {
                prompt.AppendLine("## 對話歷史");
                prompt.AppendLine("```");
                prompt.AppendLine(request.ConversationHistory);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }
            
            // 分析要求
            prompt.AppendLine("## 分析要求");
            prompt.AppendLine("請提供以下結構化分析：");
            prompt.AppendLine();
            prompt.AppendLine("### 1. 問題分類");
            prompt.AppendLine("- [ ] 編譯錯誤");
            prompt.AppendLine("- [ ] 執行時錯誤");
            prompt.AppendLine("- [ ] 功能增強");
            prompt.AppendLine("- [ ] 效能優化");
            prompt.AppendLine("- [ ] 程式碼重構");
            prompt.AppendLine("- [ ] 依賴項目問題");
            prompt.AppendLine("- [ ] 配置問題");
            prompt.AppendLine();
            prompt.AppendLine("### 2. 影響範圍");
            prompt.AppendLine("- 影響的檔案數量：");
            prompt.AppendLine("- 主要影響檔案：");
            prompt.AppendLine("- 相關聯檔案：");
            prompt.AppendLine();
            prompt.AppendLine("### 3. 修正複雜度");
            prompt.AppendLine("- [ ] 簡單（單一檔案小幅修改）");
            prompt.AppendLine("- [ ] 中等（多檔案修改或邏輯調整）");
            prompt.AppendLine("- [ ] 複雜（架構調整或大幅重構）");
            prompt.AppendLine();
            prompt.AppendLine("### 4. 修正計畫");
            prompt.AppendLine("詳細描述修正步驟和注意事項。");
            
            return prompt.ToString();
        }

        /// <summary>
        /// 程式碼結構分析 Prompt
        /// </summary>
        public static string BuildCodeStructureAnalysisPrompt(string codeStructure)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 程式碼結構分析");
            prompt.AppendLine();
            prompt.AppendLine("請分析以下程式碼結構，識別關鍵檔案和依賴關係：");
            prompt.AppendLine();
            prompt.AppendLine("## 當前程式碼結構");
            prompt.AppendLine("```");
            prompt.AppendLine(codeStructure);
            prompt.AppendLine("```");
            prompt.AppendLine();
            prompt.AppendLine("## 分析要求");
            prompt.AppendLine("1. 識別核心檔案（Controller、Model、View等）");
            prompt.AppendLine("2. 分析檔案間的依賴關係");
            prompt.AppendLine("3. 找出潛在的問題點");
            prompt.AppendLine("4. 評估修改影響範圍");
            
            return prompt.ToString();
        }

        #endregion

        #region 執行階段 Prompts

        /// <summary>
        /// 修正執行 Prompt - 基於分析結果執行程式碼修正
        /// </summary>
        public static string BuildExecutionPrompt(ConversionJob job, ConversionIterateRequest request, string analysisResult, string codeStructure)
        {
            var prompt = new StringBuilder();
            
            // 系統指令
            prompt.AppendLine("# 程式碼迭代修正執行");
            prompt.AppendLine();
            prompt.AppendLine("你是一個專業的 .NET 程式碼修正專家。基於詳細的需求分析，執行精確的程式碼修正。");
            prompt.AppendLine();
            
            // 修正原則
            prompt.AppendLine("## 修正原則");
            prompt.AppendLine("1. **精確修正**：只修改必要的部分，避免不必要的大幅度變更");
            prompt.AppendLine("2. **編譯保證**：確保修正後的程式碼能夠成功編譯");
            prompt.AppendLine("3. **功能保持**：不改變原有的業務邏輯和功能");
            prompt.AppendLine("4. **最小風險**：採用最小改動原則，降低引入新問題的風險");
            prompt.AppendLine("5. **相容性**：確保修正後的程式碼與現有程式碼相容");
            prompt.AppendLine();
            
            // 需求分析結果
            prompt.AppendLine("## 需求分析結果");
            prompt.AppendLine("```");
            prompt.AppendLine(analysisResult);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            // 程式碼結構
            prompt.AppendLine("## 當前程式碼結構");
            prompt.AppendLine("```");
            prompt.AppendLine(codeStructure);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            // 使用者具體要求
            prompt.AppendLine("## 使用者具體要求");
            prompt.AppendLine($"```");
            prompt.AppendLine(request.UserMessage);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            // 錯誤資訊（如果有）
            if (!string.IsNullOrEmpty(request.PreviousErrors))
            {
                prompt.AppendLine("## 需要修正的錯誤");
                prompt.AppendLine("```");
                prompt.AppendLine(request.PreviousErrors);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }
            
            // 建置輸出（如果有）
            if (!string.IsNullOrEmpty(request.BuildOutput))
            {
                prompt.AppendLine("## 建置輸出參考");
                prompt.AppendLine("```");
                prompt.AppendLine(request.BuildOutput);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }
            
            // 輸出要求
            prompt.AppendLine("## 輸出要求");
            prompt.AppendLine("請提供修正後的程式碼，格式要求：");
            prompt.AppendLine("1. **檔案標識**：每個檔案前標註 `=== 檔案名稱 ===`");
            prompt.AppendLine("2. **完整程式碼**：提供完整的檔案內容，不要省略");
            prompt.AppendLine("3. **修正說明**：在程式碼前簡短說明修正內容");
            prompt.AppendLine("4. **編譯檢查**：確保程式碼能夠成功編譯");
            prompt.AppendLine();
            prompt.AppendLine("範例格式：");
            prompt.AppendLine("```");
            prompt.AppendLine("修正說明：修正了 XXX 問題，添加了 YYY 功能");
            prompt.AppendLine();
            prompt.AppendLine("=== Controllers/HomeController.cs ===");
            prompt.AppendLine("// 修正後的程式碼內容");
            prompt.AppendLine("```");
            
            return prompt.ToString();
        }

        /// <summary>
        /// 錯誤修復專用 Prompt
        /// </summary>
        public static string BuildErrorFixPrompt(string errorMessage, string sourceCode, string fileName)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 錯誤修復任務");
            prompt.AppendLine();
            prompt.AppendLine("請修復以下程式碼中的錯誤：");
            prompt.AppendLine();
            
            prompt.AppendLine("## 錯誤訊息");
            prompt.AppendLine("```");
            prompt.AppendLine(errorMessage);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine($"## 問題檔案：{fileName}");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(sourceCode);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine("## 修復要求");
            prompt.AppendLine("1. 分析錯誤根本原因");
            prompt.AppendLine("2. 提供最小修正方案");
            prompt.AppendLine("3. 確保修正後能夠編譯");
            prompt.AppendLine("4. 保持原有功能不變");
            prompt.AppendLine();
            prompt.AppendLine("請直接提供修正後的完整程式碼。");
            
            return prompt.ToString();
        }

        #endregion

        #region 特定修正場景 Prompts

        /// <summary>
        /// 效能優化 Prompt
        /// </summary>
        public static string BuildPerformanceOptimizationPrompt(string sourceCode, string fileName, string performanceIssue)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 效能優化任務");
            prompt.AppendLine();
            prompt.AppendLine("請對以下程式碼進行效能優化：");
            prompt.AppendLine();
            
            prompt.AppendLine("## 效能問題描述");
            prompt.AppendLine(performanceIssue);
            prompt.AppendLine();
            
            prompt.AppendLine($"## 目標檔案：{fileName}");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(sourceCode);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine("## 優化策略");
            prompt.AppendLine("1. 使用 async/await 模式優化異步操作");
            prompt.AppendLine("2. 減少資料庫查詢次數");
            prompt.AppendLine("3. 實施快取策略");
            prompt.AppendLine("4. 優化 LINQ 查詢");
            prompt.AppendLine("5. 減少記憶體配置");
            prompt.AppendLine();
            prompt.AppendLine("請提供優化後的程式碼，並說明優化要點。");
            
            return prompt.ToString();
        }

        /// <summary>
        /// 功能增強 Prompt
        /// </summary>
        public static string BuildFeatureEnhancementPrompt(string sourceCode, string fileName, string featureRequirement)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 功能增強任務");
            prompt.AppendLine();
            prompt.AppendLine("請為以下程式碼添加新功能：");
            prompt.AppendLine();
            
            prompt.AppendLine("## 功能需求");
            prompt.AppendLine(featureRequirement);
            prompt.AppendLine();
            
            prompt.AppendLine($"## 基礎程式碼：{fileName}");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(sourceCode);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine("## 增強要求");
            prompt.AppendLine("1. 保持現有功能完整性");
            prompt.AppendLine("2. 遵循 SOLID 原則");
            prompt.AppendLine("3. 添加適當的錯誤處理");
            prompt.AppendLine("4. 包含必要的驗證邏輯");
            prompt.AppendLine("5. 確保程式碼可測試性");
            prompt.AppendLine();
            prompt.AppendLine("請提供增強後的完整程式碼。");
            
            return prompt.ToString();
        }

        /// <summary>
        /// 重構 Prompt
        /// </summary>
        public static string BuildRefactoringPrompt(string sourceCode, string fileName, string refactoringGoal)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 程式碼重構任務");
            prompt.AppendLine();
            prompt.AppendLine("請重構以下程式碼以提高程式碼品質：");
            prompt.AppendLine();
            
            prompt.AppendLine("## 重構目標");
            prompt.AppendLine(refactoringGoal);
            prompt.AppendLine();
            
            prompt.AppendLine($"## 原始程式碼：{fileName}");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(sourceCode);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine("## 重構原則");
            prompt.AppendLine("1. **可讀性**：提高程式碼可讀性和可維護性");
            prompt.AppendLine("2. **SOLID 原則**：遵循單一責任、開放封閉等原則");
            prompt.AppendLine("3. **DRY 原則**：消除重複程式碼");
            prompt.AppendLine("4. **命名規範**：使用清晰、有意義的命名");
            prompt.AppendLine("5. **方法拆分**：將大方法拆分為小的、職責單一的方法");
            prompt.AppendLine("6. **相依注入**：適當使用相依注入提高可測試性");
            prompt.AppendLine();
            prompt.AppendLine("請提供重構後的程式碼，並簡要說明重構要點。");
            
            return prompt.ToString();
        }

        #endregion

        #region 驗證階段 Prompts

        /// <summary>
        /// 修正結果驗證 Prompt
        /// </summary>
        public static string BuildValidationPrompt(string originalRequirement, string modifiedCode, string fileName)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("# 修正結果驗證");
            prompt.AppendLine();
            prompt.AppendLine("請驗證以下程式碼修正是否滿足原始需求：");
            prompt.AppendLine();
            
            prompt.AppendLine("## 原始需求");
            prompt.AppendLine("```");
            prompt.AppendLine(originalRequirement);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine($"## 修正後程式碼：{fileName}");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(modifiedCode);
            prompt.AppendLine("```");
            prompt.AppendLine();
            
            prompt.AppendLine("## 驗證檢查清單");
            prompt.AppendLine("請檢查以下項目：");
            prompt.AppendLine("- [ ] 滿足原始需求");
            prompt.AppendLine("- [ ] 程式碼能夠編譯");
            prompt.AppendLine("- [ ] 邏輯正確性");
            prompt.AppendLine("- [ ] 錯誤處理完整");
            prompt.AppendLine("- [ ] 效能合理");
            prompt.AppendLine("- [ ] 符合最佳實踐");
            prompt.AppendLine();
            prompt.AppendLine("如有問題，請提供改進建議。");
            
            return prompt.ToString();
        }

        /// <summary>
        /// 建構程式碼修正計畫提示詞
        /// </summary>
        public static string BuildModificationPlanPrompt(string analysisResult, string userMessage, string? previousErrors, string codeStructure)
        {
            return $@"
基於以下資訊生成程式碼修正計畫：

需求分析：
{analysisResult}

使用者要求：
{userMessage}

錯誤訊息：
{previousErrors ?? "無"}

程式碼結構：
{codeStructure}

請生成詳細的修正計畫，包括：
1. 需要修改的檔案清單
2. 需要新增的檔案清單
3. 需要刪除的檔案清單
4. 每個操作的具體內容
5. 修改的優先順序

重要：如果使用者要求新增檔案（例如「在M01下面新增一個空白文檔」），
請在計畫中明確包含創建新檔案的操作。

以 JSON 格式回傳，格式如下：
{{
  ""actions"": [
    {{
      ""type"": ""create"",
      ""filePath"": ""M01/新檔案.txt"",
      ""content"": ""檔案內容"",
      ""description"": ""創建新的空白文檔""
    }},
    {{
      ""type"": ""modify"",
      ""filePath"": ""現有檔案路徑"",
      ""content"": ""修改後的完整內容"",
      ""description"": ""修改描述""
    }},
    {{
      ""type"": ""delete"",
      ""filePath"": ""要刪除的檔案路徑"",
      ""description"": ""刪除原因""
    }}
  ],
  ""summary"": ""操作摘要"",
  ""risks"": [""風險描述""],
  ""notes"": [""注意事項""]
}}

支援的操作類型：
- create: 創建新檔案
- modify: 修改現有檔案  
- delete: 刪除檔案
";
        }

        #endregion
    }
}
