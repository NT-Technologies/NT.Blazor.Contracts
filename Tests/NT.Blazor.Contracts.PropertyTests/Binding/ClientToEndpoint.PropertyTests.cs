using NT.Blazor.Contracts.PropertyTests.Infrastructure;

namespace NT.Blazor.Contracts.PropertyTests.Binding;

/// <summary>
///     A value sent through a generated client reaches the generated endpoint unchanged, wherever it travels and whatever its type.
/// </summary>
public class ClientToEndpointPropertyTests(BindingServer _server) : IClassFixture<BindingServer> {
    private static readonly Gen<DateTimeOffset> _instant = Gen.Select(Gen.Long[TimeSpan.TicksPerDay, DateTime.MaxValue.Ticks - TimeSpan.TicksPerDay], Gen.Int[-14 * 60, 14 * 60], (ticks, minutes) => new DateTimeOffset(ticks, TimeSpan.FromMinutes(minutes)));

    private static readonly Gen<DateTime> _dateTime = Gen.Select(Gen.Long[0, DateTime.MaxValue.Ticks], Gen.OneOf(DateTimeKind.Utc, DateTimeKind.Unspecified), (ticks, kind) => new DateTime(ticks, kind));

    private static readonly Gen<Uri> _link = Gen.Select(Gen.OneOf("https://example.test/", "http://user@example.test:8080/a%20b/%2F/", "mailto:x@example.test?subject="), Texts.Any, (start, text) => new Uri(start + Uri.EscapeDataString(text)));

    private static Gen<Scalars> Values(Gen<string> texts, Gen<char> letters) => Gen.Select(
        Gen.Select(texts, letters, Gen.Bool, _dateTime, _instant, _link),
        Gen.Select(Gen.Byte, Gen.SByte, Gen.Short, Gen.UShort, Gen.Int, Gen.UInt, Gen.Long, Gen.ULong),
        Gen.Select(Gen.Double, Gen.Float, Gen.UShort, Gen.Decimal, Gen.ULong, Gen.ULong, Gen.Guid),
        Gen.Select(Gen.Int[0, DateOnly.MaxValue.DayNumber], Gen.Long[0, TimeOnly.MaxValue.Ticks], Gen.Long, Gen.Int[-2, 8], Gen.Int[0, 9]),
        (a, b, c, d) => new Scalars {
            Text = a.Item1,
            Letter = a.Item2,
            Flag = a.Item3,
            Local = a.Item4,
            Instant = a.Item5,
            Link = a.Item6,
            U8 = b.Item1,
            I8 = b.Item2,
            I16 = b.Item3,
            U16 = b.Item4,
            I32 = b.Item5,
            U32 = b.Item6,
            I64 = b.Item7,
            U64 = b.Item8,
            F64 = c.Item1,
            F32 = c.Item2,
            F16 = BitConverter.UInt16BitsToHalf(c.Item3),
            Money = c.Item4,
            I128 = (Int128)new UInt128(c.Item5, c.Item6),
            U128 = new UInt128(c.Item6, c.Item5),
            Id = c.Item7,
            Date = DateOnly.FromDayNumber(d.Item1),
            Time = new TimeOnly(d.Item2),
            Span = new TimeSpan(d.Item3),
            Level = (Level)d.Item4,
            Marks = (Marks)d.Item5,
        });

    private static readonly Gen<char> _letter = Gen.Char.Where(c => !char.IsSurrogate(c));

    [Fact]
    public async Task QueryValues_ArriveUnchanged() =>
        await Values(Texts.Any, _letter).SampleAsync(async v => {
            // Act
            var bound = await _server.Client.QueryAsync(v.Text, v.Letter, v.Flag, v.U8, v.I8, v.I16, v.U16, v.I32, v.U32, v.I64, v.U64, v.I128, v.U128, v.F16, v.F32, v.F64, v.Money, v.Local, v.Instant, v.Date, v.Time, v.Span, v.Id, v.Link, v.Level, v.Marks);

            // Assert
            bound.Should().Be(v.Describe());
        }, print: v => v.Describe());

    [Fact]
    public async Task QueryObjectProperties_ArriveUnchanged() =>
        await Values(Texts.Any, _letter).SampleAsync(async v => {
            // Act
            var bound = await _server.Client.ObjectAsync(v);

            // Assert
            bound.Should().Be(v.Describe());
        }, print: v => v.Describe());

    [Fact]
    public async Task RouteValues_ArriveUnchanged() =>
        // Segment rejects "", "." and ".."; servers refuse a null character in a path, and ASP.NET Core leaves an escaped slash in one escaped
        await Values(Texts.Any.Where(t => t is not ("" or "." or "..") && !t.Contains('/') && !t.Contains('\0')), _letter.Where(c => c is not ('.' or '/' or '\0'))).SampleAsync(async v => {
            // Arrange
            v.Link = new Uri("urn:example:1");

            // Act
            var bound = await _server.Client.RouteAsync(v.Text, v.Letter, v.Flag, v.U8, v.I8, v.I16, v.U16, v.I32, v.U32, v.I64, v.U64, v.I128, v.U128, v.F16, v.F32, v.F64, v.Money, v.Local, v.Instant, v.Date, v.Time, v.Span, v.Id, v.Link, v.Level, v.Marks);

            // Assert
            bound.Should().Be(v.Describe());
        }, print: v => v.Describe());

    [Fact]
    public async Task Headers_ArriveUnchanged() =>
        await Values(Texts.HeaderValue, Gen.Char['!', '~']).SampleAsync(async v => {
            // Act
            var bound = await _server.Client.HeadersAsync(v.Text, v.Letter, v.Flag, v.U8, v.I8, v.I16, v.U16, v.I32, v.U32, v.I64, v.U64, v.I128, v.U128, v.F16, v.F32, v.F64, v.Money, v.Local, v.Instant, v.Date, v.Time, v.Span, v.Id, v.Link, v.Level, v.Marks);

            // Assert
            bound.Should().Be(v.Describe());
        }, print: v => v.Describe());

    [Fact]
    public async Task FormFields_ArriveUnchanged() =>
        // ASP.NET Core reads a byte order mark that starts a field as one, and drops it
        await Values(Texts.Any.Where(t => !t.StartsWith('\ufeff')), _letter.Where(c => c != '\ufeff')).SampleAsync(async v => {
            // Act
            var bound = await _server.Client.FormAsync(new MemoryStream([1]), "text/plain", "a.txt", v.Text, v.Letter, v.Flag, v.U8, v.I8, v.I16, v.U16, v.I32, v.U32, v.I64, v.U64, v.I128, v.U128, v.F16, v.F32, v.F64, v.Money, v.Local, v.Instant,
                v.Date, v.Time, v.Span, v.Id, v.Link, v.Level, v.Marks);

            // Assert
            bound.Should().Be(v.Describe());
        }, print: v => v.Describe());

    [Fact]
    public async Task Collections_ArriveInOrder() =>
        await Gen.Select(Texts.Any.Array[0, 5], _instant.List[0, 5], Gen.Double.Where(d => !double.IsNaN(d)).Array[0, 5], Gen.Guid.HashSet[0, 5]).SampleAsync(async (texts, instants, numbers, ids) => {
            // Act
            var bound = await _server.Client.CollectionsAsync(texts, instants, numbers, ids);

            // Assert
            bound.Should().Be(Bindings.DescribeCollections(texts, instants, numbers, ids));
        });

    [Fact]
    public async Task Files_ArriveWithTheirContentTypeAndName() =>
        // ASP.NET Core drops quotes around a whole name, and a blank name is sent as the parameter's
        await Gen.Select(Gen.Byte.Array[0, 40], Gen.OneOf("text/plain", "image/svg+xml", "text/plain; charset=utf-8"), Texts.Any.Where(t => !string.IsNullOrWhiteSpace(t) && !(t[0] == '"' && t[^1] == '"'))).SampleAsync(async (content, type, name) => {
            // Act
            var bound = await _server.Client.FileAsync(new MemoryStream(content), type, name);

            // Assert
            bound.Should().Be(Bindings.DescribeFile(content, type, name));
        });

    [Fact]
    public async Task StreamedTexts_ArriveInOrderWithLineFeeds() =>
        await Texts.Any.Array[0, 6].SampleAsync(async items => {
            // Act
            var streamed = await (await _server.Client.StreamAsync(items)).ToArrayAsync();

            // Assert: server-sent events carry line breaks of any kind as the same thing
            streamed.Should().Equal(items.Select(item => item.ReplaceLineEndings("\n")));
        }, print: items => string.Join(" | ", items.Select(Uri.EscapeDataString)));

    [Fact]
    public async Task StreamedJson_ArrivesInOrder() =>
        await Gen.Select(Gen.Int, Texts.Any.Null(), (id, text) => new Note(id, text)).Array[0, 6].SampleAsync(async items => {
            // Act
            var streamed = await (await _server.Client.StreamJsonAsync(items)).ToArrayAsync();

            // Assert
            streamed.Should().Equal(items);
        });
}