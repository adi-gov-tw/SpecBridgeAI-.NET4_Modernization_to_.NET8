using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Linq;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    public class SystemDesignDocumentService : ISystemDesignDocumentService
    {
        public async Task<string> GenerateSystemDesignDocument(List<FileAnalysisResult> analysisResults)
        {
            StringBuilder sb = new();

            sb.AppendLine("# 系統設計文件");
            sb.AppendLine();
            sb.AppendLine("這份文件是基於程式碼分析結果自動生成的系統設計概述。");
            sb.AppendLine();

            // 1. 系統概述 (System Overview)
            sb.AppendLine("## 1. 系統概述");
            sb.AppendLine("本系統旨在提供..."); // Placeholder, needs more intelligent summary
            sb.AppendLine();

            // 2. 模組設計 (Module Design)
            sb.AppendLine("## 2. 模組設計");
            sb.AppendLine("### 2.1 控制器 (Controllers)");
            foreach (var result in analysisResults.Where(r => r.ArchitecturalRole != null && r.ArchitecturalRole.Contains("控制器")))
            {
                sb.AppendLine($"#### {result.FileName}");
                sb.AppendLine($"- **角色:** {result.ArchitecturalRole}");
                sb.AppendLine($"- **摘要:** {result.ClassSummary}");
                if (result.Methods != null && result.Methods.Count != 0)
                {
                    sb.AppendLine("  - **方法:**");
                    foreach (var method in result.Methods)
                    {
                        sb.AppendLine($"    - `{method.MethodSignature}`: {method.Summary}");
                    }
                }
                sb.AppendLine();
            }

            sb.AppendLine("### 2.2 服務 (Services)");
            foreach (var result in analysisResults.Where(r =>
                         r.ArchitecturalRole is not null &&
                         (r.ArchitecturalRole.Contains("服務") || r.ArchitecturalRole.Contains("Service"))))
            {
                sb.AppendLine($"#### {result.FileName}");
                sb.AppendLine($"- **角色:** {result.ArchitecturalRole}");
                sb.AppendLine($"- **摘要:** {result.ClassSummary}");
                if (result.Methods != null && result.Methods.Any())
                {
                    sb.AppendLine("  - **方法:**");
                    foreach (var method in result.Methods)
                    {
                        sb.AppendLine($"    - `{method.MethodSignature}`: {method.Summary}");
                    }
                }
                sb.AppendLine();
            }

            sb.AppendLine("### 2.3 模型 (Models)");
            foreach (var result in analysisResults.Where(r =>
                         r.ArchitecturalRole is not null &&
                         (r.ArchitecturalRole.Contains("模型") || r.ArchitecturalRole.Contains("Model"))))
            {
                sb.AppendLine($"#### {result.FileName}");
                sb.AppendLine($"- **角色:** {result.ArchitecturalRole}");
                sb.AppendLine($"- **摘要:** {result.ClassSummary}");
                sb.AppendLine();
            }

            // 3. 品質考量 (Quality Considerations)
            sb.AppendLine("## 3. 品質考量");
            foreach (var result in analysisResults.Where(r => r.QualityAnalysis is not null))
            {
                var quality = result.QualityAnalysis!;
                sb.AppendLine($"### {result.FileName}");
                sb.AppendLine($"- **可讀性:** {quality.Readability}");
                sb.AppendLine($"- **可維護性:** {quality.Maintainability}");
                sb.AppendLine($"- **安全性:** {quality.Security}");
                sb.AppendLine($"- **最佳實踐:** {quality.BestPractices}");
                sb.AppendLine();
            }

            // 4. 錯誤與跳過檔案 (Errors and Skipped Files)
            sb.AppendLine("## 4. 錯誤與跳過檔案");
            foreach (var result in analysisResults.Where(r => !string.IsNullOrEmpty(r.ErrorMessage)))
            {
                sb.AppendLine($"- **檔案:** {result.FileName}");
                sb.AppendLine($"  - **錯誤訊息:** {result.ErrorMessage}");
                sb.AppendLine();
            }


            return await Task.FromResult(sb.ToString());
        }
    }
}
