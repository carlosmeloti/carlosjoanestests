using System.Security.Cryptography;
using System.Text;

namespace AcaiPos.Contador.Services;

public static class ProtecaoLocal
{
    public static string Proteger(string texto)
        => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(texto), null, DataProtectionScope.CurrentUser));

    public static string Revelar(string protegido)
        => Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protegido), null, DataProtectionScope.CurrentUser));

    public static string Proteger(byte[] dados)
        => Convert.ToBase64String(ProtectedData.Protect(dados, null, DataProtectionScope.CurrentUser));

    public static byte[] RevelarBytes(string protegido)
        => ProtectedData.Unprotect(Convert.FromBase64String(protegido), null, DataProtectionScope.CurrentUser);
}
