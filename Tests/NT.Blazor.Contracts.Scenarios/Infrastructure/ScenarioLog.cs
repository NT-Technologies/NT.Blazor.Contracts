using System.Collections.Concurrent;
using System.Globalization;

namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     Where scenario methods without a result value record what they received, and where tests and the server signal each other, keyed by an id each test makes unique with
///     <see cref="NextId" />.
/// </summary>
public sealed class ScenarioLog {
    private readonly ConcurrentDictionary<string, string> _entries = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _signals = new();
    private int _lastId = 1000;

    public int NextId() => Interlocked.Increment(ref _lastId);

    public void Record(object key, string value) => _entries[Key(key)] = value;

    /// <summary>Completes what <see cref="WaitAsync" /> waits for under the key, before or after the wait starts.</summary>
    public void Signal(object key) => Gate(key).TrySetResult();

    public string? Take(object key) => _entries.TryRemove(Key(key), out var value) ? value : null;

    public Task WaitAsync(object key, CancellationToken cancellationToken) => Gate(key).Task.WaitAsync(cancellationToken);

    private TaskCompletionSource Gate(object key) => _signals.GetOrAdd(Key(key), _ => new(TaskCreationOptions.RunContinuationsAsynchronously));

    private static string Key(object key) => Convert.ToString(key, CultureInfo.InvariantCulture)!;
}