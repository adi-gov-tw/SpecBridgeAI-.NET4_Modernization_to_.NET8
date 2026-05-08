using CodeUpdateAIBackEnd.Interfaces.Service;
using Microsoft.ML.Tokenizers;
namespace CodeUpdateAIBackEnd.Services
{
    public class HuggingFaceTokenizerService : ITokenizerService
    {
        public int GetTokenCountAsync(string text)
        {
            Tokenizer tokenizer = TiktokenTokenizer.CreateForEncoding("cl100k_base");
            int tokens =  tokenizer.CountTokens(text);
            return tokens;
        }

        public Task<List<string>> SplitPromptIntoChunksAsync(string prompt, int maxTokensPerChunk)
        {
            List<string> chunks = [];
            for (int i = 0; i < prompt.Length; i += maxTokensPerChunk)
            {
                int length = Math.Min(maxTokensPerChunk, prompt.Length - i);
                chunks.Add(prompt.Substring(i, length));
            }
            return Task.FromResult(chunks);
        }
    }
}
