#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PdfNetStack.Signing;

// A throwaway key and self-signed certificate keep the sample self-contained. The key stands in
// for one in a key vault, an HSM or a signing service; the library gets the certificate only.
using RSA key = RSA.Create(2048);
var request = new CertificateRequest("CN=Sample Signer", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
using X509Certificate2 withKey = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
using X509Certificate2 certificate = X509CertificateLoader.LoadCertificate(withKey.RawData);   // no private key

#region sign
var provider = new KeyServiceProvider(key, certificate);
byte[] signed = await PdfSigner.SignAsync(File.ReadAllBytes("contract.pdf"), provider, new PdfSignatureOptions { Reason = "Approved" });
File.WriteAllBytes("contract-external.pdf", signed);
Console.WriteLine($"External key: intact {PdfSigner.Verify(signed)[0].IsIntact}");
#endregion

#region certificate
// A certificate with its private key, signed with RSA-PSS, from stream to stream.
var pss = new PdfCertificateSignatureProvider(withKey, PdfSignatureAlgorithm.RsaPss);
await using (FileStream input = File.OpenRead("contract.pdf"))
await using (FileStream output = File.Create("contract-pss.pdf"))
{
    await PdfSigner.SignAsync(input, output, pss, new PdfSignatureOptions { Reason = "Approved" });
}
#endregion

#region prepare
// Step one: write the file with an empty signature, and keep the state until the signature arrives.
PdfDeferredSignature pending;
await using (FileStream input = File.OpenRead("contract.pdf"))
await using (FileStream prepared = File.Create("contract-prepared.pdf"))
{
    pending = await PdfSigner.PrepareSignatureAsync(input, prepared, certificate, PdfSignatureAlgorithm.RsaPkcs1,
        new PdfSignatureOptions { Reason = "Approved remotely" });
}
byte[] state = pending.Export();           // a few kilobytes: a database row or a cache entry
byte[] hash = pending.Digest.ToArray();    // what the signing service signs, with pending.DigestAlgorithm
#endregion

// The signing service signs the hash, maybe minutes later, after the signer approves it.
byte[] signature = key.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

#region complete
// Step two, maybe in another process: check the signature and the file, and write the signed file.
PdfDeferredSignature restored = PdfDeferredSignature.Import(state);
await using (FileStream prepared = File.OpenRead("contract-prepared.pdf"))
await using (FileStream output = File.Create("contract-remote.pdf"))
{
    await PdfSigner.CompleteSignatureAsync(prepared, output, restored, signature);
}
Console.WriteLine($"Two steps: intact {PdfSigner.Verify(File.ReadAllBytes("contract-remote.pdf"))[0].IsIntact}");
#endregion

#region provider
// Signs with a key the library never sees. SignDigestAsync gets the hash of the signed
// attributes and returns the raw signature; a real provider calls its key service here.
sealed class KeyServiceProvider(RSA key, X509Certificate2 certificate) : IPdfSignatureProvider
{
    public X509Certificate2 Certificate => certificate;

    public IReadOnlyList<X509Certificate2> Chain => [];

    public PdfSignatureAlgorithm SignatureAlgorithm => PdfSignatureAlgorithm.RsaPkcs1;

    public Task<byte[]> SignDigestAsync(byte[] digest, PdfDigestAlgorithm digestAlgorithm, CancellationToken cancellationToken)
    {
        HashAlgorithmName hash = digestAlgorithm switch
        {
            PdfDigestAlgorithm.Sha384 => HashAlgorithmName.SHA384,
            PdfDigestAlgorithm.Sha512 => HashAlgorithmName.SHA512,
            _ => HashAlgorithmName.SHA256,
        };
        return Task.FromResult(key.SignHash(digest, hash, RSASignaturePadding.Pkcs1));
    }
}
#endregion
