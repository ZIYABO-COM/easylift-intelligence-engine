using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Queue;

/// <summary>Ordering key of one group (contract §4.5 / §6): decision date (missing last), type, document number, id.</summary>
public sealed record QueueGroupKey(string? DecisionDate, string AnchorType, string Number, Guid Id)
{
    public static int Compare(QueueGroupKey a, QueueGroupKey b)
    {
        var c = (a.DecisionDate is null).CompareTo(b.DecisionDate is null);
        if (c != 0) return c;
        c = string.CompareOrdinal(a.DecisionDate ?? "", b.DecisionDate ?? "");
        if (c != 0) return c;
        c = QueueCodes.AnchorOrder(a.AnchorType).CompareTo(QueueCodes.AnchorOrder(b.AnchorType));
        if (c != 0) return c;
        c = string.CompareOrdinal(a.Number, b.Number);
        return c != 0 ? c : a.Id.CompareTo(b.Id);
    }
}

/// <summary>What a valid token says: continue after this key.</summary>
public sealed record QueuePagePosition(QueueGroupKey After);

/// <summary>
/// P06 (EL-W06-04): stateless, signed page tokens (contract §6, rev 1.1). Content: token version, rule version,
/// assessment date, a hash of the normalized filters, a hash of the caller's authorization context and the last group's
/// ordering key. Signed with HMAC-SHA256; the key is derived from existing server configuration and never leaves the API
/// (not sent to the evaluator). Any mismatch on use -> the caller gets 400 and nothing from the token's queue.
/// The token carries no finding, count or value that is not already on the caller's own page.
/// </summary>
public sealed class QueuePageTokens
{
    private const string Version = "1";
    private const int SignatureBytes = 32;
    private readonly byte[] _key;

    public QueuePageTokens(byte[] key)
    {
        if (key is null || key.Length < 32) throw new ArgumentException("The page-token key must be at least 32 bytes.", nameof(key));
        _key = key.ToArray();
    }

    /// <summary>Derives the signing key from a server-only secret (for example the reader connection string).</summary>
    public static QueuePageTokens FromServerSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) throw new InvalidOperationException("No server secret for queue page tokens.");
        var key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes("easylift-portfolio-queue-page-token-v1"));
        return new QueuePageTokens(key);
    }

    /// <summary>Hash of the normalized filters (sorted anchor types and reviewer functions).</summary>
    public static string FiltersFingerprint(QueueFiltersDto normalized)
    {
        var text = "types=" + string.Join(",", normalized.AnchorTypes) + "|functions=" + string.Join(",", normalized.ReviewerFunctions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
    }

    public string Issue(QueueGroupKey last, DateOnly assessmentDate, string filtersFingerprint, string authFingerprint)
    {
        var payload = string.Join("|",
            Version,
            QueueContractVersions.Rule,
            assessmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            filtersFingerprint,
            authFingerprint,
            last.DecisionDate ?? "-",
            last.AnchorType == QueueCodes.Quotation ? "q" : "o",
            B64(Encoding.UTF8.GetBytes(last.Number)),
            last.Id.ToString("N"));
        var data = Encoding.UTF8.GetBytes(payload);
        var signature = HMACSHA256.HashData(_key, data);
        return B64(data.Concat(signature).ToArray());
    }

    /// <summary>Verifies signature, versions, assessment date and both fingerprints. Null = invalid (caller gets 400).</summary>
    public QueuePagePosition? Verify(string token, DateOnly assessmentDate, string filtersFingerprint, string authFingerprint)
    {
        try
        {
            var raw = UnB64(token);
            if (raw is null || raw.Length <= SignatureBytes) return null;
            var data = raw[..^SignatureBytes];
            var signature = raw[^SignatureBytes..];
            if (!CryptographicOperations.FixedTimeEquals(signature, HMACSHA256.HashData(_key, data))) return null;

            var parts = Encoding.UTF8.GetString(data).Split('|');
            if (parts.Length != 9) return null;
            if (parts[0] != Version || parts[1] != QueueContractVersions.Rule) return null;
            if (parts[2] != assessmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) return null;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(parts[3]), Encoding.ASCII.GetBytes(filtersFingerprint))) return null;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(parts[4]), Encoding.ASCII.GetBytes(authFingerprint))) return null;

            string? date = parts[5] == "-" ? null : parts[5];
            if (date is not null && !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return null;
            var type = parts[6] switch { "q" => QueueCodes.Quotation, "o" => QueueCodes.RentalOrder, _ => null };
            var numberBytes = UnB64(parts[7]);
            if (type is null || numberBytes is null || !Guid.TryParseExact(parts[8], "N", out var id)) return null;
            return new QueuePagePosition(new QueueGroupKey(date, type, Encoding.UTF8.GetString(numberBytes), id));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or DecoderFallbackException)
        {
            return null;
        }
    }

    private static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[]? UnB64(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '_'))) return null;
        var s = text.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
            case 1: return null;
        }
        return Convert.FromBase64String(s);
    }
}
