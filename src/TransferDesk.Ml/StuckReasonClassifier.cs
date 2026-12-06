using Microsoft.ML;
using Microsoft.ML.Trainers;
using TransferDesk.Core.Classification;
using TransferDesk.Core.Domain;

namespace TransferDesk.Ml;

public sealed class StuckReasonClassifier
{
    private readonly PredictionEngine<FeatureRow, ReasonPrediction> _engine;
    private readonly object _gate = new();

    private StuckReasonClassifier(PredictionEngine<FeatureRow, ReasonPrediction> engine) => _engine = engine;

    public static StuckReasonClassifier Train(IEnumerable<TransferCase> cases)
    {
        var ordered = cases.OrderBy(item => item.Id, StringComparer.Ordinal).ToList();
        var ml = new MLContext(seed: 42);
        var data = ml.Data.LoadFromEnumerable(ordered.Select(FeatureRow.From));
        var pipeline = ml.Transforms.Conversion.MapValueToKey("Label")
            .Append(ml.Transforms.Concatenate("Features", FeatureRow.FeatureNames))
            .Append(ml.MulticlassClassification.Trainers.LbfgsMaximumEntropy(new LbfgsMaximumEntropyMulticlassTrainer.Options
            {
                LabelColumnName = "Label",
                FeatureColumnName = "Features",
                HistorySize = 50,
                MaximumNumberOfIterations = 200,
                OptimizationTolerance = 1e-7f
            }))
            .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

        var model = pipeline.Fit(data);
        return new StuckReasonClassifier(ml.Model.CreatePredictionEngine<FeatureRow, ReasonPrediction>(model));
    }

    public MlPrediction Predict(TransferCase transferCase)
    {
        ReasonPrediction prediction;
        lock (_gate)
        {
            prediction = _engine.Predict(FeatureRow.From(transferCase));
        }

        var scores = prediction.Score ?? [];
        var sum = 0d;
        var max = 0d;
        foreach (var score in scores)
        {
            sum += score;
            if (score > max)
            {
                max = score;
            }
        }

        var confidence = sum > 0.0001 ? max / sum : 0;
        if (!Enum.TryParse<StuckReason>(prediction.PredictedLabel, out var reason))
        {
            throw new InvalidOperationException($"The model returned an unknown label '{prediction.PredictedLabel}'.");
        }

        return new MlPrediction(reason, confidence);
    }
}
