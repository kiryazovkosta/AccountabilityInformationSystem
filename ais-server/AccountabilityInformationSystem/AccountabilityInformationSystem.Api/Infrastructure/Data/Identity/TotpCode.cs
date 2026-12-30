using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace AccountabilityInformationSystem.Api.Infrastructure.Data.Identity;

/// <summary>
/// RFC 6238 authenticator codes (SHA-1, 6 digits, 30 seconds), the same scheme Identity uses. Identity only answers
/// "valid or not"; to accept a code once we also need to know which 30-second step it belongs to (AIS-038).
/// </summary>
public static class TotpCode
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;

    /// <summary>Steps accepted before and after the current one for clock differences, as in Identity.</summary>
    private const int AllowedDrift = 2;

    public static long StepAt(DateTimeOffset time) => time.ToUnixTimeSeconds() / StepSeconds;

    /// <summary>The oldest step after <paramref name="lastUsedStep"/> that the code is valid for, or null.</summary>
    public static long? FindStep(string base32Key, string? code, DateTimeOffset now, long lastUsedStep = -1)
    {
        if (!int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
        {
            return null;
        }

        byte[] key = FromBase32(base32Key);
        long current = StepAt(now);
        for (long step = Math.Max(current - AllowedDrift, lastUsedStep + 1); step <= current + AllowedDrift; step++)
        {
            if (Compute(key, step) == value)
            {
                return step;
            }
        }

        return null;
    }

    public static int Compute(ReadOnlySpan<byte> key, long step)
    {
        Span<byte> message = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(message, step);

        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
#pragma warning disable CA5350, S4790 // Authenticator apps use HMAC-SHA1 by definition (RFC 6238).
        HMACSHA1.HashData(key, message, hash);
#pragma warning restore CA5350, S4790

        int offset = hash[^1] & 0x0F;
        return (BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & 0x7FFFFFFF) % 1_000_000;
    }

    private static byte[] FromBase32(string input)
    {
        List<byte> bytes = [];
        int buffer = 0;
        int bits = 0;
        foreach (char c in input.TrimEnd('='))
        {
            int digit = Base32Alphabet.IndexOf(char.ToUpperInvariant(c), StringComparison.Ordinal);
            if (digit < 0)
            {
                throw new FormatException("The authenticator key is not valid base32.");
            }

            buffer = ((buffer << 5) | digit) & 0xFFFF;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
            }
        }

        return [.. bytes];
    }
}
