using System.Security.Cryptography;
using System.Text;

namespace KGD_GUI;

static class Crypto
{
    public static byte[] Protect(string plain) =>
        ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);

    public static string Unprotect(byte[] blob) =>
        Encoding.UTF8.GetString(ProtectedData.Unprotect(blob, null, DataProtectionScope.CurrentUser));
}
