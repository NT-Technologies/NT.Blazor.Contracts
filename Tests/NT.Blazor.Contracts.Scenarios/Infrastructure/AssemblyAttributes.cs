using NT.Blazor.Contracts.Scenarios.Infrastructure;

// Converters for both NTResult families on the client, NTResult.AspNetCore.Http and server-sent events on the server, and the failures the authorization decorator returns
[assembly: NT.Blazor.Contracts.ContractConverters(
    typeof(NT.Blazor.Contracts.Scenarios.Results.ContractResults),
    typeof(NT.Blazor.Contracts.Scenarios.Results.ServerResults),
    typeof(NTResult.AspNetCore.Http.Ext.IResultExt),
    typeof(TnTResult.AspNetCore.Http.Ext.IResultExt),
    typeof(NTResult.NTResult),
    typeof(TnTResult.TnTResult))]

// One server for every test: it holds no state between calls except ScenarioLog, which tests key by unique ids
[assembly: AssemblyFixture(typeof(ScenarioServer))]
// The same endpoints in an app without antiforgery services
[assembly: AssemblyFixture(typeof(NoAntiforgeryServer))]// The same endpoints in an app that registers antiforgery services but never calls UseAntiforgery()
[assembly: AssemblyFixture(typeof(ForgottenAntiforgeryServer))]