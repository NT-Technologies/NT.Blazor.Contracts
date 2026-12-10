using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     Loads a generator run whose diagnostics are expected (warnings or errors the harness's CompileAndLoad would reject).
/// </summary>
internal static class GeneratedCode {
    public static Assembly Load(GeneratorResult result) {
        using var stream = new MemoryStream();
        var emit = result.Compilation.Emit(stream);
        emit.Success.Should().BeTrue(string.Join(Environment.NewLine, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return Assembly.Load(stream.ToArray());
    }

    /// <summary>
    ///     Calls an instance method and returns what it returned, unwrapping the exception reflection wraps around a throw.
    /// </summary>
    public static async Task<object?> InvokeAsync(object instance, string method, params object?[] args) {
        object? task;
        try {
            task = instance.GetType().GetMethod(method)!.Invoke(instance, args);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null) {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }

        await (Task)task!;
        return task.GetType().GetProperty("Result")?.GetValue(task);
    }
}