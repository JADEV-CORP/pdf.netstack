using CorePermissions = PdfNetStack.PdfPermissions;

namespace PdfSharp.Pdf.Security;

/// <summary>Passwords, and what a reader may do who only knows the user password.</summary>
public sealed class PdfSecuritySettings
{
    private readonly PdfDocument _document;
    private CorePermissions _permissions;
    private string _user = "", _owner = "";
    private bool _changed;
    private bool _wasEncrypted;

    internal PdfSecuritySettings(PdfDocument document)
    {
        _document = document;
        _permissions = document.Core.Security.Permissions;
    }

    /// <summary>The password needed to open the document. Reading it back is not possible.</summary>
    public string UserPassword
    {
        set => Change(ref _user, value ?? "");
    }

    /// <summary>The password that gives every right.</summary>
    public string OwnerPassword
    {
        set => Change(ref _owner, value ?? "");
    }

    /// <summary>True when the document was opened with its owner password, or has none.</summary>
    public bool HasOwnerPermissions => _document.Core.Security.HasOwnerAccess;

    /// <summary>True when the document was encrypted when it was opened, or will be on save.</summary>
    public bool IsEncrypted => _wasEncrypted || _document.Core.Security.WillEncrypt || _user.Length + _owner.Length > 0;

    public bool PermitPrint
    {
        get => Has(CorePermissions.Print);
        set => Set(CorePermissions.Print, value);
    }

    public bool PermitModifyDocument
    {
        get => Has(CorePermissions.Modify);
        set => Set(CorePermissions.Modify, value);
    }

    public bool PermitExtractContent
    {
        get => Has(CorePermissions.CopyContent);
        set => Set(CorePermissions.CopyContent, value);
    }

    public bool PermitAnnotations
    {
        get => Has(CorePermissions.Annotate);
        set => Set(CorePermissions.Annotate, value);
    }

    public bool PermitFormsFill
    {
        get => Has(CorePermissions.FillForms);
        set => Set(CorePermissions.FillForms, value);
    }

    public bool PermitAssembleDocument
    {
        get => Has(CorePermissions.Assemble);
        set => Set(CorePermissions.Assemble, value);
    }

    public bool PermitFullQualityPrint
    {
        get => Has(CorePermissions.PrintHighQuality);
        set => Set(CorePermissions.PrintHighQuality, value);
    }

    internal Core.PdfEncryption Algorithm { get; set; } = Core.PdfEncryption.Aes128;

    private bool Has(CorePermissions permission) => (_permissions & permission) != 0;

    private void Set(CorePermissions permission, bool allowed) =>
        Change(ref _permissions, allowed ? _permissions | permission : _permissions & ~permission);

    private void Change<T>(ref T field, T value)
    {
        field = value;
        _changed = true;
    }

    internal void Remove()
    {
        (_user, _owner, _changed, _wasEncrypted) = ("", "", false, false);
        _document.Core.Security.RemoveEncryption();
    }

    /// <summary>As in PDFsharp, a document opened to be changed is saved without a password unless one is set again.</summary>
    internal void ForgetPasswords()
    {
        if (!_document.Core.Security.WillEncrypt) return;
        _wasEncrypted = true;
        _document.Core.Security.RemoveEncryption();
    }

    /// <summary>Hands the settings to the engine, before saving. Permissions alone, without a password, protect nothing.</summary>
    internal void Apply()
    {
        if (!_changed || _user.Length + _owner.Length == 0) return;
        _document.Core.Security.Encrypt(_user, _owner.Length > 0 ? _owner : _user, _permissions, Algorithm);
    }
}

/// <summary>The kinds of encryption PDFsharp names.</summary>
public enum PdfDefaultEncryption
{
    None = 0,
    Default = 1,
    V1 = 2,
    V2With40Bits = 3,
    V2With128Bits = 4,
    V4UsingRC4 = 5,
    V4UsingAES = 6,
    V5 = 7,
}

/// <summary>
/// Chooses the encryption. Files are written with AES only, 128 or 256 bits: a request for RC4,
/// which has been broken for years, gives AES with 128 bits.
/// </summary>
public sealed class PdfStandardSecurityHandler
{
    private readonly PdfDocument _document;

    internal PdfStandardSecurityHandler(PdfDocument document) => _document = document;

    /// <inheritdoc cref="PdfSecuritySettings.UserPassword"/>
    public string UserPassword
    {
        set => _document.SecuritySettings.UserPassword = value;
    }

    /// <inheritdoc cref="PdfSecuritySettings.OwnerPassword"/>
    public string OwnerPassword
    {
        set => _document.SecuritySettings.OwnerPassword = value;
    }

    /// <inheritdoc cref="PdfDefaultEncryption"/>
    public enum DefaultEncryption
    {
        None = 0,
        Default = 1,
        V1 = 2,
        V2With40Bits = 3,
        V2With128Bits = 4,
        V4UsingRC4 = 5,
        V4UsingAES = 6,
        V5 = 7,
    }

    public void SetEncryption(DefaultEncryption encryption) => SetEncryption((PdfDefaultEncryption)encryption);

    public void SetEncryption(PdfDefaultEncryption encryption)
    {
        if (encryption == PdfDefaultEncryption.None) SetEncryptionToNoneAndResetPasswords();
        else Set(encryption == PdfDefaultEncryption.V5 ? Core.PdfEncryption.Aes256 : Core.PdfEncryption.Aes128);
    }

    public void SetEncryptionToNoneAndResetPasswords() => _document.SecuritySettings.Remove();

    public void SetEncryptionToV1() => Set(Core.PdfEncryption.Aes128);

    public void SetEncryptionToV2(int keyLength = 40) => Set(Core.PdfEncryption.Aes128);

    public void SetEncryptionToV2With128Bits() => Set(Core.PdfEncryption.Aes128);

    public void SetEncryptionToV4UsingRC4(bool encryptMetadata = true) => Set(Core.PdfEncryption.Aes128);

    /// <summary>AES with a 128-bit key. The metadata is always encrypted.</summary>
    public void SetEncryptionToV4UsingAES(bool encryptMetadata = true) => Set(Core.PdfEncryption.Aes128);

    /// <summary>AES with a 256-bit key. The metadata is always encrypted.</summary>
    public void SetEncryptionToV5(bool encryptMetadata = true) => Set(Core.PdfEncryption.Aes256);

    private void Set(Core.PdfEncryption algorithm) => _document.SecuritySettings.Algorithm = algorithm;
}
