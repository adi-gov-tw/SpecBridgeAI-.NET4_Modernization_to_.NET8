using AngleSharp;
using AngleSharp.Dom;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Services
{
    public class CshtmlAnalysisService : ICshtmlAnalysisService
    {
        private readonly ILogger<CshtmlAnalysisService> _logger;

        public CshtmlAnalysisService(ILogger<CshtmlAnalysisService> logger)
        {
            _logger = logger;
        }

        public async Task<List<ApiCallInfo>> AnalyzeCshtmlFile(string filePath, string fileContent)
        {
            var apiCalls = new List<ApiCallInfo>();

            // Configure AngleSharp
            var config = Configuration.Default.WithDefaultLoader();
            var context = BrowsingContext.New(config);
            var document = await context.OpenAsync(req => req.Content(fileContent));

            // 1. Analyze HTML Forms
            AnalyzeHtmlForms(document, apiCalls);

            // 2. Analyze JavaScript calls (fetch, axios, $.ajax)
            AnalyzeJavaScriptCalls(document, apiCalls);

            // This is complex and might require more sophisticated parsing or Roslyn for C# parts.
            // For now, we'll use regex, but acknowledge its limitations.
            AnalyzeRazorTagHelpers(fileContent, apiCalls);

            // 4. Analyze onclick event JS function calls
            AnalyzeOnClickEvents(document, apiCalls);

            return apiCalls;
        }

        private void AnalyzeHtmlForms(IDocument document, List<ApiCallInfo> apiCalls)
        {
            foreach (var form in document.QuerySelectorAll("form"))
            {
                var method = form.GetAttribute("method")?.ToUpperInvariant() ?? "GET";
                var action = form.GetAttribute("action");
                if (!string.IsNullOrEmpty(action))
                {
                    apiCalls.Add(new ApiCallInfo
                    {
                        Type = "Form",
                        Method = method,
                        Url = action,
                        Line = GetLineNumber(form.SourceReference?.Position.Line ?? 0, form.OuterHtml), // AngleSharp provides line info
                        Source = form.OuterHtml.Trim()
                    });
                }
            }
        }

        private void AnalyzeJavaScriptCalls(IDocument document, List<ApiCallInfo> apiCalls)
        {
            var patterns = new Dictionary<string, Regex>
            {
                ["fetch"] = new Regex(@"fetch\s*\(\s*['`""](?<url>[^'`""]+)['`""]\s*(?:,\s*\{(?<options>[^}]*)\})?\s*\)",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline),

                ["axios"] = new Regex(@"axios\.(?<method>get|post|put|delete|patch|head|options)\s*\(\s*['`""](?<url>[^'`""]+)['`""]|axios\s*\(\s*\{(?<config>[^}]*)\)",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline),

                ["jquery"] = new Regex(@"\$\.ajax\s*\(\s*\{(?<config>[^}]*)\}|\$\.(?<method>get|post|put|delete)\s*\(\s*['`""](?<url>[^'`""]+)['`""]",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline),

                ["xhr"] = new Regex(@"\.open\s*\(\s*['`""](?<method>[^'`""]+)['`""]\s*,\s*['`""](?<url>[^'`""]+)['`""]",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline)
            };

            var scripts = document.QuerySelectorAll("script");
            if (scripts == null) return;

            foreach (var script in scripts)
            {
                var scriptContent = script?.TextContent;
                if (string.IsNullOrWhiteSpace(scriptContent)) continue;

                var lines = scriptContent.Split('\n');

                foreach (var (patternName, regex) in patterns)
                {
                    var matches = regex.Matches(scriptContent);
                    foreach (Match match in matches)
                    {
                        try
                        {
                            var apiCall = ExtractApiCallInfo(match, patternName, lines, scriptContent);
                            if (apiCall != null)
                            {
                                apiCalls.Add(apiCall);
                            }
                        }
                        catch (Exception ex)
                        {
                            // 🔐 System Information Leak 修正：使用 Logger 而非 Console.WriteLine
                            _logger.LogWarning(ex, "Error parsing API call for pattern: {PatternName}", patternName);
                        }
                    }
                }
            }
        }

        private ApiCallInfo ExtractApiCallInfo(Match match, string patternName, string[] lines, string scriptContent)
        {
            var url = match.Groups["url"]?.Value ?? "";
            var method = "GET";
            var fullMatch = match.Value;

            switch (patternName.ToLower())
            {
                case "fetch":
                    method = ExtractFetchMethod(match.Groups["options"]?.Value) ?? "GET";
                    break;

                case "axios":
                    method = ExtractAxiosMethod(match);
                    break;

                case "jquery":
                    method = ExtractJQueryMethod(match);
                    break;

                case "xhr":
                    method = match.Groups["method"]?.Value?.ToUpperInvariant() ?? "GET";
                    break;
            }

            var lineNumber = GetAccurateLineNumber(scriptContent, match.Index, lines);

            return new ApiCallInfo
            {
                Type = $"JavaScript ({patternName})",
                Method = method.ToUpperInvariant(),
                Url = CleanUrl(url),
                Line = lineNumber,
                Source = fullMatch.Trim()
            };
        }

        private string? ExtractFetchMethod(string? options)
        {
            if (string.IsNullOrEmpty(options)) return "GET";

            var methodMatch = Regex.Match(options, @"method\s*:\s*['`""](?<method>[^'`""]+)['`""]", RegexOptions.IgnoreCase);
            return methodMatch.Success ? methodMatch.Groups["method"].Value : "GET";
        }

        private string ExtractAxiosMethod(Match match)
        {
            var methodFromName = match.Groups["method"]?.Value;
            if (!string.IsNullOrEmpty(methodFromName))
            {
                return methodFromName;
            }

            var config = match.Groups["config"]?.Value;
            if (!string.IsNullOrEmpty(config))
            {
                var methodMatch = Regex.Match(config, @"method\s*:\s*['`""](?<method>[^'`""]+)['`""]", RegexOptions.IgnoreCase);
                return methodMatch.Success ? methodMatch.Groups["method"].Value : "GET";
            }

            return "GET";
        }

        private string ExtractJQueryMethod(Match match)
        {
            var methodFromName = match.Groups["method"]?.Value;
            if (!string.IsNullOrEmpty(methodFromName))
            {
                return methodFromName;
            }

            var config = match.Groups["config"]?.Value;
            if (!string.IsNullOrEmpty(config))
            {
                var methodMatch = Regex.Match(config, @"type\s*:\s*['`""](?<method>[^'`""]+)['`""]", RegexOptions.IgnoreCase);
                if (methodMatch.Success)
                {
                    return methodMatch.Groups["method"].Value;
                }
            }

            return "POST";
        }

        private int GetAccurateLineNumber(string scriptContent, int matchIndex, string[] lines)
        {
            var currentIndex = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (currentIndex + lines[i].Length >= matchIndex)
                {
                    return i + 1;
                }
                currentIndex += lines[i].Length + 1; // +1 for newline character
            }
            return 1;
        }

        private string CleanUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;

            return url.Trim().Replace("\\", "");
        }


        private void AnalyzeRazorTagHelpers(string fileContent, List<ApiCallInfo> apiCalls)
        {
            if (string.IsNullOrWhiteSpace(fileContent)) return;

            AnalyzeTagHelperForms(fileContent, apiCalls);
            AnalyzeTagHelperLinks(fileContent, apiCalls);
            AnalyzeHtmlBeginForms(fileContent, apiCalls);
            AnalyzeRazorPages(fileContent, apiCalls);
            AnalyzeApiCalls(fileContent, apiCalls);
        }

        private void AnalyzeTagHelperForms(string fileContent, List<ApiCallInfo> apiCalls)
        {
            var formTagHelperRegex = new Regex(
                @"<form\s+[^>]*?(?:" +
                @"(?<controller>asp-controller=[""](?<controllerValue>[^""]+)[""])|" +
                @"(?<action>asp-action=[""](?<actionValue>[^""]+)[""])|" +
                @"(?<area>asp-area=[""](?<areaValue>[^""]+)[""])|" +
                @"(?<page>asp-page=[""](?<pageValue>[^""]+)[""])|" +
                @"(?<route>asp-route-(?<routeKey>[^=]+)=[""](?<routeValue>[^""]+)[""])|" +
                @"(?<method>method=[""](?<methodValue>[^""]+)[""])" +
                @")[^>]*?>",
                RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline
            );

            var matches = formTagHelperRegex.Matches(fileContent);
            foreach (Match match in matches)
            {
                var apiCall = ExtractFormTagHelperInfo(match, fileContent);
                if (apiCall != null)
                {
                    apiCalls.Add(apiCall);
                }
            }
        }

        private void AnalyzeTagHelperLinks(string fileContent, List<ApiCallInfo> apiCalls)
        {
            var linkTagHelperRegex = new Regex(
                @"<a\s+[^>]*?(?:" +
                @"(?<controller>asp-controller=[""](?<controllerValue>[^""]+)[""])|" +
                @"(?<action>asp-action=[""](?<actionValue>[^""]+)[""])|" +
                @"(?<area>asp-area=[""](?<areaValue>[^""]+)[""])|" +
                @"(?<page>asp-page=[""](?<pageValue>[^""]+)[""])|" +
                @"(?<route>asp-route-(?<routeKey>[^=]+)=[""](?<routeValue>[^""]+)[""])" +
                @")[^>]*?>",
                RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline
            );

            var matches = linkTagHelperRegex.Matches(fileContent);
            foreach (Match match in matches)
            {
                var apiCall = ExtractLinkTagHelperInfo(match, fileContent);
                if (apiCall != null)
                {
                    apiCalls.Add(apiCall);
                }
            }
        }

        private void AnalyzeHtmlBeginForms(string fileContent, List<ApiCallInfo> apiCalls)
        {
            var beginFormPatterns = new[]
            {
        @"@Html\.BeginForm\s*\(\s*""(?<action>[^""]+)""\s*,\s*""(?<controller>[^""]+)""\s*(?:,\s*FormMethod\.(?<method>[A-Za-z]+))?\s*\)",
        @"@Html\.BeginForm\s*\(\s*""(?<action>[^""]+)""\s*,\s*""(?<controller>[^""]+)""\s*,\s*new\s*\{[^}]*\}\s*(?:,\s*FormMethod\.(?<method>[A-Za-z]+))?\s*\)",
        @"@Html\.BeginRouteForm\s*\(\s*""(?<route>[^""]+)""\s*(?:,\s*FormMethod\.(?<method>[A-Za-z]+))?\s*\)"
    };

            foreach (var pattern in beginFormPatterns)
            {
                var regex = new Regex(pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
                var matches = regex.Matches(fileContent);

                foreach (Match match in matches)
                {
                    var apiCall = ExtractBeginFormInfo(match, fileContent);
                    if (apiCall != null)
                    {
                        apiCalls.Add(apiCall);
                    }
                }
            }
        }

        private void AnalyzeRazorPages(string fileContent, List<ApiCallInfo> apiCalls)
        {
            var pageDirectiveRegex = new Regex(
                @"@page\s+""(?<route>[^""]+)""",
                RegexOptions.IgnoreCase | RegexOptions.Compiled
            );

            var matches = pageDirectiveRegex.Matches(fileContent);
            foreach (Match match in matches)
            {
                var route = match.Groups["route"].Value;
                var lineNumber = GetLineNumber(fileContent, match.Index);

                apiCalls.Add(new ApiCallInfo
                {
                    Type = "RazorPage",
                    Method = "GET",
                    Url = route,
                    Line = lineNumber,
                    Source = match.Value.Trim()
                });
            }
        }

        private void AnalyzeApiCalls(string fileContent, List<ApiCallInfo> apiCalls)
        {
            var apiCallPatterns = new[]
            {
        @"@await\s+HttpContext\.(?<method>Get|Post|Put|Delete|Patch)Async\s*\(\s*""(?<url>[^""]+)""",
        @"@HttpClient\.(?<method>Get|Post|Put|Delete|Patch)Async\s*\(\s*""(?<url>[^""]+)""",
        @"@Url\.Action\s*\(\s*""(?<action>[^""]+)""\s*,\s*""(?<controller>[^""]+)""",
        @"@Url\.Page\s*\(\s*""(?<page>[^""]+)"""
    };

            foreach (var pattern in apiCallPatterns)
            {
                var regex = new Regex(pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
                var matches = regex.Matches(fileContent);

                foreach (Match match in matches)
                {
                    var apiCall = ExtractApiCallInfo(match, fileContent);
                    if (apiCall != null)
                    {
                        apiCalls.Add(apiCall);
                    }
                }
            }
        }

        private ApiCallInfo? ExtractFormTagHelperInfo(Match match, string fileContent)
        {
            var controller = ExtractAttributeValue(match, "controllerValue");
            var action = ExtractAttributeValue(match, "actionValue");
            var area = ExtractAttributeValue(match, "areaValue");
            var page = ExtractAttributeValue(match, "pageValue");
            var method = ExtractAttributeValue(match, "methodValue") ?? "POST";

            var url = BuildUrl(controller, action, area, page);
            if (string.IsNullOrEmpty(url)) return null;

            return new ApiCallInfo
            {
                Type = "TagHelper (Form)",
                Method = method.ToUpperInvariant(),
                Url = url,
                Line = GetLineNumber(fileContent, match.Index),
                Source = match.Value.Trim()
            };
        }

        private ApiCallInfo? ExtractLinkTagHelperInfo(Match match, string fileContent)
        {
            var controller = ExtractAttributeValue(match, "controllerValue");
            var action = ExtractAttributeValue(match, "actionValue");
            var area = ExtractAttributeValue(match, "areaValue");
            var page = ExtractAttributeValue(match, "pageValue");

            var url = BuildUrl(controller, action, area, page);
            if (string.IsNullOrEmpty(url)) return null;

            return new ApiCallInfo
            {
                Type = "TagHelper (Link)",
                Method = "GET",
                Url = url,
                Line = GetLineNumber(fileContent, match.Index),
                Source = match.Value.Trim()
            };
        }

        private ApiCallInfo? ExtractBeginFormInfo(Match match, string fileContent)
        {
            var action = match.Groups["action"]?.Value;
            var controller = match.Groups["controller"]?.Value;
            var route = match.Groups["route"]?.Value;
            var method = match.Groups["method"]?.Value?.ToUpperInvariant() ?? "POST";

            var url = !string.IsNullOrEmpty(route) ? $"/{route}" : $"/{controller}/{action}";

            return new ApiCallInfo
            {
                Type = "Html.BeginForm",
                Method = method,
                Url = url,
                Line = GetLineNumber(fileContent, match.Index),
                Source = match.Value.Trim()
            };
        }

        private ApiCallInfo? ExtractApiCallInfo(Match match, string fileContent)
        {
            var method = match.Groups["method"]?.Value?.ToUpperInvariant() ?? "GET";
            var url = match.Groups["url"]?.Value;
            var action = match.Groups["action"]?.Value;
            var controller = match.Groups["controller"]?.Value;
            var page = match.Groups["page"]?.Value;

            if (!string.IsNullOrEmpty(url))
            {
            }
            else if (!string.IsNullOrEmpty(page))
            {
                url = page;
            }
            else if (!string.IsNullOrEmpty(action) && !string.IsNullOrEmpty(controller))
            {
                url = $"/{controller}/{action}";
            }
            else
            {
                return null;
            }

            return new ApiCallInfo
            {
                Type = "Razor API Call",
                Method = method,
                Url = url,
                Line = GetLineNumber(fileContent, match.Index),
                Source = match.Value.Trim()
            };
        }

        private string? ExtractAttributeValue(Match match, string groupName)
        {
            return match.Groups[groupName]?.Success == true ? match.Groups[groupName].Value : null;
        }

        private string? BuildUrl(string? controller, string? action, string? area, string? page)
        {
            if (!string.IsNullOrEmpty(page))
            {
                return page;
            }

            if (!string.IsNullOrEmpty(controller) || !string.IsNullOrEmpty(action))
            {
                var url = "/";
                if (!string.IsNullOrEmpty(area))
                {
                    url += $"{area}/";
                }
                if (!string.IsNullOrEmpty(controller))
                {
                    url += $"{controller}/";
                }
                if (!string.IsNullOrEmpty(action))
                {
                    url += action;
                }
                return url.TrimEnd('/');
            }

            return null;
        }

        private void AnalyzeOnClickEvents(IDocument document, List<ApiCallInfo> apiCalls)
        {
            if (document == null) return;

            var onClickElements = document.QuerySelectorAll("*[onclick]");
            if (onClickElements == null) return;

            foreach (var element in onClickElements)
            {
                var onClickAttribute = element.GetAttribute("onclick");
                if (string.IsNullOrWhiteSpace(onClickAttribute)) continue;

                var extractedCalls = ExtractOnClickApiCalls(onClickAttribute);
                foreach (var call in extractedCalls)
                {
                    call.Line = GetElementLineNumber(element);
                    call.Source = element.OuterHtml?.Trim() ?? "";
                    apiCalls.Add(call);
                }
            }
        }

        private List<ApiCallInfo> ExtractOnClickApiCalls(string onClickContent)
        {
            var apiCalls = new List<ApiCallInfo>();

            var patterns = new Dictionary<string, Regex>
            {
                ["location"] = new Regex(@"(?:window\.)?location\.href\s*=\s*['""](?<url>[^'""]+)['""]", RegexOptions.IgnoreCase),

                ["fetch"] = new Regex(@"fetch\s*\(\s*['""](?<url>[^'""]+)['""](?:\s*,\s*\{[^}]*method\s*:\s*['""](?<method>[^'""]+)['""][^}]*\})?\s*\)", RegexOptions.IgnoreCase),

                ["ajax"] = new Regex(@"\$\.ajax\s*\(\s*\{[^}]*url\s*:\s*['""](?<url>[^'""]+)['""](?:[^}]*(?:type|method)\s*:\s*['""](?<method>[^'""]+)['""])?[^}]*\}", RegexOptions.IgnoreCase),

                ["jquery_methods"] = new Regex(@"\$\.(?<method>get|post|put|delete)\s*\(\s*['""](?<url>[^'""]+)['""]", RegexOptions.IgnoreCase),

                ["axios"] = new Regex(@"axios\.(?<method>get|post|put|delete|patch)\s*\(\s*['""](?<url>[^'""]+)['""]|axios\s*\(\s*\{[^}]*url\s*:\s*['""](?<url>[^'""]+)['""](?:[^}]*method\s*:\s*['""](?<method>[^'""]+)['""])?[^}]*\}", RegexOptions.IgnoreCase),

                ["form_submit"] = new Regex(@"document\.forms\['""](?<form>[^'""]+)['""]\]\.submit\s*\(\s*\)|document\.getElementById\s*\(\s*['""](?<form>[^'""]+)['""]\s*\)\.submit\s*\(\s*\)", RegexOptions.IgnoreCase),

                ["function_call"] = new Regex(@"(?<function>\w+)\s*\(\s*['""](?<url>\/[^'""]*)['""]", RegexOptions.IgnoreCase)
            };

            foreach (var (patternName, regex) in patterns)
            {
                var matches = regex.Matches(onClickContent);
                foreach (Match match in matches)
                {
                    var apiCall = CreateOnClickApiCall(match, patternName, onClickContent);
                    if (apiCall != null)
                    {
                        apiCalls.Add(apiCall);
                    }
                }
            }

            return apiCalls;
        }

        private ApiCallInfo? CreateOnClickApiCall(Match match, string patternName, string onClickContent)
        {
            var url = match.Groups["url"]?.Value ?? "";
            var method = "GET";

            switch (patternName)
            {
                case "location":
                    method = "GET";
                    break;

                case "fetch":
                case "ajax":
                case "axios":
                    method = match.Groups["method"]?.Value?.ToUpperInvariant() ?? "GET";
                    break;

                case "jquery_methods":
                    method = match.Groups["method"]?.Value?.ToUpperInvariant() ?? "GET";
                    break;

                case "form_submit":
                    method = "POST";
                    url = ExtractFormAction(match.Groups["form"]?.Value) ?? "UNKNOWN";
                    break;

                case "function_call":
                    method = "UNKNOWN";
                    break;
            }

            if (string.IsNullOrEmpty(url) || url == "UNKNOWN")
            {
                return null;
            }

            return new ApiCallInfo
            {
                Type = $"OnClick ({patternName})",
                Method = method,
                Url = url,
                Line = 0,
                Source = onClickContent.Trim()
            };
        }

        private string? ExtractFormAction(string? formName)
        {
            return $"FORM:{formName}";
        }

        private int GetElementLineNumber(IElement element)
        {
            return element?.SourceReference?.Position.Line ?? 0;
        }

        private int GetLineNumber(string content, int index)
        {
            if (string.IsNullOrEmpty(content) || index < 0 || index >= content.Length)
                return 0;

            var lineCount = 1;
            for (int i = 0; i < index; i++)
            {
                if (content[i] == '\n')
                    lineCount++;
            }
            return lineCount;
        }

        private int GetLineNumber(int angleSharpLine, string sourceHtml)
        {
            return angleSharpLine;
        }
    }
}
