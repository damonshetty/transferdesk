using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TransferDesk.Core;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Tests;

public class ApiTests : IClassFixture<DeskApiFactory>
{
    private static readonly DateTime AsOf = new(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);
    private readonly DeskApiFactory _factory;

    public ApiTests(DeskApiFactory factory) => _factory = factory;

    [Fact]
    public async Task BrandingComesFromTheSingleConstant()
    {
        using var client = _factory.CreateClient();
        var branding = await client.GetFromJsonAsync<JsonElement>("/api/branding");

        Assert.Equal(AppBranding.Name, branding.GetProperty("name").GetString());
        Assert.Contains("not a real transfer system", branding.GetProperty("disclaimer").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task QueueAndDetailMaskSyntheticPiiAndCiteEvidence()
    {
        var raw = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, AsOf, CaseProfile.Demo);
        using var client = _factory.CreateClient();
        var queueJson = await client.GetStringAsync("/api/cases");
        var detail = raw.First(item => item.DemoTag == DemoTags.UnitClass);
        var detailJson = await client.GetStringAsync($"/api/cases/{detail.Id}");

        foreach (var item in raw)
        {
            Assert.DoesNotContain(item.Email, queueJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(item.ClientName, queueJson, StringComparison.Ordinal);
            Assert.DoesNotContain(item.Phone, queueJson, StringComparison.Ordinal);
            Assert.DoesNotContain(item.Email, detailJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(item.ClientName, detailJson, StringComparison.Ordinal);
            Assert.DoesNotContain(item.AccountRef, detailJson, StringComparison.Ordinal);
        }

        using var document = JsonDocument.Parse(detailJson);
        var root = document.RootElement;
        Assert.Equal("Unit-class mapping not found", root.GetProperty("chosenReasonLabel").GetString());
        Assert.True(root.GetProperty("events").GetArrayLength() >= 3);
        var citations = root.GetProperty("draft").GetProperty("citations").EnumerateArray().Select(item => item.GetString()).ToList();
        Assert.NotEmpty(citations);
        Assert.Contains(citations, id => id != null && id.StartsWith("EV-", StringComparison.Ordinal));
        Assert.Contains(citations, id => id == "RB-NOTE-01");
    }

    [Fact]
    public async Task ApprovalIsAppendOnlyAndRecordsTheGovernanceLine()
    {
        var versions = VersionSet.Load();
        using var client = _factory.CreateClient();
        var queue = await client.GetFromJsonAsync<JsonElement>("/api/cases");
        var id = queue.GetProperty("cases").EnumerateArray()
            .First(item => item.GetProperty("status").GetString() == "Open" && item.GetProperty("demoTag").GetString() == DemoTags.Residual)
            .GetProperty("id").GetString();

        var rejected = await client.PostAsJsonAsync($"/api/cases/{id}/decisions", new { decision = "Rejected", reviewer = "Casey Quinn" });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        var approved = await client.PostAsJsonAsync($"/api/cases/{id}/decisions", new
        {
            decision = "Approved",
            reviewer = "Casey Quinn",
            note = "Checked the residual quote. Contact rowan.secret@example.test if needed."
        });
        approved.EnsureSuccessStatusCode();
        var approvedJson = await approved.Content.ReadAsStringAsync();
        Assert.DoesNotContain("rowan.secret@example.test", approvedJson, StringComparison.OrdinalIgnoreCase);

        var again = await client.PostAsJsonAsync($"/api/cases/{id}/decisions", new { decision = "Approved", reviewer = "Casey Quinn" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var log = await client.GetFromJsonAsync<JsonElement>("/api/governance");
        var entry = log.EnumerateArray().Single(item => item.GetProperty("caseId").GetString() == id);
        Assert.Equal("Approved", entry.GetProperty("decision").GetString());
        Assert.Equal("Casey Quinn", entry.GetProperty("reviewer").GetString());
        Assert.Equal(versions.ModelVersion, entry.GetProperty("modelVersion").GetString());
        Assert.Equal(versions.PromptVersion, entry.GetProperty("promptVersion").GetString());
        Assert.Equal(versions.RulesVersion, entry.GetProperty("rulesVersion").GetString());
        Assert.True(entry.GetProperty("evidenceIds").GetArrayLength() > 0);
        Assert.DoesNotContain("example.test", entry.GetProperty("note").GetString(), StringComparison.OrdinalIgnoreCase);

        using var connection = new SqliteConnection(_factory.ConnectionString);
        connection.Open();
        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE governance_log SET reviewer = 'tampered' WHERE case_id = $id;";
        update.Parameters.AddWithValue("$id", id);
        var failure = Assert.Throws<SqliteException>(() => update.ExecuteNonQuery());
        Assert.Contains("append-only", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ScorecardEndpointMatchesTheEvalGate()
    {
        using var client = _factory.CreateClient();
        var scorecard = await client.GetFromJsonAsync<EvalScorecard>("/api/scorecard");

        Assert.NotNull(scorecard);
        Assert.True(scorecard.PassesFloors, scorecard.ToReport());
        Assert.Equal(0, scorecard.UncitedDrafts);
    }

    [Fact]
    public async Task DrafterStatusIsTemplateWithNoSpend()
    {
        using var client = _factory.CreateClient();
        var status = await client.GetFromJsonAsync<JsonElement>("/api/drafter");

        Assert.Equal("Template", status.GetProperty("mode").GetString());
        Assert.Equal("Template", status.GetProperty("serving").GetString());
        Assert.False(status.GetProperty("hostedConfigured").GetBoolean());
        Assert.Equal(0, status.GetProperty("estimatedCostUsdToday").GetDecimal());
        Assert.Equal(0, status.GetProperty("modelCallsToday").GetInt32());
        Assert.False(status.GetProperty("capApplies").GetBoolean());
        Assert.Contains("hosted model is off", status.GetProperty("note").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DraftEvalAndHistoryAreServedFromThisProcess()
    {
        using var client = _factory.CreateClient();
        var eval = await client.GetFromJsonAsync<JsonElement>("/api/draft-eval");
        var history = await client.GetFromJsonAsync<JsonElement>("/api/history");

        Assert.Equal("ran", eval.GetProperty("template").GetProperty("status").GetString());
        Assert.Equal(0, eval.GetProperty("template").GetProperty("piiLeaks").GetInt32());
        Assert.Equal("not run", eval.GetProperty("ollama").GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, eval.GetProperty("ollama").GetProperty("piiLeaks").ValueKind);
        Assert.Equal("not run", eval.GetProperty("azureOpenAI").GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, eval.GetProperty("azureOpenAI").GetProperty("validCitations").ValueKind);
        Assert.False(eval.GetProperty("seededChallenger").GetProperty("beatsTemplate").GetBoolean());
        Assert.Equal("not promoted", history.GetProperty("records").EnumerateArray()
            .Single(item => item.GetProperty("version").GetString() == "scripted-challenger-v0")
            .GetProperty("outcome").GetString());
        var prompt = history.GetProperty("records").EnumerateArray()
            .Single(item => item.GetProperty("kind").GetString() == "prompt");
        Assert.Equal(64, prompt.GetProperty("sha256").GetString()!.Length);
        Assert.Contains("signs off", history.GetProperty("promotionRule").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DocsAreTheModelCardAndRiskRegister()
    {
        using var client = _factory.CreateClient();
        var card = await client.GetStringAsync("/api/docs/model-card");
        var risks = await client.GetStringAsync("/api/docs/risk-register");
        var missing = await client.GetAsync("/api/docs/../appsettings.json");

        Assert.Contains("mlnet-lbfgs-v1", card, StringComparison.Ordinal);
        Assert.Contains("Risk register", risks, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}

public sealed class DeskApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"transferdesk-{Guid.NewGuid():N}.db");

    public string ConnectionString => $"Data Source={_dbPath}";

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:App", ConnectionString);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(new FixedClock(new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc)));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbPath + suffix;
            if (File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                }
                catch (IOException)
                {
                }
            }
        }
    }
}
