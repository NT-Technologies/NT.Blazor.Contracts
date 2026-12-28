using NT.Blazor.Contracts.FuzzTests.ContractHttp;
using NT.Blazor.Contracts.FuzzTests.ContractsGenerator;
using NT.Blazor.Contracts.FuzzTests.Infrastructure;
using SharpFuzz;

namespace NT.Blazor.Contracts.FuzzTests;

internal static class Program {
    private static readonly Dictionary<string, ReadOnlySpanAction> _targets = new() {
        ["http_response"] = ResponsesFuzzTests.Response,
        ["route_template"] = AttributesFuzzTests.RouteTemplate,
        ["api_version"] = AttributesFuzzTests.ApiVersion,
        ["fixed_header"] = AttributesFuzzTests.FixedHeader,
        ["xml_docs"] = XmlDocsFuzzTests.DocumentationFile,
    };

    private static int Main(string[] args) => FuzzRunner.Run(args, _targets);
}