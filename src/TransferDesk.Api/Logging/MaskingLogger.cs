using TransferDesk.Core.Privacy;

namespace TransferDesk.Api.Logging;

public sealed class MaskingLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new MaskingLogger(categoryName);

    public void Dispose()
    {
    }
}

public sealed class MaskingLogger : ILogger
{
    private readonly string _category;

    public MaskingLogger(string category) => _category = category;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        var text = MaskLine(formatter(state, exception));
        var line = $"{DateTime.UtcNow:o} {logLevel} {_category}: {text}";
        if (exception is not null)
        {
            line += Environment.NewLine + MaskLine(exception.ToString());
        }

        Console.WriteLine(line);
    }

    public static string MaskLine(string? text) => PiiMasker.Mask(text);
}
