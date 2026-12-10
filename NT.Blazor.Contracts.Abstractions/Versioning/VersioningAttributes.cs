using Asp.Versioning;

namespace NT.Blazor.Contracts;

/// <summary>
///     Asp.Versioning's <see cref="ApiVersionAttribute" />, also valid on interfaces. Put it on the contract interface to declare the versions its endpoints support; the generated client calls the
///     highest one.
/// </summary>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class NTApiVersionAttribute : ApiVersionAttribute {

    public NTApiVersionAttribute(double version, string? status = null) : base(version, status) {
    }

    public NTApiVersionAttribute(int year, int month, int day, string? status = null) : base(year, month, day, status) {
    }

    public NTApiVersionAttribute(string version) : base(version) {
    }
}

/// <summary>
///     Asp.Versioning's <c>[ApiVersionNeutral]</c>, also valid on interfaces: the contract's endpoints (or one method's) accept any version, and the generated client sends none.
/// </summary>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class NTApiVersionNeutralAttribute : Attribute, IApiVersionNeutral {
}