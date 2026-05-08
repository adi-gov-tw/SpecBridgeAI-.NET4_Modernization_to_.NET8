using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System.Text;

namespace CodeUpdateAIBackEnd.Services
{
    public class ModuleListService(IOptions<FileStorageSettings> fileStorageSettings, ILogger<SaDocumentService> logger) : IModuleListService
    {
        private readonly string _basePath = fileStorageSettings.Value.BasePath;
        private readonly ILogger<SaDocumentService> _logger = logger;

        public async Task<List<ModuleInfo>> GetModulesAsync(string fileId)
        {
            var analysisFilePath = Path.Combine(_basePath, "CodeUpdateAIManifests", fileId, "analysis_results.json");
            string analysisResultsContent;

            try
            {
                analysisResultsContent = await File.ReadAllTextAsync(analysisFilePath);
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogError(ex, "analysis_results.json not found for fileId: {FileId}", fileId);
                throw;
            }

            if (string.IsNullOrWhiteSpace(analysisResultsContent))
            {
                _logger.LogWarning("Empty analysis_results.json for fileId: {FileId}", fileId);
                return [];
            }

            var analysisResults = JsonConvert.DeserializeObject<List<FileAnalysisResult>>(analysisResultsContent);
            var moduleDict = new Dictionary<string, ModuleInfo>(StringComparer.OrdinalIgnoreCase);

            if (analysisResults != null)
            {
                foreach (var result in analysisResults)
                {
                    if (string.IsNullOrWhiteSpace(result.FileName))
                        continue;

                    var fileName = Path.GetFileName(result.FileName);
                    if (!fileName.EndsWith("Controller.cs", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var moduleName = Path.GetFileNameWithoutExtension(fileName);
                    moduleName = moduleName[..^"Controller".Length];

                    if (!moduleDict.ContainsKey(moduleName))
                    {
                        moduleDict[moduleName] = new ModuleInfo
                        {
                            Name = moduleName,
                            ClassSummary = result.ClassSummary,
                            ArchitecturalRole = result.ArchitecturalRole,
                            Type = "Controller",
                            FilePath = result.FileName
                        };
                    }
                }
            }

            return [.. moduleDict.Values];
        }
        public string ToMarkdown(List<ModuleInfo> modules)
        {
            var sb = new StringBuilder();

            sb.AppendLine("# 功能模組清單文件\n");
            sb.AppendLine("> 本文件為系統功能模組清單，提供各模組說明。\n");

           
            // 模組項目
            sb.AppendLine("\n## 模組清單\n");

            foreach (var m in modules)
            {
                sb.AppendLine("---\n");
                sb.AppendLine($"### 模組：{m.Name}\n");
                sb.AppendLine($"- **功能摘要**：{m.ClassSummary}");
                sb.AppendLine($"- **系統角色**：{m.ArchitecturalRole}");
                sb.AppendLine($"- **模組類型**：{m.Type}");
                sb.AppendLine($"- **檔案路徑**：{m.FilePath}");
                
                sb.AppendLine();
            }

            return sb.ToString();
        }
    }
}
