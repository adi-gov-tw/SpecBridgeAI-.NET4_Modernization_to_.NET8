/*
 * Interface overview: IProjectScannerService inspects extracted archives to build directory trees
 * and collect MSBuild project metadata used later in the pipeline.
 * Methods:
 *   - ScanDirectoryStructure(rootPath): Returns a DirectoryNode representing the folder hierarchy.
 *   - ExtractProjectMetadata(rootPath): Returns metadata for each discovered project file.
 */
using System.Collections.Generic;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Scans uploaded archives to discover directory trees and project metadata.
    /// </summary>
    public interface IProjectScannerService
    {
        /// <summary>
        /// Walks the root folder and constructs a directory tree representation.
        /// </summary>
        DirectoryNode ScanDirectoryStructure(string rootPath);

        /// <summary>
        /// Extracts project-level metadata (framework, references, etc.).
        /// </summary>
        List<ProjectMetadata> ExtractProjectMetadata(string rootPath);

        /// <summary>
        /// 從 .csproj 檔案中提取專案名稱
        /// 優先順序: RootNamespace > AssemblyName > 檔案名稱
        /// </summary>
        string ExtractProjectNameFromCsproj(string csprojPath);

        /// <summary>
        /// 從目錄中尋找 .csproj 並提取專案名稱
        /// </summary>
        string ExtractProjectNameFromDirectory(string rootPath);
    }
}



