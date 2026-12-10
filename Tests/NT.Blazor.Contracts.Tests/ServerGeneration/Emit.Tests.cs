using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     The authorization decorator generated for a [GenerateEndpoints] class.
/// </summary>
public class EmitTests {

    [Fact]
    public void SynchronousContractMethod_ThrowsNotSupportedWithoutCallingTheImplementation() {
        // Arrange
        var result = GeneratorHarness.Run(BuildTests.SynchronousSource());
        var assembly = GeneratedCode.Load(result);
        var implementationType = assembly.GetType("Demo.Sync.Sync", throwOnError: true)!;
        var decorator = Activator.CreateInstance(assembly.GetType("Demo.Sync.SyncAuthorizationDecorator", throwOnError: true)!, Activator.CreateInstance(implementationType), null)!;
        var count = assembly.GetType("Demo.Sync.ISync", throwOnError: true)!.GetMethod("Count")!;

        // Act
        var act = () => count.Invoke(decorator, null);

        // Assert
        act.Should().Throw<TargetInvocationException>().WithInnerException<NotSupportedException>().WithMessage("*requires async methods*");
        implementationType.GetField("Calls")!.GetValue(null).Should().Be(0);
    }
}