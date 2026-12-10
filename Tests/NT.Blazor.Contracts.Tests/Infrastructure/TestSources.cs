namespace NT.Blazor.Contracts.Tests.Infrastructure;

internal static class TestSources {

    public const string Client = """
        namespace Demo.Client
        {
            using System.Threading.Tasks;
            using Demo.Shared;
            using NT.Blazor.Contracts;

            [GenerateHttpClient]
            public partial class MyRepository : IMyRepository
            {
                // Custom implementation: the generator must not forward this one
                public Task<MyDto> SaveAsync(MyDto dto) => ContractResponses.ContentAsync(_api.SaveAsync(dto with { Name = dto.Name.Trim() }));
            }
        }
        """;

    // NTResult on both ends: [ContractConverters] picks ToNTResultAsync (client), ToIResultAsync (server) and Failure (decorator)
    public const string Results = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.Results.ContractResults), typeof(NTResult.AspNetCore.Http.Ext.IResultExt), typeof(NTResult.NTResult))]
        namespace Demo.Results
        {
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            using NT.Blazor.Contracts;
            using NTResult;
            using NTResult.Exceptions;

            public record Item(int Id, string Name);

            /// <summary>
            ///     The client converter: what an NTResult adapter for IContractResponse would look like.
            /// </summary>
            public static class ContractResults
            {
                public static async Task<INTResult<T>> ToNTResultAsync<T>(Task<IContractResponse<T>> response)
                {
                    using var result = await response.ConfigureAwait(false);
                    return result.IsSuccessful ? NTResult.Success(result.Content!) : NTResult.Failure<T>(ToError(result));
                }

                public static async Task<INTResult> ToNTResultAsync(Task<IContractResponse> response)
                {
                    using var result = await response.ConfigureAwait(false);
                    return result.IsSuccessful ? NTResult.Successful : NTResult.Failure(ToError(result));
                }

                private static System.Exception ToError(IContractResponse result) => result.StatusCode switch
                {
                    System.Net.HttpStatusCode.Unauthorized => new System.UnauthorizedAccessException(result.Error?.Message),
                    System.Net.HttpStatusCode.Forbidden => new ForbiddenException(result.Error?.Message),
                    System.Net.HttpStatusCode.NotFound => new NotFoundException(result.Error?.Message),
                    _ => result.Error!,
                };
            }

            [NTAuthorize]
            public interface IItemRepository
            {
                [NTHttpGet("/api/items/{id}"), AllowAnonymous]
                Task<INTResult<Item>> GetAsync(int id);

                [NTHttpPost("/api/items"), NTAuthorize(Policy = "Admin")]
                Task<INTResult<Item>> SaveAsync([NTBody] Item item);

                [NTHttpDelete("/api/items/{id}")]
                Task<INTResult> DeleteAsync(int id);

                [NTHttpGet("/api/items/count")]
                ValueTask<int> CountAsync();
            }

            [GenerateEndpoints]
            public class ItemRepository : IItemRepository
            {
                public Task<INTResult<Item>> GetAsync(int id) => Task.FromResult(id == 0
                    ? NTResult.Failure<Item>(new NotFoundException("No item 0"))
                    : NTResult.Success(new Item(id, "item " + id)));

                public Task<INTResult<Item>> SaveAsync(Item item) => Task.FromResult(NTResult.Success(item));

                public Task<INTResult> DeleteAsync(int id) => Task.FromResult(NTResult.Successful);

                public ValueTask<int> CountAsync() => ValueTask.FromResult(7);
            }

            [GenerateHttpClient]
            public partial class ItemClient : IItemRepository
            {
            }
        }
        """;

    // Plain business logic: authorization comes from the interface
    public const string Server = """
        namespace Demo.Server
        {
            using System.Threading;
            using System.Threading.Tasks;
            using Demo.Shared;
            using NT.Blazor.Contracts;

            [GenerateEndpoints]
            public class MyRepository : IMyRepository
            {
                public Task<MyDto> GetAsync(int id, CancellationToken cancellationToken) =>
                    Task.FromResult(new MyDto(id, "item " + id));

                public Task<MyDto[]> SearchAsync(Search search) =>
                    Task.FromResult(new[] { new MyDto(search.Page, search.Term ?? "") });

                public Task<int> CountAsync(string? filter) => Task.FromResult(filter?.Length ?? 0);

                public Task<MyDto> SaveAsync(MyDto dto) => Task.FromResult(dto);

                [ExcludeEndpoint]
                public Task DeleteAsync(int id) => Task.CompletedTask;

                public Task<MyDto[]> FindAsync(Search search) =>
                    Task.FromResult(new[] { new MyDto(search.Page, "found " + search.Term) });
            }
        }
        """;

    public const string Shared = """
        namespace Demo.Shared
        {
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            using NT.Blazor.Contracts;

            public record MyDto(int Id, string Name);

            public record Search(string? Term, int Page);

            [NTAuthorize]
            public interface IMyRepository
            {
                /// <summary>
                ///     Gets one item.
                /// </summary>
                /// <remarks>
                ///     Includes archived <see cref="MyDto" /> items.
                ///     <para>Read-only.</para>
                /// </remarks>
                /// <param name="id">               The item id.</param>
                /// <param name="cancellationToken">Not part of the request.</param>
                /// <returns>The item.</returns>
                /// <response code="404">No item with that id.</response>
                [NTHttpGet("/api/my/{id}"), AllowAnonymous]
                Task<MyDto> GetAsync(int id, CancellationToken cancellationToken);

                [NTHttpGet("/api/my")]
                Task<MyDto[]> SearchAsync([NTQuery] Search search);

                /// <param name="filter">Text the items must contain.</param>
                [NTHttpGet("/api/my/count"), System.ComponentModel.DisplayName("Count items")]
                Task<int> CountAsync([NTAliasAs("q")] string? filter);

                /// <summary>
                ///     Saves an item.
                /// </summary>
                /// <param name="dto">The item to save.</param>
                /// <response code="201">Created.</response>
                [NTHttpPost("/api/my"), NTAuthorize(Policy = "Admin")]
                Task<MyDto> SaveAsync([NTBody] MyDto dto);

                [NTHttpDelete("/api/my/{id}")]
                Task DeleteAsync(int id);

                [NTHttpQuery("/api/my/find")]
                Task<MyDto[]> FindAsync(Search search);
            }
        }
        """;

    // Asp.Versioning: the client calls the highest version each method supports
    public const string Versions = """
        namespace Demo.Versions
        {
            using System.Threading.Tasks;
            using Asp.Versioning;
            using NT.Blazor.Contracts;

            [NTApiVersion(1.0), NTApiVersion("2.0")]
            public interface IThingRepository
            {
                [NTHttpGet("/api/v{version:apiVersion}/things")]
                Task<string> ListAsync();

                [NTHttpGet("/api/things/count")]
                Task<int> CountAsync();

                [NTHttpGet("/api/things/legacy"), MapToApiVersion(1.0)]
                Task<string> LegacyAsync();

                [NTHttpGet("/api/things/health"), NTApiVersionNeutral]
                Task<string> HealthAsync();
            }

            [GenerateEndpoints]
            public class ThingRepository : IThingRepository
            {
                public Task<string> ListAsync() => Task.FromResult("list");
                public Task<int> CountAsync() => Task.FromResult(2);
                public Task<string> LegacyAsync() => Task.FromResult("legacy");
                public Task<string> HealthAsync() => Task.FromResult("ok");
            }

            [GenerateHttpClient]
            public partial class ThingClient : IThingRepository
            {
            }
        }
        """;
}