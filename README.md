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

## Web service

```bash
docker build -t ocgen-web . && docker run --rm -p 8080:8080 ocgen-web
```

The browser UI at `/`, the REST API under `/api/v1` and an MCP server for agents at `/mcp`; see
[the web service guide](guides/web-service.md).

## Documentation

- [The component definition format](guides/definition-format.md): how to write a definition.
- [Definition reference](guides/reference.md): every package family, pin role and symbol layout
  (generated from the code by `ocgen reference`).
- [JSON Schema](schemas/component-definition.schema.json) of the definition format.
- [Examples](examples/): complete definitions for real parts.
- [Importing pins](guides/importing-pins.md): start a definition from a vendor pin tool's file
  (CubeMX, SysConfig, MCUXpresso, ATDF, …) or another library (KiCad, Eagle, Altium, BXL, IBIS).
- [The web service](guides/web-service.md): REST API, MCP server, container and limits.
