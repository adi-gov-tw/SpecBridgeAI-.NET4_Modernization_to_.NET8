using System;
using System.IO;
using System.Collections.Generic;
using System.Xml.Linq;
using System.Linq;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Interfaces.Service;

namespace CodeUpdateAIBackEnd.Services
{
    public class ProjectScannerService : IProjectScannerService
    {
        // 1. 掃描目錄結構
        public DirectoryNode ScanDirectoryStructure(string rootPath)
        {
            var root = new DirectoryNode
            {
                Name = new DirectoryInfo(rootPath).Name,
                FullPath = rootPath,
                SubDirectories = [],
                Files = []
            };

            ScanRecursive(root, rootPath);
            return root;
        }

        private void ScanRecursive(DirectoryNode parent, string path)
        {
            // 掃描資料夾
            foreach (var dir in Directory.GetDirectories(path))
            {
                var child = new DirectoryNode
                {
                    Name = Path.GetFileName(dir),
                    FullPath = dir,
                    SubDirectories = [],
                    Files = []
                };
                parent.SubDirectories.Add(child);
                ScanRecursive(child, dir);
            }

            // 掃描檔案
            foreach (var file in Directory.GetFiles(path))
            {
                parent.Files.Add(new FileNode
                {
                    Name = Path.GetFileName(file),
                    FullPath = file,
                });
            }
        }

        // 2. 專案元資料提取
        public List<ProjectMetadata> ExtractProjectMetadata(string rootPath)
        {
            var projects = new List<ProjectMetadata>();
            foreach (var csprojPath in Directory.GetFiles(rootPath, "*.csproj", SearchOption.AllDirectories))
            {
                var xdoc = XDocument.Load(csprojPath);
                var project = new ProjectMetadata
                {
                    Name = Path.GetFileNameWithoutExtension(csprojPath),
                    Path = csprojPath,
                    TargetFramework =
                        xdoc.Descendants("TargetFramework").FirstOrDefault()?.Value ?? "Unknown",
                    PackageReferences = new List<PackageReference>()
                };

                // 解析 <PackageReference>
                foreach (var pkg in xdoc.Descendants("PackageReference"))
                {
                    var id = pkg.Attribute("Include")?.Value ?? "";
                    var ver = pkg.Attribute("Version")?.Value ?? "";
                    project.PackageReferences.Add(new PackageReference { Id = id, Version = ver });
                }

                // 解析 packages.config(舊專案格式)
                var pkgConfigPath = Path.Combine(Path.GetDirectoryName(csprojPath)!, "packages.config");
                if (File.Exists(pkgConfigPath))
                {
                    var pkgConfigDoc = XDocument.Load(pkgConfigPath);
                    foreach (var pkg in pkgConfigDoc.Descendants("package"))
                    {
                        var id = pkg.Attribute("id")?.Value ?? "";
                        var ver = pkg.Attribute("version")?.Value ?? "";
                        project.PackageReferences.Add(new PackageReference { Id = id, Version = ver });
                    }
                }

                // 判斷專案類型(簡單範例,可依需求擴充)
                project.ProjectType = DetectProjectType(xdoc);
                projects.Add(project);
            }
            return projects;
        }

        // 判斷專案類型(僅供範例)
        private string DetectProjectType(XDocument xdoc)
        {
            if (xdoc.ToString().Contains("Microsoft.NET.Sdk.Web"))
                return "ASP.NET Core web";
            if (xdoc.ToString().Contains("System.Web"))
                return "ASP.NET WebForms";
            if (xdoc.ToString().Contains("WCF"))
                return "WCF";
            return "Library/Other";
        }

        /// <summary>
        /// 從 .csproj 檔案中提取專案名稱
        /// 優先順序: RootNamespace > AssemblyName > 檔案名稱
        /// </summary>
        public string ExtractProjectNameFromCsproj(string csprojPath)
        {
            try
            {
                if (!File.Exists(csprojPath))
                {
                    return ConversionUploadRequest.DefaultProjectName;
                }

                var xdoc = XDocument.Load(csprojPath);

                // 1. 優先讀取 RootNamespace
                var rootNamespace = xdoc.Descendants("RootNamespace").FirstOrDefault()?.Value;
                if (!string.IsNullOrWhiteSpace(rootNamespace))
                {
                    return rootNamespace;
                }

                // 2. 其次讀取 AssemblyName
                var assemblyName = xdoc.Descendants("AssemblyName").FirstOrDefault()?.Value;
                if (!string.IsNullOrWhiteSpace(assemblyName))
                {
                    return assemblyName;
                }

                // 3. 最後使用檔案名稱
                return Path.GetFileNameWithoutExtension(csprojPath);
            }
            catch (Exception)
            {
                // 如果解析失敗，使用檔案名稱
                return Path.GetFileNameWithoutExtension(csprojPath);
            }
        }

        /// <summary>
        /// 從目錄中尋找 .csproj 並提取專案名稱
        /// </summary>
        public string ExtractProjectNameFromDirectory(string rootPath)
        {
            try
            {
                var csprojFiles = Directory.GetFiles(rootPath, "*.csproj", SearchOption.AllDirectories);
                if (csprojFiles.Length > 0)
                {
                    // 如果有多個 .csproj，選擇最上層的
                    var topLevelCsproj = csprojFiles
                        .OrderBy(f => f.Split(Path.DirectorySeparatorChar).Length)
                        .FirstOrDefault();

                    if (topLevelCsproj != null)
                    {
                        return ExtractProjectNameFromCsproj(topLevelCsproj);
                    }
                }

                return ConversionUploadRequest.DefaultProjectName;
            }
            catch (Exception)
            {
                return ConversionUploadRequest.DefaultProjectName;
            }
        }
    }
}
