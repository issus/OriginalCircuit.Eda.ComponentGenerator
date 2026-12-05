using System.Text;
using System.Xml;
using System.Xml.Linq;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Import;

/// <summary>What an importer reads with: companion files and the issue list.</summary>
public sealed class ImportContext
{
    private readonly IReadOnlyList<ImportFile> _companions;

    /// <summary>Creates a context.</summary>
    public ImportContext(IReadOnlyList<ImportFile>? companions, IssueList issues)
    {
        _companions = companions ?? [];
        Issues = issues;
    }

    /// <summary>Problems and notes.</summary>
    public IssueList Issues { get; }

    /// <summary>A companion file by name (case-insensitive), or null.</summary>
    public ImportFile? Companion(string name) =>
        _companions.FirstOrDefault(f => string.Equals(Path.GetFileName(f.Name), name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Reads one kind of pin-data file. Importers detect their files from content where they can
/// (vendor XML namespaces, header lines) and fall back to the extension.
/// </summary>
public abstract class PinImporter
{
    /// <summary>The most characters an XML or text source may hold once decoded.</summary>
    protected const long MaxCharacters = 64L * 1024 * 1024;

    /// <summary>The importer's id ("cubemx").</summary>
    public abstract string Id { get; }

    /// <summary>What it reads, for people.</summary>
    public abstract string Name { get; }

    /// <summary>Which files to give it, and where vendors keep them.</summary>
    public abstract string Files { get; }

    /// <summary>Files this importer reads from beside the main one, when they are there (by name).</summary>
    public virtual IReadOnlyList<string> Companions => [];

    /// <summary>Whether the file looks like one this importer reads.</summary>
    public abstract bool CanRead(ImportFile file);

    /// <summary>Reads the parts in the file; problems go to the context's issues.</summary>
    public abstract IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context);

    /// <summary>The file as text: UTF-8 (or UTF-16 with a byte order mark), any BOM removed.</summary>
    protected static string Text(ImportFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        ReadOnlySpan<byte> b = file.Content;
        if (b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return Encoding.Unicode.GetString(b[2..]);
        }

        if (b.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return Encoding.BigEndianUnicode.GetString(b[2..]);
        }

        return Encoding.UTF8.GetString(b.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? b[3..] : b);
    }

    /// <summary>The first <paramref name="characters"/> characters of the file, for detection.</summary>
    protected static string Head(ImportFile file, int characters = 4096)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Encoding.UTF8.GetString(file.Content.AsSpan(0, Math.Min(file.Content.Length, characters * 2)));
    }

    /// <summary>
    /// Parses XML safely: no DTDs or external entities, a size limit, and the encoding the text
    /// already has (some vendor files declare encodings they do not use).
    /// </summary>
    protected static XDocument Xml(ImportFile file)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxCharacters,
            IgnoreComments = true,
        };
        using var text = new StringReader(Text(file));
        using var reader = XmlReader.Create(text, settings);
        return XDocument.Load(reader);
    }

    /// <summary>An attribute's value, or null.</summary>
    protected static string? Attr(XElement? element, string name) => element?.Attribute(name)?.Value;

    /// <summary>Descendant elements by local name (vendor files differ in how they qualify names).</summary>
    protected static IEnumerable<XElement> All(XContainer container, string localName) =>
        container.Descendants().Where(e => e.Name.LocalName == localName);

    /// <summary>Child elements by local name.</summary>
    protected static IEnumerable<XElement> Kids(XElement? element, string localName) =>
        element?.Elements().Where(e => e.Name.LocalName == localName) ?? [];

    /// <summary>The first child element by local name, or null.</summary>
    protected static XElement? Kid(XElement? element, string localName) => Kids(element, localName).FirstOrDefault();

    /// <inheritdoc/>
    public override string ToString() => Name;
}
