using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;

namespace CodeUpdateAIBackEnd.Services
{
    public class ManifestService : IManifestServiceInterface
    {
        // 產生 Manifest 並儲存為 JSON 檔案
        public string GenerateProjectManifest(
            DirectoryNode directoryTree,
            List<ProjectMetadata> projects,
            string outputFolder)
        {
            // 設計 Manifest 資料結構
            var manifest = new ProjectManifest
            {
                GeneratedAt = DateTime.UtcNow,
                DirectoryTree = directoryTree,
                Projects = projects
            };

            // 將 manifest 物件序列化為 JSON 字串
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(manifest, options);

            // 儲存 JSON 到指定資料夾
            Directory.CreateDirectory(outputFolder);
            string manifestPath = Path.Combine(outputFolder, "manifest.json");
            File.WriteAllText(manifestPath, json);

            return manifestPath; // 回傳 manifest 路徑
        }
    }
}
