/*
 * Interface overview: IFileTreeInterface transforms backend directory nodes into
 * the flattened structure used by the frontend tree view.
 * Methods:
 *   - ConvertDirectoryNodeToFrontendFileNode(directoryNode): Recursively maps metadata into a FrontendFileNode DTO.
 */
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// 檔案樹轉換介面：將後端的目錄樹模型轉換為前端可視化的檔案樹格式。
    /// </summary>
    public interface IFileTreeInterface
    {
        /// <summary>
        /// 將目錄樹節點轉換為前端檔案樹節點。
        /// </summary>
        /// <param name="directoryNode">後端的目錄樹根或子節點。</param>
        public FrontendFileNode ConvertDirectoryNodeToFrontendFileNode(DirectoryNode directoryNode);
    }
}


