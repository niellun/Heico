using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Heico.Tests.Security;

// Certificates shared by all tests. Creating one takes about a second on
// macOS, so a certificate per test, or even per test class, would make the
// suite needlessly slow. They live until the test process ends.
internal static class TestCertificates
{
    public static readonly X509Certificate2 Server = CreateSelfSigned();
    public static readonly X509Certificate2 Interceptor = CreateSelfSigned();

    // The same kind of certificate the server makes for itself at start
    // (Heico.Server Program.CreateSelfSigned, which tests cannot reach).
    private static X509Certificate2 CreateSelfSigned()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Heico", key, HashAlgorithmName.SHA256);

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddYears(10));

        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }
}
