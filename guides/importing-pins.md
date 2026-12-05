# Importing pins

Typing a large part's pin table by hand is slow and error-prone. The importers read the pins
from the files that vendor pin tools and other libraries already have, and write a
**symbol-only definition** for each part in the file: its part number, its manufacturer and
package name when the file gives them, and every pin with its number, name and alternate
functions.

An imported definition is a starting point, not a finished part:

- **Check the roles.** Most files do not say what a pin does, so the generator classifies each
  pin from its name. Where it cannot, validation says so and asks for the role (`pins[12].role`).
  Take the roles from the datasheet's pin-description table, as for any definition. Some formats
  give hints that the importer passes on:
  - electrical types from KiCad, Altium and BXL libraries;
  - grounds and unconnected pins from IBIS models and BXL;
  - the exposed pad from Simplicity Studio.
- **Add the package** (`package`, `orientation`) to generate footprints and a 3D model. The
  imported definition asks only for a SchLib. The package name the file gives is kept as the
  `Package` part parameter.
- **Unconnected pins are kept.** CelestialPinArranger dropped NC pins. The importers keep them,
  so the symbol has a pin for every pad, and the generator places them as `nc`.

## Formats

| Id | Reads | Where to find it |
|---|---|---|
| `cubemx` | STM32CubeMX MCU XML | The part's file in STM32CubeMX's `db/mcu` folder (`STM32G071R(6-8-B)Tx.xml`). The part number is CubeMX's family pattern: refine it to the ordering code. |
| `mcuxpresso` | NXP MCUXpresso pin data | `signal_configuration.xml` in the MCUXpresso Config Tools processor data. |
| `atdf` | Microchip (Atmel) device file | The `.atdf` in the device family pack's `atdf` folder. One part per ordering code (variant). |
| `spacwiz` | Infineon (Cypress/Spansion) SPaCWiz XML | The device file from SPaCWiz's MCU-Info library. |
| `renesas` | Renesas pin mapping XML | The device's pin mapping file from the FSP/SSP pack (TASKING `pinmappings` schema). |
| `simplicity` | Silicon Labs Simplicity Studio `.device` | The part's `.device` file. Give `PORTIO.portio` from the same folder with it for the alternate functions. |
| `sysconfig` | TI SysConfig device data | The device JSON in SysConfig's `deviceData` folder. One part per package. The file name gives the part number. |
| `xilinx` | AMD (Xilinx) package pinout | The ASCII package pinout (`xc7a35tcsg324pkg.txt` or `.csv`) from AMD's package files. |
| `schlib` | Altium `.SchLib` | Any schematic library. One part per component. |
| `bxl` | Ultra Librarian `.bxl` | A BXL download from Ultra Librarian or a manufacturer's CAD model page. |
| `eagle` | Eagle `.lbr` | An Eagle 6 or later library. One part per device. |
| `kicad` | KiCad 6+ `.kicad_sym` | A KiCad symbol library. |
| `kicad5` | KiCad 5 `.lib` | A legacy KiCad symbol library. |
| `ibis` | IBIS `.ibs` | The part's IBIS model. |
| `cljson` | CelestialPinArranger `.cljson` | A file saved by CelestialPinArranger. |
| `csv` | A pin table (`.csv`, `.tsv`, `.txt`) | See below. |

The file is recognised from its content where the format allows, and otherwise from its
extension. To force a format, give its id (`--importer`, `?importer=`, the `importer` argument).

### Pin tables

A CSV, TSV or semicolon-separated table with a header row, in either of two layouts.

**One part.** A number column (`Number`, `Pin`, `Ball`, `Pad` or `Designator`) and a `Name`
column, with any of these optional columns:

- `Role`: a role id;
- `Type`: `I`, `O`, `I/O`, `OD`, `Power`, …;
- `Description`;
- `Alternate`: functions separated by `/`, `;` or `,`.

```
Pin,Name,Type,Alternate
1,VDD,Power,
2,PA0,I/O,UART_TX/TIM2_CH1
```

**One part per package.** A `Name` column, then one column per package. Each cell holds that
package's pin number(s) for the name (`2, 5` for several; `-` for none). This is the layout of a
datasheet's pin table across packages.

```
Name	SOT-23	SC-70
VIN	1	4
GND	2	2, 5
EN	3	-
```

The part number is the file name (`LDO1.tsv` → `LDO1`).

## Using it

**Command line.**

```bash
ocgen importers                                   # the formats
ocgen import STM32G071RBTx.xml -o definitions/    # one definition per part, as JSON
ocgen import EFR32BG22.device -o definitions/     # PORTIO.portio is read from beside it
ocgen import pins.csv --manufacturer "Texas Instruments" -o definitions/
```

Each part is written as `<part number>.json`. When parts share a number, the package is added
to the file name. `--json` prints what was read.

**Browser UI.** **Import pins** in the toolbar loads the pins into the editor and keeps the
package you have entered. With a Simplicity Studio `.device`, select `PORTIO.portio` too. When
the file holds several parts, choose one under **Imported part**.

**REST.** `POST /api/v1/import` with a `multipart/form-data` form: a `file` part, and up to four
`companion` parts. The file name matters, because its extension tells the formats apart.

```bash
curl -F "file=@STM32G071RBTx.xml" http://localhost:8080/api/v1/import
```

The response is `{ importer, success, issues, parts }`. Each part has its `definition`, ready to
edit and send to `/api/v1/validate`. A file no importer can read gets `422`. `GET
/api/v1/importers` lists the formats.

**MCP.** The `import_pins` tool takes `file: { fileName, content | contentBase64 }`, optional
`companions` and `importer`, and returns the definitions.

## Limits

The importers read files from memory and never open other paths:

- XML is read without DTDs or external entities.
- A BXL file's declared size is checked before it is decoded.
- A malformed file is reported as an error, not a crash.

The web service limits each upload, the file and its companions together, to
`Limits:MaxImportBytes` (32 MiB by default). The command line reads files of up to 256 MiB.
