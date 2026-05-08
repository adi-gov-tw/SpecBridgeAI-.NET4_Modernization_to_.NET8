using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Prompts
{
    /// <summary>
    /// Provides prompt templates that guide the LLM through the .NET Framework to .NET 8 migration workflow.
    /// </summary>
    public static class CodeConversionPrompts
    {
        #region Helpers

        private static string GetProjectNamespace(ConversionJob job)
        {
            if (!string.IsNullOrEmpty(job.ExtractedProjectName) &&
                !string.Equals(job.ExtractedProjectName, ConversionUploadRequest.DefaultProjectName, StringComparison.Ordinal))
            {
                return job.ExtractedProjectName;
            }

            if (!string.IsNullOrEmpty(job.Settings?.ProjectName))
            {
                return job.Settings.ProjectName;
            }

            return ConversionUploadRequest.DefaultProjectName;
        }

        private static string GetFolderType(string filePath)
        {
            var path = filePath.Replace('\\', '/').ToLowerInvariant();

            if (path.Contains("/controllers/"))
                return "Controllers";
            if (path.Contains("/models/"))
                return "Models";
            if (path.Contains("/views/"))
                return "Razor Views";
            if (path.Contains("/wwwroot/"))
                return "Static Assets";
            if (path.EndsWith(".csproj", StringComparison.Ordinal))
                return "Project Files";
            if (path.EndsWith("program.cs", StringComparison.Ordinal) || path.EndsWith("startup.cs", StringComparison.Ordinal))
                return "Entry Points";
            if (path.EndsWith(".json", StringComparison.Ordinal))
                return "Configuration";

            return "Other";
        }

        #endregion

        #region System Instruction

        public static string SystemInstruction => @"
You are a senior .NET engineer responsible for upgrading legacy .NET Framework solutions to ASP.NET Core on .NET 8.

Your responsibilities:
- Guarantee the produced code builds successfully on .NET 8 using SDK style projects.
- Preserve existing behaviour while modernising syntax only when it is safe and readable.
- Focus on controllers, Razor views, configuration files and supporting project files. Do not generate unit tests.
- Migrate configuration data from web.config into appsettings.json + environment specific files.
- Always provide the full updated source file in your response.
- Prefer idiomatic C# 12 features (file-scoped namespaces, expression-bodied members, pattern matching) when they improve clarity.
";

        #endregion

        #region Conversion Prompts

        public static string BuildConversionPrompt(ConvertedFile file, ConversionJob job)
        {
            var prompt = new StringBuilder();
            var settings = job.Settings;

            prompt.AppendLine(SystemInstruction);
            prompt.AppendLine();

            prompt.AppendLine("## Conversion Requirements");
            prompt.AppendLine($"- Target runtime: ASP.NET Core on .NET 8 ({settings?.OutputFormat ?? "MVC"}).");
            prompt.AppendLine("- Use SDK style projects and modern dependency injection.");
            prompt.AppendLine("- Keep behaviour identical unless explicitly instructed to improve it.");
            prompt.AppendLine("- Never introduce unit or integration tests.");
            prompt.AppendLine("- Return compilable C# code with the proper namespace.");
            prompt.AppendLine("- If the original file was part of web.config, migrate the configuration to appsettings.json.");

            if (settings?.PreserveComments == true)
            {
                prompt.AppendLine("- Preserve existing comments whenever they add context.");
            }

            if (settings?.ModernizeCode == true)
            {
                prompt.AppendLine("- Modernise syntax to current C# patterns (file-scoped namespaces, using directives, etc.).");
            }

            prompt.AppendLine();
            AppendReferenceInformation(prompt, job);
            AppendFileSpecificInstructions(prompt, file, job);

            prompt.AppendLine("## Source File");
            prompt.AppendLine($"- Path: {file.OriginalPath}");
            prompt.AppendLine($"- Language: {file.Language}");
            prompt.AppendLine();
            prompt.AppendLine("```");
            prompt.AppendLine(file.ConvertedContent ?? string.Empty);
            prompt.AppendLine("```");
            prompt.AppendLine();

            prompt.AppendLine("## Output Guidelines");
            prompt.AppendLine("1. Return only the final source code. Do not wrap it with explanations.");
            prompt.AppendLine("2. If you create additional files, clearly label each section with `=== relative/path ===`.");
            prompt.AppendLine("3. Ensure the file compiles without additional manual edits.");
            prompt.AppendLine("4. Keep namespaces consistent with the project structure.");

            return prompt.ToString();
        }

        public static string BuildDiagnosisPrompt(ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine("# .NET Upgrade Diagnostic Checklist");
            prompt.AppendLine();
            prompt.AppendLine("You are reviewing an extracted project after an automated conversion.");
            prompt.AppendLine("Identify missing files, malformed content, or dependencies that prevent a successful build.");
            prompt.AppendLine();

            prompt.AppendLine("## Areas to Inspect");
            prompt.AppendLine("1. Project completeness (Program.cs, csproj files, configuration, wwwroot).");
            prompt.AppendLine("2. Invalid or mixed file content (Razor mixed with C#, malformed XML, dangling markup).");
            prompt.AppendLine("3. Dependency issues: missing packages, incorrect versions, obsolete references.");

            if (job.ConvertedFiles?.Any() == true)
            {
                prompt.AppendLine();
                prompt.AppendLine("## Sample of Converted Files");
                foreach (var file in job.ConvertedFiles.Take(20))
                {
                    prompt.AppendLine($"- {file.OriginalPath} ({file.Language})");
                    if (!string.IsNullOrEmpty(file.Error))
                    {
                        prompt.AppendLine($"  Error: {file.Error}");
                    }
                }

                if (job.ConvertedFiles.Count > 20)
                {
                    prompt.AppendLine($"- ... {job.ConvertedFiles.Count - 20} additional files omitted for brevity.");
                }
            }

            prompt.AppendLine();
            prompt.AppendLine("## Expected Output");
            prompt.AppendLine("Provide a structured report that contains:");
            prompt.AppendLine("1. A bullet list of identified problems grouped by severity.");
            prompt.AppendLine("2. Root cause analysis for each problem.");
            prompt.AppendLine("3. Concrete remediation steps.");
            prompt.AppendLine("4. Any follow-up validations or build steps you expect to run.");

            return prompt.ToString();
        }

        public static string BuildStructureAnalysisPrompt(ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine("# ASP.NET Core MVC Structure Review");
            prompt.AppendLine();
            prompt.AppendLine("Validate whether the extracted project satisfies the typical ASP.NET Core MVC layout.");
            prompt.AppendLine();

            prompt.AppendLine("## Checklist");
            prompt.AppendLine("- [ ] SDK style csproj targeting net8.0.");
            prompt.AppendLine("- [ ] Program.cs present and bootstrapping the application.");
            prompt.AppendLine("- [ ] appsettings.json and appsettings.Development.json exist.");
            prompt.AppendLine("- [ ] Controllers/, Models/, Views/ folders are populated.");
            prompt.AppendLine("- [ ] Views/_ViewImports.cshtml, Views/_ViewStart.cshtml and Views/Shared/_Layout.cshtml exist.");
            prompt.AppendLine("- [ ] wwwroot/ contains CSS/JS assets.");
            prompt.AppendLine();

            prompt.AppendLine("## Files discovered during extraction");
            if (job.ConvertedFiles?.Any() == true)
            {
                var grouped = job.ConvertedFiles.GroupBy(f => GetFolderType(f.OriginalPath));
                foreach (var group in grouped)
                {
                    prompt.AppendLine($"### {group.Key}");
                    foreach (var file in group.Take(10))
                    {
                        var status = string.IsNullOrEmpty(file.Error) ? "[OK]" : "[ISSUE]";
                        prompt.AppendLine($"{status} {file.OriginalPath}");
                        if (!string.IsNullOrEmpty(file.Error))
                        {
                            prompt.AppendLine($"    {file.Error}");
                        }
                    }

                    if (group.Count() > 10)
                    {
                        prompt.AppendLine($"    ... {group.Count() - 10} additional files omitted.");
                    }

                    prompt.AppendLine();
                }
            }

            prompt.AppendLine("## Deliverables");
            prompt.AppendLine("1. Score the overall completeness from 1 to 10.");
            prompt.AppendLine("2. List all missing mandatory files.");
            prompt.AppendLine("3. Highlight problematic files that require manual cleanup.");
            prompt.AppendLine("4. Recommend concrete actions to reach a compilable MVC project.");

            return prompt.ToString();
        }

        public static string BuildContentSeparationPrompt(ConvertedFile file)
        {
            var prompt = new StringBuilder();
            prompt.AppendLine("# Mixed Content Separation Task");
            prompt.AppendLine();
            prompt.AppendLine("The file below mixes multiple responsibilities (controller logic, view markup, models, etc.).");
            prompt.AppendLine("Split the content into individual files using the correct language for each part.");
            prompt.AppendLine();

            prompt.AppendLine("## Original Content");
            prompt.AppendLine("```");
            prompt.AppendLine(file.ConvertedContent ?? string.Empty);
            prompt.AppendLine("```");
            prompt.AppendLine();

            prompt.AppendLine("## Output Format");
            prompt.AppendLine("Describe each extracted file using the following convention:");
            prompt.AppendLine("```");
            prompt.AppendLine("=== Controllers/HomeController.cs ===");
            prompt.AppendLine("// C# controller implementation");
            prompt.AppendLine();
            prompt.AppendLine("=== Views/Home/Index.cshtml ===");
            prompt.AppendLine("<!-- Razor markup -->");
            prompt.AppendLine("```");
            prompt.AppendLine();
            prompt.AppendLine("Keep only the necessary code, discard comments that are not relevant and ensure each file compiles on its own.");

            return prompt.ToString();
        }

        public static string BuildMissingFilesCreationPrompt(ConversionJob job, List<string> missingFiles)
        {
            var prompt = new StringBuilder();
            var projectNamespace = GetProjectNamespace(job);

            prompt.AppendLine("# Create Missing .NET 8 Files");
            prompt.AppendLine();
            prompt.AppendLine("Generate the required scaffolding for the missing files listed below.");
            prompt.AppendLine();

            prompt.AppendLine("## Files to generate");
            foreach (var file in missingFiles)
            {
                prompt.AppendLine($"- {file}");
            }

            prompt.AppendLine();
            prompt.AppendLine("## Guidelines");
            prompt.AppendLine($"- Use namespace `{projectNamespace}` (or a child namespace) that matches the folder structure.");
            prompt.AppendLine("- Target framework: net8.0.");
            prompt.AppendLine("- Use minimal boilerplate while keeping the files compilable.");
            prompt.AppendLine("- Do not add tests or sample data.");

            return prompt.ToString();
        }

        public static string BuildSystematicCleanupPrompt(ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine("# Codebase Cleanup Plan");
            prompt.AppendLine();
            prompt.AppendLine("Design a cleanup plan for the converted project focusing on:");
            prompt.AppendLine("- Removing duplicated files or legacy artifacts.");
            prompt.AppendLine("- Aligning namespace conventions.");
            prompt.AppendLine("- Normalising Razor formatting (one file = one responsibility).");
            prompt.AppendLine("- Consolidating configuration and connection strings.");
            prompt.AppendLine();

            if (job.ConvertedFiles?.Any(f => !string.IsNullOrEmpty(f.Error)) == true)
            {
                prompt.AppendLine("## Files flagged during conversion");
                foreach (var file in job.ConvertedFiles.Where(f => !string.IsNullOrEmpty(f.Error)).Take(15))
                {
                    prompt.AppendLine($"- {file.OriginalPath}: {file.Error}");
                }

                prompt.AppendLine();
            }

            prompt.AppendLine("## Deliverables");
            prompt.AppendLine("1. High level cleanup goals.");
            prompt.AppendLine("2. File-by-file checklist grouped by category.");
            prompt.AppendLine("3. Verification steps to run after the cleanup (build, run, format).");

            return prompt.ToString();
        }

        #endregion

        #region Iteration Prompts

        public static string BuildIterationAnalysisPrompt(ConversionIterateRequest request)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine("# Iteration Analysis");
            prompt.AppendLine();
            prompt.AppendLine("Review the request below and outline the corrections that should be applied in the next iteration.");
            prompt.AppendLine();

            prompt.AppendLine("## User Request");
            prompt.AppendLine(request.UserMessage ?? string.Empty);
            prompt.AppendLine();

            if (!string.IsNullOrEmpty(request.PreviousErrors))
            {
                prompt.AppendLine("## Compilation / Runtime Errors");
                prompt.AppendLine("```");
                prompt.AppendLine(request.PreviousErrors);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }

            if (!string.IsNullOrEmpty(request.BuildOutput))
            {
                prompt.AppendLine("## Build Output");
                prompt.AppendLine("```");
                prompt.AppendLine(request.BuildOutput);
                prompt.AppendLine("```");
                prompt.AppendLine();
            }

            if (!string.IsNullOrEmpty(request.ConversationHistory))
            {
                prompt.AppendLine("## Conversation History");
                prompt.AppendLine(request.ConversationHistory);
                prompt.AppendLine();
            }

            prompt.AppendLine("## Expected Analysis");
            prompt.AppendLine("1. Categorise the problem (compilation error, runtime behaviour, refactor, polish, etc.).");
            prompt.AppendLine("2. List the impacted files or components.");
            prompt.AppendLine("3. Describe the minimal code changes required.");
            prompt.AppendLine("4. Mention the validation steps after the fix.");

            return prompt.ToString();
        }

        public static string BuildIterationExecutionPrompt(
            ConversionJob job,
            ConversionIterateRequest request,
            string analysisResult,
            string codeStructure)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine(SystemInstruction);
            prompt.AppendLine();

            prompt.AppendLine("## Iteration Task");
            prompt.AppendLine("Apply the requested changes without breaking previously working behaviour.");
            prompt.AppendLine();

            prompt.AppendLine("### Summary of required changes");
            prompt.AppendLine(analysisResult);
            prompt.AppendLine();

            prompt.AppendLine("### Relevant code snapshot");
            prompt.AppendLine("```");
            prompt.AppendLine(codeStructure ?? string.Empty);
            prompt.AppendLine("```");
            prompt.AppendLine();

            prompt.AppendLine("### User request");
            prompt.AppendLine(request.UserMessage ?? string.Empty);
            prompt.AppendLine();

            prompt.AppendLine("### Constraints");
            prompt.AppendLine("1. Modify only what is necessary to satisfy the request.");
            prompt.AppendLine("2. Keep the project compatible with .NET 8.");
            prompt.AppendLine("3. Maintain existing business logic.");
            prompt.AppendLine("4. The output must compile without additional edits.");

            return prompt.ToString();
        }

        #endregion

        #region File-type Prompts

        public static string BuildWebConfigConversionPrompt(string webConfigContent, ConversionJob job)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine("# Web.config to appsettings.json Migration");
            prompt.AppendLine();
            prompt.AppendLine("Convert the configuration below into .NET 8 format.");
            prompt.AppendLine();

            prompt.AppendLine("## web.config");
            prompt.AppendLine("```xml");
            prompt.AppendLine(webConfigContent ?? string.Empty);
            prompt.AppendLine("```");
            prompt.AppendLine();

            prompt.AppendLine("## Deliverables");
            prompt.AppendLine("1. appsettings.json");
            prompt.AppendLine("2. appsettings.Development.json (if any development overrides exist).");
            prompt.AppendLine("3. appsettings.Production.json (if production overrides exist).");
            prompt.AppendLine("4. Any Program.cs / builder.Services updates required.");

            return prompt.ToString();
        }

        public static string BuildProjectFileGenerationPrompt(ConversionJob job, List<string> existingFiles)
        {
            var prompt = new StringBuilder();
            var settings = job.Settings;

            prompt.AppendLine("# Generate .NET 8 Project Scaffolding");
            prompt.AppendLine();
            prompt.AppendLine("Create the minimal set of project files required to run the converted solution.");
            prompt.AppendLine();

            prompt.AppendLine("## Known files");
            foreach (var file in existingFiles)
            {
                prompt.AppendLine($"- {file}");
            }

            prompt.AppendLine();
            prompt.AppendLine($"Output format: {settings?.OutputFormat ?? "MVC"}");
            prompt.AppendLine($"Modernise code: {settings?.ModernizeCode ?? false}");
            prompt.AppendLine();

            prompt.AppendLine("## Required files");
            prompt.AppendLine("1. Project file (.csproj) targeting net8.0.");
            prompt.AppendLine("2. Program.cs entry point.");
            prompt.AppendLine("3. appsettings.json and optional environment overrides.");
            prompt.AppendLine("4. GlobalUsings.cs if helpful to reduce boilerplate.");
            prompt.AppendLine("5. Any other supporting files referenced by the converted code.");

            return prompt.ToString();
        }

        #endregion

        #region Append helpers

        private static void AppendReferenceInformation(StringBuilder prompt, ConversionJob job)
        {
            if (!string.IsNullOrEmpty(job.SystemArchitectureAnalysis))
            {
                prompt.AppendLine("## System Architecture Context");
                prompt.AppendLine(job.SystemArchitectureAnalysis.Length > 3000
                    ? job.SystemArchitectureAnalysis.Substring(0, 3000) + "..."
                    : job.SystemArchitectureAnalysis);
                prompt.AppendLine();
            }

            if (!string.IsNullOrEmpty(job.SaDocumentContent))
            {
                prompt.AppendLine("## Solution Architecture Document Excerpt");
                prompt.AppendLine(job.SaDocumentContent.Length > 2000
                    ? job.SaDocumentContent.Substring(0, 2000) + "..."
                    : job.SaDocumentContent);
                prompt.AppendLine();
            }

            if (!string.IsNullOrEmpty(job.IntermediateJsonContent))
            {
                prompt.AppendLine("## Extraction Summary (JSON)");
                prompt.AppendLine(job.IntermediateJsonContent.Length > 1000
                    ? job.IntermediateJsonContent.Substring(0, 1000) + "..."
                    : job.IntermediateJsonContent);
                prompt.AppendLine();
            }
        }

        private static void AppendFileSpecificInstructions(StringBuilder prompt, ConvertedFile file, ConversionJob job)
        {
            if (file.OriginalPath.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            {
                AppendRazorViewInstructions(prompt, job);
            }
            else if (string.Equals(file.Language, "C#", StringComparison.OrdinalIgnoreCase) &&
                     (file.OriginalPath.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
                      file.OriginalPath.EndsWith("Controller.cs", StringComparison.OrdinalIgnoreCase)))
            {
                AppendControllerInstructions(prompt, job);
            }
            else if (file.OriginalPath.EndsWith("web.config", StringComparison.OrdinalIgnoreCase))
            {
                AppendWebConfigInstructions(prompt);
            }
            else if (file.OriginalPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                AppendProjectFileInstructions(prompt);
            }

            prompt.AppendLine();
        }

        private static void AppendRazorViewInstructions(StringBuilder prompt, ConversionJob job)
        {
            var format = job.Settings?.OutputFormat ?? "MVC";
            prompt.AppendLine("## Razor View Guidance");

            if (string.Equals(format, "Razor Pages", StringComparison.OrdinalIgnoreCase))
            {
                prompt.AppendLine("- Convert MVC views into Razor Pages (PageModel + .cshtml).");
                prompt.AppendLine("- Replace ViewBag/ViewData with strongly typed PageModel properties.");
                prompt.AppendLine("- Use `<form method=\"post\">` instead of Html.BeginForm.");
                prompt.AppendLine("- Replace `@Html.ActionLink` with `<a asp-page=\"...\">` helpers.");
                prompt.AppendLine("- Add the `@page` directive to page entry files.");
            }
            else
            {
                prompt.AppendLine("- Keep MVC views but make them compatible with ASP.NET Core 8.");
                prompt.AppendLine("- Ensure `@model` references correct namespaces.");
                prompt.AppendLine("- Prefer Tag Helpers (`asp-for`, `asp-action`, `asp-controller`).");
                prompt.AppendLine("- Remove `System.Web` dependencies.");
            }
        }

        private static void AppendControllerInstructions(StringBuilder prompt, ConversionJob job)
        {
            var format = job.Settings?.OutputFormat ?? "MVC";
            prompt.AppendLine("## Controller Guidance");

            if (string.Equals(format, "Razor Pages", StringComparison.OrdinalIgnoreCase))
            {
                prompt.AppendLine("- Controllers should be converted to Razor PageModel classes.");
                prompt.AppendLine("- Map actions to OnGet/OnPost handlers.");
                prompt.AppendLine("- Replace `View()` with `Page()` or redirects appropriate for Razor Pages.");
            }
            else
            {
                prompt.AppendLine("- Inherit from `Controller` in `Microsoft.AspNetCore.Mvc`.");
                prompt.AppendLine("- Return `IActionResult` (or `Task<IActionResult>` for async).");
                prompt.AppendLine("- Update routing attributes and dependency injection to ASP.NET Core idioms.");
                prompt.AppendLine("- Remove uses of `System.Web.Mvc`.");
            }
        }

        private static void AppendWebConfigInstructions(StringBuilder prompt)
        {
            prompt.AppendLine("## Web.config Migration Notes");
            prompt.AppendLine("- Move connection strings to the `ConnectionStrings` section in appsettings.json.");
            prompt.AppendLine("- Move application settings to the `AppSettings` section.");
            prompt.AppendLine("- Convert HTTP modules/handlers to ASP.NET Core middleware.");
            prompt.AppendLine("- Update Program.cs or extension methods to load the new configuration.");
        }

        private static void AppendProjectFileInstructions(StringBuilder prompt)
        {
            prompt.AppendLine("## Project File Notes");
            prompt.AppendLine("- Use `<Project Sdk=\"Microsoft.NET.Sdk.Web\">`.");
            prompt.AppendLine("- Set `<TargetFramework>net8.0</TargetFramework>`.");
            prompt.AppendLine("- Enable nullable reference types and implicit usings.");
            prompt.AppendLine("- Keep only necessary `PackageReference` entries compatible with .NET 8.");
            prompt.AppendLine("- Remove legacy `<Reference>` and `<Content>` entries not needed in SDK style projects.");
        }

        #endregion
    }
}
