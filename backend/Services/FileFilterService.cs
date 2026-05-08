using CodeUpdateAIBackEnd.Interfaces.Service;
using System.Text.RegularExpressions;

namespace CodeUpdateAIBackEnd.Services
{
    public class FileFilterService : IFileFilterService
    {
        private readonly HashSet<string> _excludedFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            ".vs",
            ".git",
            "packages",
            "node_modules",
            "Content",
            "Scripts",
            "fonts",
            "images",
            "assets",
            "App_Themes",
            "App_GlobalResources",
            "wwwroot/lib",
            "wwwroot/fonts",
            "wwwroot/images"
        };

        private readonly HashSet<string> _excludedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".svg",
            ".css", ".scss", ".less",
            ".woff", ".woff2", ".ttf", ".eot",
            ".ico", ".cur", ".resx",
            ".zip", ".rar", ".nupkg",
            ".map", ".pdf", ".psd", ".xd", ".fig",
            ".mp4", ".webm",
            ".min.css" // Added for explicit exclusion
        };

        private readonly List<string> _excludedFilePatterns =
        [
            "*jquery*.js",
            "*jquery*.min.js",
            "*bootstrap*.js",
            "*bootstrap*.css",
            "*bootstrap*.min.css",
            "*moment*.js",
            "*chart*.js",
            "*highcharts*.js",
            "*d3*.js",
            "*fontawesome*.css",
            "*popper*.js",
            "*modernizr*.js",
            "*respond*.js",
            "*underscore*.js",
            "*lodash*.js",
            "*.min.js"
        ];

        private readonly HashSet<string> _includedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".cs",
            ".vb",
            ".aspx", ".ascx", ".master", ".asax", ".cshtml",
            ".config", ".csproj", ".vbproj", ".json", ".sln"
            //".js"
        };

        public bool ShouldIncludeFile(string filePath)
        {
            string fileName = Path.GetFileName(filePath);
            string extension = Path.GetExtension(filePath);
            string normalizedFilePath = string.Join("/", filePath.Split(Path.DirectorySeparatorChar)); // Normalize path for consistent matching

            // 1. Check for excluded folders
            foreach (var excludedFolder in _excludedFolders)
            {
                // Check if the path contains the folder name as a segment
                // e.g., /bin/, /obj/, /node_modules/, /wwwroot/lib/
                if (normalizedFilePath.Contains($"/{excludedFolder}/", StringComparison.OrdinalIgnoreCase) ||
                    normalizedFilePath.EndsWith($"/{excludedFolder}", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            // 2. Check for excluded extensions
            if (_excludedExtensions.Contains(extension))
            {
                return false;
            }

            // 3. Check for excluded file patterns (e.g., *jquery*.js)
            foreach (var pattern in _excludedFilePatterns)
            {
                // Convert glob pattern to regex
                string regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$";
                if (Regex.IsMatch(fileName, regexPattern, RegexOptions.IgnoreCase))
                {
                    return false;
                }
            }

            // 4. Check for included extensions (whitelist)
            // If the extension is not in the whitelist, exclude it.
            if (!_includedExtensions.Contains(extension))
            {
                return false;
            }

            return true;
        }
    }
}