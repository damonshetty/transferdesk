using System.Text.Json;

namespace TransferDesk.Core.Versioning;

public sealed class VersionSet
{
    public string PromptVersion { get; init; } = "";
    public string ModelVersion { get; init; } = "";
    public string RulesVersion { get; init; } = "";
    public string DrafterVersion { get; init; } = "";
    public double ClassifierAccuracyFloor { get; init; }
    public double HybridAccuracyFloor { get; init; }
    public double ConflictAccuracyFloor { get; init; }
    public double RulesPrecisionFloor { get; init; }
    public double CitationCoverageFloor { get; init; }
    public double MacroRecallFloor { get; init; }

    public static VersionSet Load()
    {
        var path = Locate("config/versions.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<VersionSet>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("config/versions.json was empty.");
    }

    public static string Locate(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not find {relative} from {AppContext.BaseDirectory}.");
    }

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TransferDesk.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root.");
    }
}
