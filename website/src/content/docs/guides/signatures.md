---
title: Digitally sign PDF files in C# and .NET
description: Sign PDFs in .NET with PAdES B-B to B-LTA signatures, timestamps and long term validation data, and validate them against your trust anchors. MIT.
since: '1.1'
sidebar:
  label: Signatures
faq:
  - q: Which signature levels does PdfNetStack write?
    a: PAdES baseline B-B, B-T with an RFC 3161 signature timestamp, B-LT with certificates, OCSP responses and CRLs in the document security store, and B-LTA with a document timestamp. Each step is an incremental update.
  - q: Does signing need another package?
    a: No. The CMS structure is encoded by the library itself, on top of the .NET cryptography classes.
  - q: Does PdfSigner.Verify check that the certificate is trusted?
    a: With PdfValidationOptions it builds the chain to the trust anchors you supply and checks validity, key usage and revocation. Without options it checks the byte range, the digest and the signature, and returns the certificate for your own decision.
  - q: Does the library call a time stamping authority or an OCSP responder itself?
    a: No. The library makes no network calls. It builds the requests and checks the replies; your application sends the bytes, so it decides which services to use and how.
  - q: Can I sign a PDF with a key in Azure Key Vault, AWS KMS or an HSM?
    a: Yes, from version 1.4. Implement IPdfSignatureProvider, which signs a hash with your key service, and call PdfSigner.SignAsync. The library never sees the key.
  - q: How do I sign a PDF when the signature arrives later, from a remote signing service?
    a: From version 1.4, PdfSigner.PrepareSignatureAsync writes the file with an empty signature and returns the hash to sign. Keep its exported state, then call CompleteSignatureAsync with the signature when it arrives.
---

Sign a PDF with a certificate, add a visible signature box, timestamp it, add the data that keeps
it verifiable for years, and validate every signature a file carries.

## Short answer

Call `PdfSigner.Sign` with the PDF bytes and an `X509Certificate2` that has a private key. It
appends a PAdES B-B signature in an incremental update and returns the signed file.
`PdfSigner.Verify` lists every signature with what held and what did not.

```csharp sample="signatures-sign.cs" region="sign"
```

The certificate can come from a .pfx file, the Windows certificate store, or a smart card through
its provider: anything `X509Certificate2` can reach with a private key. The sample creates a
throwaway self-signed certificate so it runs anywhere.

| Level | What it adds | How |
|---|---|---|
| B-B | The signature, with the signing certificate | `PdfSigner.Sign` |
| B-T | A trusted time: an RFC 3161 timestamp on the signature | `PdfSignatureOptions.Timestamp` |
| B-LT | Certificates, OCSP responses and CRLs in the document security store | `PdfSigner.AddValidationData` |
| B-LTA | A document timestamp over the whole file, including that data | `PdfSigner.AddDocumentTimestamp` |

![A contract page with a visible signature box in the top right corner](/previews/signatures-visible.webp)

## What a signature contains

- A CAdES detached CMS signature (`ETSI.CAdES.detached`) with the ESS signing certificate v2
  attribute, as PAdES baseline B-B requires.
- A digest of SHA-256 (the default), SHA-384 or SHA-512, and an RSA or ECDSA key. From 1.4, RSA
  with PSS padding too, through a signature provider.
- The signing time, reason, location and contact information you pass, in the signature
  dictionary.
- Intermediate certificates from `Chain`, so validators can build the path to a trusted root.

The CMS structure is encoded by the library. No package beyond .NET is needed, and OpenSSL
verifies the result.

## Options

| `PdfSignatureOptions` | Default | Notes |
|---|---|---|
| `Reason`, `Location`, `ContactInfo` | null | Written to the signature dictionary |
| `FieldName` | null | The signature field's name; null picks Signature1, Signature2 and so on |
| `Digest` | `Sha256` | `Sha384` and `Sha512` are also available |
| `Chain` | empty | Intermediate certificates to embed |
| `Appearance` | null | A visible box; null signs invisibly |
| `SigningTime` | now | The time recorded in the signature dictionary, not a trusted timestamp |
| `Timestamp` | null | A `PdfTimestampClient`: adds an RFC 3161 signature timestamp (PAdES B-T) |

## A visible signature

`PdfSignatureAppearance` places a box on a page. `PageIndex` is zero based, and `X`, `Y`,
`Width` and `Height` are in points from the top left of the page, as for
[drawing](/guides/drawing/). By default the box shows "Digitally signed by", the signer's name, the
date and the reason. `Text` replaces that text and `Font` changes the font (Helvetica by default;
use an embedded font in a [PDF/A](/guides/pdf-a/) document).

## Verify signatures

```csharp sample="signatures-sign.cs" region="verify"
```

For each signature field with a value, `Verify` checks that the byte range excludes exactly the
signature's own contents, that the signed bytes still hash to the signed digest, and that the
signature verifies with the certificate's public key.

| `PdfSignatureInfo` | Meaning |
|---|---|
| `IsIntact` | The revision it signed is intact and the signature is cryptographically valid |
| `DigestMatches`, `SignatureValid` | The two checks behind `IsIntact` |
| `CoversWholeDocument` | Nothing was appended after this signature |
| `Problem` | Why verification failed, or null |
| `SignerName`, `Certificate` | The signer's common name and certificate |
| `Validation` | With `PdfValidationOptions`: the chain, validity, key usage and revocation checks, see below |
| `Timestamp` | The signature timestamp, or null |
| `IsDocumentTimestamp` | This entry is a document timestamp rather than a signature |
| `FieldName`, `SubFilter`, `Reason`, `Location`, `SigningTime` | What the signature dictionary says |

Change one signed byte and the signature no longer holds:

```csharp sample="signatures-sign.cs" region="tamper"
```

## Timestamps and long term validation

A plain signature says who signed, but not when in a way others can rely on, and it stops being
checkable once the signer's certificate expires or the revocation services go away. The PAdES
levels above B-B address both.

The library makes no network calls. `PdfTimestampClient` builds each RFC 3161 request (the hash,
a random nonce, an optional policy) and checks the reply: its status, the hash, the nonce, the
token's signature, and a certificate marked for time stamping. Your code sends the request,
usually as an HTTP POST, and returns the reply.

```csharp sample="signatures-ltv.cs" region="timestamp"
```

`PdfSigner.AddValidationData` writes the document security store (DSS): the certificate chains
of every signature and timestamp, the OCSP responses and CRLs your `IPdfRevocationSource`
returns, and a VRI entry per signature, in an incremental update. `AddDocumentTimestamp` then
adds a /DocTimeStamp over the whole file.

```csharp sample="signatures-ltv.cs" region="ltv"
```

The revocation source gets one `PdfRevocationRequest` per certificate, with its issuer, the OCSP
and CRL addresses the certificate lists, and a ready OCSP request. Return what you have, or
`PdfRevocationValues.None`.

```csharp sample="signatures-ltv.cs" region="source"
```

Only revocation data that matches the certificate and is signed by its issuer, or by a responder
the issuer delegated, is kept. Delta and partitioned CRLs are not used.

`PdfTimestampClient` options: `Digest` (SHA-256 by default), `PolicyOid` (null for the
authority's default), and `ReservedSize`, the bytes reserved in the PDF for a token (12288 by
default, enough for a token that carries the authority's chain; signing fails after the request
when a token is larger).

This sample needs a time stamping authority and revocation services, so CI compiles it without
running it. CI runs the library's own tests of every level against a local test authority.

## Validate against your trust anchors

`PdfSigner.Verify(pdf, options)` goes further than the integrity checks: it builds each
certificate chain up to the trust anchors you supply and checks every certificate in it.

```csharp sample="signatures-validate.cs" region="validate"
```

For each certificate, `PdfCertificateCheck` reports the validity period, the key usage (signer,
CA with its path length, time stamp authority) and revocation, each as `Passed`, `Failed`,
`Indeterminate` or `NotChecked`, with the reason. `PdfCertificateValidation.Status` sums them up,
`Chain` tells whether the chain reaches a trust anchor, and `Problems` lists what went wrong.
Certificates are checked at the time of a valid timestamp when its authority validates,
otherwise now, or at `ValidationTime` when you set it. `TimeSource` says which.

Revocation comes from the document security store and from `RevocationSource`, with OCSP
freshness checks and delegated responders. Without revocation data the result is
indeterminate, not passed:

```csharp sample="signatures-validate.cs" region="revocation"
```

| `PdfValidationOptions` | Default | Notes |
|---|---|---|
| `TrustAnchors` | empty | The roots you trust. With none, chains are built but not judged |
| `Certificates` | empty | Extra certificates, such as intermediate CAs, for building chains |
| `CheckRevocation` | true | Check every certificate below the trust anchor |
| `UseDocumentSecurityStore` | true | Use the certificates, OCSP responses and CRLs the file carries |
| `RevocationSource` | null | Revocation data beyond the document security store |
| `ValidationTime` | null | The time to check at; null for a valid timestamp's time, else now |

`PdfSignatureInfo.Timestamp` describes a signature's timestamp (its time, authority, whether its
imprint matches, and its own validation), and document timestamps appear in the list with
`IsDocumentTimestamp` set.

## Several signatures

Each signature is appended in its own incremental update that matches the file's cross-reference
style, so earlier signatures stay valid. After a second signature, the first one reports
`IsIntact` true and `CoversWholeDocument` false: it is valid for the revision it signed, and
something was added after it.

A file is unchanged since a signature only when that signature reports both `IsIntact` and
`CoversWholeDocument`. When something was appended, PdfNetStack does not yet check it against the
signature's DocMDP or FieldMDP permissions, so decide in your own code which later changes you accept:
a later signature or a document timestamp, for example.

```csharp sample="signatures-sign.cs" region="countersign"
```

To prepare an empty signature field for someone else to sign, see
[Forms](/guides/forms/). `PdfSigner.Sign` adds a new field of its own each time.

## Keys in a vault, an HSM or a signing service

:::note[Available since 1.4]
:::

When the private key cannot be in the process, implement `IPdfSignatureProvider` and call
`PdfSigner.SignAsync`. The library builds the CAdES signed attributes, hashes them, and asks the
provider for the raw signature of that hash. It never sees the key.

```csharp sample="signatures-external.cs" region="provider"
```

```csharp sample="signatures-external.cs" region="sign"
```

| `IPdfSignatureProvider` | Meaning |
|---|---|
| `Certificate` | The signer's certificate, without its private key; its public key must match the key that signs |
| `Chain` | Intermediate certificates to embed; `PdfSignatureOptions.Chain` adds to them |
| `SignatureAlgorithm` | `RsaPkcs1`, `RsaPss` or `Ecdsa`; it must suit the certificate's key |
| `SignDigestAsync` | Signs the hash made with the given `PdfDigestAlgorithm` and returns the raw signature |

`SignDigestAsync` gets a hash, not data: the operation Key Vault calls Sign, AWS KMS calls Sign
with `MessageType` DIGEST, and .NET calls `SignHash`. RSA signatures are returned as they are.
ECDSA signatures can be r followed by s (what .NET, Key Vault and PKCS #11 return) or DER (what
AWS KMS returns); the library writes DER.

Every signature is verified with the certificate's public key before it is written. A provider
that signs with another key, another scheme or another hash makes the call throw
`CryptographicException` instead of producing a file that does not verify.

`PdfCertificateSignatureProvider` signs with the private key of an `X509Certificate2`, as
`PdfSigner.Sign` does. Its second constructor picks the scheme, which is how a certificate signs
with RSA-PSS. `SignAsync` also reads from a stream and writes to another:

```csharp sample="signatures-external.cs" region="certificate"
```

The [samples/signing](https://github.com/JADEV-CORP/pdf.netstack/tree/main/samples/signing)
folder of the repository has a provider for an Azure Key Vault key and one for an AWS KMS key.

## Sign in two steps

:::note[Available since 1.4]
:::

Some signatures arrive after the request has ended: a remote qualified signature the signer
approves on a phone (ETSI TS 119 432, the Cloud Signature Consortium API), or a signing service
behind a queue. `PdfSigner.PrepareSignatureAsync` writes the file with the signature field and an
empty, sized signature, and returns a `PdfDeferredSignature`: the hash to have signed and what the
second step needs.

```csharp sample="signatures-external.cs" region="prepare"
```

`Export` turns the state into a few kilobytes to keep in a database row or a cache entry. It
holds public data only: the certificates, the hash algorithm and scheme, the prepared file's
digest and where its signature goes. No key, and not the document. Nothing stays in memory
between the steps.

When the signature arrives, `PdfDeferredSignature.Import` reads the state back, in another process
if need be, and `PdfSigner.CompleteSignatureAsync` writes the signed file:

```csharp sample="signatures-external.cs" region="complete"
```

`CompleteSignatureAsync` checks the prepared file and the signature against the state before it
writes anything:

| Problem | Exception |
|---|---|
| The prepared file is not the one the state describes | `ArgumentException` |
| The signature does not verify with the certificate | `CryptographicException` |
| The signature and timestamp do not fit the space reserved, or the file changed while it was copied | `InvalidOperationException` |
| The exported state is damaged or from another version | `FormatException`, from `Import` |

`Digest` is the hash to send to a sign operation for a hash, such as the CSC API's
`signatures/signHash`. `DataToSign` is the encoded signed attributes it is the hash of, for a
signer that hashes what it signs. The signing time recorded is the time of the first step. To
timestamp the signature (PAdES B-T), pass a `PdfTimestampClient` to `CompleteSignatureAsync`;
the `Timestamp` option of the first step only sizes the space reserved for the token.

The repository's
[RemoteSigningFlow.cs](https://github.com/JADEV-CORP/pdf.netstack/blob/main/samples/signing/RemoteSigningFlow.cs)
shows the two steps around a document store and a signing service.

## Asynchronous timestamps and validation data

:::note[Available since 1.4]
:::

`PdfTimestampClient` also takes a delegate that returns a task and gets a cancellation token, so a
request to the time stamping authority holds no thread and stops when the call is cancelled.
Only the asynchronous methods accept such a client: `Sign`, `AddDocumentTimestamp` and the other
synchronous methods refuse it with `InvalidOperationException` rather than block a thread on the
network.

```csharp sample="signatures-async.cs" region="timestamp"
```

`AddValidationDataAsync` and `AddDocumentTimestampAsync` are the asynchronous forms of the B-LT and
B-LTA steps, each for a byte array or from stream to stream. `AddValidationDataAsync` asks an
`IAsyncPdfRevocationSource` for the OCSP responses and CRLs of each certificate.
`PdfRevocationValues` implements both source interfaces, so `PdfRevocationValues.None` embeds
certificates only.

```csharp sample="signatures-async.cs" region="ltv"
```

```csharp sample="signatures-async.cs" region="source"
```

This sample needs a time stamping authority and an OCSP responder, so CI compiles it without
running it.

## Signed documents elsewhere in PdfNetStack

- Editing a signed document with `PdfDocument` and saving it in full invalidates its signatures.
  `SaveIncremental` appends the changes after the signed bytes instead, so they stay intact, see
  [Large files](/guides/large-files/).
- The [optimizer](/guides/compress-pdf/) never rewrites a signed file: it returns the input
  unchanged.
- Sign last: create, fill, convert or archive the document first, then sign the saved bytes.

## Limits

- Validation covers chains, validity, key usage and revocation. Full ETSI EN 319 102-1 validation
  (certificate policies, name constraints, qualified status) is on the [roadmap](/roadmap/).
- Delta and partitioned CRLs are not used.
- The library makes no network calls: timestamps and revocation data come through your code.
- `SigningTime` is the time the signer's software recorded. Only a timestamp gives a trusted time.
- Encrypted documents cannot be signed: `Sign`, `SignAsync` and `PrepareSignatureAsync` throw
  `NotSupportedException`.

## Related

- [PDF/A](/guides/pdf-a/): archive first, then sign
- [Forms](/guides/forms/): signature fields
- [Encryption](/guides/encryption/)
- API: [PdfSigner](/api/pdfnetstack-signing/pdfsigner/), [PdfSignatureOptions](/api/pdfnetstack-signing/pdfsignatureoptions/), [PdfTimestampClient](/api/pdfnetstack-signing/pdftimestampclient/), [IPdfRevocationSource](/api/pdfnetstack-signing/ipdfrevocationsource/), [PdfValidationOptions](/api/pdfnetstack-signing/pdfvalidationoptions/), [PdfCertificateValidation](/api/pdfnetstack-signing/pdfcertificatevalidation/), [PdfSignatureInfo](/api/pdfnetstack-signing/pdfsignatureinfo/), [IPdfSignatureProvider](/api/pdfnetstack-signing/ipdfsignatureprovider/), [PdfDeferredSignature](/api/pdfnetstack-signing/pdfdeferredsignature/), [IAsyncPdfRevocationSource](/api/pdfnetstack-signing/iasyncpdfrevocationsource/)
