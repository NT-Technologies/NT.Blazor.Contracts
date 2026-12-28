using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace NT.Blazor.Contracts.PropertyTests.Binding;

/// <summary>
///     The generated endpoints in a TestServer, and the generated client that calls them.
/// </summary>
public sealed class BindingServer : IAsyncLifetime {
    private WebApplication? _app;

    public IBindings Client { get; private set; } = null!;

    public async ValueTask InitializeAsync() {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders(); // thousands of requests a second
        builder.Services.AddAuthorization();
        NTContractsServerExtensions.AddNTContracts(builder.Services);

        _app = builder.Build();
        NTContractsServerExtensions.MapNTContracts(_app);
        await _app.StartAsync();
        Client = new BindingsClient(_app.GetTestClient());
    }

    public async ValueTask DisposeAsync() => await _app!.DisposeAsync();
}