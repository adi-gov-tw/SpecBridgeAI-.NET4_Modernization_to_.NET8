//using CodeUpdateAIBackEnd.Interfaces.Service;
//using CodeUpdateAIBackEnd.Models;
//using System.Text;

//namespace CodeUpdateAIBackEnd.Services
//{
//    public class ChunkingService(ITokenizerService tokenizerService, ILogger<ChunkingService> logger, IFileFilterService fileFilterService) : IChunkingService
//    {
//        private readonly ITokenizerService _tokenizerService = tokenizerService;
//        private readonly ILogger<ChunkingService> _logger = logger;
//        private readonly IFileFilterService _fileFilterService = fileFilterService;

//        public async Task<List<string>> GeneratePromptChunksAsync(ProjectManifest manifest, int maxTokensPerChunk)
//        {
//            List<string> chunks = [];
//            if (manifest == null || manifest.DirectoryTree == null)
//            {
//                _logger.LogWarning("Manifest or DirectoryTree is null. Returning empty chunks.");
//                return chunks;
//            }

//            List<FileNode> allFiles = [.. FlattenDirectoryTree(manifest.DirectoryTree).Where(f => _fileFilterService.ShouldIncludeFile(f.FullPath))];

//            StringBuilder currentChunkContent = new();
//            int currentChunkTokens = 0;

//            foreach (var file in allFiles)
//            {
//                try
//                {
//                    string fileContentForPrompt = await ProcessFileAsync(file);
//                    if (string.IsNullOrEmpty(fileContentForPrompt))
//                    {
//                        continue;
//                    }

//                    int fileTokens =  _tokenizerService.GetTokenCountAsync(fileContentForPrompt);

//                    if (currentChunkTokens + fileTokens > maxTokensPerChunk && currentChunkContent.Length > 0)
//                    {
//                        await AddContentToChunksAsync(chunks, currentChunkContent, maxTokensPerChunk);
//                        currentChunkTokens = 0;
//                    }

//                    if (fileTokens > maxTokensPerChunk)
//                    {
//                        _logger.LogInformation($"File '{file.FullPath}' (summary/snippet) is too large ({fileTokens} tokens). Splitting it.");
//                        var fileContentChunks = await _tokenizerService.SplitPromptIntoChunksAsync(fileContentForPrompt, maxTokensPerChunk);
//                        foreach (var contentChunk in fileContentChunks)
//                        {
//                            chunks.Add(contentChunk);
//                        }
//                    }
//                    else
//                    {
//                        currentChunkContent.Append(fileContentForPrompt);
//                        currentChunkTokens += fileTokens;
//                    }
//                }
//                catch (Exception ex)
//                {
//                    _logger.LogWarning(ex, $"Could not read or process file {file.FullPath}. Skipping.");
//                }
//            }

//            await AddContentToChunksAsync(chunks, currentChunkContent, maxTokensPerChunk);

//            _logger.LogInformation($"Generated {chunks.Count} chunks in total.");

//            return chunks;
//        }

//        private async Task AddContentToChunksAsync(List<string> chunks, StringBuilder currentChunkContent, int maxTokensPerChunk)
//        {
//            if (currentChunkContent.Length == 0)
//            {
//                return;
//            }

//            int actualTokens = _tokenizerService.GetTokenCountAsync(currentChunkContent.ToString());
//            if (actualTokens > maxTokensPerChunk)
//            {
//                _logger.LogWarning($"Accumulated chunk exceeded maxTokensPerChunk ({actualTokens} > {maxTokensPerChunk}). Splitting.");
//                var splitChunks = await _tokenizerService.SplitPromptIntoChunksAsync(currentChunkContent.ToString(), maxTokensPerChunk);
//                chunks.AddRange(splitChunks);
//            }
//            else
//            {
//                chunks.Add(currentChunkContent.ToString());
//            }

//            currentChunkContent.Clear();
//        }

//        private static List<FileNode> FlattenDirectoryTree(DirectoryNode node)
//        {
//            List<FileNode> files = [.. node.Files];
//            foreach (var subDir in node.SubDirectories)
//            {
//                files.AddRange(FlattenDirectoryTree(subDir));
//            }
//            return files;
//        }

//        private static Task<string> ProcessFileAsync(FileNode file)
//        {
//            if (string.IsNullOrWhiteSpace(file.CodeSnippet) && string.IsNullOrWhiteSpace(file.Summary))
//            {
//                return Task.FromResult(string.Empty);
//            }

//            StringBuilder filePrompt = new StringBuilder();
//            filePrompt.AppendLine($"File: {file.FullPath}");
//            if (!string.IsNullOrWhiteSpace(file.Summary))
//            {
//                filePrompt.AppendLine($"--- Summary ---");
//                filePrompt.AppendLine(file.Summary);
//            }
//            if (!string.IsNullOrWhiteSpace(file.CodeSnippet))
//            {
//                filePrompt.AppendLine($"--- Code Snippet ---");
//                filePrompt.AppendLine(file.CodeSnippet);
//            }
//            filePrompt.AppendLine("---");

//            return Task.FromResult(filePrompt.ToString());
//        }

//        public async Task<List<string>> GeneratePromptChunksAsync(List<string> fileContents, int maxTokensPerChunk)
//        {
//            List<string> chunks = [];
//            StringBuilder currentChunkContent = new();
//            int currentChunkTokens = 0;

//            foreach (var content in fileContents)
//            {
//                if (string.IsNullOrEmpty(content))
//                {
//                    continue;
//                }

//                // Add a separator between file contents for clarity in the prompt
//                string formattedContent = $"--- File Content ---\n{content}\n---\n";
//                int contentTokens = _tokenizerService.GetTokenCountAsync(formattedContent);

//                if (currentChunkTokens + contentTokens > maxTokensPerChunk && currentChunkContent.Length > 0)
//                {
//                    chunks.Add(currentChunkContent.ToString());
//                    currentChunkContent.Clear();
//                    currentChunkTokens = 0;
//                }

//                if (contentTokens > maxTokensPerChunk)
//                {
//                    _logger.LogInformation($"Individual file content is too large ({contentTokens} tokens). Splitting it.");
//                    var fileContentChunks = await _tokenizerService.SplitPromptIntoChunksAsync(formattedContent, maxTokensPerChunk);
//                    foreach (var contentChunk in fileContentChunks)
//                    {
//                        chunks.Add(contentChunk);
//                    }
//                }
//                else
//                {
//                    currentChunkContent.Append(formattedContent);
//                    currentChunkTokens += contentTokens;
//                }
//            }

//            if (currentChunkContent.Length > 0)
//            {
//                chunks.Add(currentChunkContent.ToString());
//            }

//            _logger.LogInformation($"Generated {chunks.Count} chunks from file contents.");
//            return chunks;
//        }

//        public async Task<List<string>> SplitTextIntoChunksAsync(string text, int maxTokensPerChunk, string promptTemplate)
//        {
//            var chunks = new List<string>();
//            var templateTokens = _tokenizerService.GetTokenCountAsync(promptTemplate.Replace("{{ModuleSections}}", ""));

//            var lines = text.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries).ToList();
//            var currentChunkLines = new List<string>();
//            int currentChunkTokens = 0;

//            foreach (var line in lines)
//            {
//                int lineTokens =  _tokenizerService.GetTokenCountAsync(line + Environment.NewLine);
//                if (templateTokens + currentChunkTokens + lineTokens > maxTokensPerChunk && currentChunkLines.Count > 0)
//                {
//                    chunks.Add(string.Join(Environment.NewLine, currentChunkLines));
//                    currentChunkLines.Clear();
//                    currentChunkTokens = 0;
//                }
//                currentChunkLines.Add(line);
//                currentChunkTokens += lineTokens;
//            }

//            if (currentChunkLines.Count > 0)
//            {
//                chunks.Add(string.Join(Environment.NewLine, currentChunkLines));
//            }

//            return chunks;
//        }
//    }
//}