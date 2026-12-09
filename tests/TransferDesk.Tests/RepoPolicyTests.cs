using TransferDesk.Core.Versioning;

namespace TransferDesk.Tests;

public class RepoPolicyTests
{
    [Fact]
    public void VisibleProductNameIsNotHardCodedInTheWebApp()
    {
        var web = Path.Combine(VersionSet.RepoRoot(), "web", "src");
        var hits = Directory.GetFiles(web, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".ts") || path.EndsWith(".html") || path.EndsWith(".css"))
            .Select(path => new { path, text = File.ReadAllText(path) })
            .Where(item => item.text.Contains("TransferDesk", StringComparison.Ordinal))
            .Select(item => item.path)
            .ToList();

        Assert.True(hits.Count == 0, "Hard-coded product name in: " + string.Join(", ", hits));
    }

    [Fact]
    public void WorkbenchDoesNotCallTheVersionPageARegistry()
    {
        var web = Path.Combine(VersionSet.RepoRoot(), "web", "src");
        var hits = Directory.GetFiles(web, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".ts") || path.EndsWith(".html"))
            .Where(path => File.ReadAllText(path).Contains("registry", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.True(hits.Count == 0, "Do not name the version history a registry: " + string.Join(", ", hits));
    }

    [Fact]
    public void ConfigurationDoesNotContainSecrets()
    {
        var root = VersionSet.RepoRoot();
        var files = Directory.GetFiles(root, "appsettings*.json", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(root, "*.env", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("AZURE_OPENAI_API_KEY=", text, StringComparison.Ordinal);
            Assert.DoesNotContain("sk-", text, StringComparison.Ordinal);
            Assert.False(text.Contains("\"ApiKey\":", StringComparison.OrdinalIgnoreCase) && text.Contains("sk-", StringComparison.Ordinal));
        }
    }
}
