using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Planner.Application.Auth;

public static class SessionTokens
{
    public const int TokenLength = 43;

    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static bool IsWellFormed(string? token) =>
        token is { Length: TokenLength } && Base64Url.IsValid(token);

    // The hash covers the cookie text itself, so a lookup needs no decoding step.
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.ASCII.GetBytes(token));
}
