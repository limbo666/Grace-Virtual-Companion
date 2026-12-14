using System.Text.Json;
using System.Text.Json.Serialization;
using Companion.Core.Models;

namespace Companion.Core.Engine;

public sealed class CompanionPackage
{
    public CompanionManifest Manifest { get; }
    public string RootDirectory { get; }

    public CompanionPackage(CompanionManifest manifest, string rootDirectory)
    {
        Manifest = manifest;
        RootDirectory = rootDirectory;
    }

    public string GetSpritePath(int heightPreset, string fileName)
        => Path.Combine(RootDirectory, "sprites", heightPreset.ToString(), fileName);
}

public static class CompanionLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static JsonSerializerOptions SerializerOptions => JsonOptions;

    public static List<CompanionPackage> DiscoverCompanions(string companionsRoot)
    {
        var result = new List<CompanionPackage>();
        if (!Directory.Exists(companionsRoot))
            return result;

        foreach (var dir in Directory.GetDirectories(companionsRoot))
        {
            var manifestPath = Path.Combine(dir, "companion.json");
            if (!File.Exists(manifestPath))
                continue;

            var json = File.ReadAllText(manifestPath);
            var manifest = JsonSerializer.Deserialize<CompanionManifest>(json, JsonOptions);
            if (manifest is null)
                continue;

            manifest.BuildIndex();
            result.Add(new CompanionPackage(manifest, dir));
        }

        return result;
    }
}
