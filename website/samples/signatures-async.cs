#:project ../../src/PdfNetStack/PdfNetStack.csproj
// since: 1.4
// run: build-only needs a time stamping authority and OCSP or CRL services on the network
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using PdfNetStack.Signing;

using var http = new HttpClient();
using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(1));
CancellationToken cancellationToken = cancellation.Token;
X509Certificate2 signer = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", Environment.GetEnvironmentVariable("PFX_PASSWORD"));
X509Certificate2[] chain = [X509CertificateLoader.LoadCertificateFromFile("issuing-ca.cer")];

#region timestamp
// An asynchronous delegate: the request holds no thread and stops when the token fires. Only the
// asynchronous methods of PdfSigner accept such a client.
var tsa = new PdfTimestampClient(async (request, token) =>
{
    using var content = new ByteArrayContent(request);
    content.Headers.ContentType = new MediaTypeHeaderValue("application/timestamp-query");
    using HttpResponseMessage reply = await http.PostAsync("https://tsa.example.com/", content, token);
    reply.EnsureSuccessStatusCode();
    return await reply.Content.ReadAsByteArrayAsync(token);
});

var provider = new PdfCertificateSignatureProvider(signer) { Chain = chain };
byte[] pdf = await PdfSigner.SignAsync(File.ReadAllBytes("contract.pdf"), provider,
    new PdfSignatureOptions { Reason = "Approved", Timestamp = tsa }, cancellationToken);
#endregion

#region ltv
pdf = await PdfSigner.AddValidationDataAsync(pdf, new OcspOverHttp(http), chain, cancellationToken);
pdf = await PdfSigner.AddDocumentTimestampAsync(pdf, tsa, cancellationToken: cancellationToken);
File.WriteAllBytes("contract-lta.pdf", pdf);
#endregion

#region source
// Fetches OCSP responses from the addresses each certificate lists, without holding a thread.
sealed class OcspOverHttp(HttpClient http) : IAsyncPdfRevocationSource
{
    public async Task<PdfRevocationValues> GetRevocationValuesAsync(PdfRevocationRequest request, CancellationToken cancellationToken)
    {
        var responses = new List<byte[]>();
        foreach (string url in request.OcspUrls)
        {
            using var content = new ByteArrayContent(request.CreateOcspRequest());
            content.Headers.ContentType = new MediaTypeHeaderValue("application/ocsp-request");
            using HttpResponseMessage reply = await http.PostAsync(url, content, cancellationToken);
            if (reply.IsSuccessStatusCode)
            {
                responses.Add(await reply.Content.ReadAsByteArrayAsync(cancellationToken));
            }
        }
        return new PdfRevocationValues { OcspResponses = responses };
    }
}
#endregion
