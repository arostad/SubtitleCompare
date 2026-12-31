using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.Tests;

public class AuthenticodeSecurityTests
{
    private static X509Certificate2 MakeCert(string subject, string eku)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid(eku) }, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    [Theory]
    [InlineData("CN=Andrew Rostad, O=Andrew Rostad, C=US", true)]
    [InlineData("CN=\"X, CN=Andrew Rostad\"", false)]
    [InlineData("CN=X, O=\"Y, CN=Andrew Rostad\"", false)]
    [InlineData("CN=Andrew Rostad Evil, C=US", false)]
    [InlineData("CN=andrew rostad", false)]
    public void Signer_name_is_read_from_the_certificate(string subject, bool expected)
    {
        using var cert = MakeCert(subject, "1.3.6.1.5.5.7.3.3");
        Assert.Equal(expected, AuthenticodeVerifier.IsExpectedSigner(cert));
    }

    [Fact]
    public void Trust_data_uses_default_provider_flags()
    {
        var type = typeof(AuthenticodeVerifier).GetNestedType("WinTrustData", BindingFlags.NonPublic)!;
        var method = typeof(AuthenticodeVerifier).GetMethod("CreateTrustData", BindingFlags.NonPublic | BindingFlags.Static)!;
        var data = method.Invoke(null, new object[] { IntPtr.Zero })!;
        var flags = (uint)type.GetField("dwProvFlags", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(data)!;
        Assert.NotEqual(0x4u, flags);
        Assert.Equal(0u, flags);
    }
}
