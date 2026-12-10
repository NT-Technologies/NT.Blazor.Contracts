using Microsoft.AspNetCore.Authorization;

namespace NT.Blazor.Contracts;

/// <summary>
///     ASP.NET's <see cref="AuthorizeAttribute" />, also valid on interfaces. Put it on the contract interface or its methods. Its own name keeps it apart from other libraries' <c>[Authorize]</c> attributes.
/// </summary>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class NTAuthorizeAttribute : AuthorizeAttribute {

    public NTAuthorizeAttribute() {
    }

    public NTAuthorizeAttribute(string policy) : base(policy) {
    }
}