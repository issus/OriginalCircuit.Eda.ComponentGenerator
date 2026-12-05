using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Altium;

if (args.Length >= 2 && args[0] == "inspect")
{
    bool all = args.Contains("--all");
    var options = new AltiumTextDump.Options(IncludeDefaults: all);
    string path = args[1];
    string text = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".pcblib" => AltiumTextDump.Dump((PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(path), options),
        ".schlib" => AltiumTextDump.Dump((SchLibrary)await AltiumLibrary.OpenSchLibAsync(path), options),
        _ => throw new ArgumentException($"Not a PcbLib or SchLib: {path}"),
    };
    Console.Write(text);
    return 0;
}

Console.Error.WriteLine("usage: ocgen inspect <file.PcbLib|file.SchLib> [--all]");
return 1;
