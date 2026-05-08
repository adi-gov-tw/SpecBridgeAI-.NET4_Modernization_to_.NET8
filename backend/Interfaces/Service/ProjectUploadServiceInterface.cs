/*
 * Interface overview: IProjectUploadService receives project archives from clients, stores them,
 * and provides helpers for extracting and converting configuration files.
 * Methods:
 *   - UploadProjectArchiveAsync(file): Persists the uploaded archive and returns a file identifier.
 *   - ExtractProjectFiles(fileId): Extracts the archive to a working directory and returns the path.
 *   - GetWebConfigAndConvertAsync(fileId): Returns both the raw web.config and the generated appsettings.json content.
 */
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Handles upload, extraction, and basic configuration retrieval for project archives.
    /// </summary>
    public interface IProjectUploadService
    {
        /// <summary>
        /// Stores the uploaded archive and returns a generated file identifier.
        /// </summary>
        Task<string> UploadProjectArchiveAsync(IFormFile file);

        /// <summary>
        /// Extracts the uploaded archive to a working directory and returns the path.
        /// </summary>
        string ExtractProjectFiles(string fileId);

        /// <summary>
        /// Retrieves web.config content and its converted appsettings.json counterpart.
        /// </summary>
        Task<(string WebConfigContent, string AppSettingsContent)> GetWebConfigAndConvertAsync(string fileId);
    }
}


