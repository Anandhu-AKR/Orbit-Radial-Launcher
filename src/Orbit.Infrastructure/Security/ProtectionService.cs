using System.Security.Cryptography;
using System.Text;
using Orbit.Core.Interfaces;

namespace Orbit.Infrastructure.Security;

public class ProtectionService : IProtectionService
{
    public string Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protectedBytes);
    }

    public string Unprotect(string protectedText)
    {
        if (string.IsNullOrEmpty(protectedText)) return protectedText;
        var protectedBytes = Convert.FromBase64String(protectedText);
        var bytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(bytes);
    }
}
