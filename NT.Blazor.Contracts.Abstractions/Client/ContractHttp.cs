using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace NT.Blazor.Contracts;

/// <summary>
///     What generated clients call to build and send requests. Values are written the way the generated endpoints parse
///     them: invariant culture, round-trip dates, arrays as repeated query keys, JSON bodies.
/// </summary>
public static class ContractHttp {

    /// <summary>
    ///     The contract interface a request was sent for, in <see cref="HttpRequestMessage.Options" />; for message handlers.
    /// </summary>
    public static readonly HttpRequestOptionsKey<Type> ContractKey = new("NT.Blazor.Contracts.Contract");

    /// <summary>
    ///     The contract method a request was sent for, in <see cref="HttpRequestMessage.Options" />; for message handlers.
    /// </summary>
    public static readonly HttpRequestOptionsKey<string> MethodKey = new("NT.Blazor.Contracts.Method");

    /// <summary>
    ///     The value as a JSON body.
    /// </summary>
    public static HttpContent Body<T>(T value, JsonSerializerOptions json) => JsonContent.Create(value, TypeInfo<T>(json));

    /// <summary>
    ///     Adds the stream as a file part named <paramref name="name" />, sent as <paramref name="fileName" /> (or <paramref name="name" />); nothing for null. The request takes the stream.
    /// </summary>
    public static void File(MultipartFormDataContent form, string name, Stream? content, string? contentType, string? fileName) {
        if (content is null) {
            return;
        }

        var part = new StreamContent(content);
        if (!string.IsNullOrWhiteSpace(contentType)) {
            part.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        }

        // MultipartFormDataContent throws for a quote or a control character in a file name, and sends a last backslash as an escaped quote. The name goes whole in filename*, which servers prefer
        var file = string.IsNullOrWhiteSpace(fileName) ? name : fileName;
        form.Add(part, name, string.Concat(file.Select(c => c is '"' or '\\' || char.IsControl(c) ? '_' : c)));
        part.Headers.ContentDisposition!.FileNameStar = file;
    }

    /// <summary>
    ///     Adds each stream as a file part named <paramref name="name" />, with the content type and file name at the same position.
    /// </summary>
    /// <exception cref="ArgumentException">The content types or file names don't line up one to one with the streams.</exception>
    public static void Files(MultipartFormDataContent form, string name, IEnumerable<Stream?>? contents, IEnumerable<string?>? contentTypes, IEnumerable<string?>? fileNames) {
        var streams = contents?.ToList() ?? [];
        var types = contentTypes?.ToList() ?? [];
        var names = fileNames?.ToList();
        if (types.Count != streams.Count || (names is not null && names.Count != streams.Count)) {
            throw new ArgumentException($"'{name}' has {streams.Count} streams and {types.Count} content types{(names is null ? "" : $" and {names.Count} file names")}; send one of each per stream.", name);
        }

        for (var i = 0; i < streams.Count; i++) {
            File(form, name, streams[i], types[i], names?[i]);
        }
    }

    /// <summary>
    ///     Adds the value as a form field, written as <see cref="Text{T}" /> writes it; nothing for null.
    /// </summary>
    public static void Form<T>(MultipartFormDataContent form, string name, T value) {
        if (Text(value) is { } text) {
            form.Add(new StringContent(text), name);
        }
    }

    /// <summary>
    ///     Adds the field once per value, which is how minimal APIs bind arrays.
    /// </summary>
    public static void FormAll<T>(MultipartFormDataContent form, string name, IEnumerable<T>? values) {
        foreach (var value in values ?? []) {
            Form(form, name, value);
        }
    }

    /// <summary>
    ///     Adds the value as a JSON form field; nothing for null.
    /// </summary>
    public static void FormJson<T>(MultipartFormDataContent form, string name, T value, JsonSerializerOptions json) {
        if (value is not null) {
            // UTF-8 straight from the serializer, without a string in between
            form.Add(new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(value, TypeInfo<T>(json))) { Headers = { ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" } } }, name);
        }
    }

    /// <summary>
    ///     Adds the header; nothing for null. A content header (set the body first) replaces the content's own value, so
    ///     <c>Content-Type: application/json-patch+json</c> overrides the JSON body's <c>application/json</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The value holds a line break or a null character.</exception>
    public static void Header<T>(HttpRequestMessage request, string name, T value) {
        if (Text(value) is not { } text) {
            return;
        }

        // Neither HttpClient nor TryAddWithoutValidation checks for these: a line break in the value would add headers of its own to the request
        if (text.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0) {
            throw new ArgumentException($"The value of header '{name}' can't hold a line break or a null character.", nameof(value));
        }

        if (!request.Headers.TryAddWithoutValidation(name, text) && request.Content is { } content) {
            content.Headers.Remove(name);
            content.Headers.TryAddWithoutValidation(name, text);
        }
    }

    /// <summary>
    ///     Appends <c>&amp;name=value</c>, escaped; nothing for null.
    /// </summary>
    public static void Query<T>(StringBuilder query, string name, T value) {
        if (Text(value) is { } text) {
            query.Append('&').Append(Uri.EscapeDataString(name)).Append('=').Append(Uri.EscapeDataString(text));
        }
    }

    /// <summary>
    ///     Appends <c>&amp;name=key,value</c>, the form NTComponents' item requests bind sort pairs from.
    /// </summary>
    public static void Query<TKey, TValue>(StringBuilder query, string name, KeyValuePair<TKey, TValue> pair) => Query(query, name, Text(pair.Key) + "," + Text(pair.Value));

    /// <summary>
    ///     Appends the key once per value, which is how minimal APIs bind arrays.
    /// </summary>
    public static void QueryAll<T>(StringBuilder query, string name, IEnumerable<T>? values) {
        foreach (var value in values ?? []) {
            Query(query, name, value);
        }
    }

    /// <summary>
    ///     Appends the key once per pair, each as <c>key,value</c>.
    /// </summary>
    public static void QueryAll<TKey, TValue>(StringBuilder query, string name, IEnumerable<KeyValuePair<TKey, TValue>>? pairs) {
        foreach (var pair in pairs ?? []) {
            Query(query, name, pair);
        }
    }

    /// <summary>
    ///     The query parameters, starting with <paramref name="first" />: '?', or '&amp;' after a route's own query string.
    /// </summary>
    public static string QueryString(StringBuilder query, char first) => query.Length == 0 ? "" : first + query.ToString(1, query.Length - 1);

    /// <summary>
    ///     A request for <paramref name="route" /> under the client's base address, keeping the base address's path.
    /// </summary>
    public static HttpRequestMessage Request(HttpClient client, string method, string route, Type contract, string contractMethod) {
        var uri = client.BaseAddress is null
            ? new Uri(route, UriKind.RelativeOrAbsolute)
            : new Uri(client.BaseAddress.GetLeftPart(UriPartial.Path).TrimEnd('/') + "/" + route.TrimStart('/'));
        var request = new HttpRequestMessage(new HttpMethod(method), uri);
        request.Options.Set(ContractKey, contract);
        request.Options.Set(MethodKey, contractMethod);
        return request;
    }

    /// <summary>
    ///     A route value, escaped. Null, empty, "." and ".." throw <see cref="ArgumentException" />.
    /// </summary>
    public static string Segment<T>(T value) {
        // An empty, "." or ".." segment would collapse the path onto another route (DELETE /items/{id} becoming DELETE /items)
        var text = Text(value);
        return text is null or "" or "." or ".." ? throw new ArgumentException($"'{text}' can't be a route value.", nameof(value)) : Uri.EscapeDataString(text);
    }

    /// <summary>
    ///     Sends the request and reads the body: text for string, the stream for Stream, otherwise JSON. Failures are returned, not thrown. A Stream is handed over as it arrives, not
    ///     buffered: it reads the response, so dispose it (or the IContractResponse) when done.
    /// </summary>
    public static async Task<IContractResponse<T>> SendAsync<T>(HttpClient client, HttpRequestMessage request, JsonSerializerOptions json, CancellationToken cancellationToken) {
        var completion = typeof(T) == typeof(Stream) ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead;
        var (response, error) = await TrySendAsync(client, request, cancellationToken, completion).ConfigureAwait(false);
        if (response is null || error is not null) {
            return new ContractResponse<T>(response, default, error);
        }

        try {
            var content = response.StatusCode == HttpStatusCode.NoContent ? default
                : typeof(T) == typeof(string) ? (T)(object)await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : typeof(T) == typeof(Stream) ? (T)(object)await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false)
                : await response.Content.ReadFromJsonAsync(TypeInfo<T>(json), cancellationToken).ConfigureAwait(false);
            return new ContractResponse<T>(response, content, null);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException) {
            // InvalidOperationException: a charset .NET doesn't know. Guessing another could corrupt the content without anyone noticing
            return new ContractResponse<T>(response, default, exception);
        }
    }

    /// <summary>
    ///     Sends the request. Failures are returned, not thrown.
    /// </summary>
    public static async Task<IContractResponse> SendAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken) {
        var (response, error) = await TrySendAsync(client, request, cancellationToken).ConfigureAwait(false);
        return new ContractResponse(response, error);
    }

    /// <summary>
    ///     Sends the request and streams the body as it arrives: server-sent events (each event's data is one JSON item, or the text itself for string), or a JSON array. Failures are returned,
    ///     not thrown. The stream owns the response: enumerating to the end, or disposing the enumerator, releases it; disposing the IContractResponse first ends the stream.
    /// </summary>
    public static async Task<IContractResponse<IAsyncEnumerable<T>>> StreamAsync<T>(HttpClient client, HttpRequestMessage request, JsonSerializerOptions json, CancellationToken cancellationToken) {
        request.Headers.Accept.ParseAdd("text/event-stream");
        request.Headers.Accept.ParseAdd("application/json; q=0.9");
        var (response, error) = await TrySendAsync(client, request, cancellationToken, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        return new ContractResponse<IAsyncEnumerable<T>>(response, response is null || error is not null ? null : ReadStream<T>(response, json, cancellationToken), error);
    }

    /// <summary>
    ///     A value as the endpoints parse it: invariant culture, round-trip dates, URIs as they were written. Null for null.
    /// </summary>
    public static string? Text<T>(T value) => value switch {
        null => null,
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
        // ToString() unescapes the URI, which can change it
        Uri uri => uri.OriginalString,
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    /// <summary>
    ///     Finishes a generated client's JSON options: when nothing set a resolver (e.g. a source-generated context) and the app allows reflection-based JSON, the default resolver. Trimmed apps that
    ///     disable it must set their own.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Guarded by JsonSerializer.IsReflectionEnabledByDefault, which trimming turns into false when reflection-based JSON is disabled.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Guarded by JsonSerializer.IsReflectionEnabledByDefault, which trimming turns into false when reflection-based JSON is disabled.")]
    public static JsonSerializerOptions WithDefaultResolver(JsonSerializerOptions options) {
        if (options.TypeInfoResolver is null && JsonSerializer.IsReflectionEnabledByDefault) {
            options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        }

        return options;
    }

    /// <summary>
    ///     The response, plus a <see cref="ContractException" /> for an unsuccessful status; or no response and the transport failure.
    /// </summary>
    private static async Task<(HttpResponseMessage? Response, Exception? Error)> TrySendAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken, HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead) {
        HttpResponseMessage response;
        try {
            response = await client.SendAsync(request, completion, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)) {
            // Connection failures and HttpClient's timeout; the caller's own cancellation still throws
            return (null, exception);
        }
        return (response, response.IsSuccessStatusCode ? null : await ContractException.CreateAsync(response, cancellationToken).ConfigureAwait(false));
    }

    private static async IAsyncEnumerable<T> ReadStream<T>(HttpResponseMessage response, JsonSerializerOptions json, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        using var _ = response;
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream") {
            var typeInfo = TypeInfo<T>(json);
            var events = SseParser.Create(stream, (_, data) => typeof(T) == typeof(string) ? (T)(object)Encoding.UTF8.GetString(data) : JsonSerializer.Deserialize(data, typeInfo)!);
            await foreach (var item in events.EnumerateAsync(cancellationToken).ConfigureAwait(false)) {
                yield return item.Data;
            }
        }
        else {
            await foreach (var item in JsonSerializer.DeserializeAsyncEnumerable(stream, TypeInfo<T>(json), cancellationToken).ConfigureAwait(false)) {
                yield return item!;
            }
        }
    }

    private static JsonTypeInfo<T> TypeInfo<T>(JsonSerializerOptions json) => (JsonTypeInfo<T>)json.GetTypeInfo(typeof(T));
}