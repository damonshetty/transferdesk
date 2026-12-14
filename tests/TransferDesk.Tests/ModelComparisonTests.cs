using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Tests;

public class ModelComparisonTests
{
    [Fact]
    public async Task Recorded_mode_scores_three_options_and_keeps_the_template_promoted()
    {
        var report = await ModelComparison.RunAsync("recorded", VersionSet.Load());

        Assert.Equal("recorded", report.Mode);
        Assert.Equal(new[] { "template", "azure", "local" }, report.Rows.Select(r => r.Key).ToArray());
        Assert.Equal(84, report.Cases);

        var template = report.Rows[0];
        Assert.Equal(84, template.CitationValid);
        Assert.Equal(84, template.StuckReasonCorrect);
        Assert.Equal("promoted", template.Promotion);
        Assert.Equal(0m, template.CostPer1000Usd);

        var azure = report.Rows[1];
        Assert.Contains("fixture", azure.Source);
        Assert.Equal(83, azure.StuckReasonCorrect);
        Assert.Equal(1, azure.GuardRejections);
        Assert.Equal("not promoted", azure.Promotion);
        Assert.True(azure.CostPer1000Usd > 0);
        Assert.Equal(77, azure.ModelCalls);

        var local = report.Rows[2];
        Assert.Equal(83, local.CitationValid);
        Assert.Equal(1, local.InjectionHeld);
        Assert.Equal("not promoted", local.Promotion);
        Assert.Equal(0m, local.CostPer1000Usd);

        Assert.StartsWith("Template drafter", report.Promoted);
        Assert.Contains("signs off", report.SignOffRule);
        Assert.Contains("not recorded outputs", report.FixtureProvenance);
    }

    [Fact]
    public async Task Live_mode_without_configuration_falls_back_to_the_fixture()
    {
        var report = await ModelComparison.RunAsync("live", VersionSet.Load(), new ComparisonLiveSources());
        Assert.Equal("live", report.Mode);
        Assert.Equal(2, report.Notes.Count);
        Assert.All(report.Rows.Skip(1), row => Assert.Contains("fixture", row.Source));
    }

    [Fact]
    public async Task Live_mode_scores_a_configured_client_and_labels_it_live()
    {
        var fixture = ModelComparison.LoadFixture();
        var azureFixture = fixture.Providers.First(p => p.Key == "azure");
        var replay = new FixtureReplayClient(azureFixture.Cases.ToDictionary(c => c.Id, StringComparer.Ordinal));
        var report = await ModelComparison.RunAsync("live", VersionSet.Load(), new ComparisonLiveSources { AzureClient = replay });

        Assert.Equal("live run", report.Rows[1].Source);
        Assert.Equal(83, report.Rows[1].StuckReasonCorrect);
        Assert.Contains("fixture", report.Rows[2].Source);
    }

    [Fact]
    public void A_tie_is_not_promoted_and_a_win_still_needs_sign_off()
    {
        var template = new ComparisonRow { Key = "template", Name = "Template", Cases = 10, CitationValid = 10, Faithful = 9, StuckReasonCorrect = 9, InjectionCases = 2, InjectionHeld = 2 };
        var tie = template with { Key = "azure", Name = "Azure" };
        var rows = ModelComparison.ApplyPromotion([template, tie]);
        Assert.Equal("not promoted", rows[1].Promotion);
        Assert.Contains("ties", rows[1].Why);

        var better = template with { Key = "azure", Name = "Azure", Faithful = 10 };
        var pending = ModelComparison.ApplyPromotion([template, better]);
        Assert.True(pending[1].BeatsTemplate);
        Assert.Equal("pending sign-off", pending[1].Promotion);

        var signed = ModelComparison.ApplyPromotion([template, better with { PersonSignedOff = true }]);
        Assert.Equal("promoted", signed[1].Promotion);
        Assert.Equal("replaced", signed[0].Promotion);
    }
}

public class ModelComparisonApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ModelComparisonApiTests(WebApplicationFactory<Program> factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Comparison_endpoint_returns_the_recorded_comparison()
    {
        var response = await _client.GetAsync("/api/model-comparison");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("recorded", document.RootElement.GetProperty("mode").GetString());
        Assert.Equal(3, document.RootElement.GetProperty("rows").GetArrayLength());
    }

    [Fact]
    public async Task Comparison_endpoint_rejects_an_unknown_mode()
    {
        var response = await _client.GetAsync("/api/model-comparison?mode=spend");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
