using SharpFuzz;

namespace NT.Blazor.Contracts.FuzzTests.Infrastructure;

/// <summary>
///     The command line <c>Tests/fuzz.cs</c> drives.
/// </summary>
internal static class FuzzRunner {
    /// <summary>
    ///     Runs the named target under libFuzzer. With <c>--list</c>, or no known target, prints the targets one per line. A second argument is a file to run through the target once, without
    ///     libFuzzer: that reproduces a finding, under a debugger if need be. With <c>FUZZ_PROGRESS</c> set, also prints <c>fuzz-progress &lt;inputs run&gt;</c> lines to stderr.
    /// </summary>
    public static int Run(string[] args, IReadOnlyDictionary<string, ReadOnlySpanAction> targets) {
        if (args.Length == 0 || !targets.TryGetValue(args[0], out var target)) {
            Console.WriteLine(string.Join(Environment.NewLine, targets.Keys));
            return args is ["--list"] ? 0 : 2;
        }

        if (args is [_, var file]) {
            target(File.ReadAllBytes(file));
            return 0;
        }

        // Tests/fuzz.cs sets FUZZ_PROGRESS to show progress: the inputs run so far, four times a second
        long runs = 0;
        using var progress = Environment.GetEnvironmentVariable("FUZZ_PROGRESS") is null ? null : new Timer(_ => Console.Error.WriteLine($"fuzz-progress {Interlocked.Read(ref runs)}"), null, 0, 250);
        Fuzzer.LibFuzzer.Run(data => {
            Interlocked.Increment(ref runs);
            target(data);
        });
        return 0;
    }
}