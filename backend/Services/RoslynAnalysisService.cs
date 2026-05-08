using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models; // Added for CSharpAnalysisResult
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    public class RoslynAnalysisService : IRoslynAnalysisService
    {
        private readonly ILogger<RoslynAnalysisService> _logger;

        public RoslynAnalysisService(ILogger<RoslynAnalysisService> logger)
        {
            _logger = logger;
        }

        public async Task<CSharpAnalysisResult> AnalyzeCSharpFile(string fileName, string fileContent)
        {
            var result = new CSharpAnalysisResult();
            try
            {
                SyntaxTree tree = CSharpSyntaxTree.ParseText(fileContent);
                CompilationUnitSyntax root = tree.GetCompilationUnitRoot();

                // Line Count
                result.LineCount = root.GetText().Lines.Count;

                // Classes
                result.Classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                                   .Select(c => c.Identifier.Text)
                                   .ToList();

                // Comment Ratio (simplified calculation for now)
                // This is a basic approximation. A more accurate calculation would involve
                // analyzing trivia for comments and comparing with total lines of code.
                int totalLines = result.LineCount;
                int commentLines = root.DescendantTrivia()
                                       .Count(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
                                                   t.IsKind(SyntaxKind.MultiLineCommentTrivia));
                result.CommentRatio = totalLines > 0 ? (double)commentLines / totalLines : 0.0;


                // Code Snippet (first 500 characters or less if file is smaller)
                result.CodeSnippet = fileContent.Length > 500 ? fileContent.Substring(0, 500) + "..." : fileContent;

                // Summary
                StringBuilder summaryBuilder = new StringBuilder();
                var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().ToList();

                summaryBuilder.AppendLine($"File: {fileName}");
                summaryBuilder.AppendLine($"Total Lines: {result.LineCount}");
                summaryBuilder.AppendLine($"Classes Found: {string.Join(", ", result.Classes)}");
                summaryBuilder.AppendLine($"Comment Ratio: {result.CommentRatio:P2}"); // Formatted as percentage

                if (methods.Any())
                {
                    summaryBuilder.AppendLine($"Methods Found: {methods.Count}");
                    foreach (var method in methods)
                    {
                        var lineSpan = method.GetLocation().GetLineSpan();
                        int startLine = lineSpan.StartLinePosition.Line + 1;
                        int endLine = lineSpan.EndLinePosition.Line + 1;
                        int methodLineCount = endLine - startLine + 1;
                        summaryBuilder.AppendLine($"  - Method: {method.Identifier.Text} (Lines: {startLine}-{endLine}, Length: {methodLineCount})");
                        if (methodLineCount > 50)
                        {
                            summaryBuilder.AppendLine("    ⚠️ Suggestion: Method exceeds 50 lines. Consider refactoring.");
                        }
                    }
                }
                else
                {
                    summaryBuilder.AppendLine("No methods found in this file.");
                }

                // Overall Conclusion
                if (methods.Count > 10)
                {
                    summaryBuilder.AppendLine("Overall Conclusion: This file seems to have many methods, potentially indicating multiple responsibilities.");
                }
                else if (methods.Any(m => (m.GetLocation().GetLineSpan().EndLinePosition.Line + 1) - (m.GetLocation().GetLineSpan().StartLinePosition.Line + 1) + 1 > 50))
                {
                    summaryBuilder.AppendLine("Overall Conclusion: Some methods are quite long, suggesting potential for refactoring.");
                }
                else
                {
                    summaryBuilder.AppendLine("Overall Conclusion: This file appears to be well-structured based on method length and count.");
                }

                result.Summary = summaryBuilder.ToString();

                await Task.CompletedTask;
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error analyzing C# file {fileName}");
                // Return a default/empty result in case of error
                result.Summary = $"Analysis failed for {Path.GetFileName(fileName)}: 內部錯誤";
                result.ErrorMessage = "分析失敗，請查看伺服器日誌";
                return result;
            }
        }
    }
}