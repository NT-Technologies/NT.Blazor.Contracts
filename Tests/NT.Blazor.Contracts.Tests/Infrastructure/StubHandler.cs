using System.Net;

namespace NT.Blazor.Contracts.Tests.Infrastructure;

/// <summary>
///     An in-memory HTTP boundary: answers every request from a delegate, records what was sent, and sets the response's RequestMessage as a real handler does.
/// </summary>
internal sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond) : HttpMessageHandler {

    /// <summary>
    ///     The requests the handler received, in order.
    /// </summary>
    public List<HttpRequestMessage> Requests { get; } = [];

    public static StubHandler Returning(Func<HttpResponseMessage> response) => new((_, _) => Task.FromResult(response()));

    public static StubHandler Returning(HttpStatusCode status, HttpContent? content = null) => Returning(() => new HttpResponseMessage(status) { Content = content ?? new StringContent("") });

    public static StubHandler Throwing(Exception exception) => new((_, _) => throw exception);

    /// <summary>
    ///     Never answers until the request's cancellation token fires.
    /// </summary>
    public static StubHandler Hanging(TaskCompletionSource? started = null) => new(async (_, ct) => {
        started?.TrySetResult();
        await Task.Delay(Timeout.Infinite, ct);
        return new HttpResponseMessage();
    });

    public HttpClient CreateClient(string? baseAddress = null) => new(this, disposeHandler: false) { BaseAddress = baseAddress is null ? null : new Uri(baseAddress) };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
        Requests.Add(request);
        var response = await _respond(request, cancellationToken);
        response.RequestMessage = request;
        return response;
    }

    /// <summary>
    ///     A response body over a stream that records whether it was disposed (disposing the HttpResponseMessage disposes it) and hands the stream out as it is, unbuffered.
    /// </summary>
    public sealed class TrackedContent : HttpContent {
        private readonly Stream _stream;

        public TrackedContent(Stream stream, string mediaType) {
            _stream = stream;
            Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
        }

        public TrackedContent(string text, string mediaType) : this(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)), mediaType) {
        }

        public bool Disposed { get; private set; }

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) => Task.FromResult(_stream);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) => _stream.CopyToAsync(stream, cancellationToken);

        protected override bool TryComputeLength(out long length) {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing) {
            Disposed = true;
            if (disposing) {
                _stream.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///     A body whose reading fails with the given exception.
    /// </summary>
    public sealed class FailingContent(Exception _exception) : HttpContent {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.FromException(_exception);

        protected override bool TryComputeLength(out long length) {
            length = 0;
            return false;
        }
    }

    /// <summary>
    ///     Yields the first bytes at once, then waits (honoring cancellation) until released before ending: a response whose body is still arriving.
    /// </summary>
    public sealed class GatedStream(byte[] _first, Task _release) : Stream {
        private bool _sent;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            if (!_sent) {
                _sent = true;
                _first.CopyTo(buffer);
                return _first.Length;
            }

            await _release.WaitAsync(cancellationToken);
            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}