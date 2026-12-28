namespace NT.Blazor.Contracts.PropertyTests.Binding;

/// <summary>
///     Each place a value can travel, for every type that travels as text. The server answers with what it bound.
/// </summary>
public interface IBindings {

    [NTHttpGet("/route/{text}/{letter}/{flag}/{u8}/{i8}/{i16}/{u16}/{i32}/{u32}/{i64}/{u64}/{i128}/{u128}/{f16}/{f32}/{f64}/{money}/{local}/{instant}/{date}/{time}/{span}/{id}/{link}/{level}/{marks}")]
    Task<string> RouteAsync(string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money,
        DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks);

    [NTHttpGet("/query")]
    Task<string> QueryAsync(string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money,
        DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks);

    [NTHttpGet("/object")]
    Task<string> ObjectAsync(Scalars values);

    [NTHttpGet("/headers")]
    Task<string> HeadersAsync([NTHeader("X-Text")] string text, [NTHeader("X-Letter")] char letter, [NTHeader("X-Flag")] bool flag, [NTHeader("X-U8")] byte u8, [NTHeader("X-I8")] sbyte i8, [NTHeader("X-I16")] short i16,
        [NTHeader("X-U16")] ushort u16, [NTHeader("X-I32")] int i32, [NTHeader("X-U32")] uint u32, [NTHeader("X-I64")] long i64, [NTHeader("X-U64")] ulong u64, [NTHeader("X-I128")] Int128 i128, [NTHeader("X-U128")] UInt128 u128,
        [NTHeader("X-F16")] Half f16, [NTHeader("X-F32")] float f32, [NTHeader("X-F64")] double f64, [NTHeader("X-Money")] decimal money, [NTHeader("X-Local")] DateTime local, [NTHeader("X-Instant")] DateTimeOffset instant,
        [NTHeader("X-Date")] DateOnly date, [NTHeader("X-Time")] TimeOnly time, [NTHeader("X-Span")] TimeSpan span, [NTHeader("X-Id")] Guid id, [NTHeader("X-Link")] Uri link, [NTHeader("X-Level")] Level level,
        [NTHeader("X-Marks")] Marks marks);

    [NTHttpPost("/form")]
    Task<string> FormAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream file, string type, string name, string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32,
        long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money, DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks);

    [NTHttpGet("/collections")]
    Task<string> CollectionsAsync(string[] texts, List<DateTimeOffset> instants, IReadOnlyList<double> numbers, HashSet<Guid> ids);

    [NTHttpPost("/files")]
    Task<string> FileAsync([NTFile(ContentType = nameof(type), FileName = nameof(name))] Stream file, string type, string name);

    [NTHttpPost("/stream")]
    Task<IAsyncEnumerable<string>> StreamAsync([NTBody] string[] items);

    [NTHttpPost("/stream/json")]
    Task<IAsyncEnumerable<Note>> StreamJsonAsync([NTBody] Note[] items);
}