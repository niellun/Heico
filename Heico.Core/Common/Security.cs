using System.Security.Cryptography;

namespace Heico.Core.Common;

public class Proof
{
    public static bool Check(ReadOnlySpan<byte> proof, ReadOnlySpan<byte> secret, ReadOnlySpan<byte> cert, ReadOnlySpan<byte> challange)
    {
        Span<byte> expected = stackalloc byte[HMACSHA256.HashSizeInBytes];
        Compute(expected, secret, cert, challange);
        return CryptographicOperations.FixedTimeEquals(proof, expected);
    }

    public static void Compute(Span<byte> proof, ReadOnlySpan<byte> secret, ReadOnlySpan<byte> cert, ReadOnlySpan<byte> challange)
    {
        byte[] data = [.. cert, .. challange];
        HMACSHA256.HashData(secret, data, proof);
    }
}