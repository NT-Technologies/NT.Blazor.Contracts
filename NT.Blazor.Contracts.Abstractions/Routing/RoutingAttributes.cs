namespace NT.Blazor.Contracts;

/// <summary>
///     Sends the parameter as the JSON request body. Optional on POST, PUT, PATCH and QUERY when the method has a single complex parameter that isn't in the route.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NTBodyAttribute : Attribute;

/// <summary>
///     Links a Stream parameter, sent as a multipart/form-data file part, to the string parameters describing it. <see cref="ContentType" /> is required; without <see cref="FileName" /> the part is
///     named after the parameter. For a collection of streams both name collections of strings, one item per stream. On the server the linked parameters are filled from the uploaded file.
/// </summary>
/// <example><c>Task ImportAsync([NTFile(ContentType = nameof(contentType), FileName = nameof(fileName))] Stream file, string contentType, string fileName)</c></example>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NTFileAttribute : Attribute {
    /// <summary>The parameter holding the content type, e.g. <c>nameof(contentType)</c>.</summary>
    public string? ContentType { get; set; }

    /// <summary>The parameter holding the file name, e.g. <c>nameof(fileName)</c>.</summary>
    public string? FileName { get; set; }
}

/// <summary>
///     Sends the parameter as the request header <paramref name="name" />.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NTHeaderAttribute(string name) : Attribute {
    public string Name { get; } = name;
}

/// <summary>
///     Fixed request headers, each <c>"Name: value"</c>, for every method of the interface or for one method.
/// </summary>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Method)]
public sealed class NTHeadersAttribute(params string[] headers) : Attribute {
    public string[] Headers { get; } = headers;
}

/// <summary>
///     Sends the contract method as an HTTP DELETE to <paramref name="path" />.
/// </summary>
public sealed class NTHttpDeleteAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the contract method as an HTTP GET to <paramref name="path" />.
/// </summary>
public sealed class NTHttpGetAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the contract method as an HTTP HEAD to <paramref name="path" />.
/// </summary>
public sealed class NTHttpHeadAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     The HTTP method and route of a contract method. The generator reads the method from the attribute's name ( <c> NTHttpGetAttribute</c> is GET), so derived attributes must be named <c>NTHttp{Method}Attribute</c>.
/// </summary>
/// <param name="path">The route, e.g. <c>/api/items/{id}</c>. Placeholders bind parameters by name (or <see cref="NTAliasAsAttribute" />).</param>
[AttributeUsage(AttributeTargets.Method)]
public abstract class NTHttpMethodAttribute(string path) : Attribute {
    public string Path { get; } = path;
}

/// <summary>
///     Sends the contract method as an HTTP OPTIONS to <paramref name="path" />.
/// </summary>
public sealed class NTHttpOptionsAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the contract method as an HTTP PATCH to <paramref name="path" />.
/// </summary>
public sealed class NTHttpPatchAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the contract method as an HTTP POST to <paramref name="path" />.
/// </summary>
public sealed class NTHttpPostAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the contract method as an HTTP PUT to <paramref name="path" />.
/// </summary>
public sealed class NTHttpPutAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the contract method as an HTTP QUERY to <paramref name="path" />.
/// </summary>
/// <remarks>QUERY is a safe, idempotent request that carries its input in the body, like a GET with a body.</remarks>
public sealed class NTHttpQueryAttribute(string path) : NTHttpMethodAttribute(path);

/// <summary>
///     Sends the parameter in the query string. A complex object is flattened into one query parameter per public property. Only needed where the parameter would otherwise be the body (a complex
///     parameter on POST, PUT, PATCH or QUERY) or a form field (any parameter beside a file upload).
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NTQueryAttribute : Attribute;

/// <summary>
///     Sends the parameter under <paramref name="name" />: the route placeholder or query key it binds to.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NTAliasAsAttribute(string name) : Attribute {
    public string Name { get; } = name;
}