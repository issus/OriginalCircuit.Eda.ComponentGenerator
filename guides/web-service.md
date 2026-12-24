# The web service

The web service runs the same generator as the command line, for people and for LLM agents.
The same definition gives the same files from either.

- **REST API** under `/api/v1`, for scripts and tools.
- **MCP server** at `/mcp` (Streamable HTTP, stateless), for agents.
- **Browser UI** at `/`, for people.

## Running it

```bash
dotnet run --project src/OriginalCircuit.Eda.ComponentGenerator.Web   # http://localhost:5180
```

As a container:

```bash
git submodule update --init --recursive
docker build -t ocgen-web .
docker run --rm -p 8080:8080 ocgen-web
```

The image listens on port 8080 as a non-root user. `GET /health` answers `"ok"`.


## Browser UI

Open the service's root (`http://localhost:8080/` in the container) for the editor. You can:

- start from an example (`/?example=ti-tlv9002-opamp.json` opens one directly) or from a definition file;
- fill in the part, the package and the symbol;
- paste the pin table from the datasheet and set each pin's role;
- import the pins from a vendor pin tool's file or another library (see
  [Importing pins](importing-pins.md)).

The issues and pictures of the symbol, the footprints and (optionally) the 3D model update as you
edit. **Download the files** returns the zip from the REST API. **Save the JSON** keeps the
definition for later.

For the chip, SOIC/SOP/SOT-23 and QFP/QFN families the form shows a sketch of what each
dimension letter measures. For other families, read each dimension's description, since the same
letter means different things in different families.

The form edits the definition JSON, which stays the source of truth. Fields the form does not
show, such as land patterns and pin placements, are kept, and you can edit them in the
**Definition JSON** panel.

## REST API

| Request | Returns |
|---|---|
| `GET /api/v1` | The service version and its endpoints. |
| `GET /api/v1/families` | The package families, with their dimensions and parameters. |
| `GET /api/v1/families/{id}` | One family. |
| `GET /api/v1/roles` | The pin roles, with where each is placed. |
| `GET /api/v1/layouts` | The symbol layouts. |
| `GET /api/v1/examples`, `GET /api/v1/examples/{name}` | The example definitions. |
| `GET /api/v1/schema` | The JSON Schema of the definition format. |
| `GET /api/v1/reference`, `GET /api/v1/guide` | The reference and the format guide (Markdown). |
| `POST /api/v1/validate` | `{ valid, issues }`: every problem generation would report. |
| `POST /api/v1/generate` | A zip of the files (`?format=json` for JSON with base64 files, `&previews=true` to add pictures). |
| `POST /api/v1/preview` | `{ success, issues, manifest, previews }`: an SVG of each symbol part and footprint, and a PNG of the 3D model (`?model=false` to skip the model). A footprint with pads or paste on the bottom of the board has a second picture, of that side, marked `"side": "bottom"`. |
| `GET /api/v1/importers` | The pin file formats import reads. |
| `POST /api/v1/import` | `{ importer, success, issues, parts }`: a symbol-only definition for each part in a pin file (multipart `file`, optional `companion` parts; see [Importing pins](importing-pins.md)). |

You can send a definition in either of two forms:

- as the request body, with `Content-Type: application/json`;
- as a `multipart/form-data` form with a `definition` part. Add a `footprintLibrary` part (a
  PcbLib) to check a symbol-only definition's pins against the pads of the footprint it names.
  Add a `bodyModel` part (a STEP file) when the definition names one in `package.body.model`.

```bash
curl -X POST -H "Content-Type: application/json" --data-binary @part.json \
     -o part.zip http://localhost:8080/api/v1/generate

curl -X POST -F "definition=@symbol.json" -F "footprintLibrary=@footprints.PcbLib" \
     http://localhost:8080/api/v1/validate
```

A definition with errors gets `422` and the issues. Each issue gives the JSON path it concerns:

```json
{ "valid": false, "issues": [ { "severity": "error", "path": "pins[0].role", "message": "..." } ] }
```

The service answers other problems with these status codes:

| Status | Cause |
|---|---|
| `400` | A malformed request (wrong content type, a part too large, an unknown form part). |
| `429` | Too many requests from one client, or too many generations waiting. |
| `503` | A generation that ran out of time. |

## MCP server

Point an MCP client at `http://<host>:8080/mcp`. The tools:

| Tool | Does |
|---|---|
| `get_definition_guide` | Returns the format guide and the reference, and optionally the JSON Schema. Read this first. |
| `list_families`, `describe_family` | The package families. A family's description includes a complete example definition. |
| `get_example` | Returns the example definitions. |
| `validate_component` | Checks a definition and returns every issue with its path. |
| `preview_component` | Draws each symbol part and footprint (as SVG text) and the 3D model (as a PNG image). |
| `generate_component` | Returns the files as embedded resources: SchLib, PcbLib, STEP, the manifest and the report. |
| `import_pins` | Reads a vendor pin file or library (CubeMX, SysConfig, ATDF, KiCad, SchLib, BXL, IBIS, CSV, …) into symbol-only definitions to finish. |

An agent's usual sequence:

1. Read the guide.
2. Write the definition from the datasheet. When there is a vendor pin file, start from `import_pins`. Take the pin roles from the pin-description table, and the package dimensions, with their tolerances, from the package drawing.
3. Validate the definition and fix what is reported.
4. Preview it, then generate.

## Limits

The service accepts untrusted input. It never touches the file system for a request, and every
request is bounded. You can change these settings in `appsettings.json` or with environment
variables (`Limits__MaxDefinitionBytes=…`):

| Setting | Default | Meaning |
|---|---|---|
| `Limits:MaxDefinitionBytes` | 1 MiB | The largest definition. |
| `Limits:MaxFootprintLibraryBytes` | 16 MiB | The largest uploaded footprint library. |
| `Limits:MaxBodyModelBytes` | 16 MiB | The largest uploaded 3D body model (STEP). |
| `Limits:MaxImportBytes` | 32 MiB | The largest pin file to import, with its companion files. |
| `Limits:GenerationTimeout` | 60 s | How long one generation may run. |
| `Limits:MaxConcurrentGenerations` | processor count | Generations running at once. |
| `Limits:GenerationQueueLimit` | 32 | Generations allowed to wait for a slot before further ones get `429`. |
| `RateLimit:PermitsPerMinute` | 60 | Validate, generate, preview, import and MCP requests per client address per minute. |

Behind a reverse proxy, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Without it, the rate
limit counts every request as coming from the proxy's address.
