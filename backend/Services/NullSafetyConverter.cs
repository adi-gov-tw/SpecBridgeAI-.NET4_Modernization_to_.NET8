using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace CodeUpdateAIBackEnd.Services
{
    /// <summary>
    /// Converts code to use null-safe syntax patterns
    /// </summary>
    public class NullSafetyConverter
    {
        private readonly ILogger<NullSafetyConverter> _logger;
        private static readonly HashSet<string> SimpleValueTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "int",
            "long",
            "short",
            "byte",
            "double",
            "float",
            "decimal",
            "bool",
            "datetime",
            "guid"
        };

        public NullSafetyConverter(ILogger<NullSafetyConverter> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Converts Razor content to use null-safe syntax
        /// </summary>
        public string ConvertToNullSafe(string razorContent)
        {
            if (string.IsNullOrWhiteSpace(razorContent))
                return razorContent;

            var result = razorContent;

            try
            {
                // Convert Model property access to null-safe
                result = ConvertModelPropertyAccess(result);

                // Convert ViewData/TempData access to null-safe
                result = ConvertViewDataAccess(result);
                result = ConvertTempDataAccess(result);

                // Convert ViewBag access to null-safe
                result = ConvertViewBagAccess(result);

                // Fix method group usages that were turned into null-coalescing expressions
                result = FixMethodGroupReferences(result);

                _logger.LogDebug("Applied null-safety conversions to Razor content");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error applying null-safety conversions");
            }

            return result;
        }

        /// <summary>
        /// Converts C# code to use null-safe syntax
        /// </summary>
        public string ConvertCSharpToNullSafe(string csharpCode)
        {
            if (string.IsNullOrWhiteSpace(csharpCode))
                return csharpCode;

            var result = csharpCode;

            try
            {
                // Convert ViewData/TempData assignments to null-safe
                result = ConvertViewDataAssignments(result);
                result = ConvertTempDataAssignments(result);

                // Convert Model property access to null-safe
                result = ConvertCSharpModelAccess(result);

                // Fix method group usages that were turned into null-coalescing expressions
                result = FixMethodGroupReferences(result);

                _logger.LogDebug("Applied null-safety conversions to C# code");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error applying null-safety conversions to C# code");
            }

            return result;
        }

        /// <summary>
        /// Converts Model property access to null-safe syntax in Razor
        /// </summary>
        private string ConvertModelPropertyAccess(string content)
        {
            // The Razor engine already handles most Model.* expressions safely.
            // Previous aggressive transformations caused invalid method-group conversions,
            // so we keep the original text here to avoid introducing compile-time errors.
            return content;
        }

        /// <summary>
        /// Converts ViewData access to null-safe syntax
        /// </summary>
        private string ConvertViewDataAccess(string content)
        {
            var result = content;

            // Pattern: ViewData["key"] as Type
            var pattern = @"ViewData\[\s*""([^""]+)""\s*\]\s+as\s+([a-zA-Z_][a-zA-Z0-9_<>?]*)";
            result = Regex.Replace(result, pattern, match =>
            {
                var key = match.Groups[1].Value;
                var rawType = match.Groups[2].Value.Trim();
                var type = rawType.TrimEnd('?');

                if (string.Equals(type, "string", StringComparison.OrdinalIgnoreCase))
                {
                    return $"(ViewData[\"{key}\"] as string ?? string.Empty)";
                }

                if (SimpleValueTypes.Contains(type))
                {
                    var defaultValue = GetDefaultValue(type);
                    return $"(ViewData[\"{key}\"] as {type}? ?? {defaultValue})";
                }

                if (!string.Equals(rawType, type, StringComparison.Ordinal))
                {
                    var defaultValue = GetDefaultValue(type);
                    return $"(ViewData[\"{key}\"] as {rawType} ?? {defaultValue})";
                }

                return $"(ViewData[\"{key}\"] as {rawType} ?? default({rawType}))";
            });

            // Pattern: @ViewData["key"] without as cast
            pattern = @"@ViewData\[\s*""([^""]+)""\s*\]";
            result = Regex.Replace(result, pattern, match =>
            {
                var key = match.Groups[1].Value;
                return $"@(ViewData[\"{key}\"]?.ToString() ?? string.Empty)";
            });

            return result;
        }

        /// <summary>
        /// Converts TempData access to null-safe syntax
        /// </summary>
        private string ConvertTempDataAccess(string content)
        {
            var result = content;

            // Pattern: TempData["key"] as Type
            var pattern = @"TempData\[\s*""([^""]+)""\s*\]\s+as\s+([a-zA-Z_][a-zA-Z0-9_<>?]*)";
            result = Regex.Replace(result, pattern, match =>
            {
                var key = match.Groups[1].Value;
                var rawType = match.Groups[2].Value.Trim();
                var type = rawType.TrimEnd('?');

                if (string.Equals(type, "string", StringComparison.OrdinalIgnoreCase))
                {
                    return $"(TempData[\"{key}\"] as string ?? string.Empty)";
                }

                if (SimpleValueTypes.Contains(type))
                {
                    var defaultValue = GetDefaultValue(type);
                    return $"(TempData[\"{key}\"] as {type}? ?? {defaultValue})";
                }

                if (!string.Equals(rawType, type, StringComparison.Ordinal))
                {
                    var defaultValue = GetDefaultValue(type);
                    return $"(TempData[\"{key}\"] as {rawType} ?? {defaultValue})";
                }

                return $"(TempData[\"{key}\"] as {rawType} ?? default({rawType}))";
            });

            // Pattern: @TempData["key"] without as cast
            pattern = @"@TempData\[\s*""([^""]+)""\s*\]";
            result = Regex.Replace(result, pattern, match =>
            {
                var key = match.Groups[1].Value;
                return $"@(TempData[\"{key}\"]?.ToString() ?? string.Empty)";
            });

            return result;
        }

        /// <summary>
        /// Converts ViewBag access to null-safe syntax
        /// </summary>
        private string ConvertViewBagAccess(string content)
        {
            // Pattern: @ViewBag.Property
            var pattern = @"@ViewBag\.([a-zA-Z_][a-zA-Z0-9_]*)";
            
            return Regex.Replace(content, pattern, match =>
            {
                var property = match.Groups[1].Value;
                return $"@(ViewBag.{property} ?? string.Empty)";
            });
        }

        /// <summary>
        /// Converts ViewData assignments to null-safe syntax in C#
        /// </summary>
        private string ConvertViewDataAssignments(string content)
        {
            // Pattern: ViewData["key"] = value;
            var pattern = @"ViewData\[\s*""([^""]+)""\s*\]\s*=\s*([^;]+);";

            return Regex.Replace(content, pattern, match =>
            {
                var key = match.Groups[1].Value;
                var value = match.Groups[2].Value.Trim();

                if (!AppearsToBeStringExpression(value))
                {
                    return match.Value;
                }

                var safeValue = EnsureNullCoalescing(value, "string.Empty");
                return $"ViewData[\"{key}\"] = {safeValue};";
            });
        }

        /// <summary>
        /// Converts TempData assignments to null-safe syntax in C#
        /// </summary>
        private string ConvertTempDataAssignments(string content)
        {
            // Pattern: TempData["key"] = value;
            var pattern = @"TempData\[\s*""([^""]+)""\s*\]\s*=\s*([^;]+);";
            
            return Regex.Replace(content, pattern, match =>
            {
                var key = match.Groups[1].Value;
                var value = match.Groups[2].Value.Trim();

                if (!AppearsToBeStringExpression(value))
                {
                    return match.Value;
                }

                var safeValue = EnsureNullCoalescing(value, "string.Empty");
                return $"TempData[\"{key}\"] = {safeValue};";
            });
        }

        /// <summary>
        /// Converts Model property access to null-safe syntax in C#
        /// </summary>
        private string ConvertCSharpModelAccess(string content)
        {
            var result = content;

            // Pattern: Model.Property (in variable assignments)
            var pattern = @"var\s+([a-zA-Z_][a-zA-Z0-9_]*)\s*=\s*Model\.([a-zA-Z_][a-zA-Z0-9_]*);";
            result = Regex.Replace(result, pattern, match =>
            {
                var variable = match.Groups[1].Value;
                var property = match.Groups[2].Value;
                return $"var {variable} = Model?.{property};";
            });

            // Pattern: string name = Model.Property;
            pattern = @"string\s+([a-zA-Z_][a-zA-Z0-9_]*)\s*=\s*Model\.([a-zA-Z_][a-zA-Z0-9_]*);";
            result = Regex.Replace(result, pattern, match =>
            {
                var variable = match.Groups[1].Value;
                var property = match.Groups[2].Value;
                return $"string? {variable} = Model?.{property};";
            });

            // Pattern: return Model.Property;
            pattern = @"return\s+Model\.([a-zA-Z_][a-zA-Z0-9_]*);";
            result = Regex.Replace(result, pattern, match =>
            {
                var property = match.Groups[1].Value;
                return $"return Model?.{property};";
            });

            return result;
        }

        /// <summary>
        /// Checks if a property access pattern is already null-safe
        /// </summary>
        private bool IsAlreadyNullSafe(string expression)
        {
            return expression.Contains("?.") || 
                   expression.Contains("??") || 
                   expression.Contains("as ") ||
                   expression.Contains("default(");
        }

        private bool AppearsToBeStringExpression(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
            {
                return false;
            }

            var trimmed = expression.Trim();

            if (IsStringLiteral(trimmed))
            {
                return true;
            }

            if (trimmed.Contains("ToString", StringComparison.Ordinal))
            {
                return true;
            }

            if (trimmed.StartsWith("string.", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("string.Empty", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return Regex.IsMatch(trimmed, @"^(ViewData|TempData|ViewBag)\[", RegexOptions.CultureInvariant);
        }

        private bool IsStringLiteral(string expression)
        {
            return expression.StartsWith("\"", StringComparison.Ordinal) ||
                   expression.StartsWith("@\"", StringComparison.Ordinal) ||
                   expression.StartsWith("$\"", StringComparison.Ordinal) ||
                   expression.StartsWith("$@\"", StringComparison.Ordinal) ||
                   expression.StartsWith("@$\"", StringComparison.Ordinal);
        }

        private string EnsureNullCoalescing(string expression, string fallback)
        {
            var trimmed = expression.Trim();
            if (IsStringLiteral(trimmed) || IsAlreadyNullSafe(trimmed))
            {
                return trimmed;
            }

            return $"{trimmed} ?? {fallback}";
        }

        /// <summary>
        /// Gets the default value for a given type
        /// </summary>
        private string GetDefaultValue(string typeName)
        {
            var normalized = typeName.ToLowerInvariant();

            return normalized switch
            {
                "string" => "string.Empty",
                "int" => "0",
                "long" => "0L",
                "short" => "0",
                "byte" => "0",
                "double" => "0.0",
                "float" => "0.0f",
                "decimal" => "0.0m",
                "bool" => "false",
                "datetime" => "DateTime.MinValue",
                "guid" => "Guid.Empty",
                _ => $"default({typeName})"
            };
        }

        private string FixMethodGroupReferences(string content)
        {
            var pattern = new Regex(@"Model\.([a-zA-Z_][a-zA-Z0-9_]*)\s*\?\?\s*(?<fallback>""[^""]*""|string\.Empty)", RegexOptions.CultureInvariant);
            return pattern.Replace(content, match =>
            {
                var methodName = match.Groups[1].Value;
                var fallback = match.Groups["fallback"].Value;
                return $"Model?.{methodName}()?.ToString() ?? {fallback}";
            });
        }
    }
}
