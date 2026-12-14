using System.Security.Cryptography;
using System.Text;

namespace Game.Maskyr.Applications.Matchmaking;

internal sealed class ServerAdmissionCredential
{
    private readonly byte[]? expected;
    public ServerAdmissionCredential(string? key)
    {
        if(!string.IsNullOrEmpty(key))
        {
            if(key.Length!=64 || !key.All(Uri.IsHexDigit))
                throw new InvalidOperationException("Match server key must be 32 random bytes encoded as 64 hex characters.");
            expected=SHA256.HashData(Encoding.UTF8.GetBytes(key));
        }
    }

    public bool Accepts(string? supplied)
    {
        if(expected is null || supplied is null || supplied.Length!=64) return false;
        return CryptographicOperations.FixedTimeEquals(expected,SHA256.HashData(Encoding.UTF8.GetBytes(supplied)));
    }
}
