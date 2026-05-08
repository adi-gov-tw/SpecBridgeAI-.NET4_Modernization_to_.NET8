/*
 * Interface overview: IManifestServiceInterface produces manifest documents that capture the project
 * directory layout and project metadata discovered during scanning.
 * Methods:
 *   - GenerateProjectManifest(directoryTree, projects, outputFolder): Creates the manifest and returns its location/content.
 */
using System.Collections.Generic;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Builds the project manifest that captures directory structure and project metadata.
    /// </summary>
    public interface IManifestServiceInterface
    {
        /// <summary>
        /// Generates a manifest document for the supplied directory tree and project list.
        /// </summary>
        /// <param name="directoryTree">Directory hierarchy discovered during scanning.</param>
        /// <param name="projects">Project metadata extracted from the upload.</param>
        /// <param name="outputFolder">Base folder where manifest artefacts should be stored.</param>
        string GenerateProjectManifest(DirectoryNode directoryTree, List<ProjectMetadata> projects, string outputFolder);
    }
}



