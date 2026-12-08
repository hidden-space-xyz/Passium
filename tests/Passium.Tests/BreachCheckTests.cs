using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Passium.Internal;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PasswordToolkit.CheckBreachAsync(ReadOnlySpan{char}, CancellationToken)"/> and the
/// Pwned Passwords client behind it, run against a fake HTTP handler: what is sent, how responses are parsed, how
/// both Unicode forms are checked and how every failure is reported as unavailable.
/// </summary>
public sealed class BreachCheckTests
{
    private const string PasswordSuffix = "1E4C9B93F3F0682250B6CF8331B7EE68FD8";
    private const string OtherSuffix = "0018A45C4D1DEF81644B54AB7F969B88D65";

    [Fact]
    internal async Task SendsOnlyTheHashPrefixWithPaddingAndUserAgent()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:9659365\r\n{OtherSuffix}:0\r\n"));

        BreachStatus status = await CheckAsync(handler, "password");

        Assert.Equal(BreachStatus.Breached, status);
        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.pwnedpasswords.com/range/5BAA6", request.RequestUri!.AbsoluteUri);
        Assert.Equal("true", Assert.Single(request.Headers.GetValues("Add-Padding")));
        Assert.Equal(PwnedPasswordsClient.UserAgent, request.Headers.UserAgent.ToString());
        Assert.Null(request.Content);
        Assert.DoesNotContain(PasswordSuffix, request.RequestUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    internal async Task AcceptsLowercaseHexAndLfLineEndings()
    {
        var handler = new FakeHandler(_ => Ok($"{OtherSuffix}:7\n{PasswordSuffix.ToLowerInvariant()}:3\n"));

        Assert.Equal(BreachStatus.Breached, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task PaddingEntriesWithZeroCountAreNotBreaches()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:0\r\n"));

        Assert.Equal(BreachStatus.NotBreached, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task AbsentSuffixIsNotBreached()
    {
        var handler = new FakeHandler(_ => Ok($"{OtherSuffix}:12\r\n\r\n00D4F6E8FA6EECAD2A3AA415EEC418D38EC:2"));

        Assert.Equal(BreachStatus.NotBreached, await CheckAsync(handler, "password"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    [InlineData("not a range response")]
    [InlineData("1E4C9B93F3F0682250B6CF8331B7EE68FD8\r\n")]
    [InlineData("1E4C9B93F3F0682250B6CF8331B7EE68FD:12\r\n")]
    [InlineData("1E4C9B93F3F0682250B6CF8331B7EE68FDZ:12\r\n")]
    [InlineData("1E4C9B93F3F0682250B6CF8331B7EE68FD8:-1\r\n")]
    [InlineData("1E4C9B93F3F0682250B6CF8331B7EE68FD8:12345678901234567890\r\n")]
    [InlineData("<html><body>challenge</body></html>")]
    internal async Task MalformedResponsesFailClosed(string body)
    {
        var handler = new FakeHandler(_ => Ok(body));

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MovedPermanently)]
    internal async Task UnexpectedStatusCodesFailClosed(HttpStatusCode code)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(code) { Content = new StringContent($"{PasswordSuffix}:1") });

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task OversizedResponsesFailClosed()
    {
        byte[] body = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat($"{OtherSuffix}:1\r\n", (PwnedPasswordsClient.MaxResponseBytes / 39) + 1)));
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new UnknownLengthStream(body)) });

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task ResponsesUpToTheSizeLimitAreRead()
    {
        string padding = string.Concat(Enumerable.Repeat($"{OtherSuffix}:1\r\n", (PwnedPasswordsClient.MaxResponseBytes / 39) - 1));
        byte[] body = Encoding.ASCII.GetBytes(padding + $"{PasswordSuffix}:2");
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new UnknownLengthStream(body)) });

        Assert.Equal(BreachStatus.Breached, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task DeclaredOversizedContentLengthFailsClosed()
    {
        var handler = new FakeHandler(_ => Ok(new string('A', PwnedPasswordsClient.MaxResponseBytes + 1)));

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task CorruptCompressedBodiesFailClosed()
    {
        byte[] garbage = [0x1F, 0x8B, 0x08, 0x00, 0xDE, 0xAD, 0xBE, 0xEF, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08];
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new GZipStream(new MemoryStream(garbage), CompressionMode.Decompress)),
        });

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task BodyReadErrorsFailClosed()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new FailingStream()) });

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task NetworkErrorsFailClosed()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("boom"));

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password"));
    }

    [Fact]
    internal async Task TimeoutsFailClosed()
    {
        var handler = new FakeHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Ok(string.Empty);
        });

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(handler, "password", TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    internal async Task CallerCancellationPropagates()
    {
        using var cts = new CancellationTokenSource();
        var handler = new FakeHandler(async (_, token) =>
        {
            await cts.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Ok(string.Empty);
        });
        var client = new PwnedPasswordsClient(new HttpClient(handler), PwnedPasswordsClient.DefaultTimeout);

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.CheckAsync("password", cts.Token));
        Assert.Equal(cts.Token, exception.CancellationToken);
    }

    [Fact]
    internal async Task AlreadyCancelledTokensSendNothing()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:1\r\n"));
        var client = new PwnedPasswordsClient(new HttpClient(handler), PwnedPasswordsClient.DefaultTimeout);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Task<BreachStatus> check = client.CheckAsync("password", cts.Token);

        Assert.True(check.IsCanceled);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PasswordToolkit.CheckBreachAsync("password", cts.Token));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    internal async Task AmbientTraceContextIsNotForwarded()
    {
        var seen = new List<Activity?>();
        var handler = new FakeHandler(_ =>
        {
            seen.Add(Activity.Current);
            return Ok($"{OtherSuffix}:1");
        });
        using var activity = new Activity("user-request").SetIdFormat(ActivityIdFormat.W3C).Start();
        activity.AddBaggage("user.id", "42");

        await CheckAsync(handler, "password");

        Assert.Null(Assert.Single(seen));
        Assert.Same(activity, Activity.Current);
    }

    [Fact]
    internal async Task CanonicalPasswordsAreCheckedOnce()
    {
        var handler = new FakeHandler(_ => Ok($"{OtherSuffix}:1"));

        Assert.Equal(BreachStatus.NotBreached, await CheckAsync(handler, "café"));

        Assert.EndsWith("/" + Sha1Hex("café")[..5], Assert.Single(handler.Requests).RequestUri!.AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    internal async Task DecomposedPasswordsAreCheckedInBothForms()
    {
        string canonical = Sha1Hex("café");
        string raw = Sha1Hex("café");
        var handler = new FakeHandler(request => IsFor(request, raw) ? Ok($"{raw[5..]}:4") : Ok($"{OtherSuffix}:1"));

        Assert.Equal(BreachStatus.Breached, await CheckAsync(handler, "café"));

        Assert.Equal([canonical[..5], raw[..5]], handler.Requests.Select(r => r.RequestUri!.Segments[^1]));
    }

    [Fact]
    internal async Task ABreachedCanonicalFormStopsTheCheck()
    {
        string canonical = Sha1Hex("café");
        var handler = new FakeHandler(_ => Ok($"{canonical[5..]}:4"));

        Assert.Equal(BreachStatus.Breached, await CheckAsync(handler, "café"));

        Assert.Single(handler.Requests);
    }

    [Fact]
    internal async Task AnUnavailableFormMakesTheResultUnavailable()
    {
        string raw = Sha1Hex("café");
        var canonicalFails = new FakeHandler(request => IsFor(request, raw) ? Ok($"{OtherSuffix}:1") : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var rawFails = new FakeHandler(request => IsFor(request, raw) ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Ok($"{OtherSuffix}:1"));

        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(canonicalFails, "café"));
        Assert.Equal(BreachStatus.Unavailable, await CheckAsync(rawFails, "café"));
        Assert.Equal(2, canonicalFails.Requests.Count);
        Assert.Equal(2, rawFails.Requests.Count);
    }

    [Fact]
    internal void InvalidPasswordsAreRejectedBeforeAnyRequest()
    {
        Assert.Throws<ArgumentException>(() => { _ = PasswordToolkit.CheckBreachAsync(new string('a', PasswordToolkit.MaxLength + 1), TestContext.Current.CancellationToken); });
        Assert.Throws<ArgumentException>(() => { _ = PasswordToolkit.CheckBreachAsync("pass" + (char)0xD800, TestContext.Current.CancellationToken); });
        Assert.Throws<ArgumentException>(() => { _ = PasswordToolkit.CheckBreachAsync((char)0xDC00 + "word", TestContext.Current.CancellationToken); });
    }

    [Fact]
    internal void Sha1HexMatchesKnownValue()
    {
        Assert.Equal("5BAA61E4C9B93F3F0682250B6CF8331B7EE68FD8", Sha1Hex("password"));
    }

    [Theory]
    [InlineData(39)]
    [InlineData(41)]
    internal void Sha1HexRequiresAnExactlySizedBuffer(int length)
    {
        char[] hex = new char[length];
        Assert.Throws<InvalidOperationException>(() => PwnedPasswordsClient.ComputeSha1Hex("password", hex));
    }

    [Fact]
    internal void Sha1HexRejectsMalformedUtf16()
    {
        char[] hex = new char[40];
        Assert.Throws<ArgumentException>(() => PwnedPasswordsClient.ComputeSha1Hex("pass" + (char)0xD800, hex));
    }

    [Fact]
    [SuppressMessage("Security", "CA5398:Avoid hardcoded SslProtocols values", Justification = "The test asserts that the handler pins TLS 1.2 and 1.3.")]
    internal void SharedClientIsASingleHardenedInstance()
    {
        Assert.Same(PwnedPasswordsClient.Shared, PwnedPasswordsClient.Shared);
        Assert.Throws<ArgumentNullException>(() => new PwnedPasswordsClient(null!, PwnedPasswordsClient.DefaultTimeout));

        using SocketsHttpHandler handler = PwnedPasswordsClient.CreateHandler();
        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.Null(handler.ActivityHeadersPropagator);
        Assert.Equal(PwnedPasswordsClient.DefaultTimeout, handler.ConnectTimeout);
        SslClientAuthenticationOptions tls = handler.SslOptions;
        Assert.Equal(SslProtocols.Tls12 | SslProtocols.Tls13, tls.EnabledSslProtocols);
        Assert.Equal(X509RevocationMode.Online, tls.CertificateRevocationCheckMode);
        Assert.Equal("https", PwnedPasswordsClient.RangeAddress.Scheme);
    }

    private static Task<BreachStatus> CheckAsync(FakeHandler handler, string password, TimeSpan? timeout = null)
    {
        var client = new PwnedPasswordsClient(new HttpClient(handler), timeout ?? PwnedPasswordsClient.DefaultTimeout);
        return client.CheckAsync(password, TestContext.Current.CancellationToken);
    }

    private static string Sha1Hex(string password)
    {
        char[] hex = new char[40];
        PwnedPasswordsClient.ComputeSha1Hex(password, hex);
        return new string(hex);
    }

    private static bool IsFor(HttpRequestMessage request, string hash) =>
        string.Equals(request.RequestUri!.Segments[^1], hash[..5], StringComparison.Ordinal);

    private static HttpResponseMessage Ok(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.ASCII, "text/plain") };

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
            : this((request, _) => Task.FromResult(respond(request)))
        {
        }

        public FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) => _respond = respond;

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return _respond(request, cancellationToken);
        }
    }

    private sealed class UnknownLengthStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();
    }

    private sealed class FailingStream() : MemoryStream([0x30])
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("Connection reset.");

        public override int Read(Span<byte> buffer) => throw new IOException("Connection reset.");

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromException<int>(new IOException("Connection reset."));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromException<int>(new IOException("Connection reset."));
    }
}
