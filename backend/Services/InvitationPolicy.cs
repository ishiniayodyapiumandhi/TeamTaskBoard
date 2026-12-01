using System.Security.Cryptography;
using System.Text;

namespace TeamTaskBoard.Api.Services;

internal static class InvitationPolicy
{
    internal static bool CanInvite(string actor, string role) =>
        (actor, role) is ("Owner", "Admin" or "Member" or "Viewer") or ("Admin", "Member" or "Viewer");

    internal static string Generate() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    internal static bool ValidToken(string? token) =>
        token is { Length: 64 } && token.All(Uri.IsHexDigit);

    internal static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token.ToUpperInvariant())));
}
