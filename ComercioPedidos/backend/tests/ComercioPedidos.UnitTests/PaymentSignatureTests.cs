using System.Security.Cryptography;
using System.Text;
using ComercioPedidos.Application.Rules;
namespace ComercioPedidos.UnitTests;

public sealed class PaymentSignatureTests
{
    [Fact]
    public void SignatureMatchesOfficialManifestAndNormalizesAlphanumericId()
    {
        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes("test-only-secret"), Encoding.UTF8.GetBytes("id:abc123;request-id:req-123;ts:1700000000000;")));
        Assert.Equal(expected, MercadoPagoSignature.Sign("ABC123", "req-123", "1700000000000", "test-only-secret"));
        Assert.True(MercadoPagoSignature.Verify("ABC123", "req-123", $"ts=1700000000000,v1={expected}", "test-only-secret"));
    }
    [Theory]
    [InlineData("")]
    [InlineData("ts=1")]
    [InlineData("ts=1,v1=bad")]
    [InlineData("ts=x,v1=0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("ts=1,ts=2,v1=bad")]
    [InlineData("ts=1,v1=bad,other=1")]
    public void MissingMalformedAndDuplicateHeadersAreRejected(string signature) => Assert.False(MercadoPagoSignature.Verify("123", "req", signature, "test-only-secret"));
    [Fact]
    public void TamperingResourceRequestOrSecretRejectsOtherwiseValidSignature()
    {
        var signature = "ts=1,v1=" + MercadoPagoSignature.Sign("123", "req", "1", "test-only-secret"); Assert.False(MercadoPagoSignature.Verify("124", "req", signature, "test-only-secret")); Assert.False(MercadoPagoSignature.Verify("123", "other", signature, "test-only-secret")); Assert.False(MercadoPagoSignature.Verify("123", "req", signature, "different-secret")); Assert.False(MercadoPagoSignature.Verify("123", "req", signature, ""));
    }
}
