using System.Security.Cryptography;
using System.Text;

namespace UretimTakibi.Application;

public static class ErpApiKey
{
    public const string HeaderName = "X-Erp-Key";
    public const int MinimumLength = 32;

    public static bool IsConfigured(string? key) => !string.IsNullOrWhiteSpace(key) && key.Length >= MinimumLength;

    public static bool Matches(string expected, string provided)
        => CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)));
}
