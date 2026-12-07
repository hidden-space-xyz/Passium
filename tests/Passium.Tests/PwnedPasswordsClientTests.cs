using System.Net;
using System.Text;
using Passium.Breach;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PwnedPasswordsClient"/> against a fake HTTP handler: what is sent, how responses
/// are parsed and how every failure is reported as unavailable.
/// </summary>
public sealed class PwnedPasswordsClientTests
{
    private const string PasswordSuffix = "1E4C9B93F3F0682250B6CF8331B7EE68FD8";

    [Fact]
    internal async Task SendsOnlyTheHashPrefixWithPaddingAndUserAgent()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:9659365\r\n0018A45C4D1DEF81644B54AB7F969B88D65:0\r\n"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Found, result.Status);
        Assert.Equal(9659365, result.Prevalence);
        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.pwnedpasswords.com/range/5BAA6", request.RequestUri!.AbsoluteUri);
        Assert.Equal("true", Assert.Single(request.Headers.GetValues("Add-Padding")));
        Assert.Contains("Passium", request.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.Null(request.Content);
        Assert.DoesNotContain(PasswordSuffix, request.RequestUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    internal async Task AcceptsLowercaseHexAndLfLineEndings()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix.ToLowerInvariant()}:3\n"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Found, result.Status);
        Assert.Equal(3, result.Prevalence);
    }

    [Fact]
    internal async Task PaddingEntriesWithZeroCountAreNotBreaches()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:0\r\n"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.NotFound, result.Status);
    }

    [Fact]
    internal async Task AbsentSuffixIsNotFound()
    {
        var handler = new FakeHandler(_ => Ok("0018A45C4D1DEF81644B54AB7F969B88D65:12\r\n00D4F6E8FA6EECAD2A3AA415EEC418D38EC:2\r\n"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.NotFound, result.Status);
    }

    [Theory]
    [InlineData("")]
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
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Unavailable, result.Status);
        Assert.Equal(BreachCheckFailure.MalformedResponse, result.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MovedPermanently)]
    internal async Task UnexpectedStatusCodesFailClosed(HttpStatusCode status)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(status) { Content = new StringContent($"{PasswordSuffix}:1") });
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Unavailable, result.Status);
        Assert.Equal(BreachCheckFailure.UnexpectedStatus, result.Failure);
        Assert.Equal((int)status, result.HttpStatusCode);
    }

    [Fact]
    internal async Task OversizedResponsesAreRejected()
    {
        var line = "0018A45C4D1DEF81644B54AB7F969B88D65:1\r\n";
        var body = new StringBuilder();
        while (body.Length <= 70 * 1024)
        {
            body.Append(line);
        }

        var options = new PwnedPasswordsClientOptions { MaxResponseBytes = 64 * 1024 };
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new UnknownLengthStream(Encoding.ASCII.GetBytes(body.ToString()))) });
        using var client = new PwnedPasswordsClient(new HttpClient(handler), options);

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckFailure.ResponseTooLarge, result.Failure);
    }

    [Fact]
    internal async Task DeclaredOversizedContentLengthIsRejected()
    {
        var options = new PwnedPasswordsClientOptions { MaxResponseBytes = 64 * 1024 };
        var handler = new FakeHandler(_ => Ok(new string('A', (64 * 1024) + 1)));
        using var client = new PwnedPasswordsClient(new HttpClient(handler), options);

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckFailure.ResponseTooLarge, result.Failure);
    }

    [Fact]
    internal async Task CorruptCompressedBodiesFailClosed()
    {
        byte[] garbage = [0x1F, 0x8B, 0x08, 0x00, 0xDE, 0xAD, 0xBE, 0xEF, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08];
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new System.IO.Compression.GZipStream(new MemoryStream(garbage), System.IO.Compression.CompressionMode.Decompress)),
        });
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckFailure.MalformedResponse, result.Failure);
    }

    [Fact]
    internal async Task AmbientTraceContextIsNotForwarded()
    {
        System.Diagnostics.Activity? seen = new("sentinel");
        var handler = new FakeHandler(_ =>
        {
            seen = System.Diagnostics.Activity.Current;
            return Ok("0018A45C4D1DEF81644B54AB7F969B88D65:1");
        });
        using var client = new PwnedPasswordsClient(new HttpClient(handler));
        using var activity = new System.Diagnostics.Activity("user-request").SetIdFormat(System.Diagnostics.ActivityIdFormat.W3C).Start();
        activity.AddBaggage("user.id", "42");

        await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Null(seen);
        Assert.Same(activity, System.Diagnostics.Activity.Current);
    }

    [Fact]
    internal async Task NetworkErrorsFailClosed()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("boom"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckFailure.Network, result.Failure);
    }

    [Fact]
    internal async Task TimeoutsFailClosed()
    {
        var handler = new FakeHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Ok(string.Empty);
        });
        using var client = new PwnedPasswordsClient(new HttpClient(handler), new PwnedPasswordsClientOptions { Timeout = TimeSpan.FromSeconds(1) });

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckFailure.Timeout, result.Failure);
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
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await client.CheckAsync("password".AsMemory(), cts.Token));
    }

    [Fact]
    internal async Task SelfHostedMirrorIsUsed()
    {
        var handler = new FakeHandler(_ => Ok("0018A45C4D1DEF81644B54AB7F969B88D65:12\r\n"));
        var options = new PwnedPasswordsClientOptions { BaseAddress = new Uri("https://hibp-mirror.internal.example/pwned/") };
        using var client = new PwnedPasswordsClient(new HttpClient(handler), options);

        await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal("https://hibp-mirror.internal.example/pwned/range/5BAA6", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://api.pwnedpasswords.com/")]
    [InlineData("https://user:secret@api.pwnedpasswords.com/")]
    [InlineData("https://api.pwnedpasswords.com/?x=1")]
    [InlineData("ftp://api.pwnedpasswords.com/")]
    internal void InsecureOrAmbiguousBaseAddressesAreRejected(string address)
    {
        var options = new PwnedPasswordsClientOptions { BaseAddress = new Uri(address) };
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(new HttpClient(new FakeHandler(_ => Ok(string.Empty))), options));
    }

    [Fact]
    internal void OutOfRangeOptionsAreRejected()
    {
        using var http = new HttpClient(new FakeHandler(_ => Ok(string.Empty)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { Timeout = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { MaxResponseBytes = 1 }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { UserAgent = "bad\r\nheader" }));
    }

    [Fact]
    internal async Task DisposedClientThrows()
    {
        var client = new PwnedPasswordsClient(new HttpClient(new FakeHandler(_ => Ok(string.Empty))));
        client.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken));
    }

    [Fact]
    internal void Sha1HexMatchesKnownValue()
    {
        Span<char> hex = stackalloc char[40];
        PwnedPasswordsClient.ComputeSha1Hex("password", hex);
        Assert.Equal("5BAA61E4C9B93F3F0682250B6CF8331B7EE68FD8", hex.ToString());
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
        Assert.Throws<ArgumentException>(() => PwnedPasswordsClient.ComputeSha1Hex((char)0xDC00 + "word", hex));
    }

    [Fact]
    internal async Task MalformedPasswordsAreRejectedBeforeAnyRequest()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:1\r\n"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        await Assert.ThrowsAsync<ArgumentException>(async () => await client.CheckAsync(("pass" + (char)0xD800).AsMemory(), TestContext.Current.CancellationToken));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    internal async Task BodyReadErrorsAreReportedAsNetworkFailures()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new FailingStream()) });
        using var client = new PwnedPasswordsClient(new HttpClient(handler));

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Unavailable, result.Status);
        Assert.Equal(BreachCheckFailure.Network, result.Failure);
    }

    [Fact]
    internal async Task AlreadyCancelledTokensAreHonouredBeforeHashing()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:1\r\n"));
        using var client = new PwnedPasswordsClient(new HttpClient(handler));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await client.CheckAsync("password".AsMemory(), cts.Token));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    internal async Task OwnedHttpClientIsReleasedWithTheChecker()
    {
        var client = new PwnedPasswordsClient();
        var withoutRevocation = new PwnedPasswordsClient(new PwnedPasswordsClientOptions { CheckCertificateRevocation = false });
        client.Dispose();
        client.Dispose();
        withoutRevocation.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await withoutRevocation.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(new PwnedPasswordsClientOptions { BaseAddress = new Uri("http://api.pwnedpasswords.com/") }));
    }

    [Fact]
    internal async Task SuppliedHttpClientIsNotDisposedWithTheChecker()
    {
        var handler = new FakeHandler(_ => Ok(string.Empty));
        using var http = new HttpClient(handler);
        var client = new PwnedPasswordsClient(http);
        client.Dispose();

        using HttpResponseMessage response = await http.GetAsync(new Uri("https://example.invalid/"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    internal void MissingOrUnusableOptionValuesAreRejected()
    {
        using var http = new HttpClient(new FakeHandler(_ => Ok(string.Empty)));
        Assert.Throws<ArgumentNullException>(() => new PwnedPasswordsClient((HttpClient)null!));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { BaseAddress = null! }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { BaseAddress = new Uri("range/", UriKind.Relative) }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { BaseAddress = new Uri("https://api.pwnedpasswords.com/v3") }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { BaseAddress = new Uri("https://api.pwnedpasswords.com/#range") }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { UserAgent = "   " }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { UserAgent = null! }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { UserAgent = new string('a', 257) }));
        Assert.Throws<ArgumentException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { UserAgent = "Passium/1.0 (café)" }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { Timeout = TimeSpan.FromSeconds(61) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PwnedPasswordsClient(http, new PwnedPasswordsClientOptions { MaxResponseBytes = (16 * 1024 * 1024) + 1 }));
    }

    [Fact]
    internal async Task BoundaryOptionValuesAreAccepted()
    {
        var handler = new FakeHandler(_ => Ok($"{PasswordSuffix}:2\r\n"));
        var options = new PwnedPasswordsClientOptions
        {
            Timeout = TimeSpan.FromSeconds(60),
            MaxResponseBytes = 16 * 1024 * 1024,
            UserAgent = new string('a', 256),
        };
        using var client = new PwnedPasswordsClient(new HttpClient(handler), options);

        BreachCheckResult result = await client.CheckAsync("password".AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Found, result.Status);
        Assert.Equal(new string('a', 256), Assert.Single(handler.Requests).Headers.UserAgent.ToString());
    }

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
