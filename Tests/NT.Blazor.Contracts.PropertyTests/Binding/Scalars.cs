using System.Globalization;

namespace NT.Blazor.Contracts.PropertyTests.Binding;

/// <summary>
///     One value of every type a contract parameter can send as text. A class with settable properties, so it's also a query object.
/// </summary>
public sealed class Scalars {
    public string Text { get; set; } = "";
    public char Letter { get; set; }
    public bool Flag { get; set; }
    public byte U8 { get; set; }
    public sbyte I8 { get; set; }
    public short I16 { get; set; }
    public ushort U16 { get; set; }
    public int I32 { get; set; }
    public uint U32 { get; set; }
    public long I64 { get; set; }
    public ulong U64 { get; set; }
    public Int128 I128 { get; set; }
    public UInt128 U128 { get; set; }
    public Half F16 { get; set; }
    public float F32 { get; set; }
    public double F64 { get; set; }
    public decimal Money { get; set; }
    public DateTime Local { get; set; }
    public DateTimeOffset Instant { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }
    public TimeSpan Span { get; set; }
    public Guid Id { get; set; }
    public Uri Link { get; set; } = new("https://example.test/");
    public Level Level { get; set; }
    public Marks Marks { get; set; }

    /// <summary>
    ///     Every value written so that two different values never look alike, independently of how ContractHttp writes them.
    /// </summary>
    public string Describe() => string.Join('\n',
        $"Text={string.Join(' ', Text.Select(c => ((int)c).ToString("x4", CultureInfo.InvariantCulture)))}",
        $"Letter={(int)Letter:x4}", $"Flag={Flag}",
        string.Create(CultureInfo.InvariantCulture, $"Integers={U8} {I8} {I16} {U16} {I32} {U32} {I64} {U64} {I128} {U128}"),
        $"Floats={(Half.IsNaN(F16) ? "NaN" : BitConverter.HalfToUInt16Bits(F16))} {(float.IsNaN(F32) ? "NaN" : BitConverter.SingleToUInt32Bits(F32))} {(double.IsNaN(F64) ? "NaN" : BitConverter.DoubleToUInt64Bits(F64))}",
        $"Money={string.Join(' ', decimal.GetBits(Money))}",
        $"Local={Local.Ticks} {Local.Kind}", $"Instant={Instant.Ticks} {Instant.Offset.Ticks}", $"Date={Date.DayNumber}", $"Time={Time.Ticks}", $"Span={Span.Ticks}",
        $"Id={Id:N}", $"Link={Link.OriginalString}", $"Level={(int)Level}", $"Marks={(int)Marks}");
}