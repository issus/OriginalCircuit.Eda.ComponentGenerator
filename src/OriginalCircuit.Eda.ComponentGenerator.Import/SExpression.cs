using System.Text;

namespace OriginalCircuit.Eda.ComponentGenerator.Import;

/// <summary>A node of an S-expression (KiCad 6+ files): an atom or a list.</summary>
internal sealed class SExpression
{
    private const int MaxDepth = 256;

    private SExpression(string? atom, List<SExpression>? items)
    {
        Atom = atom;
        Items = items ?? [];
    }

    /// <summary>The atom's text, or null for a list.</summary>
    public string? Atom { get; }

    /// <summary>A list's items.</summary>
    public List<SExpression> Items { get; }

    /// <summary>A list's head symbol ("symbol", "pin"), or null.</summary>
    public string? Head => Items.Count > 0 ? Items[0].Atom : null;

    /// <summary>The item at an index's atom, or null.</summary>
    public string? AtomAt(int index) => index < Items.Count ? Items[index].Atom : null;

    /// <summary>The child lists with a head.</summary>
    public IEnumerable<SExpression> Children(string head) => Items.Where(i => i.Head == head);

    /// <summary>The first child list with a head, or null.</summary>
    public SExpression? Child(string head) => Items.FirstOrDefault(i => i.Head == head);

    /// <summary>Parses the first expression in the text.</summary>
    public static SExpression Parse(string text)
    {
        int position = 0;
        SkipSpace(text, ref position);
        return ParseAt(text, ref position, 0);
    }

    private static SExpression ParseAt(string text, ref int position, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new FormatException("The file nests more deeply than any symbol file does.");
        }

        if (position >= text.Length)
        {
            throw new FormatException("The file ends inside an expression.");
        }

        if (text[position] == '(')
        {
            position++;
            var items = new List<SExpression>();
            while (true)
            {
                SkipSpace(text, ref position);
                if (position >= text.Length)
                {
                    throw new FormatException("The file ends inside a list.");
                }

                if (text[position] == ')')
                {
                    position++;
                    return new SExpression(null, items);
                }

                items.Add(ParseAt(text, ref position, depth + 1));
            }
        }

        if (text[position] == '"')
        {
            position++;
            var atom = new StringBuilder();
            while (position < text.Length && text[position] != '"')
            {
                if (text[position] == '\\' && position + 1 < text.Length)
                {
                    position++;
                    atom.Append(text[position] switch { 'n' => '\n', 't' => '\t', char c => c });
                }
                else
                {
                    atom.Append(text[position]);
                }

                position++;
            }

            position++;
            return new SExpression(atom.ToString(), null);
        }

        int start = position;
        while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not '(' and not ')')
        {
            position++;
        }

        return new SExpression(text[start..position], null);
    }

    private static void SkipSpace(string text, ref int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }
    }
}
