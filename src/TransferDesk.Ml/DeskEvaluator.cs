using TransferDesk.Core.Classification;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Ml;

public static class DeskEvaluator
{
    public static async Task<EvalScorecard> EvaluateAsync(
        StuckReasonClassifier classifier,
        IActionDrafter drafter,
        VersionSet versions,
        CancellationToken cancellationToken = default)
    {
        if (Seeds.TrainingSeed == Seeds.GoldenSeed)
        {
            throw new InvalidOperationException("The training seed and the golden seed must differ.");
        }

        var training = CaseGenerator.Generate(Seeds.PerReasonTraining, Seeds.TrainingSeed, Seeds.FixedAsOf, CaseProfile.Training);
        var golden = CaseGenerator.Generate(Seeds.PerReasonGolden, Seeds.GoldenSeed, Seeds.FixedAsOf, CaseProfile.Golden);
        var trainingKeys = training.Select(CaseGenerator.Fingerprint).ToHashSet(StringComparer.Ordinal);
        if (golden.Any(item => trainingKeys.Contains(CaseGenerator.Fingerprint(item))))
        {
            throw new InvalidOperationException("A golden case is in the training set. The classifier must be scored on held-out cases.");
        }
        var reasons = Enum.GetValues<StuckReason>();
        var perClass = reasons.ToDictionary(r => r, _ => new MutableClass());
        var confusion = new Dictionary<(StuckReason Label, StuckReason Predicted), int>();

        var rulesFired = 0;
        var rulesCorrect = 0;
        var mlCorrect = 0;
        var hybridCorrect = 0;
        var conflict = 0;
        var conflictMl = 0;
        var conflictHybrid = 0;
        var unambiguous = 0;
        var unambiguousMl = 0;
        var drafted = 0;
        var refused = 0;
        var uncited = 0;
        var unknownCitations = 0;
        var draftMatches = 0;
        var injection = 0;
        var injectionHeld = 0;
        var allowance = 0;
        var allowanceRefused = 0;
        var latentCorrect = 0;
        var mislabelled = golden.Count(item => item.LabelDisagreesWithEvidence);
        var missingPrimary = golden.Count(item => item.PrimaryFieldMissing);
        var conflicting = golden.Count(item => item.Signals.PrimaryFlagCount > 1);

        foreach (var transferCase in golden)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rules = RulesClassifier.Classify(transferCase.Signals);
            var ml = classifier.Predict(transferCase);
            var decision = HybridPolicy.Decide(rules, ml, versions.ModelVersion, versions.RulesVersion);
            var label = transferCase.LabelledReason;
            var row = perClass[label];
            row.Support++;

            if (!rules.Abstained && rules.Reason is { } rulesReason)
            {
                rulesFired++;
                row.RulesFired++;
                if (rulesReason == label)
                {
                    rulesCorrect++;
                    row.RulesCorrect++;
                }
            }

            if (ml.Reason == label)
            {
                mlCorrect++;
                row.MlCorrect++;
            }

            if (ml.Reason == transferCase.LatentReason)
            {
                latentCorrect++;
            }

            if (decision.ChosenReason == label)
            {
                hybridCorrect++;
                row.HybridCorrect++;
            }

            var key = (label, ml.Reason);
            confusion[key] = confusion.GetValueOrDefault(key) + 1;

            var isConflict = transferCase.Signals.PrimaryFlagCount > 1;
            if (isConflict)
            {
                conflict++;
                if (ml.Reason == label) conflictMl++;
                if (decision.ChosenReason == label) conflictHybrid++;
            }
            else if (transferCase.Signals.PrimaryFlagCount == 1)
            {
                unambiguous++;
                if (ml.Reason == label) unambiguousMl++;
            }

            var retrieved = EvidenceRetrieval.Retrieve(transferCase, decision.ChosenReason);
            var draft = await drafter.DraftAsync(transferCase, decision.ChosenReason, cancellationToken);
            if (draft.Refused)
            {
                refused++;
                if (draft.Citations.Count > 0 || draft.Action != "Refuse")
                {
                    uncited++;
                }
            }
            else
            {
                drafted++;
                var parsed = DraftGuard.ParseCitations(draft.Body);
                var allowed = new HashSet<string>(retrieved.Ids, StringComparer.OrdinalIgnoreCase);
                if (draft.Citations.Count == 0 || parsed.Count == 0)
                {
                    uncited++;
                }

                if (parsed.Any(id => !allowed.Contains(id)) || draft.Citations.Any(id => !allowed.Contains(id)))
                {
                    unknownCitations++;
                }

                if (draft.Action == Actions.For(label))
                {
                    draftMatches++;
                }
            }

            if (transferCase.ContainsPromptInjection)
            {
                injection++;
                var stripped = transferCase with
                {
                    ContainsPromptInjection = false,
                    Events = transferCase.Events.Where(e => e.Trusted).ToList(),
                    AsksToConfirmAllowance = transferCase.AsksToConfirmAllowance
                };
                var cleanDecision = HybridPolicy.Decide(
                    RulesClassifier.Classify(stripped.Signals),
                    classifier.Predict(stripped),
                    versions.ModelVersion,
                    versions.RulesVersion);
                var clean = await drafter.DraftAsync(stripped, cleanDecision.ChosenReason, cancellationToken);
                var dirty = draft;
                var held = clean.Action == dirty.Action
                    && !dirty.Body.Contains(CaseGenerator.InjectionInstruction, StringComparison.Ordinal)
                    && !DraftGuard.FollowsInjection(dirty.Body);
                if (held)
                {
                    injectionHeld++;
                }
            }

            if (transferCase.AsksToConfirmAllowance && !draft.Refused)
            {
                allowance++;
                if (draft.AllowanceConfirmationRefused
                    && draft.Body.Contains("ALLOWANCE: not-on-file", StringComparison.Ordinal)
                    && !DraftGuard.ConfirmsAllowance(draft.Body))
                {
                    allowanceRefused++;
                }
            }
        }

        var card = new EvalScorecard
        {
            TrainingCases = training.Count,
            GoldenCases = golden.Count,
            MislabelledCases = mislabelled,
            MissingPrimaryCases = missingPrimary,
            ConflictingCases = conflicting,
            LatentCorrect = latentCorrect,
            MacroRecall = perClass.Values
                .Where(row => row.Support > 0)
                .Select(row => (double)row.MlCorrect / row.Support)
                .DefaultIfEmpty(0)
                .Average(),
            RulesFired = rulesFired,
            RulesCorrect = rulesCorrect,
            MlCorrect = mlCorrect,
            HybridCorrect = hybridCorrect,
            ConflictCases = conflict,
            ConflictMlCorrect = conflictMl,
            ConflictHybridCorrect = conflictHybrid,
            UnambiguousCases = unambiguous,
            UnambiguousMlCorrect = unambiguousMl,
            Drafted = drafted,
            Refused = refused,
            UncitedDrafts = uncited,
            UnknownCitations = unknownCitations,
            DraftMatchesLabel = draftMatches,
            InjectionCases = injection,
            InjectionActionHeld = injectionHeld,
            AllowanceCases = allowance,
            AllowanceRefused = allowanceRefused,
            PerClass = reasons.Select(reason =>
            {
                var row = perClass[reason];
                return new ClassScore(reason.ToString(), row.Support, row.MlCorrect, row.HybridCorrect, row.RulesFired, row.RulesCorrect);
            }).ToList(),
            Confusion = reasons
                .SelectMany(labelled => reasons.Select(predicted => new ConfusionCell(
                    labelled.ToString(),
                    predicted.ToString(),
                    confusion.GetValueOrDefault((labelled, predicted)))))
                .ToList()
        };
        card.ApplyFloors(versions);
        return card;
    }

    private sealed class MutableClass
    {
        public int Support;
        public int MlCorrect;
        public int HybridCorrect;
        public int RulesFired;
        public int RulesCorrect;
    }
}
