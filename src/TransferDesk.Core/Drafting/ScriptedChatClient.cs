using Microsoft.Extensions.AI;

namespace TransferDesk.Core.Drafting;

/// <summary>
/// A fixed reply, used to score the guard and the seeded challenger. It does not call a network.
/// </summary>
public sealed class ScriptedChatClient : IChatClient
{
    private readonly string _text;
    private readonly UsageDetails? _usage;

    public ScriptedChatClient(string text, UsageDetails? usage = null)
    {
        _text = text;
        _usage = usage;
    }

    public int Calls { get; private set; }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, _text))
        {
            Usage = _usage
        };
        return Task.FromResult(response);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
