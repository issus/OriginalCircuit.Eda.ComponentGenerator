# OriginalCircuit.Eda.ComponentGenerator

Generates electronic component library parts from a JSON component definition: an Altium
**SchLib** (schematic symbol), an Altium **PcbLib** (the manufacturer's land pattern plus
IPC-7351 least / nominal / most material condition footprints, each with an embedded STEP 3D
body), or both, in one call. Outputs are independently optional.

The same generator is available as a command-line tool and as a web service (REST API, MCP
server for LLM agents, and a browser UI).

Pure .NET 10; runs on Windows, Linux and macOS. MIT licensed.

## Building

```bash
git clone --recurse-submodules <repo>
dotnet build OriginalCircuit.Eda.ComponentGenerator.slnx
dotnet test OriginalCircuit.Eda.ComponentGenerator.slnx
```

AltiumSharp and OriginalCircuit.Mech.STEP are vendored as git submodules under `shared/`.
