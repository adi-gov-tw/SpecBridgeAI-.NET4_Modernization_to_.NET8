using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Performs lightweight analysis to infer and add missing using directives.
    /// </summary>
    public class UsingStatementAnalyzer
    {
        private static readonly HashSet<string> IgnoredSymbols = new(StringComparer.Ordinal)
        {
            "var",
            "dynamic",
            "ValueTask"
        };

        private static readonly Dictionary<string, string[]> SymbolNamespaces = new(StringComparer.Ordinal)
        {
            ["Action"] = new[] { "System" },
            ["ArgumentException"] = new[] { "System" },
            ["ArgumentNullException"] = new[] { "System" },
            ["CancellationToken"] = new[] { "System.Threading" },
            ["Console"] = new[] { "System" },
            ["CultureInfo"] = new[] { "System.Globalization" },
            ["DateTime"] = new[] { "System" },
            ["Dictionary"] = new[] { "System.Collections.Generic" },
            ["Encoding"] = new[] { "System.Text" },
            ["Environment"] = new[] { "System" },
            ["File"] = new[] { "System.IO" },
            ["FileInfo"] = new[] { "System.IO" },
            ["FileStream"] = new[] { "System.IO" },
            ["Guid"] = new[] { "System" },
            ["HashSet"] = new[] { "System.Collections.Generic" },
            ["HttpClient"] = new[] { "System.Net.Http" },
            ["HttpContext"] = new[] { "Microsoft.AspNetCore.Http" },
            ["HttpRequest"] = new[] { "Microsoft.AspNetCore.Http" },
            ["HttpResponse"] = new[] { "Microsoft.AspNetCore.Http" },
            ["IConfiguration"] = new[] { "Microsoft.Extensions.Configuration" },
            ["IEnumerable"] = new[] { "System.Collections.Generic", "System.Collections" },
            ["IEnumerator"] = new[] { "System.Collections" },
            ["ILogger"] = new[] { "Microsoft.Extensions.Logging" },
            ["ILoggerFactory"] = new[] { "Microsoft.Extensions.Logging" },
            ["IMemoryCache"] = new[] { "Microsoft.Extensions.Caching.Memory" },
            ["IOptions"] = new[] { "Microsoft.Extensions.Options" },
            ["IServiceCollection"] = new[] { "Microsoft.Extensions.DependencyInjection" },
            ["JArray"] = new[] { "Newtonsoft.Json.Linq" },
            ["JObject"] = new[] { "Newtonsoft.Json.Linq" },
            ["JsonConvert"] = new[] { "Newtonsoft.Json" },
            ["JsonDocument"] = new[] { "System.Text.Json" },
            ["JsonElement"] = new[] { "System.Text.Json" },
            ["List"] = new[] { "System.Collections.Generic" },
            ["MemoryStream"] = new[] { "System.IO" },
            ["Path"] = new[] { "System.IO" },
            ["Regex"] = new[] { "System.Text.RegularExpressions" },
            ["RequestDelegate"] = new[] { "Microsoft.AspNetCore.Http" },
            ["StringBuilder"] = new[] { "System.Text" },
            ["Task"] = new[] { "System.Threading.Tasks" },
            ["TimeSpan"] = new[] { "System" },
            ["Uri"] = new[] { "System" }
        };

        private readonly ILogger<UsingStatementAnalyzer> _logger;

        public UsingStatementAnalyzer(ILogger<UsingStatementAnalyzer> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Adds inferred missing using statements to the provided source text.
        /// </summary>
        public string AddMissingUsings(string sourceText)
        {
            if (string.IsNullOrWhiteSpace(sourceText))
            {
                return sourceText;
            }

            try
            {
                var syntaxTree = CSharpSyntaxTree.ParseText(sourceText);
                var root = syntaxTree.GetCompilationUnitRoot();

                var existingUsings = new HashSet<string>(
                    root.Usings
                        .Select(u => u.Name?.ToString())
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Select(n => n!.Trim()),
                    StringComparer.Ordinal);

                var candidateSymbols = CollectCandidates(root);
                var missingNamespaces = InferNamespaces(candidateSymbols, existingUsings);

                if (missingNamespaces.Count == 0)
                {
                    return sourceText;
                }

                var directives = missingNamespaces
                    .OrderBy(ns => ns, StringComparer.Ordinal)
                    .Select(ns => SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(ns))
                        .WithTrailingTrivia(SyntaxFactory.ElasticCarriageReturnLineFeed))
                    .ToArray();

                var updatedRoot = root.AddUsings(directives);
                _logger.LogDebug("Added {Count} missing using directives", directives.Length);
                return updatedRoot.ToFullString();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to infer missing using statements");
                return sourceText;
            }
        }

        private static HashSet<string> CollectCandidates(CompilationUnitSyntax root)
        {
            var identifiers = new HashSet<string>(StringComparer.Ordinal);

            foreach (var identifier in root.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                var name = identifier.Identifier.ValueText;
                if (string.IsNullOrEmpty(name) || IgnoredSymbols.Contains(name))
                {
                    continue;
                }

                if (char.IsUpper(name[0]))
                {
                    identifiers.Add(name);
                }
            }

            foreach (var generic in root.DescendantNodes().OfType<GenericNameSyntax>())
            {
                var name = generic.Identifier.ValueText;
                if (!string.IsNullOrEmpty(name) && char.IsUpper(name[0]))
                {
                    identifiers.Add(name);
                }
            }

            return identifiers;
        }

        private HashSet<string> InferNamespaces(HashSet<string> candidateSymbols, HashSet<string> existingUsings)
        {
            var inferred = new HashSet<string>(StringComparer.Ordinal);

            foreach (var symbol in candidateSymbols)
            {
                if (!SymbolNamespaces.TryGetValue(symbol, out var namespaces))
                {
                    continue;
                }

                foreach (var ns in namespaces)
                {
                    if (!existingUsings.Contains(ns))
                    {
                        inferred.Add(ns);
                    }
                }
            }

            return inferred;
        }
    }
}
