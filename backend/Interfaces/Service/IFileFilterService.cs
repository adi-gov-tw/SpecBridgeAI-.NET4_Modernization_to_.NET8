/*
 * Interface overview: IFileFilterService centralises include/exclude rules that limit which files
 * enter the analysis and conversion pipelines (e.g. skip binaries, temp files).
 * Methods:
 *   - ShouldIncludeFile(filePath): Returns true when the file should be processed by downstream services.
 */
namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// æª”æ??æ¿¾è¦å?ä»‹é¢ï¼šæ±ºå®šç‰¹å®šè·¯å¾‘æ˜¯?¦ç??¥å???è½‰æ???    /// </summary>
    public interface IFileFilterService
    {
        /// <summary>
        /// ?¤æ–·?‡å?æª”æ?è·¯å??¯å¦?‰ç??¥è??†ï??½å???é»‘å????¯æ??ç?è¦å?ï¼‰ã€?        /// </summary>
        bool ShouldIncludeFile(string filePath);
    }
}


