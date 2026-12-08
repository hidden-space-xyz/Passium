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
using Passium.Internal.Text;

namespace Passium.Internal;

internal sealed class PwnedPasswordsClient
{
    public const int MaxResponseBytes = 1024 * 1024;
    public const string UserAgent = "Passium";

    public static readonly Uri RangeAddress = new("https://api.pwnedpasswords.com/range/", UriKind.Absolute);
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private const int HexLength = 2 * SHA1.HashSizeInBytes;
    private const int PrefixLength = 5;
    private const int SuffixLength = HexLength - PrefixLength;
    private const int MaxPrevalenceDigits = 18;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly Lazy<PwnedPasswordsClient> SharedInstance = new(CreateShared, LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly HttpClient _httpClient;
    private readonly TimeSpan _timeout;

    public PwnedPasswordsClient(HttpClient httpClient, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _timeout = timeout;
    }

    public static PwnedPasswordsClient Shared => SharedInstance.Value;

    public Task<BreachStatus> CheckAsync(ReadOnlySpan<char> wellFormed, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<BreachStatus>(cancellationToken);
        }

        return CheckHashesAsync(HashForms(wellFormed), cancellationToken);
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

    internal static BreachStatus MatchRange(ReadOnlySpan<byte> body, ReadOnlySpan<char> suffix)
    {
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
                return BreachStatus.Unavailable;
            }

            lines++;
            found |= SuffixEquals(line[..SuffixLength], suffix) && count > 0;
        }

        if (lines == 0)
        {
            return BreachStatus.Unavailable;
        }

        return found ? BreachStatus.Breached : BreachStatus.NotBreached;
    }

    [SuppressMessage("Security", "CA5398:Avoid hardcoded SslProtocols values", Justification = "The Pwned Passwords API only supports TLS 1.2 and 1.3; pinning them prevents downgrade on misconfigured hosts.")]
    internal static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
        ConnectTimeout = DefaultTimeout,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxResponseHeadersLength = 64,
        ActivityHeadersPropagator = null,
        SslOptions = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            CertificateRevocationCheckMode = X509RevocationMode.Online,
        },
    };

    private static SensitiveBuffer<char> HashForms(ReadOnlySpan<char> wellFormed)
    {
        bool isCanonical = wellFormed.IsNormalized(NormalizationForm.FormC);
        var hashes = new SensitiveBuffer<char>(isCanonical ? HexLength : 2 * HexLength);
        try
        {
            if (isCanonical)
            {
                ComputeSha1Hex(wellFormed, hashes.Span);
            }
            else
            {
                using SensitiveBuffer<char> canonical = PasswordText.Normalize(wellFormed, NormalizationForm.FormC);
                ComputeSha1Hex(canonical.Span, hashes.Span[..HexLength]);
                ComputeSha1Hex(wellFormed, hashes.Span[HexLength..]);
            }

            return hashes;
        }
        catch
        {
            hashes.Dispose();
            throw;
        }
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The client lives for the whole process, as Microsoft recommends for HttpClient with PooledConnectionLifetime; it owns the handler (disposeHandler: true).")]
    private static PwnedPasswordsClient CreateShared() =>
        new(new HttpClient(CreateHandler(), disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan }, DefaultTimeout);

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

    private async Task<BreachStatus> CheckHashesAsync(SensitiveBuffer<char> hashes, CancellationToken cancellationToken)
    {
        using (hashes)
        {
            BreachStatus status = BreachStatus.NotBreached;
            for (int offset = 0; offset < hashes.Length; offset += HexLength)
            {
                BreachStatus form = await QueryAsync(hashes.Memory.Slice(offset, HexLength), cancellationToken).ConfigureAwait(false);
                if (form == BreachStatus.Breached)
                {
                    return BreachStatus.Breached;
                }

                if (form == BreachStatus.Unavailable)
                {
                    status = BreachStatus.Unavailable;
                }
            }

            return status;
        }
    }

    private async Task<BreachStatus> QueryAsync(ReadOnlyMemory<char> hex, CancellationToken cancellationToken)
    {
        Uri requestUri = new(RangeAddress, new string(hex.Span[..PrefixLength]));
        Activity.Current = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("Add-Padding", "true");
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxResponseBytes)
            {
                return BreachStatus.Unavailable;
            }

            Stream stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                return await ReadAndMatchAsync(stream, hex[PrefixLength..], timeout.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(exception.Message, exception, cancellationToken);
        }
        catch (Exception exception) when (exception is OperationCanceledException or HttpRequestException or InvalidDataException or IOException)
        {
            return BreachStatus.Unavailable;
        }
    }

    private static async Task<BreachStatus> ReadAndMatchAsync(Stream stream, ReadOnlyMemory<char> suffix, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        int length = 0;
        try
        {
            while (true)
            {
                if (length == buffer.Length)
                {
                    byte[] larger = ArrayPool<byte>.Shared.Rent(Math.Min(buffer.Length * 2, MaxResponseBytes + 1));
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
                if (length > MaxResponseBytes)
                {
                    return BreachStatus.Unavailable;
                }
            }

            return MatchRange(buffer.AsSpan(0, length), suffix.Span);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
}
