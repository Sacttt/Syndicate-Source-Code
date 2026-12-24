using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace SyndicateLauncher.Services;

/// <summary>
/// Creates a per-user legacy XMPP certificate and replaces the matching built-in trust
/// root in the old Fortnite executable. The private key is never shipped or committed.
/// </summary>
public static class LegacyXmppTrust
{
    public const int CertificateByteLength = 1144;
    private const string ExpiredRootBase64 = "MIIEdDCCA1ygAwIBAgIQRL4Mi1AAJLQR0zYq/mUK/TANBgkqhkiG9w0BAQUFADCBlzELMAkGA1UEBhMCVVMxCzAJBgNVBAgTAlVUMRcwFQYDVQQHEw5TYWx0IExha2UgQ2l0eTEeMBwGA1UEChMVVGhlIFVTRVJUUlVTVCBOZXR3b3JrMSEwHwYDVQQLExhodHRwOi8vd3d3LnVzZXJ0cnVzdC5jb20xHzAdBgNVBAMTFlVUTi1VU0VSRmlyc3QtSGFyZHdhcmUwHhcNOTkwNzA5MTgxMDQyWhcNMTkwNzA5MTgxOTIyWjCBlzELMAkGA1UEBhMCVVMxCzAJBgNVBAgTAlVUMRcwFQYDVQQHEw5TYWx0IExha2UgQ2l0eTEeMBwGA1UEChMVVGhlIFVTRVJUUlVTVCBOZXR3b3JrMSEwHwYDVQQLExhodHRwOi8vd3d3LnVzZXJ0cnVzdC5jb20xHzAdBgNVBAMTFlVUTi1VU0VSRmlyc3QtSGFyZHdhcmUwggEiMA0GCSqGSIb3DQEBAQUAA4IBDwAwggEKAoIBAQCx98M4P7Sof885glFn0G2f0v9Y8+efK+wNiVSZuTiZFvfgIXlIwrthdBKWHTxqctU8EGc6Oe0rE81m65UJM6Rsl7HoxuzBdXmcRl6Nq9Bq/bkqVRcQVLMZ8Jr28bFdtqdt++BxF2uiiPsA3/4aMXcMmgF6sTLjKwEHOG7DpV4jvEWbe1DByTCP2+UretNb+zNAHqDVmBe8i4fDidNdoI6yqqr2jmmIBsX6iSHzCJ1pLgkzmykNRg+MzEk0sGlRvfkGzWitZky8PqxhvQqIDsjfPe58BEydCl5rkdbux+0ojatNh4lz0G6k0B4WixThdkQDf2Os5M1JnMWS9KsyoUhbAgMBAAGjgbkwgbYwCwYDVR0PBAQDAgHGMA8GA1UdEwEB/wQFMAMBAf8wHQYDVR0OBBYEFKFyXyYbKJhDlV0HN9WFlp1L0sNFMEQGA1UdHwQ9MDswOaA3oDWGM2h0dHA6Ly9jcmwudXNlcnRydXN0LmNvbS9VVE4tVVNFUkZpcnN0LUhhcmR3YXJlLmNybDAxBgNVHSUEKjAoBggrBgEFBQcDAQYIKwYBBQUHAwUGCCsGAQUFBwMGBggrBgEFBQcDBzANBgkqhkiG9w0BAQUFAAOCAQEARxkP3nTGmZev/K0oXnWO6y1n7k57K9cM//bey1WiCuFMVGWTYGufEpytXoMs61quwOQt9ABjHbjAbPLPSbtNk28GpgoiskliCE7/yMgUsogWXecB5BKV5UU0s4tpvc+0hY91UZ59Ojg6FEgSxvunOxqNDYJAB+gECJChicsZUN/KHAG8HQQZexB2lzvukJDKxA4fFm517zP4029bHpbj4HR3dHuKom4t3XbWOTCC8KucUvIqx69JXn7HaOWCgchqJ/kniCrVWFCVH/A7HFe7fRQ5YiuayZSSKqMiDP+JJn1fIytH1xUdqWqeUQ0qUZ6B+dQ7XnASfxAynB67nfhmqA==";
    private const string TemplateCertificateBase64 = "MIIEdDCCA1ygAwIBAgIBKjANBgkqhkiG9w0BAQsFADCBszELMAkGA1UEBhMCVVMxFzAVBgNVBAoMDlByb2plY3QgVGlsdGVkMUMwQQYDVQQLDDpUaWx0ZWQgbG9jYWwgWE1QUCB4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4MSYwJAYDVQQLDB1Mb29wYmFjayBvbmx5IHl5eXl5eXl5eXl5eXl5eTEeMBwGA1UEAwwVcHJvZC5vbC5lcGljZ2FtZXMuY29tMB4XDTI2MTAzMTAwMDAwMFoXDTM2MTAyODAwMDAwMFowgbMxCzAJBgNVBAYTAlVTMRcwFQYDVQQKDA5Qcm9qZWN0IFRpbHRlZDFDMEEGA1UECww6VGlsdGVkIGxvY2FsIFhNUFAgeHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eDEmMCQGA1UECwwdTG9vcGJhY2sgb25seSB5eXl5eXl5eXl5eXl5eXkxHjAcBgNVBAMMFXByb2Qub2wuZXBpY2dhbWVzLmNvbTCCASIwDQYJKoZIhvcNAQEBBQADggEPADCCAQoCggEBALPdliKtZiJ6xxCEaUrU0rUvLsjspL/6lgAwfgGQIggogb1EtS7AvQF0lf3U8kSLaEyTppynhbGEH9bHqSp9DxDSbENB1l9bpfhpDiyUa/lhwaN5EcvwxdCKYQbEOrHzpx6Th05H5daIU34sKelIuPqflpZQnwhyLEMpgnIdxvNJoXgUrqAQNqJuRrXpa8DVXjXAJepQhP5uWISkPTkBZpC7oChdCF/bDVuPRHJwE2pFn00ASyx8rYmalVw3eWZzUTr/NUQdsXd8JF2kzXSALjVjwGZeF7yzBXkzhoco3/d00XMkI0yRs9ziSHYhTti91Gx6SrWxZNJ05Bl0hC+kIAECAwEAAaOBkDCBjTAdBgNVHQ4EFgQUJBVk30IL4+VpSl09DGSDSawrZ00wHwYDVR0jBBgwFoAUJBVk30IL4+VpSl09DGSDSawrZ00wOgYDVR0RBDMwMYIVcHJvZC5vbC5lcGljZ2FtZXMuY29tghIqLm9sLmVwaWNnYW1lcy5jb22HBH8AAAEwDwYDVR0TAQH/BAUwAwEB/zANBgkqhkiG9w0BAQsFAAOCAQEAYZByC/GmnVwYkbww74RL6/IIofhEwkyunavqik6CSTqTyLkZH40WLan1hZUaG89louISrOGdqZnSaZCUr9UWADssLteMkK+J7mb5GOtKTs4Hccz78CXBQIPdx/c9GJ4c/3zFE4txrqZ6axp4lZH6ibC6dfvtaWhnh1LovIHVq1RIDnqhambEiNpjbP+Zsn7s/rs/xBnkxH/nGXig7ef79txYkLukJMR9lMLHOMQn1hT3IAtdtd3OgzSNfNEUdL9AOjqQY9kqG2kM7udRUhcJjIIV11m/rTvptrgwdmLPs9Z93SnFzkDScDYR536OBEoHuQYEkLKct8Kojq/yzgNegg==";
    private const string PreviousCertificateBase64 = "MIIEdDCCA1ygAwIBAgIBKjANBgkqhkiG9w0BAQsFADCBszELMAkGA1UEBhMCVVMxFzAVBgNVBAoMDlByb2plY3QgVGlsdGVkMUMwQQYDVQQLDDpUaWx0ZWQgbG9jYWwgWE1QUCB4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4MSYwJAYDVQQLDB1Mb29wYmFjayBvbmx5IHl5eXl5eXl5eXl5eXl5eTEeMBwGA1UEAwwVcHJvZC5vbC5lcGljZ2FtZXMuY29tMB4XDTI2MTAyNjAyMjY0NFoXDTM2MTAyMzAyMjY0NFowgbMxCzAJBgNVBAYTAlVTMRcwFQYDVQQKDA5Qcm9qZWN0IFRpbHRlZDFDMEEGA1UECww6VGlsdGVkIGxvY2FsIFhNUFAgeHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eDEmMCQGA1UECwwdTG9vcGJhY2sgb25seSB5eXl5eXl5eXl5eXl5eXkxHjAcBgNVBAMMFXByb2Qub2wuZXBpY2dhbWVzLmNvbTCCASIwDQYJKoZIhvcNAQEBBQADggEPADCCAQoCggEBALKNp7KDMcVbhob3RKIA+fOJkVkPT00P0wjDA/proizZzZD+XrSi8lfTWc4hVoNSmDCjEtp+/j6xFyJX09jmNuZTbsQNAv7Rh+qJezOHG3TCEjyvId/ju62NJG6Uzl4NoavAGjYgLdJ6ospD9fh+F99jcTw+AMQrMw+XBs9bnTbFjgnWuxwQL65XASWdngOjdRqR0rvdaP8+BXM2A9yIMDRkZI2HXNJnjk/zmP2BZ7BgPdB1aYEPchgeJRlnZVI4HFiqozmZVbM2zU1y507PFbWT6PR4AnkxuDiozjuYr7W3h0nB0IwA8fot4d8PuaQpsTx+t607aHtA1ZQQwo6KG+UCAwEAAaOBkDCBjTAdBgNVHQ4EFgQUkY+Do4REg4PDQNMk56blaQx5np4wHwYDVR0jBBgwFoAUkY+Do4REg4PDQNMk56blaQx5np4wOgYDVR0RBDMwMYIVcHJvZC5vbC5lcGljZ2FtZXMuY29tghIqLm9sLmVwaWNnYW1lcy5jb22HBH8AAAEwDwYDVR0TAQH/BAUwAwEB/zANBgkqhkiG9w0BAQsFAAOCAQEANUNAQSlMkrynag+dW5zzfcYHXwWGItLrwhgHnfEanKXxmX3WwfQkEMU9v8ySTg7nwO0egp0gwN9H1wRRh2FaDulvB6hQ53FoobeJiHFwvFvxu3eEz4aCxYO01IGd3Wnpok9krSsr226imvU7JG3i5sLG8n0PbvYY95IbW4WGQGolL4tCuYxCWZtU9ekDrJUX4hJw2dskPpb7RWogslVR3oPU8cQK1sihsXOFN95eRYykxaLghxs7pSZ3lpV/DRaBu2PnhW8CV7WETAM1aK0OORLUJhLxeE34Yv427fynoy3XXtH4Fa4UP4ZkPdBkkQ0l0XXrxq13H6OQaseZZeEgmA==";

    private static readonly string[] ReplaceableRoots =
    {
        ExpiredRootBase64,
        TemplateCertificateBase64,
        PreviousCertificateBase64
    };

    public static string TlsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SyndicateLauncher", "LegacyXmppTls");

    /// <summary>Creates or validates the private per-user certificate files for the backend.</summary>
    public static string PrepareTlsFiles(string? directory = null)
    {
        string target = Path.GetFullPath(directory ?? TlsDirectory);
        Directory.CreateDirectory(target);
        string certPath = Path.Combine(target, "cert.pem");
        string keyPath = Path.Combine(target, "key.pem");

        if (TryLoadPair(certPath, keyPath))
            return target;

        GeneratePair(certPath, keyPath);
        if (!TryLoadPair(certPath, keyPath))
            throw new CryptographicException("The generated legacy XMPP certificate/key pair could not be loaded.");

        return target;
    }

    /// <summary>
    /// Installs the per-user certificate into supported legacy Fortnite executables.
    /// A backup is retained beside the executable before any bytes are changed.
    /// </summary>
    public static void Ensure(string gameExecutable, string version, Action<string>? log = null)
    {
        if (version is not ("1.7.2" or "1.8" or "1.8.2" or "1.11"))
            return;
        if (!File.Exists(gameExecutable))
            throw new FileNotFoundException("The Fortnite executable was not found for the legacy XMPP trust patch.", gameExecutable);

        string directory = PrepareTlsFiles();
        using var certificate = X509Certificate2.CreateFromPemFile(
            Path.Combine(directory, "cert.pem"), Path.Combine(directory, "key.pem"));
        byte[] replacement = certificate.Export(X509ContentType.Cert);
        if (replacement.Length != CertificateByteLength)
            throw new InvalidDataException($"The legacy XMPP certificate must be exactly {CertificateByteLength} bytes.");

        byte[] executable = File.ReadAllBytes(gameExecutable);
        if (executable.AsSpan().IndexOf(replacement) >= 0)
        {
            log?.Invoke("Legacy XMPP certificate is already trusted by this Fortnite executable.");
            return;
        }

        var offsets = new List<int>();
        foreach (string rootBase64 in ReplaceableRoots)
        {
            byte[] root = Convert.FromBase64String(rootBase64);
            if (root.Length != replacement.Length)
                continue;
            int start = 0;
            while (start <= executable.Length - root.Length)
            {
                int relative = executable.AsSpan(start).IndexOf(root);
                if (relative < 0) break;
                offsets.Add(start + relative);
                start += relative + root.Length;
            }
        }

        offsets = offsets.Distinct().OrderBy(x => x).ToList();
        if (offsets.Count == 0)
            throw new InvalidDataException(
                "The expected legacy XMPP trust root was not found in this Fortnite executable. " +
                "The executable may not be the supported 1.8.2 / CL-3741772 build.");

        string backup = gameExecutable + ".tilted-original";
        if (!File.Exists(backup))
            File.Copy(gameExecutable, backup);

        FileAttributes attributes = File.GetAttributes(gameExecutable);
        bool wasReadOnly = (attributes & FileAttributes.ReadOnly) != 0;
        if (wasReadOnly)
            File.SetAttributes(gameExecutable, attributes & ~FileAttributes.ReadOnly);

        try
        {
            using var stream = new FileStream(gameExecutable, FileMode.Open, FileAccess.Write, FileShare.Read);
            foreach (int offset in offsets)
            {
                stream.Position = offset;
                stream.Write(replacement, 0, replacement.Length);
            }
            stream.Flush(true);
        }
        finally
        {
            if (wasReadOnly && File.Exists(gameExecutable))
                File.SetAttributes(gameExecutable, attributes);
        }

        log?.Invoke($"Installed the local legacy XMPP trust certificate ({offsets.Count} trust-root occurrence(s)); original backup: {Path.GetFileName(backup)}.");
    }

    private static bool TryLoadPair(string certPath, string keyPath)
    {
        if (!File.Exists(certPath) || !File.Exists(keyPath))
            return false;
        try
        {
            using var certificate = X509Certificate2.CreateFromPemFile(certPath, keyPath);
            return certificate.HasPrivateKey &&
                   certificate.Export(X509ContentType.Cert).Length == CertificateByteLength;
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static void GeneratePair(string certPath, string keyPath)
    {
        using var template = new X509Certificate2(Convert.FromBase64String(TemplateCertificateBase64));
        using RSA rsa = RSA.Create();
        rsa.KeySize = 2048;

        var request = new CertificateRequest(
            template.SubjectName, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        bool hasSubjectKeyIdentifier = false;
        foreach (X509Extension extension in template.Extensions)
        {
            string oid = extension.Oid?.Value ?? string.Empty;
            if (oid == "2.5.29.14")
            {
                request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
                hasSubjectKeyIdentifier = true;
            }
            else if (oid != "2.5.29.35")
            {
                request.CertificateExtensions.Add(new X509Extension(extension.Oid!, extension.RawData, extension.Critical));
            }
        }
        if (!hasSubjectKeyIdentifier)
            request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        // The legacy Fortnite executable reserves a fixed 1,144-byte DER trust slot.
        // The reconstructed certificate is 35 bytes shorter than the original template;
        // this non-critical private extension provides deterministic padding without
        // changing the subject, SAN, key usage, validity, or public-key properties.
        request.CertificateExtensions.Add(new X509Extension(
            new System.Security.Cryptography.Oid("1.3.6.1.4.1.57264.1.1"), new byte[17], false));

        var generator = X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1);
        var generated = request.Create(
            template.SubjectName,
            generator,
            new DateTimeOffset(template.NotBefore.ToUniversalTime()),
            new DateTimeOffset(template.NotAfter.ToUniversalTime()),
            new byte[] { 0x2b });

        using var certificate = generated.CopyWithPrivateKey(rsa);
        byte[] der = certificate.Export(X509ContentType.Cert);
        if (der.Length != CertificateByteLength)
            throw new InvalidDataException(
                $"Generated legacy XMPP certificate is {der.Length} bytes; the Fortnite trust slot requires {CertificateByteLength} bytes.");

        File.WriteAllText(certPath, certificate.ExportCertificatePem(), new UTF8Encoding(false));
        File.WriteAllText(keyPath, rsa.ExportPkcs8PrivateKeyPem(), new UTF8Encoding(false));
    }
}
