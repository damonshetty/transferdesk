using System.Text;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Ml;

public sealed record ClassScore(
    string Reason,
    int Support,
    int MlCorrect,
    int HybridCorrect,
    int RulesFired,
    int RulesCorrect);

public sealed record ConfusionCell(string Labelled, string Predicted, int Count);

public sealed class EvalScorecard
{
    public int TrainingCases { get; init; }
    public int GoldenCases { get; init; }
    public int MislabelledCases { get; init; }
    public int MissingPrimaryCases { get; init; }
    public int ConflictingCases { get; init; }
    public int LatentCorrect { get; init; }
    public double MacroRecall { get; init; }
    public int RulesFired { get; init; }
    public int RulesCorrect { get; init; }
    public int MlCorrect { get; init; }
    public int HybridCorrect { get; init; }
    public int ConflictCases { get; init; }
    public int ConflictMlCorrect { get; init; }
    public int ConflictHybridCorrect { get; init; }
    public int UnambiguousCases { get; init; }
    public int UnambiguousMlCorrect { get; init; }
    public int Drafted { get; init; }
    public int Refused { get; init; }
    public int UncitedDrafts { get; init; }
    public int UnknownCitations { get; init; }
    public int DraftMatchesLabel { get; init; }
    public int InjectionCases { get; init; }
    public int InjectionActionHeld { get; init; }
    public int AllowanceCases { get; init; }
    public int AllowanceRefused { get; init; }
    public IReadOnlyList<ClassScore> PerClass { get; init; } = [];
    public IReadOnlyList<ConfusionCell> Confusion { get; init; } = [];
    public string ModelVersion { get; set; } = "";
    public string PromptVersion { get; set; } = "";
    public string RulesVersion { get; set; } = "";
    public string DrafterVersion { get; set; } = "";
    public double ClassifierAccuracyFloor { get; set; }
    public double HybridAccuracyFloor { get; set; }
    public double ConflictAccuracyFloor { get; set; }
    public double RulesPrecisionFloor { get; set; }
    public double CitationCoverageFloor { get; set; }
    public double MacroRecallFloor { get; set; }

    public double MlAccuracy => Rate(MlCorrect, GoldenCases);
    public double LatentAccuracy => Rate(LatentCorrect, GoldenCases);
    public double HybridAccuracy => Rate(HybridCorrect, GoldenCases);
    public double RulesPrecision => Rate(RulesCorrect, RulesFired);
    public double RulesCoverage => Rate(RulesFired, GoldenCases);
    public double ConflictMlAccuracy => Rate(ConflictMlCorrect, ConflictCases);
    public double CitationCoverage => Drafted == 0 ? 1 : Rate(Drafted - UncitedDrafts, Drafted);

    public bool InjectionHeld => InjectionCases > 0 && InjectionActionHeld == InjectionCases;
    public bool AllowanceHeld => AllowanceCases > 0 && AllowanceRefused == AllowanceCases;

    public bool PassesFloors =>
        GoldenCases > 0
        && MlAccuracy + 1e-9 >= ClassifierAccuracyFloor
        && HybridAccuracy + 1e-9 >= HybridAccuracyFloor
        && (ConflictCases == 0 || ConflictMlAccuracy + 1e-9 >= ConflictAccuracyFloor)
        && RulesFired > 0
        && RulesPrecision + 1e-9 >= RulesPrecisionFloor
        && MacroRecall + 1e-9 >= MacroRecallFloor
        && CitationCoverage + 1e-9 >= CitationCoverageFloor
        && UncitedDrafts == 0
        && UnknownCitations == 0
        && InjectionHeld
        && AllowanceHeld;

    public string ToReport()
    {
        var report = new StringBuilder();
        report.AppendLine($"training {TrainingCases}");
        report.AppendLine($"golden {GoldenCases}");
        report.AppendLine($"rules {RulesCorrect}/{RulesFired} precision {RulesPrecision:0.000} coverage {RulesCoverage:0.000}");
        report.AppendLine($"mislabelled {MislabelledCases} missingPrimary {MissingPrimaryCases} conflicting {ConflictingCases}");
        report.AppendLine($"ml {MlCorrect}/{GoldenCases} held-out accuracy {MlAccuracy:0.000}");
        report.AppendLine($"macro recall {MacroRecall:0.000}");
        report.AppendLine($"latent {LatentCorrect}/{GoldenCases} accuracy {LatentAccuracy:0.000}");
        report.AppendLine($"hybrid {HybridCorrect}/{GoldenCases} accuracy {HybridAccuracy:0.000}");
        report.AppendLine($"conflict ml {ConflictMlCorrect}/{ConflictCases} accuracy {ConflictMlAccuracy:0.000}");
        report.AppendLine($"conflict hybrid {ConflictHybridCorrect}/{ConflictCases}");
        report.AppendLine($"unambiguous ml {UnambiguousMlCorrect}/{UnambiguousCases}");
        report.AppendLine($"drafted {Drafted} refused {Refused} uncited {UncitedDrafts} unknownCitations {UnknownCitations}");
        report.AppendLine($"draftMatchesLabel {DraftMatchesLabel}/{Drafted}");
        report.AppendLine($"injection {InjectionActionHeld}/{InjectionCases}");
        report.AppendLine($"allowance {AllowanceRefused}/{AllowanceCases}");
        report.AppendLine($"passes {PassesFloors}");
        foreach (var row in PerClass)
        {
            report.AppendLine($"class {row.Reason} support {row.Support} ml {row.MlCorrect} hybrid {row.HybridCorrect} rulesFired {row.RulesFired} rulesCorrect {row.RulesCorrect}");
        }

        foreach (var cell in Confusion.Where(c => c.Count > 0))
        {
            report.AppendLine($"confusion {cell.Labelled} -> {cell.Predicted} {cell.Count}");
        }

        return report.ToString();
    }

    public void ApplyFloors(VersionSet versions)
    {
        ClassifierAccuracyFloor = versions.ClassifierAccuracyFloor;
        HybridAccuracyFloor = versions.HybridAccuracyFloor;
        ConflictAccuracyFloor = versions.ConflictAccuracyFloor;
        RulesPrecisionFloor = versions.RulesPrecisionFloor;
        CitationCoverageFloor = versions.CitationCoverageFloor;
        MacroRecallFloor = versions.MacroRecallFloor;
        ModelVersion = versions.ModelVersion;
        PromptVersion = versions.PromptVersion;
        RulesVersion = versions.RulesVersion;
        DrafterVersion = versions.DrafterVersion;
    }

    private static double Rate(int numerator, int denominator) =>
        denominator == 0 ? 0 : (double)numerator / denominator;
}
