using System;
using System.Text;

namespace CodeUpdateAIBackEnd.Prompts
{
    /// <summary>
    /// Provides lightweight prompt helpers for common code related requests outside of the full conversion workflow.
    /// These helpers generate English instructions that can be sent to an LLM.
    /// </summary>
    public static class CodePrompts
    {
        /// <summary>
        /// Generic system message used by ad-hoc code refinement tasks.
        /// </summary>
        public const string SystemInstruction = @"
You are a senior C# engineer tasked with improving existing code bases.
- Always preserve the original behaviour unless the user explicitly asks for changes.
- Prefer modern C# 12 constructs when they improve clarity and safety.
- Produce compilable code snippets; do not add placeholders such as TODO.
- Respond only with the requested source code or analysis. Avoid meta commentary.
";

        /// <summary>
        /// Builds a prompt that asks the model to refactor a snippet with a specific goal.
        /// </summary>
        public static string BuildRefactorPrompt(string sourceCode, string refactorGoal, string? additionalConstraints = null)
        {
            if (string.IsNullOrWhiteSpace(sourceCode))
            {
                throw new ArgumentException("Source code must be provided.", nameof(sourceCode));
            }

            if (string.IsNullOrWhiteSpace(refactorGoal))
            {
                throw new ArgumentException("A refactor goal is required.", nameof(refactorGoal));
            }

            var prompt = new StringBuilder();
            prompt.AppendLine(SystemInstruction);
            prompt.AppendLine();
            prompt.AppendLine("## Refactor objective");
            prompt.AppendLine(refactorGoal.Trim());

            if (!string.IsNullOrWhiteSpace(additionalConstraints))
            {
                prompt.AppendLine();
                prompt.AppendLine("## Additional constraints");
                prompt.AppendLine(additionalConstraints.Trim());
            }

            prompt.AppendLine();
            prompt.AppendLine("## Current code");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(sourceCode.Trim());
            prompt.AppendLine("```");
            prompt.AppendLine();
            prompt.AppendLine("## Output requirements");
            prompt.AppendLine("- Return the full refactored code block.");
            prompt.AppendLine("- Preserve public APIs and behaviour unless changes were requested.");
            prompt.AppendLine("- Ensure the code compiles without further edits.");

            return prompt.ToString();
        }

        /// <summary>
        /// Builds a prompt instructing the model to diagnose and fix a bug.
        /// </summary>
        public static string BuildBugFixPrompt(string failingScenario, string sourceCode)
        {
            if (string.IsNullOrWhiteSpace(failingScenario))
            {
                throw new ArgumentException("Failing scenario must be provided.", nameof(failingScenario));
            }

            if (string.IsNullOrWhiteSpace(sourceCode))
            {
                throw new ArgumentException("Source code must be provided.", nameof(sourceCode));
            }

            var prompt = new StringBuilder();
            prompt.AppendLine(SystemInstruction);
            prompt.AppendLine();
            prompt.AppendLine("## Bug description");
            prompt.AppendLine(failingScenario.Trim());
            prompt.AppendLine();
            prompt.AppendLine("## Current implementation");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(sourceCode.Trim());
            prompt.AppendLine("```");
            prompt.AppendLine();
            prompt.AppendLine("## Expected output");
            prompt.AppendLine("Return the corrected code and briefly explain the fix in one or two sentences.");
            prompt.AppendLine("Ensure the fix addresses the failing scenario without breaking other behaviour.");

            return prompt.ToString();
        }

        /// <summary>
        /// Builds a prompt for documenting a code block with XML comments or summaries.
        /// </summary>
        public static string BuildDocumentationPrompt(string codeSnippet, string documentationGoal = "Add clear XML documentation to public APIs.")
        {
            if (string.IsNullOrWhiteSpace(codeSnippet))
            {
                throw new ArgumentException("Code snippet must be provided.", nameof(codeSnippet));
            }

            var prompt = new StringBuilder();
            prompt.AppendLine(SystemInstruction);
            prompt.AppendLine();
            prompt.AppendLine("## Documentation goal");
            prompt.AppendLine(documentationGoal.Trim());
            prompt.AppendLine();

            prompt.AppendLine("## Code to document");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(codeSnippet.Trim());
            prompt.AppendLine("```");
            prompt.AppendLine();
            prompt.AppendLine("## Output requirements");
            prompt.AppendLine("- Return the code with XML documentation comments included.");
            prompt.AppendLine("- Keep line length reasonable (wrap at ~110 characters).");
            prompt.AppendLine("- Focus on describing intent, parameters, return values, and edge cases.");

            return prompt.ToString();
        }

        /// <summary>
        /// Builds a prompt that asks the model to summarise the difference between two versions of a file.
        /// </summary>
        public static string BuildDiffSummaryPrompt(string originalCode, string updatedCode)
        {
            if (string.IsNullOrWhiteSpace(originalCode))
            {
                throw new ArgumentException("Original code must be provided.", nameof(originalCode));
            }

            if (string.IsNullOrWhiteSpace(updatedCode))
            {
                throw new ArgumentException("Updated code must be provided.", nameof(updatedCode));
            }

            var prompt = new StringBuilder();
            prompt.AppendLine("# Summarise Code Changes");
            prompt.AppendLine();
            prompt.AppendLine("## Original version");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(originalCode.Trim());
            prompt.AppendLine("```");
            prompt.AppendLine();

            prompt.AppendLine("## Updated version");
            prompt.AppendLine("```csharp");
            prompt.AppendLine(updatedCode.Trim());
            prompt.AppendLine("```");
            prompt.AppendLine();

            prompt.AppendLine("## Expected summary");
            prompt.AppendLine("- Bullet list of the most important changes.");
            prompt.AppendLine("- Mention any behaviour differences or risk areas.");
            prompt.AppendLine("- Keep the summary under 150 words.");

            return prompt.ToString();
        }
    }
}
