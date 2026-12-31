using System.Collections;

namespace PdfSharp.Pdf.AcroForms;

/// <summary>The form of a document. Values set here are drawn at once, so every viewer and printer shows them.</summary>
public sealed class PdfAcroForm : PdfDictionary
{
    internal PdfAcroForm(PdfDocument document, CoreObjects.PdfDictionary core)
        : base(document, core, null, null) => Fields = Tree(document);

    /// <summary>The fields at the top. A name such as "address.city" reaches one inside another.</summary>
    public PdfAcroField.PdfAcroFieldCollection Fields { get; }

    /// <summary>The engine lists the fields that hold a value; the ones around them are found through /Parent.</summary>
    private static PdfAcroField.PdfAcroFieldCollection Tree(PdfDocument document)
    {
        const int MaxDepth = 64;
        var top = new List<PdfAcroField>();
        var groups = new Dictionary<string, PdfAcroField>(StringComparer.Ordinal);
        foreach (Core.PdfField field in document.Core.Form.Fields)
        {
            var around = new Stack<(string Name, CoreObjects.PdfDictionary Dictionary)>();
            CoreObjects.PdfDictionary? parent = document.Core.ResolveDictionary(field.Dictionary["Parent"]);
            for (int depth = 0; parent is not null && depth < MaxDepth; depth++)
            {
                if (Name(parent) is { } name) around.Push((name, parent));
                parent = document.Core.ResolveDictionary(parent["Parent"]);
            }

            List<PdfAcroField> siblings = top;
            string path = "";
            foreach ((string name, CoreObjects.PdfDictionary dictionary) in around)
            {
                path += name + ".";
                if (!groups.TryGetValue(path, out PdfAcroField? group))
                {
                    groups[path] = group = new PdfGenericField(document, dictionary, name);
                    siblings.Add(group);
                }

                siblings = group.Children;
            }

            siblings.Add(PdfAcroField.Create(document, field, Name(field.Dictionary) ?? field.Name));
        }

        return new PdfAcroField.PdfAcroFieldCollection(top);

        string? Name(CoreObjects.PdfDictionary dictionary) => (document.Core.Resolve(dictionary["T"]) as CoreObjects.PdfString)?.ToText();
    }
}

/// <summary>How a field behaves.</summary>
[Flags]
public enum PdfAcroFieldFlags
{
    ReadOnly = 1,
    Required = 1 << 1,
    NoExport = 1 << 2,
    Multiline = 1 << 12,
    Password = 1 << 13,
    NoToggleToOff = 1 << 14,
    Radio = 1 << 15,
    Pushbutton = 1 << 16,
    Combo = 1 << 17,
    Edit = 1 << 18,
    Sort = 1 << 19,
    FileSelect = 1 << 20,
    MultiSelect = 1 << 21,
    DoNotSpellCheckTextField = 1 << 22,
    DoNotSpellCheckChoiceField = 1 << 22,
    DoNotScroll = 1 << 23,
    CombTextField = 1 << 24,
    RichTextTextField = 1 << 25,
    RadiosInUnison = 1 << 25,
    CommitOnSelChangeChoiceField = 1 << 26,
}

/// <summary>A field of a form.</summary>
public abstract class PdfAcroField : PdfDictionary
{
    private protected PdfAcroField(PdfDocument document, Core.PdfField core, string name)
        : base(document, core.Dictionary, null, null) => (Core, Name) = (core, name);

    private protected PdfAcroField(PdfDocument document, CoreObjects.PdfDictionary dictionary, string name)
        : base(document, dictionary, null, null) => Name = name;

    /// <summary>The engine's field; null for one that only holds others.</summary>
    internal Core.PdfField? Core { get; }

    internal List<PdfAcroField> Children { get; } = [];

    internal static PdfAcroField Create(PdfDocument document, Core.PdfField field, string name) => field switch
    {
        Core.PdfTextField f => new PdfTextField(document, f, name),
        Core.PdfCheckBoxField f => new PdfCheckBoxField(document, f, name),
        Core.PdfRadioButtonField f => new PdfRadioButtonField(document, f, name),
        Core.PdfChoiceField { IsComboBox: true } f => new PdfComboBoxField(document, f, name),
        Core.PdfChoiceField f => new PdfListBoxField(document, f, name),
        Core.PdfSignatureField f => new PdfSignatureField(document, f, name),
        _ => new PdfPushButtonField(document, field, name),
    };

    /// <summary>The field's own name, without those of the fields around it.</summary>
    public string Name { get; }

    public PdfAcroFieldFlags Flags => (PdfAcroFieldFlags)Elements.GetInteger("/Ff");

    private protected void SetFlag(PdfAcroFieldFlags flag, bool value) => Elements.SetInteger("/Ff", (int)(value ? Flags | flag : Flags & ~flag));

    public bool ReadOnly
    {
        get => Core?.ReadOnly ?? (Flags & PdfAcroFieldFlags.ReadOnly) != 0;
        set => SetFlag(PdfAcroFieldFlags.ReadOnly, value);
    }

    /// <summary>The fields inside this one.</summary>
    public PdfAcroFieldCollection Fields => new(Children);

    public bool HasKids => Children.Count > 0;

    /// <summary>The field inside this one with that name, such as "city" or "home.city"; null when there is none.</summary>
    public PdfAcroField? this[string name] => Fields[name];

    /// <summary>The names of the fields inside this one that hold a value.</summary>
    public string[] GetDescendantNames() => Fields.DescendantNames;

    /// <summary>The value: a string, or the name of the state of a check box or radio button. Null when there is none.</summary>
    public virtual PdfItem? Value
    {
        get => Core?.Value is { } text ? new PdfString(text) : null;
        set
        {
            if (ReadOnly) throw new InvalidOperationException("The field is read only.");
            SetValue(Values.Text(value));
        }
    }

    /// <summary>Read only is for the person who fills the form: code that sets a field's text or state may change it, as in PDFsharp.</summary>
    private protected void Write(Action change)
    {
        if (!ReadOnly)
        {
            change();
            return;
        }

        PdfItem? own = Elements["/Ff"];
        ReadOnly = false;
        try
        {
            change();
        }
        finally
        {
            Elements["/Ff"] = own;
            ReadOnly = true;
        }
    }

    private protected virtual void SetValue(string text) => throw new InvalidOperationException($"The field {Name} takes no value.");

    /// <summary>Fields next to each other, by position or name.</summary>
    public sealed class PdfAcroFieldCollection : IEnumerable<PdfAcroField>
    {
        private readonly List<PdfAcroField> _fields;

        internal PdfAcroFieldCollection(List<PdfAcroField> fields) => _fields = fields;

        public int Count => _fields.Count;

        public string[] Names => [.. _fields.Select(f => f.Name)];

        /// <summary>The names of the fields that hold a value, those inside others written "address.city".</summary>
        public string[] DescendantNames => [.. _fields.SelectMany(f => f.HasKids ? f.GetDescendantNames().Select(n => f.Name + "." + n) : [f.Name])];

        public PdfAcroField this[int index] => _fields[index];

        /// <summary>The field of that name, such as "city" or "address.city"; null when there is none.</summary>
        public PdfAcroField? this[string name]
        {
            get
            {
                Compat.ThrowIfNull(name, nameof(name));
                foreach (PdfAcroField field in _fields)
                {
                    if (field.Name == name) return field;
                    if (name.Length > field.Name.Length && name[field.Name.Length] == '.' && name.StartsWith(field.Name, StringComparison.Ordinal)
                        && field[name.Substring(field.Name.Length + 1)] is { } inner) return inner;
                }

                return null;
            }
        }

        public IEnumerator<PdfAcroField> GetEnumerator() => ((IEnumerable<PdfAcroField>)_fields).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>A field that only holds others.</summary>
public sealed class PdfGenericField : PdfAcroField
{
    internal PdfGenericField(PdfDocument document, CoreObjects.PdfDictionary dictionary, string name)
        : base(document, dictionary, name)
    {
    }
}

/// <summary>A push button, which has no value.</summary>
public sealed class PdfPushButtonField : PdfAcroField
{
    internal PdfPushButtonField(PdfDocument document, Core.PdfField core, string name)
        : base(document, core, name)
    {
    }
}

/// <summary>A text field.</summary>
public sealed class PdfTextField : PdfAcroField
{
    private readonly Core.PdfTextField _core;

    internal PdfTextField(PdfDocument document, Core.PdfTextField core, string name)
        : base(document, core, name) => _core = core;

    public string Text
    {
        get => _core.Text ?? "";
        set => Write(() => _core.Text = value);
    }

    /// <summary>The most characters it takes, 0 for no limit.</summary>
    public int MaxLength
    {
        get => _core.MaxLength ?? 0;
        set
        {
            if (value > 0) Elements.SetInteger("/MaxLen", value);
            else Elements.Remove("/MaxLen");
        }
    }

    public bool MultiLine
    {
        get => _core.Multiline;
        set => SetFlag(PdfAcroFieldFlags.Multiline, value);
    }

    public bool Password
    {
        get => _core.Password;
        set => SetFlag(PdfAcroFieldFlags.Password, value);
    }

    private protected override void SetValue(string text) => Text = text;
}

/// <summary>A check box.</summary>
public sealed class PdfCheckBoxField : PdfAcroField
{
    private readonly Core.PdfCheckBoxField _core;

    internal PdfCheckBoxField(PdfDocument document, Core.PdfCheckBoxField core, string name)
        : base(document, core, name) => _core = core;

    public bool Checked
    {
        get => _core.Checked;
        set => Write(() => _core.Checked = value);
    }

    /// <summary>The name of the checked state, with its slash.</summary>
    public string CheckedName => "/" + _core.OnValue;

    public string UncheckedName => "/Off";

    public override PdfItem? Value
    {
        get => new PdfName(Checked ? CheckedName : UncheckedName);
        set => base.Value = value;
    }

    private protected override void SetValue(string text) => Checked = PdfName.RemoveSlash(text) == _core.OnValue;
}

/// <summary>A group of radio buttons.</summary>
public sealed class PdfRadioButtonField : PdfAcroField
{
    private readonly Core.PdfRadioButtonField _core;

    internal PdfRadioButtonField(PdfDocument document, Core.PdfRadioButtonField core, string name)
        : base(document, core, name) => _core = core;

    /// <summary>The button that is on, from 0; -1 for none.</summary>
    public int SelectedIndex
    {
        get => _core.Selected is { } selected ? _core.Options.ToList().IndexOf(selected) : -1;
        set => Write(() => _core.Selected = value < 0 ? null : _core.Options[value]);
    }

    public override PdfItem? Value
    {
        get => _core.Selected is { } selected ? new PdfName("/" + selected) : null;
        set => base.Value = value;
    }

    private protected override void SetValue(string text) => _core.Selected = PdfName.RemoveSlash(text) is { Length: > 0 } name && name != "Off" ? name : null;
}

/// <summary>A list to choose from.</summary>
public abstract class PdfChoiceField : PdfAcroField
{
    private readonly Core.PdfChoiceField _core;

    private protected PdfChoiceField(PdfDocument document, Core.PdfChoiceField core, string name)
        : base(document, core, name) => _core = core;

    /// <summary>The choice, from 0; -1 when there is none or it is not in the list.</summary>
    public int SelectedIndex
    {
        get => _core.Value is { } value ? _core.Options.ToList().FindIndex(o => o.Value == value) : -1;
        set => Write(() =>
        {
            if (value < 0) _core.Select([]);
            else _core.Select(_core.Options[value].Value);
        });
    }

    private protected override void SetValue(string text) => _core.Select(text);
}

/// <summary>A drop-down list.</summary>
public sealed class PdfComboBoxField : PdfChoiceField
{
    internal PdfComboBoxField(PdfDocument document, Core.PdfChoiceField core, string name)
        : base(document, core, name)
    {
    }
}

/// <summary>A list box.</summary>
public sealed class PdfListBoxField : PdfChoiceField
{
    internal PdfListBoxField(PdfDocument document, Core.PdfChoiceField core, string name)
        : base(document, core, name)
    {
    }
}

/// <summary>A signature. Sign with PdfNetStack: see <see cref="PdfDocument.ToPdfNetStack"/>.</summary>
public sealed class PdfSignatureField : PdfAcroField
{
    internal PdfSignatureField(PdfDocument document, Core.PdfSignatureField core, string name)
        : base(document, core, name)
    {
    }
}
