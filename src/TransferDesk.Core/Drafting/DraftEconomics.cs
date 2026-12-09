using System.Globalization;
using TransferDesk.Core.Desk;

namespace TransferDesk.Core.Drafting;

public sealed record TokenPrices(decimal InputUsdPerMillion, decimal OutputUsdPerMillion)
{
    public decimal Estimate(long inputTokens, long outputTokens)
    {
        var cost = (inputTokens / 1_000_000m) * InputUsdPerMillion
            + (outputTokens / 1_000_000m) * OutputUsdPerMillion;
        return decimal.Round(cost, 6, MidpointRounding.AwayFromZero);
    }
}

public sealed record DraftSpendSnapshot(
    decimal EstimatedCostUsd,
    long InputTokens,
    long OutputTokens,
    int ModelCalls,
    int UnpricedCalls,
    int GuardFallbacks,
    int CapFallbacks);

/// <summary>
/// In-memory spend for the life of the process. A scale-to-zero wake starts again at zero.
/// </summary>
public sealed class DraftSpend
{
    private readonly object _gate = new();
    private readonly Dictionary<DateOnly, Day> _days = new();

    public bool CapReached(DateOnly day, decimal cap)
    {
        lock (_gate)
        {
            return Bucket(day).Usd >= cap;
        }
    }

    public void Add(DateOnly day, long inputTokens, long outputTokens, decimal usd, bool unpriced)
    {
        lock (_gate)
        {
            var bucket = Bucket(day);
            bucket.Input += inputTokens;
            bucket.Output += outputTokens;
            bucket.Usd += usd;
            bucket.Calls++;
            if (unpriced)
            {
                bucket.Unpriced++;
            }
        }
    }

    public void NoteGuardFallback(DateOnly day)
    {
        lock (_gate)
        {
            Bucket(day).GuardFallbacks++;
        }
    }

    public void NoteCapFallback(DateOnly day)
    {
        lock (_gate)
        {
            Bucket(day).CapFallbacks++;
        }
    }

    public DraftSpendSnapshot Snapshot(DateOnly day)
    {
        lock (_gate)
        {
            var bucket = Bucket(day);
            return new DraftSpendSnapshot(
                bucket.Usd,
                bucket.Input,
                bucket.Output,
                bucket.Calls,
                bucket.Unpriced,
                bucket.GuardFallbacks,
                bucket.CapFallbacks);
        }
    }

    private Day Bucket(DateOnly day)
    {
        if (!_days.TryGetValue(day, out var bucket))
        {
            bucket = new Day();
            _days[day] = bucket;
        }

        return bucket;
    }

    private sealed class Day
    {
        public long Input;
        public long Output;
        public decimal Usd;
        public int Calls;
        public int Unpriced;
        public int GuardFallbacks;
        public int CapFallbacks;
    }
}

public sealed class DraftHost
{
    public required string Provider { get; init; }
    public required string ModelId { get; init; }
    public TokenPrices? Prices { get; init; }
    public decimal? DailyCapUsd { get; init; }
    public bool BlockWhenUnpriced { get; init; }
    public bool LocalModel { get; init; }
    public required DraftSpend Spend { get; init; }
    public required IClock Clock { get; init; }
    public Action<string>? Log { get; init; }

    public void Write(string message) => Log?.Invoke(message);

    public static DraftHost ForAzure(
        string deployment,
        TokenPrices? prices,
        decimal? dailyCapUsd,
        DraftSpend spend,
        IClock clock,
        Action<string>? log)
    {
        var cap = dailyCapUsd is > 0 ? dailyCapUsd : null;
        return new DraftHost
        {
            Provider = "AzureOpenAI",
            ModelId = deployment,
            Prices = prices,
            DailyCapUsd = cap,
            BlockWhenUnpriced = cap is not null && prices is null,
            LocalModel = false,
            Spend = spend,
            Clock = clock,
            Log = log
        };
    }

    public static DraftHost ForLocal(string model, DraftSpend spend, IClock clock, Action<string>? log) => new()
    {
        Provider = "Ollama",
        ModelId = model,
        Prices = new TokenPrices(0, 0),
        DailyCapUsd = null,
        BlockWhenUnpriced = false,
        LocalModel = true,
        Spend = spend,
        Clock = clock,
        Log = log
    };
}

public static class DraftUsageLog
{
    public static string Line(string caseId, string provider, long? input, long? output, decimal? cost, string? fallback)
    {
        var costText = cost?.ToString("0.######", CultureInfo.InvariantCulture) ?? "not-priced";
        return $"case {caseId} provider {provider} inputTokens {input?.ToString(CultureInfo.InvariantCulture) ?? "none"} outputTokens {output?.ToString(CultureInfo.InvariantCulture) ?? "none"} estimatedCostUsd {costText} fallback {fallback ?? "none"}";
    }
}
