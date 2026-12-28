namespace NT.Blazor.Contracts.PropertyTests.Binding;

[GenerateEndpoints]
public class Bindings : IBindings {

    public Task<string> RouteAsync(string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money,
        DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks) =>
        Describe(text, letter, flag, u8, i8, i16, u16, i32, u32, i64, u64, i128, u128, f16, f32, f64, money, local, instant, date, time, span, id, link, level, marks);

    public Task<string> QueryAsync(string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money,
        DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks) =>
        Describe(text, letter, flag, u8, i8, i16, u16, i32, u32, i64, u64, i128, u128, f16, f32, f64, money, local, instant, date, time, span, id, link, level, marks);

    public Task<string> ObjectAsync(Scalars values) => Task.FromResult(values.Describe());

    public Task<string> HeadersAsync(string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money,
        DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks) =>
        Describe(text, letter, flag, u8, i8, i16, u16, i32, u32, i64, u64, i128, u128, f16, f32, f64, money, local, instant, date, time, span, id, link, level, marks);

    public Task<string> FormAsync(Stream file, string type, string name, string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16,
        float f32, double f64, decimal money, DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks) =>
        Describe(text, letter, flag, u8, i8, i16, u16, i32, u32, i64, u64, i128, u128, f16, f32, f64, money, local, instant, date, time, span, id, link, level, marks);

    public Task<string> CollectionsAsync(string[] texts, List<DateTimeOffset> instants, IReadOnlyList<double> numbers, HashSet<Guid> ids) => Task.FromResult(DescribeCollections(texts, instants, numbers, ids));

    public async Task<string> FileAsync(Stream file, string type, string name) {
        using var bytes = new MemoryStream();
        await file.CopyToAsync(bytes);
        return DescribeFile(bytes.ToArray(), type, name);
    }

    public Task<IAsyncEnumerable<string>> StreamAsync(string[] items) => Task.FromResult(items.ToAsyncEnumerable());

    public Task<IAsyncEnumerable<Note>> StreamJsonAsync(Note[] items) => Task.FromResult(items.ToAsyncEnumerable());

    public static string DescribeCollections(string[] texts, IReadOnlyList<DateTimeOffset> instants, IReadOnlyList<double> numbers, IReadOnlySet<Guid> ids) => string.Join('\n',
        string.Join('|', texts.Select(Uri.EscapeDataString)), string.Join('|', instants.Select(i => $"{i.Ticks} {i.Offset.Ticks}")), string.Join('|', numbers.Select(BitConverter.DoubleToUInt64Bits)), string.Join('|', ids.Order()));

    public static string DescribeFile(byte[] content, string type, string name) => $"{Convert.ToHexString(content)}\n{type}\n{Uri.EscapeDataString(name)}";

    private static Task<string> Describe(string text, char letter, bool flag, byte u8, sbyte i8, short i16, ushort u16, int i32, uint u32, long i64, ulong u64, Int128 i128, UInt128 u128, Half f16, float f32, double f64, decimal money,
        DateTime local, DateTimeOffset instant, DateOnly date, TimeOnly time, TimeSpan span, Guid id, Uri link, Level level, Marks marks) =>
        Task.FromResult(new Scalars {
            Text = text,
            Letter = letter,
            Flag = flag,
            U8 = u8,
            I8 = i8,
            I16 = i16,
            U16 = u16,
            I32 = i32,
            U32 = u32,
            I64 = i64,
            U64 = u64,
            I128 = i128,
            U128 = u128,
            F16 = f16,
            F32 = f32,
            F64 = f64,
            Money = money,
            Local = local,
            Instant = instant,
            Date = date,
            Time = time,
            Span = span,
            Id = id,
            Link = link,
            Level = level,
            Marks = marks,
        }.Describe());
}