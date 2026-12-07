using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Passium.Internal;

namespace Passium.Breach;

/// <summary>
/// Checks passwords against the Have I Been Pwned Pwned Passwords corpus using the k-anonymity range API.
/// </summary>
/// <remarks>
/// Only the first 5 hexadecimal characters of the SHA-1 hash of the UTF-8 password leave the process; the
/// comparison with the returned suffixes is performed locally. Responses are always requested with
/// <c>Add-Padding: true</c> so their size does not reveal the prefix. Check passwords once, when they are submitted,
/// not on every keystroke. Instances are thread-safe and should be reused.
/// </remarks>
public sealed class PwnedPasswordsClient : IBreachedPasswordChecker, IDisposable
{
    private const int PrefixLength = 5;
    private const int SuffixLength = 35;
    private const int MaxPrevalenceDigits = 18;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly PwnedPasswordsClientOptions _options;
    private int _disposed;

    /// <summary>
    /// Creates a client with its own hardened <see cref="HttpClient"/>: TLS 1.2 or 1.3 only, online revocation
    /// checking, no redirects and no cookies.
    /// </summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The HttpClient takes ownership of the handler (disposeHandler: true) and is disposed by Dispose.")]
    public PwnedPasswordsClient(PwnedPasswordsClientOptions? options = null)
    {
        _options = options ?? new PwnedPasswordsClientOptions();
        _options.Validate(nameof(options));
        _httpClient = new HttpClient(CreateHandler(_options), disposeHandler: true)
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        };
        _ownsHttpClient = true;
    }

    /// <summary>
    /// Creates a client that sends requests through the supplied <see cref="HttpClient"/>, for example one created by
    /// <c>IHttpClientFactory</c>. Its configuration (TLS, proxy, redirects) is the caller's responsibility.
    /// </summary>
    /// <param name="httpClient">The HTTP client. It is not disposed by this instance.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    public PwnedPasswordsClient(HttpClient httpClient, PwnedPasswordsClientOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _options = options ?? new PwnedPasswordsClientOptions();
        _options.Validate(nameof(options));
        _httpClient = httpClient;
        _ownsHttpClient = false;
    }

    /// <inheritdoc />
    public async ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        cancellationToken.ThrowIfCancellationRequested();

        using var hex = new SensitiveBuffer<char>(2 * SHA1.HashSizeInBytes);
        ComputeSha1Hex(password.Span, hex.Span);
        string prefix = new(hex.Span[..PrefixLength]);
        Uri requestUri = new(_options.BaseAddress, "range/" + prefix);

        Activity.Current = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("Add-Padding", "true");
            request.Headers.TryAddWithoutValidation("User-Agent", _options.UserAgent);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return BreachCheckResult.Unavailable(BreachCheckFailure.UnexpectedStatus, (int)response.StatusCode);
            }

            if (response.Content.Headers.ContentLength > _options.MaxResponseBytes)
            {
                return BreachCheckResult.Unavailable(BreachCheckFailure.ResponseTooLarge);
            }

            Stream stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                return await ReadAndMatchAsync(stream, hex.Memory[PrefixLength..], timeout.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return BreachCheckResult.Unavailable(BreachCheckFailure.Timeout);
        }
        catch (HttpRequestException)
        {
            return BreachCheckResult.Unavailable(BreachCheckFailure.Network);
        }
        catch (InvalidDataException)
        {
            return BreachCheckResult.Unavailable(BreachCheckFailure.MalformedResponse);
        }
        catch (IOException)
        {
            return BreachCheckResult.Unavailable(BreachCheckFailure.Network);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0 && _ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    [SuppressMessage("Security", "CA5350:Do not use weak cryptographic algorithms", Justification = "SHA-1 is mandated by the Pwned Passwords k-anonymity protocol; it is used for lookup, not for protection.")]
    internal static void ComputeSha1Hex(ReadOnlySpan<char> password, Span<char> hex)
    {
        int byteCount;
        try
        {
            byteCount = StrictUtf8.GetByteCount(password);
        }
        catch (EncoderFallbackException)
        {
            throw new ArgumentException("The password is not well-formed UTF-16.", nameof(password));
        }

        using var utf8 = new SensitiveBuffer<byte>(byteCount);
        StrictUtf8.GetBytes(password, utf8.Span);
        Span<byte> hash = stackalloc byte[SHA1.HashSizeInBytes];
        try
        {
            SHA1.HashData(utf8.Span, hash);
            if (!Convert.TryToHexString(hash, hex, out int written) || written != hex.Length)
            {
                throw new InvalidOperationException("Hex encoding failed.");
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    internal static BreachCheckResult MatchRange(ReadOnlySpan<byte> body, ReadOnlySpan<char> suffix)
    {
        long prevalence = 0;
        bool found = false;
        int lines = 0;
        while (!body.IsEmpty)
        {
            int newline = body.IndexOf((byte)'\n');
            ReadOnlySpan<byte> line = newline < 0 ? body : body[..newline];
            body = newline < 0 ? [] : body[(newline + 1)..];
            if (!line.IsEmpty && line[^1] == (byte)'\r')
            {
                line = line[..^1];
            }

            if (line.IsEmpty)
            {
                continue;
            }

            if (!TryParseLine(line, out long count))
            {
                return BreachCheckResult.Unavailable(BreachCheckFailure.MalformedResponse);
            }

            lines++;
            if (SuffixEquals(line[..SuffixLength], suffix) && count > 0)
            {
                found = true;
                prevalence = count;
            }
        }

        if (lines == 0)
        {
            return BreachCheckResult.Unavailable(BreachCheckFailure.MalformedResponse);
        }

        return found ? BreachCheckResult.Found(prevalence) : BreachCheckResult.NotFound;
    }

    private static bool TryParseLine(ReadOnlySpan<byte> line, out long count)
    {
        count = 0;
        if (line.Length < SuffixLength + 2 || line[SuffixLength] != (byte)':')
        {
            return false;
        }

        foreach (byte b in line[..SuffixLength])
        {
            if (!char.IsAsciiHexDigit((char)b))
            {
                return false;
            }
        }

        ReadOnlySpan<byte> digits = line[(SuffixLength + 1)..];
        if (digits.Length > MaxPrevalenceDigits)
        {
            return false;
        }

        foreach (byte b in digits)
        {
            if (b is < (byte)'0' or > (byte)'9')
            {
                return false;
            }

            count = (count * 10) + (b - '0');
        }

        return true;
    }

    private static bool SuffixEquals(ReadOnlySpan<byte> candidate, ReadOnlySpan<char> suffix)
    {
        int difference = 0;
        for (int k = 0; k < SuffixLength; k++)
        {
            difference |= char.ToUpperInvariant((char)candidate[k]) ^ suffix[k];
        }

        return difference == 0;
    }

    private async Task<BreachCheckResult> ReadAndMatchAsync(Stream stream, ReadOnlyMemory<char> suffix, CancellationToken cancellationToken)
    {
        int limit = _options.MaxResponseBytes;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        int length = 0;
        try
        {
            while (true)
            {
                if (length == buffer.Length)
                {
                    byte[] larger = ArrayPool<byte>.Shared.Rent(Math.Min(buffer.Length * 2, limit + 1));
                    buffer.AsSpan(0, length).CopyTo(larger);
                    ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                    buffer = larger;
                }

                int read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                length += read;
                if (length > limit)
                {
                    return BreachCheckResult.Unavailable(BreachCheckFailure.ResponseTooLarge);
                }
            }

            return MatchRange(buffer.AsSpan(0, length), suffix.Span);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    [SuppressMessage("Security", "CA5398:Avoid hardcoded SslProtocols values", Justification = "The Pwned Passwords API only supports TLS 1.2 and 1.3; pinning them prevents downgrade on misconfigured hosts.")]
    private static SocketsHttpHandler CreateHandler(PwnedPasswordsClientOptions options) => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
        ConnectTimeout = options.Timeout,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxResponseHeadersLength = 64,
        ActivityHeadersPropagator = null,
        SslOptions = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            CertificateRevocationCheckMode = options.CheckCertificateRevocation ? X509RevocationMode.Online : X509RevocationMode.NoCheck,
        },
    };
}
