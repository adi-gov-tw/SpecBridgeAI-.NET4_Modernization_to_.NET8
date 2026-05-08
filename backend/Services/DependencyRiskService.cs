using CodeUpdateAIBackEnd.Models;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;
using System.Xml.Linq;

namespace CodeUpdateAIBackEnd.Services;

public class DependencyRiskService
{
    // 取得 csproj 裡的 PackageReference 列表
    public List<(string Name, string Version)> LoadPackageReferencesFromCsproj(string csprojPath)
    {
        var doc = XDocument.Load(csprojPath);
        return [.. doc.Descendants("PackageReference")
                  .Select(x => (
                      x.Attribute("Include")?.Value ?? "",
                      x.Attribute("Version")?.Value ?? ""
                  ))];
    }

    // 取得 packages.config 裡的套件列表
    public List<(string Name, string Version)> LoadPackageReferencesFromPackagesConfig(string packagesConfigPath)
    {
        var doc = XDocument.Load(packagesConfigPath);
        return [.. doc.Descendants("package")
                  .Select(x => (
                      x.Attribute("id")?.Value ?? "",
                      x.Attribute("version")?.Value ?? ""
                  ))];
    }

    // 取得 NuGet.org 上的最新版本
    public async Task<string> GetLatestVersionAsync(string packageId)
    {
        var providers = Repository.Provider.GetCoreV3();
        var repo = new SourceRepository(new PackageSource("https://api.nuget.org/v3/index.json"), providers);

        var metadata = await repo.GetResource<PackageMetadataResource>()
                                 .GetMetadataAsync(packageId, includePrerelease: false, includeUnlisted: false,
                                     new SourceCacheContext(), NullLogger.Instance, CancellationToken.None);

        var latest = metadata
            .OrderByDescending(m => m.Identity.Version)
            .FirstOrDefault()?.Identity.Version;

        return latest?.ToNormalizedString() ?? "";
    }

    // 偵測簡單升級風險規則（你可以再加入更細的邏輯）
    public string DetermineRisk(string current, string latest)
    {
        if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(latest)) return "Unknown";

        var currentVer = NuGetVersion.Parse(current);
        var latestVer = NuGetVersion.Parse(latest);

        if (currentVer.Major < latestVer.Major) return "High";
        if (currentVer.Minor < latestVer.Minor) return "Medium";
        return "Low";
    }

    // 找出哪些 .cs 檔案有引用某套件（依照 namespace 前綴）
    public List<string> FindFilesUsingPackage(string projectRoot, string packageNamespacePrefix)
    {
        var results = new List<string>();

        foreach (var file in Directory.GetFiles(projectRoot, "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(file);

            if (lines.Any(line => line.Contains($"using {packageNamespacePrefix}"))
                || lines.Any(line => line.Contains(packageNamespacePrefix + ".")))
            {
                results.Add(file.Replace(projectRoot, "").TrimStart('\\', '/'));
            }
        }

        return results;
    }

    // 主分析流程：同時檢查 csproj 及 packages.config
    public async Task<List<PackageRiskUsage>> AnalyzeDependenciesAsync(string projectDir)
    {
        var results = new List<PackageRiskUsage>();
        var packageDict = new Dictionary<string, string>(); // name -> version

        // 1. 讀取 packages.config
        var packagesConfigPath = Directory.GetFiles(projectDir, "packages.config", SearchOption.AllDirectories).FirstOrDefault();
        if (packagesConfigPath != null)
        {
            foreach (var (name, version) in LoadPackageReferencesFromPackagesConfig(packagesConfigPath))
            {
                if (!string.IsNullOrEmpty(name) && !packageDict.ContainsKey(name))
                    packageDict[name] = version;
            }
        }

        // 2. 讀取 csproj
        var csprojPath = Directory.GetFiles(projectDir, "*.csproj", SearchOption.AllDirectories).FirstOrDefault();
        if (csprojPath != null)
        {
            foreach (var (name, version) in LoadPackageReferencesFromCsproj(csprojPath))
            {
                if (!string.IsNullOrEmpty(name) && !packageDict.ContainsKey(name))
                    packageDict[name] = version;
            }
        }

        // 3. 分析每個套件
        foreach (var (name, version) in packageDict)
        {
            var latest = await GetLatestVersionAsync(name);
            var risk = DetermineRisk(version, latest);
            var usage = FindFilesUsingPackage(projectDir, name.Split('.')[0]);
            results.Add(new PackageRiskUsage
            {
                PackageName = name,
                CurrentVersion = version,
                LatestVersion = latest,
                UpgradeRisk = risk,
                UsedInFiles = usage
            });
        }

        return results;
    }
}
