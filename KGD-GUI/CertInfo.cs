using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

// При желании оставь using-и BC сверху — мы попробуем, но не будем падать
using Org.BouncyCastle.Pkcs;
using BcX509 = Org.BouncyCastle.X509;

namespace KGD_GUI;

static class CertInfo
{
    public static (string displayName, string? thumbprint, string? binOrIin)
        Read(string p12Path, string password)
    {
        password = password?.Trim() ?? "";

        // 1) Пытаемся через Windows
        try
        {
            var col = new X509Certificate2Collection();
            col.Import(p12Path, password,
                X509KeyStorageFlags.UserKeySet |
                X509KeyStorageFlags.EphemeralKeySet |
                X509KeyStorageFlags.Exportable);

            if (col.Count > 0)
            {
                using var cert = col[0];
                return BuildDisplay(cert.Subject,
                                   cert.GetNameInfo(X509NameType.SimpleName, false),
                                   cert.Thumbprint);
            }
        }
        catch { /* игнорируем — попробуем BC */ }

        // 2) Пытаемся через BouncyCastle (если не умеет — идём в фолбэк)
        try
        {
            using var fs = File.OpenRead(p12Path);
            var store = new Pkcs12StoreBuilder().Build();
            store.Load(fs, password.ToCharArray());

            var alias = store.Aliases.Cast<string>()
                         .FirstOrDefault(a => store.IsKeyEntry(a))
                      ?? store.Aliases.Cast<string>().FirstOrDefault();

            if (alias != null)
            {
                BcX509.X509Certificate bcCert = store.GetCertificate(alias).Certificate;
                var subject = bcCert.SubjectDN.ToString();
                var thumb = BitConverter.ToString(Sha1(bcCert.GetEncoded())).Replace("-", string.Empty);
                return BuildDisplay(subject, /*cn*/ null, thumb);
            }
        }
        catch { /* ок, не вышло — фолбэк */ }

        // 3) Фолбэк: имя профиля = имя файла (можно потом переименовать в UI)
        var fallback = Path.GetFileNameWithoutExtension(p12Path);
        return (fallback, null, null);
    }

    static (string display, string? thumb, string? idn) BuildDisplay(string subject, string? cn, string? thumb)
    {
        var org = Match(subject, @"O\s*=\s*([^,]+)");
        var bin = Match(subject, @"\bBIN\s*=?\s*(\d{12})");
        var iin = Match(subject, @"\bIIN\s*=?\s*(\d{12})")
               ?? Match(subject, @"SERIALNUMBER\s*=\s*IIN(\d{12})");
        var idn = bin ?? iin;

        var label = !string.IsNullOrWhiteSpace(org) ? org
                   : !string.IsNullOrWhiteSpace(cn) ? cn
                   : "Сертификат";
        var display = idn != null ? $"{label} ({(bin != null ? "BIN" : "IIN")} {idn})" : label;

        return (display, thumb, idn);
    }

    static string? Match(string s, string pattern)
    {
        var m = Regex.Match(s ?? "", pattern, RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    static byte[] Sha1(byte[] data)
    {
        using var sha = SHA1.Create();
        return sha.ComputeHash(data);
    }
}
