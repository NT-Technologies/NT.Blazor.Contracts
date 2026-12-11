using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

namespace NT.Blazor.Contracts.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class ContractsGenerator : IIncrementalGenerator {

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        context.RegisterPostInitializationOutput(static ctx =>
            ctx.AddSource("NT.Blazor.Contracts.Attributes.g.cs", SourceText.From(StaticSources.Attributes, Encoding.UTF8)));

        // The generated code calls NT.Blazor.Contracts.Abstractions as of this version, so another version is an error here rather than a confusing one in generated code
        var abstractions = context.CompilationProvider.Select(static (c, _) => c.ReferencedAssemblyNames.FirstOrDefault(a => a.Name == "NT.Blazor.Contracts.Abstractions")?.Version.ToString(3));
        context.RegisterSourceOutput(abstractions, static (spc, referenced) => {
            var own = typeof(ContractsGenerator).Assembly.GetName().Version!.ToString(3);
            if (referenced is not null && referenced != own) {
                spc.ReportDiagnostic(Diagnostic.Create(Diagnostics.PackageVersionMismatch, Location.None, own, referenced));
            }
        });

        var clientBuilds = context.SyntaxProvider.ForAttributeWithMetadataName(
            "NT.Blazor.Contracts.GenerateHttpClientAttribute",
            static (node, _) => node is ClassDeclarationSyntax,
            static (ctx, ct) => ClientGeneration.Build(ctx, ct));

        // Diagnostics carry source positions, which an edit above a class shifts without changing its meaning: they're reported on their own, so the models that drive emit stay cached
        context.RegisterSourceOutput(clientBuilds.Select(static (m, _) => m.Diagnostics), static (spc, diagnostics) => Diagnostics.Report(spc, diagnostics));
        var clients = clientBuilds.Select(static (m, _) => m with { Diagnostics = EquatableArray<DiagnosticInfo>.Empty, Contract = WithoutDiagnostics(m.Contract) }).WithTrackingName("ClientModels");
        context.RegisterSourceOutput(clients, static (spc, model) => ClientGeneration.Emit(spc, model));
        // Blazor apps have AntiforgeryStateProvider, whose page token the clients send; other callers have no token to send
        var antiforgery = context.CompilationProvider.Select(static (c, _) => c.GetTypeByMetadataName("Microsoft.AspNetCore.Components.Forms.AntiforgeryStateProvider") is not null);
        var validClients = clients.Where(static m => m.IsValid);

        // Client projects (Blazor WebAssembly, or NTContractsGenerateClients) get a client for each referenced contract that no [GenerateHttpClient] class covers
        var generateClients = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.NTContractsGenerateClients", out var value) && bool.TryParse(value, out var generate) && generate);
        var defaultClients = context.CompilationProvider.Combine(generateClients)
            .Select(static (pair, ct) => pair.Right ? ClientGeneration.Defaults(pair.Left, ct) : EquatableArray<ClientModel>.Empty)
            .Combine(clientBuilds.Select(static (m, _) => m.Contract?.ContractType).Collect())
            .SelectMany(static (pair, _) => pair.Left.Where(d => !pair.Right.Contains(d.Contract!.ContractType)))
            .WithTrackingName("DefaultClientModels");
        context.RegisterSourceOutput(defaultClients, static (spc, model) => {
            Diagnostics.Report(spc, model.Diagnostics);
            ClientGeneration.Emit(spc, model);
        });

        context.RegisterSourceOutput(validClients.Collect().Combine(defaultClients.Collect()).Combine(antiforgery),
            static (spc, pair) => ClientGeneration.EmitRegistration(spc, pair.Left.Left.AddRange(pair.Left.Right), pair.Right));

        var serverBuilds = context.SyntaxProvider.ForAttributeWithMetadataName(
            "NT.Blazor.Contracts.GenerateEndpointsAttribute",
            static (node, _) => node is ClassDeclarationSyntax,
            static (ctx, ct) => ServerGeneration.Build(ctx, ct));

        context.RegisterSourceOutput(serverBuilds.Select(static (build, _) => build.Model.Diagnostics), static (spc, diagnostics) => Diagnostics.Report(spc, diagnostics));
        var servers = serverBuilds.Select(static (build, _) => build.Model with { Diagnostics = EquatableArray<DiagnosticInfo>.Empty, Contract = WithoutDiagnostics(build.Model.Contract) })
            .WithTrackingName("ServerModels");
        context.RegisterSourceOutput(serverBuilds.Select(static (build, _) => build.Names).Collect(), static (spc, names) => ServerGeneration.ReportDuplicateNames(spc, names));

        context.RegisterSourceOutput(servers, static (spc, model) => ServerGeneration.Emit(spc, model));

        // Contracts usually live in a referenced project, whose XML docs only reach the compiler as AdditionalFiles
        var docs = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".xml", System.StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => XmlDocs.ReadMembers(file.GetText(ct)))
            .Collect();

        var validServers = servers.Where(static m => m.IsValid);
        context.RegisterSourceOutput(validServers.Collect().Combine(docs), static (spc, pair) => ServerGeneration.EmitRegistration(spc, pair.Left, pair.Right));

        // One permissions class per contract, whether a client class, a server class or both use it, each its own output so editing one contract regenerates only its class
        var contracts = validClients.Select(static (m, _) => m.Contract!).Collect()
            .Combine(defaultClients.Select(static (m, _) => WithoutDiagnostics(m.Contract)!).Collect())
            .Combine(validServers.Select(static (m, _) => m.Contract!).Collect())
            .SelectMany(static (pair, _) => ContractGeneration.Distinct(pair.Left.Left.AddRange(pair.Left.Right).AddRange(pair.Right)).ToImmutableArray())
            .WithTrackingName("Contracts");
        context.RegisterSourceOutput(contracts, static (spc, contract) => ContractGeneration.Emit(spc, contract));

        // The contracts' own diagnostics, once per contract
        var contractDiagnostics = clientBuilds.Where(static m => m.IsValid).Select(static (m, _) => m.Contract!).Collect()
            .Combine(defaultClients.Select(static (m, _) => m.Contract!).Collect())
            .Combine(serverBuilds.Where(static b => b.Model.IsValid).Select(static (b, _) => b.Model.Contract!).Collect());
        context.RegisterSourceOutput(contractDiagnostics, static (spc, pair) =>
            Diagnostics.Report(spc, ContractGeneration.Distinct(pair.Left.Left.AddRange(pair.Left.Right).AddRange(pair.Right)).SelectMany(c => c.Diagnostics)));
    }

    private static ContractModel? WithoutDiagnostics(ContractModel? contract) => contract is null ? null : contract with { Diagnostics = EquatableArray<DiagnosticInfo>.Empty };
}