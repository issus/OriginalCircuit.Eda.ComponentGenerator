# The component definition format

A component definition is one JSON document describing one part: what to generate, the part's
identity, its pins (for a symbol), and its package (for footprints and the 3D model). The
generator turns it into an Altium SchLib, a PcbLib with the manufacturer's land pattern and the
IPC-7351 least, nominal and most density footprints (each with the embedded STEP body), and a
standalone STEP model, together with a manifest and a report.

- The JSON Schema is [`schemas/component-definition.schema.json`](../schemas/component-definition.schema.json)
  (also printed by `ocgen schema`).
- Every package family, dimension, parameter, pin role and symbol layout is listed in
  [reference.md](reference.md) (also printed by `ocgen reference`).
- Complete, working definitions for each kind of request are in [`examples/`](../examples).

All lengths are in millimetres.

## Top level

```json
{
  "schemaVersion": "1.0",
  "outputs": ["schlib", "pcblib", "step"],
  "part": { ... },
  "pins": [ ... ],
  "symbol": { ... },
  "package": { ... },
  "landPatterns": { ... },
  "orientation": { ... }
}
```

| Field | Needed for | Meaning |
|---|---|---|
| `schemaVersion` | always | `"1.0"`. |
| `outputs` | always | Any of `"schlib"`, `"pcblib"`, `"step"`. Each is generated only when asked for. |
| `part` | always | Manufacturer, part number, description, category, extra parameters. |
| `pins` | `schlib` | The pins, with their numbers, names and (ideally) roles. |
| `symbol` | — | Symbol options: name, designator prefix, layout, the existing footprint. |
| `package` | `pcblib`, `step` | The package family and its dimensions. |
| `landPatterns` | — | The manufacturer's recommended land pattern, when the datasheet gives one. |
| `orientation` | `pcblib` | Where pin 1 sits with the part in its tape or tray. |

The outputs are independent. A symbol-only request needs no package; a footprint-only request
needs no pins. Validation reports only on what was asked for, with the JSON path of every
problem (`pins[3].role`, `package.dims.E`).

## part

```json
"part": {
  "manufacturer": "Texas Instruments",
  "partNumber": "TLV75533PDBV",
  "description": "500 mA low-dropout linear regulator, 3.3 V fixed output",
  "category": "Power - LDO",
  "datasheet": "https://www.ti.com/lit/gpn/tlv755p",
  "parameters": { "Output Voltage": "3.3 V" }
}
```

`manufacturer` is written in names in its short form ("Texas Instruments" → "TI"); the style
profile holds the table. A trailing company suffix doesn't hide an entry: "Monolithic Power Systems,
Inc." finds "Monolithic Power Systems" (MPS), as do Inc., Corp., Ltd., Co., Ltd., LLC, GmbH and AG. `category` becomes part of the file names
(`SCH - POWER - LDO - TI TLV75533PDBV SOT-23-5.SchLib`). `parameters` are added to the symbol
as hidden component parameters.

## pins

```json
"pins": [
  { "number": "1", "name": "IN", "role": "power.in" },
  { "number": "2", "name": "GND", "role": "ground" },
  { "number": "3", "name": "EN", "role": "control.enable", "description": "Enable input, active high" },
  { "number": "4", "name": "nRESET", "role": "control.reset", "activeLow": true },
  { "number": "5", "name": "PA0", "role": "io.port", "group": "PA", "index": 0,
    "alternateFunctions": ["ADC_IN0", "TIM2_CH1"] }
]
```

| Field | Meaning |
|---|---|
| `number` | The pin number, which is the footprint pad designator. Unique. |
| `name` | The name as the datasheet prints it. |
| `role` | Where the pin belongs, from the role vocabulary in [reference.md](reference.md#pin-roles). |
| `electrical` | An explicit electrical type, used only when the profile takes types from roles: `input`, `output`, `bidirectional`, `open-collector`, `open-emitter`, `passive`, `hi-z` or `power`. The house profile makes every pin passive, in every layout. |
| `activeLow` | `true` draws the whole name with an overbar; `false` keeps it plain. Left out, it is guessed from the name: `nRESET`, `RESET#`, `~CS`, a trailing `_N`, and TI's `n` or `z` after an upper-case stem before any index (`DDR_RASn`, `RESETn`, `MCU_PORz`, `DDR_CSn0`). An `n` is not barred when another pin is its differential mate: `_P` or the bare stem for `_N` (`CK_n` beside `CK_p` or `CK`), `p`, `P`, `_P` or the bare stem for an inner `n` (`DDR_CKn` beside `DDR_CK`, `DQSn0` beside `DQSp0`). Each `/` alternative is matched on its own, so `XIN/FB_N` beside `XOUT/FB_P` is a pair. To bar only part of a name, see [Partly barred names](#partly-barred-names). |
| `group`, `index` | The port or bus a pin belongs to and its bit (`PA`, `7`). Port names such as PA7, P1_3 and GPIO12 are recognised, also with a function after the bit (`PA19/SWDIO`, `PA0-WKUP`). A group of pins with different roles is a block (see below). |
| `channel` | The channel the pin belongs to (`A`, `1`, a phase `U`). Each channel is drawn as its own part, in channel order, after part 1 (the pins that name no channel; when those are only supplies and grounds they go on the first channel's part instead) and any part named with `placement.part`. A pin gives a channel or `placement.part`, not both. |
| `alternateFunctions` | The pin's other functions, one entry each (`["SPI0_CS2", "TIMG14_C1", "ADC0_3 (A3)"]`). They are written to Altium's pin Functions, and the name keeps the name only (`PA24`). A profile with `symbol.alternateFunctionsInName` set also joins them into the name (`PA0/ADC_IN0/TIM2_CH1`), as the v2 library did. |
| `description` | The pin description. |
| `hidden` | Hides the pin. |
| `placement` | Overrides the role table: `{ "side": "right", "zone": "lower", "order": 2, "part": 3 }`. Each field is optional: without `side` the pin keeps its role's side and zone, so `{ "part": 2 }` only moves it to part 2. `gapBefore` sets the blank rows above the pin (0 to 8) in place of the gap the layout gives: `{ "gapBefore": 1 }` puts a row between VOUT and FB, and `{ "gapBefore": 0 }` closes a gap. On its own it moves nothing else. |

**Give each pin its role.** The role is what the symbol layout works from, and the datasheet's
pin-description table settles it far better than the name alone. A pin without a role is
classified from its name. Each decision is listed in the report, and a name the classifier
cannot settle (no rule matches, or two roles score too close, as `CSN` can be an SPI chip select
or a current-sense input) is an error that asks for the role.

The house style places power inputs top left, grounds at the bottom left with configuration
straps above them, controls, inputs, clocks and buses on the left, and outputs, I/O ports and
status signals on the right. Pins are grouped by role, port and bus with a gap between groups.
Supplies and grounds sort by name: a family (VddRF1 to VddRF5) together, in natural number order
(VDD9 before VDD10), the families in the order of their first pin number, and pins of one name
together. A pin's `index` comes first: indexed pins sort before their unindexed fellows of the
same role, so VBAT given `"index": 1` heads a BGA's supplies whatever its ball. Output, switch,
bootstrap, discharge and pump pins follow their channel instead.
A pin that enables, sleeps or shuts down the whole chip is the first pin below the supplies, one
blank row under them and above the side's other pins (several sit together): a `control.enable` named EN, CE, SHDN, STB, SLP, SLEEP, PD or ENABLE (with an active-low N
or B too: nSLEEP, STB_N, SHDN_N, PDN, ENB), or any pin given `control.enable.chip`. Numbered and
function enables (EN1, ENOSC, an RS-485 DE) keep their places. On an RS-485 transceiver a
whole-chip enable joins the transceiver's RE and DE instead.
Bus signals follow a canonical order. SPI stacks CS, SCLK, MOSI, MISO from the top; a part
without some of them keeps that order (CS, SCLK, MISO on a read-only converter). Name the signal
in the role (`bus.spi.cs`). A plain `bus.spi` pin takes it from its name, and a select may be
named CS, CSB, nCS, CS_N, SS, NSS, or FS or SYNC where a frame sync serves as the select, and
its clock SCK, SCLK, SPC, CLK or SCL (MICROWIRE's LE and DATA are read as the select and data in). A second SPI port, told apart by the rest of its names
(`OCS_Aux`, `SDO_Aux`), sits after the first, in the same order. A port takes its name only when
two or more SPI pins share it: a dual-function select such as `A2_SS` (I2C address bit A2, or the
SPI select) is the select of the device's one port. A `group` on the SPI pins names the port
outright.

That is a controller's layout. For an SPI peripheral (a slave-only device such as a DAC or
ADC), set `symbol.spi: "peripheral"`: its select, clock and data in (MOSI, SDI, DIN) go on the
left as inputs, in the same order. Data out (MISO, SDO) is an output and stays with them at the
bottom of the stack, so the port is drawn as one group. A pin's own `placement` or `electrical`
still wins.

A line transceiver reads from the controller on the left to the line on the right. Give the line
pins and the logic pins the bus's role: `bus.can` (TXD, RXD, CANH, CANL), `bus.lin` (TXD, RXD, LIN,
INH, WAKE), `bus.rs485` (RO or R,
RE, DE, DI or D, and A, B, Y, Z; RS-422 too), `bus.lvds` (LVDS and other differential line drivers
and receivers, such as LVPECL and CML, read as `bus.rs485`) or `bus.rs232` (T1IN, R1OUT, T1OUT,
R1IN; DIN and ROUT also read). A channel number before or after the signal (1D, 2Y, RO1) is read
too. The logic side (TXD and RXD; RO, RE, DE and DI; the drivers' inputs and the
receivers' outputs) then goes on the left, and the line (CANH above CANL; A, B, Y, Z; the drivers'
outputs and receivers' inputs) on the right, each pin with its direction, and balancing doesn't
move them. A part counts as a CAN transceiver when a `bus.can` pin is CANH or CANL: a
controller's CAN TX and RX stay on the right. A role may name the signal (`bus.rs485.ro`) where
the pin's name doesn't give it. An RS-232 charge pump's capacitor pins and rails (C1+, C1−, C2+,
C2−, V+, V−) take `power.pump`, grouped at the bottom right.
An RS-485 transceiver's logic side draws its enables on top (RE, then DE, then a whole-chip enable
such as SHDN), a gap, then its data pins together (RO, then DI), level with the line: A and B, then
Y and Z on a full-duplex part. Each channel of a multi-channel part draws its own so. A pin given
a `placement` stays where it is put.
A transceiver's own pins lead each side, its logic pins level with its line pins; the side's other
pins follow a gap: SPLIT or VREF below CANH and CANL, WAKE below a LIN transceiver's TXD and RXD,
INH below LIN. A LIN transceiver draws TXD above RXD on the left, LIN level with TXD on the right.
An LVDS channel with its own enables draws them on top, then a gap, then D and R together, level
with Y and Z, A and B below.
A transceiver's symbol is drawn in channel rows, as the `logic` layout draws gates: supplies above,
then each channel (the number in its pins' names, or their `group`) on its own rows, its logic pins
level with its line pins (T1IN with T1OUT, R1OUT with R1IN), and the grounds and pump below.
Within a channel the transceiver's own pins lead on both sides, so they pair row for row (TXD with
CANH, RXD with CANL); other pins on either side (VREF, SPLIT, S) follow below them.
On a full-duplex channel (Y and Z driven, A and B received: LVDS, RS-422), each driver input is
level with the pair it drives (D with Y, Z below) and each receiver output with the pair it
receives (R with A, B below).

A low or negative reference (VREF−, VREFL, VREFN, ADREFLO, AREF−) takes `power.ref.low`: it is a
reference, not a ground, and sits on the left directly above the ground block, one blank row
between. A pin that is also an analog ground (VSSA/VREF−) is a ground: give it `ground.analog`.
The positive reference (VREF+, VREFH) stays `power.ref`, with the supplies.

A reference output (REFOUT, VREFOUT, VZCR) takes `analog.ref.out`: on the right below the analog
outputs, one blank row between (VIOUT, a row, VZCR).

`placement.gapBefore` sets the blank rows between a pin and the pin above it on its side. On a
side's top pin it is the rows above the pin, which starts that much lower (a system-side pin level
with its connector-side partner). The channel-row layouts (logic gates, line transceivers) can
only open rows there: the pin gets at least that many blank rows above it, counting the rows its
channel already leaves. The `opamp` and `comparator` layouts place each pin by its role and don't
use it; a warning says so.

A current sensor's current path (IP+, IP−: Allegro ACS, LEM) takes `analog.current`, at the top of the
left side's middle. Where the halves of a pair repeat (IP+, IP−, IP+, IP− on a SOIC-8 or QSOP-24),
every pin of the positive name is drawn first, then every pin of the negative, rather than
interleaved; this holds for any repeated pair of one role.

A quick-output-discharge pin (`power.discharge`, QOD) sits directly below the output it
discharges, so the resistor between them is a short connection, as a bootstrap pin sits above
its switch node.

A switching controller that drives external FETs draws its power stage on the right, above
`feedback`, as the FETs are drawn:

- `power.gate` is a gate drive: a single one (PGATE, DR, a current-mode controller's OUTPUT)
  heads the group. A synchronous controller's high-side drive (HO, HDRV) goes between its
  bootstrap pin and its switch node. Two separate drives (OUT and AUX) stand two rows apart; one drive's split source and sink outputs (OUTH and OUTL, OUT1H and OUT1L, GATE_H and GATE_L, or pins described as source and sink) stay together.
- `power.gate.low` is a synchronous controller's low-side drive (LO, LDRV), below the switch
  node. A synchronous stage leaves two empty rows between each of its pins: BOOT, two rows, HO,
  two rows, SW, two rows, LO. Without a gate drive (an integrated regulator), a bootstrap pin
  keeps its one empty row above the switch node.
- `power.sense` is a current-sense input (ISENSE, CS, CSP and CSN), two rows below the drives
  and switch node. A pair stays together, positive first, with a ground return (CSG) directly
  below its CS.

A stage that ends in a drive or switch node leaves the regulator's two empty rows before
`feedback`; one that ends in sense pins leaves the ordinary one. So a current-mode controller
reads OUTPUT, two rows, ISENSE, a row, VFB, and a synchronous one BOOT, HO, SW, LO (two rows
between each), two rows, CS, CSG, a row, FB. On a part with a feedback or compensation pin and a gate drive, these names take the
roles without being given them; on other parts CS stays a chip select.

Switch-node pins of two different names (a bootstrap return PHASE and the switch node SW) stand
two empty rows apart, the pins of each name together. The bootstrap return (PHASE, BOOT_RTN,
BST_RTN, or a pin described as the bootstrap return) comes first, directly below the bootstrap
pin, whatever its pin numbers; the other names follow their first pin number.

`feedback.sense` is an output sense that connects straight to the output (VOUT or VSNS as a
sense input, a boost's OUTS). It sits one empty row below the switch node or supply output,
with two empty rows before `feedback`: BOOT, a row, PHASE, PHASE, two rows, SW, SW, SW, a row,
VSNS, two rows, VFB. A remote-sense pair (VSEN+ and VSEN-) stays together.

A port pin on the ports' side stays with its port in bit order, whatever its role there. With
`PA19/SWDIO` and `PA20/SWCLK` given the role `debug`, the right side reads PA0, PA19, PA20, PA24,
PA27 as one group. A port pin whose role puts it on another side stays there (`PA1/NRST` as
`control.reset` goes on the left with the controls), and so does a pin with a `placement`.

Pins that share a `group` but have different roles sit together as one block, with a gap
between blocks. This is how a gate driver's half-bridge phases are drawn: give each phase's
bootstrap (`power.boot`), high-side gate (`signal.out`), switch node (`power.switch`) and
low-side gate (`signal.out`) the same group (`A`, `B`, `C`) and their `index` in order (0 to 3),
and the right side reads BSTA, GHA, SHA, GLA, a gap, BSTB, and so on. A block sits where its
leading pin's role puts it (the highest zone, then the lowest rank), and its pins follow their
index, or without indices their role order (a bootstrap pin then goes above its switch node,
one row apart). Each role still sets its pin's side and electrical type, so a block only
gathers pins on the same side; a pin with a `placement` keeps its own zone.

### Partly barred names

`activeLow` bars the whole name. To bar only part of it, write the name with Altium's own
overbar markers: a backslash after each barred character. In JSON each backslash is doubled:

```json
{ "number": "8", "name": "PA1/N\\R\\S\\T\\", "role": "control.reset" }
```

This draws PA1/NRST with the bar over NRST only. A name with markers is drawn exactly as written,
and `activeLow` is ignored on it. Classifying, port matching and measuring read the name without
the markers. A backslash must follow the character it bars. One at the start of a name, after a
space or after another backslash is an error.

## symbol

```json
"symbol": {
  "name": "TI TLV9002IDR",
  "designatorPrefix": "IC",
  "layout": "opamp",
  "footprint": "TI SOIC-8 D0008A",
  "footprintLibrary": "../footprints/PCB - SOIC - TI SOIC-8 D0008A.PcbLib",
  "maxPinsPerSide": 30
}
```

| Field | Meaning |
|---|---|
| `name` | The symbol name; by default `{manufacturer} {partNumber} {package name}`. |
| `designatorPrefix` | Default `IC`, written as `IC?`. |
| `layout` | `rectangle` (the default), `logic`, `opamp` or `comparator`. See [reference.md](reference.md#symbol-layouts). |
| `controlPins` | The `logic` layout's control pins in order from the top, with `"\|"` for a blank row (see below). |
| `footprint` | For a symbol-only request: the existing footprint the symbol links to. When footprints are generated in the same request, the symbol links to all of them instead (the manufacturer pattern current, else IPC nominal). |
| `footprintLibrary` | A PcbLib holding that footprint, so the pins can be checked against its pads. A path relative to the definition, read by the command line only. The web service takes the library as an upload. |
| `maxPinsPerSide` | Above this many pins on a side, the symbol is split into parts. The default is 30. |
| `maxPartHeight` | The tallest a part's body may be, in mil. The default is 3000, about what fits an A4 sheet. |
| `spi` | `controller` (the default) or `peripheral`: where the SPI pins go (see above). |

When footprints are generated with the symbol, or a footprint library is supplied, every pin
must have a pad of its number (an error otherwise), and a numbered pad without a pin is
reported as a warning.

### Control pins of a flip-flop or register

The `logic` layout lines each input up with its output. `controlPins` gives the order of the pins
above those rows:

```json
"symbol": { "layout": "logic", "controlPins": ["PRE", "|", "CLR", "|", "OE", "|", "CLK"] }
```

- A `"|"` is a blank row. The first data row follows the last control pin directly (the clock above
  the data), unless the list ends with `"|"`.
- A pin the device lacks is left out with its blank row, so one list does for a whole family: an
  octal register draws VCC, a row, OE, a row, CLK, 1D to 8D, a row, GND.
- An entry is a pin's name, whole or without the channel's number (`CLK` is also 1CLK and 2CLK), or
  a role (`clock.in`). Overbars and capitals don't matter.
- Where every channel has its own pin of an entry (1CLK and 2CLK), each heads its own channel's
  rows, on one part or on a part a channel (`channel`). Otherwise the entry's pins (CLK, or OE1 and
  OE2) stand above all the channels.
- Channels of one row each stand together with no blank row between. Outputs are in name order, as
  inputs are, with Q above its inverted output; `placement.order` still wins.
- A flip-flop's Q (and Q-bar under it) starts at the top right, level with its own first control
  pin: PRE, or CLR, OE or CLK where that is the first it has. That is a channel with one output and
  at most two data inputs (D, or J and K) under controls of its own. The bits of a register, whose
  controls are common, have each output level with its input.

Large parts are split into a multi-part symbol. Power, ground, configuration, control, clock and
bus pins stay on part 1 where they fit; I/O ports fill part 1's right side and then further
parts, each port kept whole where it fits.

The split moves whole groups, as the layout draws them with gaps between: a port, the pins
sharing a `group`, or one role's pins in a zone. Pins of the same name (one net) are always one
group. Before a part is added, whole groups of system pins (controls, buses, clocks, status) move from
the taller side to the shorter while the body, as laid out, gets shorter: a symbol that then fits
`maxPartHeight` stays one part. Only pins of no direction change side: an input stays on the left and an
output (open collector or emitter too) on the right, so a part that can only be balanced
otherwise is split instead. I/O ports keep the right side. An SPI peripheral's bus
(`symbol.spi: "peripheral"`) keeps its sides too. The groups of one role (twelve clock outputs in
pairs) go on one part together when they fit one, rather than filling the rest of part 1. Too
many for one part, they are spread evenly, whole groups, over sides of their own (28 clock outputs
in fours: 16 and 12).
Supplies, grounds and pins given a `placement.side` stay where they are. Then power and ground go
on part 1, and each other group on the first part with room for it. A group taller than a part on
its own is split, each net kept whole, and the report says so. Last, the parts are checked as laid
out: the control interface (buses, status and control pins) moves to part 1 where part 1 stays
within the height, and a last part whose groups fit the parts before it is folded into them
(a system group may take the other side for this), so that a few pins don't get a part of their
own.

A supply dedicated to a bank of outputs, such as a clock generator's `VDDO3` or `VDD_Y0_Y1`, goes
on the part that holds those outputs. It sits on their side, above the first of them, with one
blank row between; a bank's several supplies (seven VCC_OUT) sit together. Supplies for the core, PLL, VCO, references or I/O stay on part 1. A supply's
bank comes from, in order:

- **`supplies`:** the outputs the pin's `supplies` field names. Each entry is a group, a pin name,
  or a pin pair's stem: `"OUT3"` for OUT3 and OUT3b, `"Y0"` for Y0_P and Y0_N.
- **A shared `group`:** the signal pins of a `group` the supply shares with them.
- **The name:**
  - `VDD_Y0_Y1` supplies Y0 and Y1, and `VDDO3` or `VDDO_3` supplies OUT3.
  - `VDDO_23` supplies OUT2 and OUT3 where there is no OUT23. `VDDO_01` supplies OUT0 and OUT1.
  - `VCC_OUT`, `VDDO` or `VCCO` without a number supplies every output.
  - Numbered names are used only when together they divide the outputs into banks, each output
    named once and none left over. Four VDDOs for twelve outputs don't say which bank each
    powers: give those `supplies`.

A bank's groups are drawn as one block under their supply, in the order of its first group, and a
split keeps them on one part where they fit one. A bank still spread over parts (its outputs put on
several by hand) takes its supply to the part with most of it. Where drawing the supplies with their
outputs would make a part too tall, the outputs go on more parts, whole banks, each with its
supplies above it: a split counts each bank's supplies and their blank row, and outputs placed on a
part by hand (`placement.part`) that no longer fit there spill onto parts inserted after it, the
banks shared out evenly in order. The report names each part's banks. Only a bank too tall for a
part on its own leaves its supplies with the other supplies, and the report says so. A
supply placed by hand and a single-part symbol are left as they are.

```json
{ "number": "4", "name": "VDDO1", "role": "power.in.io", "supplies": ["OUT0", "OUT1", "OUT2"] }
```

The split also keeps every part within `maxPartHeight`, counting the gaps between groups: it puts
fewer pins on a side until each part fits. A part that is still taller, such as one split by hand
with `placement.part`, is reported as a warning.

A part with several alike channels, such as a dual DAC's outputs or a three-phase gate
driver's phases, can be drawn one channel to a part. Give each channel's pins the same
`channel`. Part 1 keeps the pins that name no channel, the whole device's supplies, references
and controls. When those are only supplies and grounds (a dual transceiver's VCC and GND), they
go on the first channel's part instead, laid out as supplies there, and the channels start at part
1; not when a pin names its part. Device pins can also go on parts of their own with `placement.part`, such as a
parallel data bus on part 2. Each channel then follows on its own part, in channel order, after
the highest part named. Channels with the same pins (by side and role) take the widest one's
body width, so they are drawn alike, the first channel's supplies aside. A channel with other pins is sized on its own.

## package

```json
"package": {
  "family": "sot-23",
  "name": "SOT-23-5",
  "code": "DBV0005A",
  "dims": {
    "D": { "min": 2.75, "max": 3.05 },
    "E1": { "min": 1.45, "max": 1.75 },
    "E": { "min": 2.6, "max": 3.0 },
    "A": { "max": 1.45 },
    "e": 0.95,
    "b": { "min": 0.25, "max": 0.5 },
    "L": { "min": 0.3, "max": 0.6 }
  },
  "params": { "pinsPerSide": 3, "omit": [5] }
}
```

`family` chooses the package family. The [reference](reference.md#package-families) lists
each family's dimensions by their usual drawing letters, and its parameters (pin counts,
omitted places, lead form).

Each dimension is a number or an object:

| Form | Meaning |
|---|---|
| `0.95` | A nominal value with no tolerance. Where the IPC calculation needs its tolerance, it is taken as exact, with a warning. |
| `{ "basic": 1.0 }` | A basic (boxed, BSC) value, exact on the drawing: taken as exact with no warning. Use it for a body size the drawing boxes, such as Skyworks MLPD-6's 1.00 BSC. |
| `{ "min": 0.25, "max": 0.5 }` | A range, as most drawings give it. |
| `{ "nom": 1.6, "tol": 0.1 }` | A nominal value with a symmetric tolerance. |
| `{ "min": 0.3, "nom": 0.4, "max": 0.5 }` | All three. |

A maximum or minimum alone (`{ "max": 7.6 }`) is no range. Where the IPC calculation needs the
dimension, it treats it as exact, and you get a warning, as for a value with no tolerance.

Take the values straight from the manufacturer's package drawing, with their tolerances: the
IPC-7351 calculation uses the extremes. Lead places are numbered as if every place were filled
(pin 1 at the top of the left row, counter-clockwise), and `omit` lists the empty places. The
remaining leads are numbered in sequence, skipping the empty places. On the dual-row families
(`soic`, `sop`, `sot-23`, `sot-flat-lead`), `params.numbering: "places"` keeps each lead's place
number instead, as a `dip` does. Broadcom's ASSR-601J, an SO-16 without places 11 to 14, then has
leads 1 to 10, 15 and 16, in the footprint and the 3D body alike, and an exposed pad is numbered
after the highest lead.

`name` and `code` make the footprint name: `{manufacturer} {name} {code}`, so the example above
gives `TI SOT-23-5 DBV0005A`. The three IPC density levels add the IPC-7351 density letter:
`TI SOT-23-5 DBV0005A-L`, `-N` and `-M` (least, nominal, most). The manufacturer pattern has no
suffix. A code the name already says, as the whole name or its last part (Toshiba `WCSP4F` coded
`WCSP4F`), is left out rather than repeated. `footprintName` overrides the template.

Each footprint's description starts with the family's title ("Chip resistor, 3.2 x 1.6 x 0.55 mm,
IPC-7351 nominal density"). For a part built on another kind's family, `package.description` gives
other words for that start, such as `"Chip jumper"` (1 to 64 characters).

Names write the code in its short form: a number of four or more digits after a separator (`-`,
`_`, `.` or a space) drops its leading zeros, so MaxLinear's `POD-00000098` is written `POD-98`
and AOS's `PO-00009` `PO-9`. An all-zero number keeps one `0`. Shorter numbers, the code's first
part and digits inside letters keep their zeros (JEDEC `MS-001`, TI `DRC0010K`). The footprint
description ends with the full code (`, drawing POD-00000098`) and the report says how it was
written. Give `"codeVerbatim": true` to keep a code whose zeros matter exactly as given; a
profile turns shortening off with `naming.shortenCodes: false`.

Altium keeps at most 31 characters of a footprint name, so every name must fit: the base name may
be at most 29 characters, or 31 if only the manufacturer pattern is generated. A longer name is
refused at `package.name` (or `package.footprintName`), with the room the base name has.
Shorten the package name or code to fit. Keep the pin count in the name, because one package
code can cover footprints with different pin counts.

A gull-wing lead (SOIC, SOP, TSSOP, QFP, SOT-23 and the like) leaves the body at its side, so
its heel is never under the body. Where the IPC-7351 heel goal would put a land's inner edge
inside the body (a wide foot-length tolerance does), the generator clips the land at the body's
smallest width (E1 min, or D1 min across a QFP's top and bottom rows) and keeps the toe. The
report gives the IPC gap, the clipped gap and the land length before and after. J-leads, tabs,
exposed pads and no-lead parts keep their lands under the body.

IPC-7351 sets the lands' inner edges from the smallest gap the terminations can leave,
Smin = L min − 2 × T max, less the heel goals. A wide tolerance on T (a chip inductor's
T 0.5 ± 0.3) or Table 3-8's bottom-only heels can bring two-terminal lands far closer than the
terminations are. When a two-terminal part's lands at a density level are under 0.3 mm apart (at
or just above the 0.2 mm floor) though the terminations are at least 0.3 mm further apart
(L − 2 × T nominal), the report and the manifest warn, giving the gap computed before the floor. Check T and its tolerance. Where the drawing gives
the gap between the terminations, give it as `G` (chip resistors, capacitors and inductors,
`wound-inductor`, `chip-led` on top or reverse mounting, the moulded families): it replaces the
L − 2 × T stack where larger, and a value with no tolerance (REF, TYP) is taken as exact. With
`G` given, T's tolerance is out of the stack: if the lands still close under 0.3 mm, the
warning says the heel goals alone do it (Table 3-8's bottom-only heels on a short part), and
the manufacturer's pattern may leave more room.

A `wound-inductor` with bottom-only terminations (the unshielded and semi-shielded default)
stops its heels at that smallest gap instead: the lands are never closer than Smin (the drawing's
`G` min, else L min − 2 × T max, rounded down to 0.1 mm), as power inductors' own layouts leave
them (Bourns SRN3015: 1.0 mm). The report notes the clip. A `sod` with flat leads does the same
where Table 3-12's heels would close the lands under 0.3 mm at any density level (then on every
level, so they stay in order): micro packages whose leads lie almost wholly under the body
(onsemi SOD-923), or where `L` is only the stand-out because the
drawing gives no contact length. A SOD-123F keeps its IPC heels. `sod` and `do-214` take the
drawing's lead gap as `G`.

Two opposite rows of unequal terminals each take their heel from their own terminals. Examples are
placed `dfn` or `flat-lead` terminals, a MicroSMP's long cathode against its short anode, and TI
RLT0007A's four short terminals against three long ones. Where the two rows' lands would come closer than the minimum pad spacing, they are set that far apart, centred in the
terminals' nominal gap (E − T1 − T2). The closed-gap warning measures against that gap too.

A two-sided `dfn` takes the drawing's gap between its terminals as `G` in `package.dims`, with
`terminals` or `pinsPerSide`. The heel goal for these terminals is zero, so the lands' inner ends then
stop at the terminals' own, `G` apart at every density level, instead of running in by the tolerances of
`E` and the lengths (TTM C6N50Z4, terminals 0.43 and 1.02 long: lands 0.58 apart, not 0.25). `G` is for
two opposite rows, those of a row all one length, with no exposed pad between them. A warning asks you
to check it where the body and the lengths can't leave that gap.

On a small quad no-lead or LGA package, the IPC lands of two perpendicular rows can meet at
the corners. The generator trims only the heels of the lands that come within 0.2 mm of each
other. Every other land keeps its full IPC length. For each pair that is too close:

- If one land needs clearly less trimmed than the other, only that land is trimmed.
- If they need about the same, as at a square package's corners, both are trimmed a little,
  until their inner corners are 0.2 mm apart diagonally. The pattern stays symmetric, and each
  land keeps more of its terminal.

Gaps are measured between the nearest points of the copper, so diagonal neighbours and rounded
corners are measured corner to corner. If a trimmed land is left covering less than half its
terminal, the generator warns: check that pattern, or give the manufacturer's.

The silkscreen follows the body outline, broken where it would come near a pad. On a small
part whose pads cover almost all of an edge, such as a 2 × 2 mm WSON, that edge moves out just
clear of the pads, by up to 0.3 mm, so the body is still outlined. An edge under a row of leads
whose toes reach further out is left off. Pin 1 of a polarised part gets two marks:

- **A dot outside the body**, beyond pin 1's pad. For a ball grid array it goes left of the
  body, level with row A.
- **A filled chamfer under the body**: a right triangle hanging from the outline at the corner
  nearest pin 1. Where pin 1's pad covers that corner, the chamfer moves along the edge to just
  past the pad. It never moves past pin 1's pad, and it shrinks to clear the pads. Because it is
  under the part, a neighbouring part can't hide it even when it sits right against pin 1. A
  body whose pads leave no room gets only the dot.

Where pin 1 is the middle pad of an edge (a `custom` part with the manufacturer's pads, such as
Susumu's PS power dividers, whose input sits mid-way along the top), a corner chamfer would point
at a corner pin. The dot goes beyond pin 1's pad off that edge, there is no silkscreen chamfer, and
the assembly outline has a V notch in that edge over pin 1 in place of its corner chamfer.

A polarised round body (a `radial` can) gets neither. Its cathode side, where the sleeve's stripe
is, gets a filled segment under the body instead. The segment is the area between the body
circle and a chord across the line through the leads. The chord sits the silkscreen-to-pad
clearance plus half the line width beyond the farthest reach of any pad that way. The cathode is
pin 2, the negative lead. The assembly layer draws the same chord. When the segment would be
shallower than the profile's `silkscreenCathodeSegmentMinDepth` (0.3 mm), a dot inside the
outline marks the cathode instead, and there is no chord. The dot sits beside the cathode's pad,
or, where leads formed out to the can's edge leave no room there, between the pads on the
cathode's side. Where neither place is clear the dot is left off: silkscreen never runs past the
can.

A polarised two-terminal part (a tantalum capacitor, a diode) gets a bold bar across its pin-1
end instead. Where the bar lies beyond pad 1 the courtyard takes it in, so it never lies outside
the courtyard. On a two-terminal `dfn` the outline lines are also cut
back to the courtyard, so no silkscreen lies outside it where the pads are wider than the body
(Comchip SOD-923F). `params.polarised: false` on a two-terminal `dfn` or a `chip-diode`, as on a
`sod` or `do-214`, is for a part with no polarity (a bidirectional ESD diode): no bar, no chamfer on
the assembly outline, and no dot or band on the body unless `body.pin1Band` asks for one.

`body.terminalFinish` (`tin`, `gold` or `silver`) colours the terminal metal as the datasheet plates
it, on every body: leads, sawn no-lead terminals, balls, exposed pads and tabs. The default is matte
tin, except gold on a `qfn` LCC, an `rf-transformer`'s castellations and a `pin-header`'s posts.
Pick the nearest colour for other finishes (NiPdAu reads as `silver` or `gold`, as the photo
shows).

`body.colour` (`#RRGGBB`) and `body.simplified` adjust the 3D model. The colour paints the
moulding whatever the template's default: epoxy, a resistor's overcoat, ceramic, ferrite, and a
tantalum capacitor's yellow (`#1C1C1C` for a black MnO2 part such as Vishay TMCP), and a radial
electrolytic's sleeve. `body.stripeColour` paints that sleeve's polarity stripe, and a printed
cathode band: an `axial`, moulded or `chip-diode` diode's.
A `qfn` of `params.kind` `LCC` is a ceramic leadless chip carrier: its body defaults to black ceramic
and its terminals to gold, unless `body.colour` paints it.
`body.markColour` paints the polarity mark on an aluminium electrolytic's can top (KEMET
prints it red), leaving the vent as it is: an `aluminium-electrolytic`, and a `radial` marked on its
top (`params.stripe` `top`, or a bare can). `body.stripeColour` does not paint that mark. `body.pin1MarkDiameter` (mm) sizes the pin-1
dot on the top of an IC, crystal or BGA body, where the datasheet gives it (Skyworks Si5344's
QFN-44 laser mark is 1.4 mm); bodies that draw no dot warn and ignore it.
A `dip` body marks pin 1 with a half-round notch in its end. `body.pin1Dot: true` (or
`body.pin1MarkDiameter`, which sizes it) gives a round moulded dimple by pin 1 in place of the
notch, as Vishay's DIP-6 and DIP-8 drawings show. `body.pin1Notch` sets the notch either way: true
for both the notch and the dimple, false for neither. The dual-row bodies (`soic`, `sop`, `sot-23`,
`sot-flat-lead`) have no notch unless `body.pin1Notch: true` or `body.pin1NotchDiameter` (mm) asks
for one, as Allegro's MA/LA SOIC-16W show (R0.76: `pin1NotchDiameter: 1.52`, with `pin1Dot: false`
to drop the corner dimple). Their default diameter is min(1.0, 0.4 × the body's smaller side), and
it must be under half the body's width across its end. `pin1NotchDiameter` sizes a dip's notch too.
`body.topRound` (mm) rounds the moulding's top perimeter, for a filleted look. It works on a
gull-wing body (`soic`, `sop`, `sot-23`, `qfp` and the like), `flat-lead`, `dip`, `sod`, `do-214`,
`moulded-capacitor`, `do-218` and a moulded `bga`'s cap (not a wafer-level die). Each already
rounds its top by default, in proportion to the body: at most 0.1 mm on most, 0.2 on a DIP, 0.3 on
a DO-218. Gull-wing leads already bend with a radius
about the lead's thickness. On a `chip-array` it rounds every ceramic edge, the plating following it
(a concave array's notched long edges stay square); it is square-edged unless `topRound` is given.
A `qfn` or `dfn` moulding is square-edged unless `topRound` is given. On
a lidded one (`Ab`, `Dl`, `El`), the lid's top edge takes the round and the base keeps its square
edge, since the ledge around the lid is usually narrower than the radius. A radius too big for the
body is an error. On an `aluminium-electrolytic` with `params.antiVibration`, it rounds the moulded
holder posts' top edges, and their outer corners at three times the radius. The posts' thinnest wall
beside the can limits it (about 0.39 mm on a 10 mm can). The metal can itself keeps its shape.
Other bodies ignore `topRound` with a warning.

`body.cornerRadius` (mm) rounds a dual-row moulding's corners seen from above, where the drawing
rounds them (Mini-Circuits CD542): `soic`, `sop`, `sot-23`, `sot-flat-lead`, `flat-lead` and the like.
The default is square. Other bodies ignore it with a warning. The radius must be larger than the mould
draft's inset at the top (about 0.16 mm on a 1.1 mm tall body); a smaller one is an error that gives
the least radius. With rounded corners the default top round shrinks to fit them.

`body.pin1MarkAt` (`{ "x", "y" }`, mm from the body centre in the top view, pin 1 at the top left)
moves the pin-1 mark off its corner, where the drawing shows it elsewhere: TTM's Xinger parts carry
theirs in the middle of a short side. Mirror a bottom view's x. The mark must stay on the top, no
nearer an edge than the corner mark; a mark off the top is an error. It works on `lga`, `qfn`,
`bga`, `dfn`, `rf-transformer` and the dual-row bodies (`soic`, `sop`, `sot-23`, `sot-flat-lead`);
other bodies ignore it
with a warning.

`body.pin1DotColour` (#RRGGBB) colours the pin-1 mark and any band printed on the top. By default
the mark is white, or near-black when `body.colour` is light, so it shows on Mini-Circuits' white
bodies. A `chip-array` body has no pin-1 mark unless asked: `body.pin1Mark` (`dot` or `square`, as
Sunlord SLBL prints a square) or `pin1Dot: true` prints one at pin 1's corner, and
`pin1MarkDiameter` sizes it.
`body.pin1Bevel` (mm) bevels a dual-row body's top edge on pin 1's side (`soic`, `sop`, `sot-23` and the like; `dip`)
at 45°, reaching that far in across the top, as NXP marks SOT96-1 (JEDEC MS-012 gives 0.25 to
0.50). `body.pin1Dot: false` leaves the dot off, for a body marked by the bevel alone. A `sot-23`
with `params.omit` (SOT-23-5, SOT-23-3) has a dimple at pin 1's corner like the six-lead body,
though its leads already show which end pin 1 is (TI DBV0005A's pin 1 index area).
`body.pin1Band: true` marks a `qfn` or `dfn` body, or a dual-row one, with a band printed across
the top at pin 1's end in place of the dot, as two-terminal no-lead diodes mark their cathode
(onsemi DSN2, Comchip CDBU00340). `body.pin1BandWidth` (mm) sets its width, by default 0.15 of
the body across that end, and `body.pin1BandOffset` (mm) its gap from that end (default the smaller
of 0.1 and 0.05 of the body across it; 0 prints it right to the end, as Comchip CDBU0240). Don't
give `pin1Dot: true` or `pin1MarkDiameter` with it. On a `sod`, `do-214` or `chip-diode` body it
draws the cathode band even when `params.polarised` is false, for a bidirectional part printed with
a band (onsemi ESD5B5.0S): the footprint stays unmarked. A `sod` or `do-214` band sits at the end and
takes no `pin1BandOffset`. Other bodies warn and ignore it. A pads-only `qfn` or `dfn`
(`terminals: []`) takes the band at the end nearest its first exposed pad, along the axis that pad
lies farther out on (the left end for a centred pad).

For `qfn` and `dfn` bodies, `body.wettableFlank` draws wettable-flank (step-cut) terminals: `depth`
is how far in from the body edge the step reaches, and `height` its height up from the
terminal's underside (default half of `A3`). `body.cornerLeadChamfer` (mm) puts a 45° chamfer on
the corner leads of the uniform rows: the inner-end corner of each row's first and last terminal,
the one that faces the package corner (Skyworks QFN-56: `0.17`). Both are for the 3D body only,
and the land pattern is unaffected. The template refuses a step on terminals that are pulled
back, a step as deep as the terminal's run, and a chamfer as large as the terminal. Other bodies
warn and ignore both.

A `qfn` or `dfn` body can be stepped, with a moulded lid on a full-size base (MACOM AQFN-12). `Ab`
is the base's top above the seating plane, and `Dl` and `El` are the lid's top length and width.
Give the three together. `params.lidDraft` is the lid's side draft in degrees, from its top
outward down to the base (default 10). The drafted lid must stand on the base, inside its edges
(a foot that its draft takes out past the base by up to 0.01 mm a side is fitted to the edge, as
Micron's VFQFPN8 6x5 lid at its TYP size), and the base's top must lie between the lead frame and
`A`. `Ab` may equal `A3`: the base stands flush with the lead frame and the terminals' tops show
round the lid (TI RTK); `topRound` must then be left out. The land pattern is unaffected.
With `body.cornerChamfer` the lid is chamfered to clear the base's corners (ADI CP-24-2).
`body.cornerChamfer` (mm) cuts all four corners of a `qfn` or `dfn` body at 45° in plan, this far
along each side, as a punched package's corners are (TI RTK VQFN-20). Terminals, exposed pads and a
lid must stay inside it, and the corner pin-1 mark moves in to keep clear. A pin-1 band needs a lid
with it. Other bodies ignore it with a warning.

The dual-row families (`soic`, `sop`, `sot-23` and `sot-flat-lead`) take `params.draft`, the
moulding's side draft in degrees, for the 3D body. Without it the template's draft is used, 7° to
12° by package. Give 0 for vertical sides (Mini-Circuits CD542).
`params.draftBelow` drafts the sides below the parting line apart from those above, where the drawing
gives two (Coto C338S: `draft` 10, `draftBelow` 2). The gull-wing families (`soic`, `sop`, `sot-23`)
also take `b1`, the lead's width at the shoulder, from the body down the drop, narrowing to `b` at
the lower bend (Coto CS128: `b1` 1.2, `b` 0.5), and `params.leadAngle`, the drop's angle to the
board in degrees, 20 to 90 (Toshiba LF4: 45; default about 80). A shallow drop needs room between
`E1` and `E`: a span too tight for it is an error, and a shortened foot is reported. All three shape
the 3D body only; the land pattern is unaffected.

`body.topPads` sets exposed metal into the body's top, such as a top-cooled DFN's source clip
(onsemi Dual Cool). Give each pad as a rectangle in top view, IPC zero orientation: `x` and `y` from
the body centre, `width` along X, `height` along Y, and an optional `cornerRadius`. The pads take the
terminals' finish. `body.topPadThickness` is how deep they are set in (default the smaller of 0.1
and `A`/4), and `body.topPadProtrusion` how far they stand above the moulding (default 0, flush;
the body's height becomes `A` plus it). They work on `qfn`, `dfn` and the dual-row leaded families
(`soic`, `sop`, `sot-23`, `sot-flat-lead`, `flat-lead`, `sot-143`, `sot-223`). On a no-lead body a
pad may reach the edge; on a leaded body it must stay on the flat of the top, inside the draft.
The land pattern is unaffected. Other families, and a body model, refuse them.

A `power-tab` body takes `body.tabSlots`, slots cut right through the tab, as an LFPAK's mounting
base has (Nexperia LFPAK56: three 0.56 × 0.85 slots). Each is a rectangle in top view, IPC zero
orientation (leads left, tab right), with `x`, `y`, `width`, `height` and an optional `cornerRadius`
(up to half the smaller side, for round ends). Under the body the moulding fills a slot; out of it
the slot is open. A power-tab body has no pin-1 mark unless `body.pin1Dot` is `true` or
`body.pin1MarkDiameter` is given: then a moulded dimple near the pin-1 corner. Where an LFPAK drawing
gives the leads' length from the body (`L1`) and `H` overall but not the tab's stand-out, leave out
`L3`: it is H − D − L1.

A `flat-lead` body has no pin-1 mark unless `body.pin1Dot` is `true` or `body.pin1MarkDiameter` is
given (a dot), or `body.pin1Band` is `true` (a band across the top). The mark goes at the end of
the first lead, the first terminal in `package.terminals`. On a diode (a `pinout` naming K) that
must be the cathode, so list the cathode's terminal first; a mark at the anode end is refused.

A `sot-flat-lead` body likewise has no pin-1 mark unless `body.pin1Dot` is `true` or
`body.pin1MarkDiameter` is given. Either one gives it the moulded dimple at pin 1's corner that a
`soic` has, and `pin1MarkDiameter` sets its size (Panasonic AQY221 SSOP4).

A `flat-lead` body takes `body.leadCombs`, bars joining leads along the moulding's side, as a
TOLL's source comb: `[{ "pins": ["2", "3", "4", "5", "6", "7", "8"], "length": 0.45 }]`. Each comb
joins two or more leads on one side, with no other lead between them, in the gaps between them,
reaching `length` out from the moulding (short of the tips), flush with the underside. Each lead
keeps its own pad.

A comb under the moulding, as on Infineon's HSOF-8, takes `slotLength` in place of `length`: how
far the slots between the leads run in from their tips (L4 on the HSOF outline). The leads stay
apart for that length, and beyond it the comb joins them under the body, flush with the underside
and covered by the moulding. It runs in to the leads' inner ends (`L` from the tips), or by
`length` if given. The slots must end short of those inner ends. HSOF (L4 1.15, 0.60 of stand-out,
`L` 1.80): `[{ "pins": ["2", "3", "4", "5", "6", "7", "8"], "slotLength": 1.15 }]`, which puts the
bar 0.55 to 1.20 inside the moulding's side.

A TOLL's long drain is an off-centre exposed pad joined to the tab: `E2` is the
tab's exposed underside less `L` (TOLL: 6.95 − 1.19 = 5.76), centred at `x` = E1/2 − (L − (E − E1)/2) − E2/2.

`body.model`
replaces the template with a body modelled elsewhere: see [Externally modelled bodies](#externally-modelled-bodies).

### Pulled-back terminals

In a pull-back QFN or DFN (TI's TQFN, such as RER0016A), the terminals stop short of the body
edge. Give the pull-back as `L1`, how far the terminals' outer ends sit in from the edge, and `L`
as the terminal's own length from that end. The lands' toe is measured from the terminals' real
outer ends, and the body draws them set in. IPC-7351 (2005) has no goals for pulled-back
terminals, so the no-lead goals are used from those ends, and an info says so. A wettable flank
can't be cut on pulled-back terminals.
Where the maker says the land should be no larger than the pad (Bourns' TBU packages), set
`params.pullBackLands` to `pad`: each IPC land is then the terminal at its nominal size at every
density level, the levels differing only in their courtyards, and an info says so. The default,
`ipc`, applies the no-lead goals as above.

Terminals that climb the end faces (Comchip CDBU0240's L-shaped plating) take `L3`: how far each
terminal's plating rises up the end face it exits by, from the underside. Give `A3` as the
plating's thickness under the body. `L3` must be over `A3` and under `A`. `b3` narrows the strip
that climbs the end face, centred on the terminal (default the terminal's width; no wider than the
narrowest terminal). Pulled-back terminals (`L1`) take `L3` too, as Nexperia's SOD1608 side pads:
a strip `b3` wide joins each terminal to the end face across the pull-back. The 3D model counts the
strip as seating metal. These are for the 3D body only.

### Corner pads

Some QFNs have small square pads in the four corners of the underside (TI RGE0024P's A1-A4), soldered
and connected to nothing. Give `cornerPadSize`, each pad's side, and `cornerPadInset`, how far each
pad's centre sits in from the body's sides (both in `params`; `qfn` and `dfn`). Every IPC pattern then
has four lands `MP` at those places, as drawn and pasted, and the 3D body has the four pads. In a
manufacturer pattern, list them as four `pads` numbered `MP`; with uniform pads too, they are all
added. `MP` may also repeat in `exposedPads`.

### Exposed pads

`qfn`, `dfn`, `qfp`, `lga`, `soic` and `sop` take an exposed (thermal) pad, centred under the
body: `D2` is its length along Y and `E2` its width along X. It is numbered one past the last lead
unless `exposedPadNumber` says otherwise. Thermal-pad small outlines (TI PowerPAD HSOIC and
HTSSOP, EPAD SO-8, PSOP-8) are `soic` or `sop` with `D2` and `E2`.
In `qfn` and `dfn`, `params.exposedPadChamfer` (mm) chamfers the `D2` × `E2` pad's pin-1 corner at
45° on the 3D body. The land stays rectangular. A pad listed in `exposedPads` gives its own
`chamfer`. `params.exposedPadChamferCorner` moves the chamfer to another corner, in top view:
`top-right`, `bottom-left` or `bottom-right` (default `top-left`, pin 1's), or `all` to chamfer every corner (NXP QFN48 98ASA00616D).

Every land pattern gets the pad at its nominal size, cut back where needed to stay 0.2 mm from
the lead lands. Only the edges that face a row of lands move: a pad between two rows gets
narrower across the rows but keeps its full length along them. A pad with a side over 1.2 mm gets a
windowpane stencil covering half its area.

The `soic` and `sop` 3D bodies show the pad flush with the underside of the moulding.

### Keep-out areas and the board edge

Any package takes `package.keepouts`, the keep-out areas the maker marks under the part (Molex
1054500101: 7.00 × 5.65 under the connector). Each is a rectangle (`width`, `height`, centred at
`x`, `y`) or an `outline` of 3 to 256 `[x, y]` corners measured from `x`, `y`, in IPC zero
orientation, at most 32. Every footprint carries each as an Altium keep-out region on the Keep-Out
layer, which keeps tracks, vias, copper and pads of every layer out of it. Altium has no keep-out
for components.

```json
"keepouts": [ { "width": 7.0, "height": 5.65 } ]
```

An area that bars only some of these names them in `bars`: any of `vias`, `tracks`, `copper` (polygon
pours, fills and regions), `smd-pads` and `through-hole-pads`. Under Samtec's low SS4 sockets, vias are
not recommended but tracks may run:

```json
"keepouts": [ { "width": 6.0, "height": 1.2, "bars": ["vias"] } ]
```

An area whose maker only wants the board's surface clear is on one copper layer: `"layer": "top"`, the
side the part is mounted on, or `"bottom"`. Planes and tracks may then run under it on the other layers.
Card sockets mark such areas where the contacts come close to the board:

```json
"keepouts": [ { "x": -3.71, "y": 0.81, "width": 1.30, "height": 2.75, "bars": ["tracks", "copper", "vias"], "layer": "top" } ]
```

Altium shows it as a region on that layer with its keep-out property set. Vias barred there are barred
by the same restriction as on the Keep-Out layer.

The report says what each area keeps out and on which layer. The footprint picture shows an area that
bars only some of them, or is on one layer, hatched instead of solid, in the layer's colour.

A connector that overhangs the board (USB, HDMI, RJ45) gives `package.boardEdge`: `{ "x": … }` for
a vertical edge or `{ "y": … }` for a horizontal one, from the body centre. The edge is drawn across
the part on the assembly layer, and on silkscreen where it is clear of the pads. The body outline
keeps its real shape past it.

### Levers, buttons and other inner shapes

Any package takes `package.innerOutlines`: up to 32 closed shapes of the part seen from above,
besides its outline. Use it for a switch's actuator, so the board shows where the lever or button is.
Each shape is one of:

- a rectangle: `width` and `height`, centred at `x`, `y`, with an optional `cornerRadius` (half the
  shorter side gives round ends);
- a circle: `diameter`, centred at `x`, `y`, drawn as a true arc;
- a polygon: `points`, 3 to 256 `[x, y]` corners measured from `x`, `y`.

`x` and `y` are from the body centre in IPC zero orientation (default 0).

```json
"innerOutlines": [
  { "y": 2.285, "width": 5.59, "height": 7.11 },
  { "x": 3.25, "y": 1, "width": 2.5, "height": 1.5, "silkscreen": false }
]
```

- **Every land pattern has the shapes**, each clipped to its own pads.
- **Assembly layer:** each shape is drawn whole.
- **Silkscreen:** each shape is kept clear of the pads, holes, mask openings and the pin-1 mark, by
  their true shapes and with the usual clearance. A piece shorter than 0.5 mm is left off (an eighth
  of the way round, on a shape under 4 mm round). Where less than a quarter of a shape is left, none
  of it is drawn, and the report says so. `"silkscreen": false` keeps a shape off silkscreen
  altogether.
- **A shape that stands out past the body** (a side lever) is one silhouette with it. The body's
  outline is opened where the shape leaves it, and the courtyard takes the shape in. Start the shape
  at the body's edge to draw only the part outside; a shape that starts inside is drawn whole.
- **The 3D body** doesn't change.

### Creepage slots

An isolated current sensor or isolator in a `soic` or `sop` body may need an unplated slot
through the board between its rows (LEM GO-SME SOIC8: 7.54 x 1 mm). Give it as
`package.boardHole`, as a reverse-mount `chip-led` gives its lens hole: `shape` (`rectangle`,
`round` or `slot`), `width`, `height`, `x` and `y` from the body centre, in IPC zero orientation.
Every footprint cuts it through the board and outlines it on the assembly layer. The IPC lands
are trimmed clear of it; a manufacturer's land reaching into it is an error.

```json
"boardHole": { "shape": "slot", "width": 1.0, "height": 7.54 }
```

`moulded-capacitor` takes them too, for a centre terminal under the body (Panasonic SP-Cap
GX-L's second cathode). A polarised capacitor's pads are named A and K, and its exposed pads K as
well, so GX-L's are A, K, K. The anode bar stays on the silkscreen. The 3D model draws the
centre terminal when there is one exposed pad on the X axis (`y` 0).

`moulded-capacitor` also draws Vishay's leadframeless polymer tantalums and their stacks. The
lands stay IPC-7351 Table 3-11's for all of them; only the 3D model changes.

- `params.terminations: "plated-cap"` (T54/T59 EE): a square-edged block with a plated cap `S`
  long over each end, as an MLCC has. The caps run the full width `W`.
- `params.terminations: "l-shape"` (EL, M1): a square-edged block with an L-shaped plate `F`
  wide up each end face and `S` under it. `B` and `D` give the notch at the outer edge of
  each plate under the body (its width across, and its depth in from the end); give both or
  neither.
- `params.rows` and `params.columns` (T54 M2, E2 to 6E): chips stacked that many high and
  across, held in a metal frame at each end. The frame is `F` wide, folded `S` under the
  bottom and over the top, with `c` its thickness (default 0.15). `params.chips` is
  `plated-cap` (EE chips, the default) or `plain` (M1 chips). A stack takes no
  `terminations`: its frames are the terminations.

None of these takes a centre terminal.

A package with several exposed pads, or one off the body centre, lists them in `exposedPads`
instead of `D2` and `E2`. Power MOSFET DFNs are the usual case: an off-centre drain pad, often
with a pin-1 chamfer, and a smaller source pad. Each entry gives:

| Field | Meaning |
|---|---|
| `width`, `height` | The pad's size along X (E2) and Y (D2), as dimensions with tolerances. |
| `x`, `y` | Its centre's offset from the body centre (default 0). |
| `number` | Its pad number (default: numbered on from the last lead, in list order). Name it by letter through `pinout`. |
| `chamfer`, `chamferCorner` | A 45° chamfer on one corner (default `top-left`), for the 3D body. The lands stay rectangular. |
| `joins` | Lead positions the pad is one piece with, such as a drain paddle that runs out to leads 5–8. |
| `corners` | Other shaped corners, for the 3D body (see below). |
| `rotation` | Turns the pad counter-clockwise about its centre, in degrees (45 for a diamond). A multiple of 90 only swaps its sides. |
| `tabs` | Rectangles that are one piece with the pad, such as tie-bar tabs out to the body edge (see below). |

```json
"pinout": { "1": "D", "2": "D", "3": "G", "4": "S", "5": "D", "6": "D", "7": "D", "8": "S" },
"exposedPads": [
  { "width": { "nom": 1.20, "tol": 0.05 }, "height": { "nom": 1.00, "tol": 0.05 }, "y": 0.28, "chamfer": 0.15 },
  { "width": { "nom": 0.785, "tol": 0.05 }, "height": { "nom": 0.23, "tol": 0.05 }, "y": -0.735 }
]
```

Each pad's land stays 0.2 mm from the lead lands and from the exposed pads listed before it, so a
later pad gives way to an earlier one. A joined lead's land isn't kept clear: it runs in along
its lead until it overlaps the pad's land by 0.05 mm, so they are one piece of copper. It runs to
the nearest piece of the pad, its main land or one of its `tabs`, so a lead can join an arm
running out from the paddle. A run that would come nearer another land than the lead's own land
did, or than the profile's pad spacing, is not made: the lead keeps its land, with a warning.

#### One pad per land

Pin numbers that share one piece of copper become **one pad**, numbered with the lowest of them
(numbers in natural order, so 2 before 10), and the symbol has one pin for it. Pads of different
numbers are never stacked on one land. The numbers that share copper are:

- an exposed pad and the leads it `joins` (PowerDI5's cathode tab 1 and pad 4 become pad 1);
- a fused terminal's `numbers` (`dfn`, `qfn`);
- a manufacturer land's `numbers`.

The report names the pads folded into each. A `pinout` entry for a folded number must name it as
the pad it joins does, and a symbol pin for a folded number is refused ("no pad for pin 4"),
with the pad it joined. A generated footprint whose pads of different numbers overlap gets a
warning; pads are compared outline against outline, so an L-shaped pad's neighbours inside its
bounds are clear. A profile with `footprint.onePadPerLand` set to `false` keeps a pad for each number
instead: it stacks the land once per number with the paste opening on the first, and then a joined
lead and its pad must be one net, through a shared `pinout` letter or pins of the same name.

One number's lands that touch or overlap along an edge are one pad too: an exposed pad and
its `tabs` (a strip's necks, the fingers of TI's routable lead frame pads, an L-shaped corner
lead given as a pad with one tab) and the IPC lead lands that run in to join an exposed pad (a
dfn's drain leads, SOT-89's middle lead and tab) become one polygon pad of their outline, in
every pattern. The outline has square corners, rounded lead lands included. The
paste openings stay as they were. With `footprint.onePadPerLand` set to `false` each piece keeps
its own pad.
[`examples/ti-vqfn-fcrlf-15-vbe.json`](../examples/ti-vqfn-fcrlf-15-vbe.json) shows TI's
VQFN-FCRLF-15: SRC and DRN pads with seven side and three end fingers each, and L-shaped leads 1
and 11.

A turned pad (`rotation` not a multiple of 90, such as the 45° diamond under TI's X2SON-4
DQN0004A) keeps its full size and outline: its land is a polygon pad. The lead lands give way
instead. Each lead land that comes within 0.2 mm of the pad is cut back along the pad's nearest
edge, so a diamond leaves 45° corners on the lands facing it, as the makers draw them. A cut land
becomes a polygon pad. A turned pad can't join leads. The `qfn` and `dfn` bodies draw it turned;
the `soic`, `sop`, `qfp` and `lga` bodies leave it off, and the report says so.

In `qfn` and `dfn` bodies every listed pad is drawn where it is, with its chamfer and corners, and
a joined pad meets its terminals. The template is stricter than the footprint here. A joined pad
must reach each terminal it joins, and any other pad mustn't touch a terminal. Where it refuses
the list, the body is drawn without the pads, with a warning at `package.exposedPads` that says
why. The `soic`, `sop`, `qfp` and `lga` bodies draw one centred pad from the list (as they draw `D2`
and `E2`) without its chamfer or corners. Off-centre or several pads are left off those bodies,
and the report says so.

Each `corners` entry shapes one corner of a pad or terminal as seen from above, for the 3D body.
The IPC lands stay rectangular unless the corner says `"land": true`:

| Field | Meaning |
|---|---|
| `corner` | `top-left`, `top-right`, `bottom-left` or `bottom-right`. |
| `shape` | `chamfer` (cut straight across), `round` (rounded to a radius) or `notch` (a quarter circle centred on the corner, cut out). |
| `size` | The chamfer along each side, or the radius, measured on the nominal size: a `round` radius less than half the shorter side, a `chamfer` or `notch` less than the shorter side (TI's X2SON terminals are bevelled 0.18 on 0.215). |
| `sizeY` | A `chamfer`'s leg along Y where it differs: `size` is then the leg along X. Each leg is less than the side it runs along (Toshiba DFN4D: 0.14 along X by 0.08 along Y). |
| `land` | `true`: the corner shapes the IPC lands too, with the same legs, all scaled down together where a land is too small for them. An exposed pad then keeps its spacing from the lead lands by their shapes. For a pad square to the body with no tabs. |

A corner may be shaped once: a pad's `chamfer` already shapes its `chamferCorner`. Two shaped
corners on one edge must leave some of it straight.

Nexperia's X2SON6 (SOT1255-2) has triangular pads 2 and 5 between chamfered corner terminals. Give
the triangles as exposed pads with two chamfers meeting at the apex, and mark every corner
`"land": true`, so the lands follow the drawing (0.16 mm apart, not the rectangles' 0.075).

Where keeping `MinExposedPadSpacing` from the lead lands would leave an exposed pad's land no size
at all, and its full-size land would touch no other land, it keeps its nominal size and the
drawing's own gap, with a warning naming that gap. A full-size land that would overlap a lead land
is still an error.

Some power QFNs run tie-bar tabs from the exposed pad out to the body edge, sometimes notched
where they meet it (3PEAK QFN3.5X3.5-14-A: 0.75 wide out to E3/2, then two 0.2 mm prongs with a
notch between). Give each piece as a rectangle in the pad's `tabs`: `x` and `y`, its centre from
the body centre, and `width` (X) and `height` (Y). Each must share an edge with the pad or with an
earlier tab, and lie within the body. A notch is the gap between two prongs given as separate
rectangles.

```json
"exposedPads": [
  { "number": "15", "width": { "min": 1.95, "max": 2.15 }, "height": { "min": 1.95, "max": 2.15 },
    "tabs": [
      { "x": 0, "y": 1.1875, "width": 0.75, "height": 0.325 },
      { "x": -0.275, "y": 1.55, "width": 0.2, "height": 0.4 },
      { "x": 0.275, "y": 1.55, "width": 0.2, "height": 0.4 } ] }
]
```

Each tab is a land of the pad's number at the tab's nominal size. It needs no spacing from the
pad's own land, and narrows only where it comes within 0.2 mm of a lead land or another exposed
pad. A tab that no longer meets the pad after that is warned about. The tab lands stop at the
body edge. The `qfn` and `dfn` bodies draw the tabs as one piece with the pad, flush with the edge
where they reach it; the other bodies leave them off, and the report says so.

A tab that is a terminal soldered at the edge takes `"terminal": true`: TI's hot-rod QFN bars and
VIN's L-shaped fingers are examples. Its IPC lands then run out past each body edge it reaches,
by the toe the peripheral leads' lands take beyond the body (0.375 at the nominal level on TI's
3 mm RPA0010A). A terminal tab must reach the body edge at its nominal size.

Some flip-chip QFNs run their VIN, SW and PGND strips under the body from one edge to the other:
a wide strip, with a narrow neck out to the body edge at each end (Rohm VQFN11X3535A). A
terminal can't reach the opposite edge, so give the strip as an exposed pad and each neck as a
tab. The neck that runs out to y = 1.75 on a 3.5 mm body, from a strip 3.2 long and 0.4 wide at
x = −0.325, is `{ "x": -0.325, "y": 1.675, "width": 0.2, "height": 0.15 }`, with its twin at
`y: -1.675`. The body then shows the metal at both edges. Each IPC land pattern draws the strip
and its necks as one pad, which runs out to the edge (one pad per land). A manufacturer land
pattern keeps the pads it lists, except that touching square-cornered pads of one number are
joined the same way.

A part with no edge terminals at all, every pin such a strip or a column with arms out to one
edge (EPC's PQFNs), gives `package.terminals` as an empty list `[]` and each pin as an exposed
pad with its tabs. The pins are numbered by the exposed pads' numbers.
[`examples/epc-epc2366-pqfn-bars.json`](../examples/epc-epc2366-pqfn-bars.json) shows EPC2366: gate
and source columns with arms to the left edge, drain and source bars running edge to edge.

A turned pad takes tabs too. They stay square to the body, given the same way, and each must
overlap the turned outline (or share an edge with an earlier tab). Toshiba DFN5B's centre pad is
a 0.63 square turned 45°, with a 0.20 wide stem running 0.18 out from its corner:
`"rotation": 45, "tabs": [ { "x": 0.4355, "y": 0, "width": 0.18, "height": 0.20 } ]`.
The tab's land is narrowed where it comes within 0.2 mm of the lead lands, which are cut back
beside the turned pad first.

### Terminals placed one by one

Many buck converter DFNs mix terminal sizes and pitches on one side, and run a switch-node strip
out to one end. A `dfn` can list its terminals in `package.terminals` instead of `pinsPerSide`,
`e`, `b` and `L`, and a `qfn` instead of `nd`, `ne`, `e`, `b` and `L`. That also places a qfn whose
pin 1 is not at the top of the left side, or whose sides have different pitches (3PEAK
QFN3.5X3.5-14-A: pins 1 and 14 on the short top edge 1.5 apart, five a side at 0.5). Number the
terminals as the datasheet does. Each terminal runs in from the body edge of its `side` (`left`, `right`, `top`
or `bottom`) and gives:

| Field | Meaning |
|---|---|
| `offset` | Its centre's position along the edge: Y for the left and right edges, X for the top and bottom. |
| `width` | Its width along the edge (b), with tolerances. |
| `length` | Its length in from the edge (L), with tolerances. |
| `number` | Its pad number (default: its place in the list, from 1). |
| `numbers` | For a fused lead, one terminal that is several pins, its pad numbers in place of `number` (Infineon PG-TDSON-8 FL, source pins 1 to 3: `["1", "2", "3"]`). The body draws one bar; every footprint has one pad for it, numbered with the lowest number (see one pad per land). A manufacturer pattern gives the land under the first number. |
| `corners` | Shaped corners for the 3D body, such as pin 1's notch (as for exposed pads). |
| `roundedEnd` | `true` draws the inner end (away from the body edge) as a full half round across the width, for the 3D body, as ST's UDFN-6 rounds pins 2-6. Not with `corners`; the terminal must be longer than half its width. The land stays rectangular. |

```json
"terminals": [
  { "side": "left", "offset": 0.675, "width": { "nom": 1.525, "tol": 0.05 }, "length": { "nom": 0.60, "tol": 0.05 } },
  { "side": "left", "offset": -0.375, "width": { "nom": 0.20, "tol": 0.05 }, "length": { "nom": 0.40, "tol": 0.05 } },
  { "side": "top", "offset": 0, "width": { "nom": 0.20, "tol": 0.05 }, "length": { "nom": 1.50, "tol": 0.05 } }
]
```

Each terminal gets its IPC-7351 land the usual way (Table 3-13 for a `qfn`, 3-14 for a `dfn`), from the body size across its
edge and its own length and width. Where neighbours on an edge are different sizes, each land
widens into the gap between them only up to the gap's midpoint, less half the 0.2 mm copper
gap. Terminals of one size at one pitch give the same lands as `pinsPerSide`. A strip may run
past the body centre, but not to the opposite edge. Both limits are judged at nominal sizes: a
terminal's nominal width may fill its whole edge (an end cap as wide as the body), and a strip
0.70 ± 0.10 long on a 0.80 body stops short of the far edge. The lands are rectangular: a notch in a
terminal (pin 1's R0.15) is drawn on the 3D body only, through `corners`. Exposed pads (`D2` and `E2`, or `exposedPads`) still apply.

The 3D body places each terminal where the list puts it, flush with its edge.

### Pads named by letters

Discretes can name their pads by letter: G, D and S on a MOSFET, B, C and E on a transistor, A
and K on a diode. The symbol is then generic, and the footprint carries the pinout. Give
`package.pinout`: each pad's designator by its position, using the numbers the family gives the
pads (each lead position, and each exposed pad's or tab's number).

```json
"package": {
  "family": "sot-23",
  "name": "SOT-23-3",
  "code": "PO-00001",
  "pinout": { "1": "G", "2": "S", "3": "D" },
  ...
}
```

- **Shared designators.** Several pads may share a designator, and Altium joins them to one
  symbol pin. On a TSOT-23-6 MOSFET, `{ "1": "D", "2": "D", "3": "G", "4": "S", "5": "D", "6": "D" }`
  gives four D pads for the symbol's one D pin. A symbol pin must find at least one pad with its
  designator. A pad designator with no symbol pin is reported as a warning.
- **Designator form.** A designator is 1 to 6 letters or digits (`G`, `D1`, `K`). A position the
  package doesn't have is an error at `package.pinout.<position>`. A pad left out of the pinout
  keeps its number, with a warning.
- **Pin-1 marks.** They stay on position 1, whatever its letter: the dot, the chamfer, and a
  diode's bar across the cathode end.
- **Names.** The pinout, the designators in position order, goes into the footprint and PcbLib
  names, so two pinouts of one package can sit side by side: `AOS SOT-23-3 PO-00001 GSD`,
  `AOS SOT-23-3 PO-00001 GSD-L`, and `PCB - MOSFET - AOS SOT-23-3 PO-00001 GSD.PcbLib`. Every name
  must still fit in 31 characters.
- **The 3D body.** It doesn't depend on the pinout, so it keeps the name without it
  (`AOS SOT-23-3 PO-00001.step`), and every pinout of the package shares it.
- **`footprintName`.** If you give one, it replaces the whole base name, pinout included.

**Polarised capacitors** have A (pin 1, positive) and K (pin 2, negative) pads without being
given a pinout, as diodes do. This covers `moulded-capacitor`, `aluminium-electrolytic`, a
polarised `radial` part and an `axial` part with `params.polarity: "positive-first"`. Their
footprints keep the package's shared name, without an `AK` suffix, whether the pinout is assumed
or given as `{ "1": "A", "2": "K" }`. If the definition's pins are numbered 1 and 2, the pads
stay numbered to match them, with a note saying so. A profile can turn this off with
`footprint.anodeCathodeCapacitorPads: false`.
[`examples/kemet-t491-case-b.json`](../examples/kemet-t491-case-b.json) and
[`examples/wurth-wcap-atg5-860020672005.json`](../examples/wurth-wcap-atg5-860020672005.json)
both come out this way.

### Externally modelled bodies

Where a family's template body is too plain (the `custom` family's box, for example) or there is
no template at all, model the body yourself and name the STEP file in `package.body.model`:

```json
"package": {
  "family": "custom",
  "body": { "model": "models/luxeon-2835.step" }
}
```

The path is relative to the definition file, and the command line reads it from there. The web
service takes the file as a `bodyModel` upload, and the MCP tool as `bodyModelBase64`. The model
replaces the template body in every footprint (the manufacturer's and IPC L, N and M) and is
written as the STEP output. It is embedded as written, read back through the STEP library.

Model it the way the template bodies are built, so it lands right in every footprint:

- in millimetres (a file in other units is measured in them and embedded unchanged);
- in IPC zero orientation, as the footprint is drawn before it is turned to `orientation`. The
  generator turns the model with the footprint, so don't rotate it for `orientation` yourself;
- with the origin at the footprint origin, which is the body centre for every family;
- with Z = 0 on the board surface and +Z up. Leads may reach below the board (through-hole parts).

Turn a drawing's view into IPC zero orientation by rotating it, never by mirroring it. A bottom
view is the top view mirrored.

The generator measures the model's extent and warns at `package.body.model` when it doesn't fit
the package:

- it looks turned a quarter turn;
- it doesn't cover the body (wrong units, origin or orientation);
- it reaches past the body, the lead tips and the through-hole leads at their holes (an axial
  part's formed leads included);
- its underside floats above the board;
- it is taller than the package's `A`, or under half of it.

The report records the file's path, size and SHA-256 and the measured extent, and the manifest's
`package.body` says `"source": "external"` with the same path, size and hash. A template body is
recorded as `"source": "template"`. The body terminals of an external model are not checked
against the lands, so check that each terminal sits on its pad.

You can build a body with the STEP library the generator uses (`shared/OriginalCircuit.Mech.STEP`,
its Modeling and Build projects), so it matches the template bodies' colours and conventions.

### J-lead packages

`soj` and `plcc` use IPC-7351 Table 3-4 (J leads). Give the span over the leads (`E`, and `D`
for a PLCC) and `T`, the length of each lead's contact with the board measured inwards from its
outer face. A PLCC follows IPC-7351's zero orientation for chip carriers: pin 1 is at the centre
of the top side, numbered counter-clockwise, so `ne` must be odd.

An `soj` has a 3D body: J leads coming out at the body's sides, bending down with their outer
faces at `E`, and curling in under the body. Three optional dimensions shape it:

- `Ej`: the spacing of the J curls' inner legs, centre line to centre line. Some drawings call
  the span over the leads E2 and this spacing E; give their E2 as `E` and their E as `Ej`. The
  default is E − c − 1.6.
- `b1`: the lead's width down to the body's underside, B on some drawings.
- `c`: the lead's thickness (default 0.22).

A TSOC's leads are formed in under the body for a low standoff, where a J curl will not fit (ADI/Maxim
21-0382: 0.152 mm). Give `params.leads: "formed-under"`. Each lead leaves the side level, bends
down with its outer face at `E`, runs down the outside and turns in under the body as a flat foot
`T` long. `Ae` is the lead's centre line where it leaves the side (21-0382: 0.926) and `R` the
bends' radius on the centre line; `Ej` and `b1` do not apply. The lands are the J-lead ones.

A `plcc` has no 3D body yet: ask for `pcblib` without `step`.

### Leadless ceramic chip carriers

`lccc` is a ceramic body with castellated terminals on all four sides, such as TI's FK (LCCC-20,
JEDEC MS-004). Each terminal is a plated half-round up the side and a pad `L` in from the edge on
the underside. Pin 1 is at the centre of the top side and the pins run counter-clockwise, so `ne`
(the terminals on the top and bottom sides) must be odd. TI's FK reads 3 2 1 20 19 across the top.
`nd` is the terminals on the left and right sides. `D` and `E` are the body along Y and X, `b` the
pad width and `e` the pitch. The lands are IPC-7351 Table 3-9 castellated lands. The 3D body is
black ceramic with a chamfered index corner and a gold lid, the castellations plated gold. `d`
sets the castellations' diameter (default 0.7 × b) and `A1` how far the pads stand proud (default
0.03).

```json
"package": {
  "family": "lccc", "name": "LCCC-20", "code": "FK",
  "dims": {
    "D": { "min": 8.69, "max": 9.09 }, "E": { "min": 8.69, "max": 9.09 }, "A": { "min": 1.63, "max": 2.03 },
    "e": 1.27, "b": { "min": 0.56, "max": 0.71 }, "L": { "min": 1.14, "max": 1.40 }
  },
  "params": { "nd": 5, "ne": 5 }
}
```

### Ceramic flatpacks

`cfp` is a ceramic dual flatpack, such as TI's CFP-14 W (MIL-STD-1835 GDFP1-F14). Its leads come
straight out of the sides and the user forms them for the board. The dimensions are those of the
`soic` family, with `E` and `L` the leads as formed: the lands are IPC gull-wing lands for them,
and by default the 3D body shows them formed. `params.leads: "straight"` draws the body as
shipped instead, its leads level in the air: `Es` is the span over their tips and `Ae` their
centre line above the seating plane (default 40 % up the body). The lands stay those of the
formed leads, and the report says so.

### Flat-lead power packages

`flat-lead` covers power packages whose flat leads and tabs stand out of the left and right ends
of a moulding, flush with its underside, with their exposed undersides running in under it:
Diodes PowerDI-123 and PowerDI5, Nexperia CFP3 and CFP5, Vishay SMPC. Draw the part with the
leads at the left and right:

- `E1` is the moulding along X and `D` along Y. `E` is the overall length over the lead tips.
- `L` is each lead's exposed underside, measured from its tip. It must reach the moulding, so it
  is at least the stand-out, (`E` − `E1`)/2. A lead may run past the middle (a MicroSMP's
  long cathode pad) so long as it stops short of the lead facing it across the part.
- `A` is the seated height. `A1` is the moulding's standoff (default 0, flush with the leads).
  `c` (lead frame thickness) and `params.draft` (the moulding's side draft in degrees) shape the
  3D model only.

For evenly spaced leads, give `params.leftLeads` and `params.rightLeads`, `e` (pitch), `b` (the
left leads' width) and `b2` (the right leads' width, default `b`). Pin 1 is at the top of the
left side, numbered down the left and up the right. For anything else, such as a tab that is
pin 1, place each lead in `package.terminals` (side `left` or `right`, `offset`, `width`,
`length`) and leave out `e`, `b`, `b2`, `L` and the lead counts. The 3D model numbers the leads
in that order.

A placed lead that widens under the moulding gives its width there as `bodyWidth`, with
tolerances. ROHM TUMD2M's cathode is `b` 0.80 where it leaves the body and `b6` 1.00 underneath:
`"width": 0.80, "bodyWidth": 1.00`. The wider part runs out from the lead's inner end to the
moulding, or `bodyLength` mm out (Toshiba US2H: `"bodyLength": 1.1`, the inner 1.1 mm). The 3D
model draws it one piece with the lead. Every footprint lays a land over it at its nominal size
and joins that land to the lead's own as one pad. The IPC part of the land still follows the
lead's `width`. A manufacturer land pattern keeps the pads it lists.

A long terminal given as a sum of drawing dimensions (PowerDI123's cathode, `L` + `L3` + `L1`)
adds up their tolerances. IPC-7351 places a land's heel from the terminal's inner end at
`E`/2 − `length`, so that stack runs the heel in and can close the gap to the facing land. When
the drawing fixes the inner end more closely, give the terminal `innerTolerance`, the ± tolerance
of the inner end's place: the heel is then calculated from the inner end at its nominal place ±
that, where this leaves more room. The heel goals of Table 3-12 still apply, so short gaps under
the body may still close to the minimum pad spacing at the N and M levels.

The leads stand out `(E − E1)`/2 from each end of the moulding. Where the drawing gives the two
ends different stand-outs (onsemi TO-277-3: the cathode tab 0.25 REF, the anodes 0.35 REF), give
each terminal its `standOut` in mm. Its tip moves from `E`/2 by the difference, keeping `E`'s
tolerance, and its IPC land moves with it. The 3D body draws that lead's tip at `E1`/2 + `standOut`,
running in under the moulding for its `length` less the stand-out.

An exposed pad (`D2` and `E2`, or `package.exposedPads`) may sit off centre. Its `joins` lists the lead
or tab it is one piece with. Name both alike through `package.pinout`, or give their pins the same
name. The IPC lands use
IPC-7351 (2005) Table 3-12 (flat lug leads): the toe beyond the lead tip, the heel in under the
moulding.

One pin's exposed pad may come in several pieces (TO-277A's heat sink and the tie bar along
its far end): list each piece in `package.exposedPads` with the same `number`. Pieces of one pin
keep no spacing from each other, so their lands may touch or overlap, and each keeps clear of the
leads only where no piece joins them. Each piece lays out its own paste grid, less any opening
that would fall on an earlier piece's. A pad or its `tabs` may run out past the moulding as
lead-frame ears: out to the lead tips in X, and out of the long sides in Y as far as the leads
stand out of the ends. The 3D model draws every exposed pad and its tabs, square and plain, each
joined to its leads. Ears stand out of the side wall as bare lead frame. Pads that touch are one
piece of lead frame in the model, so pads of different numbers must not touch.
[`examples/diodes-powerdi5.json`](../examples/diodes-powerdi5.json) shows a PowerDI5: two anode
leads and a cathode tab that is pin 1, joined to the exposed pad.

### Micro-X RF packages

`micro-x` is a small ceramic RF package with one flat strip lead out of each of its four sides, in a
cross, flush with the body's underside (Qorvo/RFMD Micro-X, as on the NBB-300). Draw it with pin 1
the left lead. The others follow counter-clockwise: 2 at the bottom, 3 at the right, 4 at the top.
Because pin 1 is on a side, `orientation.pin1` names a side (`left`, `right`, `top` or `bottom`),
as for a two-terminal part.

- `E` is the span over the left and right lead tips, and `D` over the top and bottom ones
  (default `E`).
- `E1` is the body across its flats, or its diameter.
- `b` is the width of leads 1 and 3, and `b2` of leads 2 and 4 (default `b`).
- `L` is each lead's exposed underside from its tip. It defaults to the lead's length out of the
  body.
- `A` is the overall height, and `c` the lead thickness for the 3D body.
- `params.bodyShape` is `octagon` (the default) or `round`, for the 3D body.

The lands are IPC-7351 flat lugs, as on `flat-lead`. Where the wider leads' lands would come within
the profile's spacing of their neighbours', they are cut back at the heel.
The 3D body is the STEP library's Micro-X: the ceramic body, white alumina, with the gold leads
set flush into its underside. Pin 1's lead tip is cut at 45° on its corner toward +Y. The leads'
reach under the body and the tip chamfer are the template's defaults, since drawings don't give them.
[`examples/qorvo-nbb-300-micro-x.json`](../examples/qorvo-nbb-300-micro-x.json) shows the NBB-300. Its tolerances are
assumed, because the maker's drawing gives none. Without them, each untoleranced dimension is
warned about and treated as exact.

### RF transformers, baluns and splitters

`rf-transformer` covers wound RF transformers, baluns and power splitters such as Mini-Circuits
TC, TCM and TCP and MACOM MABA, MAPD and ETC. These have a ferrite core glued on a base, with
magnet wire run to terminals in two rows at the base's edges. The body is the STEP library's
`RfTransformer` template: the base, the core, its glue, the turns and a wire to each terminal.
Only the outline and the terminals come from the drawing; the core fills the space the lands
leave unless params size it.

- **Layout.** By default the rows are on the left and right, with pin 1 at the top left,
  numbered down the left and up the right.
  - Most of these datasheets draw the rows at the top and bottom, numbered clockwise: pin 1 at
    the top left, 1-2-3 along the top, 6 under 1. Give such a part `params.clockwise: true`. It is
    then laid out as drawn, rows along the top and bottom with pin 1 at the top left, so
    `orientation.pin1` is where pin 1 sits in the tape as usual.
  - `pinsPerSide` (default 3), `omit` and `numbering` (`sequence` or `places`) work as on the
    dual-row families.
  - `unwired` lists terminals with no wire to them (a not-connected pin), for the 3D body.
- **Dims.** These are named relative to the rows, whichever way they lie:
  - `D` is the base along the rows.
  - `E` is the width over the terminals across them.
  - `A` is the overall height (the drawing's maximum).
  - `b` is the terminals' width and `e` their pitch.
  - `L` is their length on the underside, from the outer edge, as drawings dimension it.
  - `c` is the terminal thickness.
- **`params.terminalStyle`** says how the terminals are made. It sets both the land goals and
  the body:
  - `wrapped` (the default): a strip folded round the base's edge and back under it, as on
    Mini-Circuits' plastic bases. This is a three-sided wrap termination like a chip component's,
    so the lands take IPC-7351 Table 3-5: a toe fillet up the strip on the base's edge and no heel
    fillet under the base. The base is `E1 = E − 2c`. Give `E1` or `c` (default 0.1), not
    necessarily both.
  - `castellated`: plated half-holes in a laminate base's edge (MACOM MAPD and MABA). Table 3-9.
    The base is the full width `E`.
  - `gull-wing`: leads out of a moulded base (MACOM MABA-011056). Tables 3-2 and 3-3, by pitch.
    The base's width `E1` is required, and `A1` (default 0.1) is its stand-off.
- **The body.**
  - `body.colour` paints the base only; the core stays ferrite.
  - `body.terminalFinish` (`tin`, `gold` or `silver`) plates the terminals, as on any body. The default is gold on
    a castellated base and tin otherwise.
  - The core and its wire take params: `core` (`binocular` or `ring`) and `coreAxis` (`across`
    the rows, the default, or `along` them). Sizes: `coreLength`, `coreWidth`, `coreRound`,
    `holeDiameter`, `holeSpacing`, `ringWall`, `glueThickness`, `glueSpread`, `wireDiameter` and
    `turns`. Colours (#RRGGBB): `glueColour`, `wireColours` (in turn) and `topHatColour`.
  - The base and terminals take `baseThickness`, `topLength`, `castellationDiameter` and
    `leadExitHeight`.
  - `topHatThickness` (with `topHatLength` and `topHatWidth`) adds a flat pick-and-place cap on
    the core.
- **Pin-1 mark.** The body has none unless `body.pin1Dot` is true or `body.pin1Mark` (`dot` or
  `square`) asks for one. It goes on the top hat, or else on the core. `pin1MarkDiameter` sizes
  it and `pin1MarkAt` places it, in the footprint's frame. `body.pin1Surface` moves it to the base:
  `base-top` (beside pin 1, clear of the lands and glue) or `base-underside` (as MACOM's bottom views
  draw it; `pin1MarkAt` is still seen from above). It gives the part a mark by itself.

[`examples/minicircuits-tcp-2-10-db714.json`](../examples/minicircuits-tcp-2-10-db714.json) is wrapped and clockwise, with
Mini-Circuits' land. [`examples/macom-mapd-011007.json`](../examples/macom-mapd-011007.json) is castellated: a green
laminate with gold terminals.

### Metal-frame capacitors

`metal-frame-capacitor` is a ceramic capacitor of one chip, or two stacked, held between two metal
frames whose feet bend inward under the body (TDK CKG MegaCap, KEMET KPS, Murata KRM). Draw it with
the frames at the left and right; pins 1 and 2 are not polarised and carry no marks. Give `L`,
`W` and `T` over the frames, and `E`, each foot's length under the body from the end (TDK's
"metal-frame width"). The lands are IPC-7351 Table 3-11's inward L-bend lands, as for a moulded
capacitor. `F` is the foot's width across the part, which defaults to `W`. `params.stack` is 1
(default) or 2 for stacked chips (TDK's CKG..N types). For the 3D body, `c` is the frame thickness
and `A1` the chips' standoff above the board. A maker's land pattern goes in
`landPatterns.manufacturer` as usual. The 3D body draws each frame as a plate up the end with its
foot on the board, and the chips between them; the frame is 0.1 thick and the chips stand 0.2 off
the board unless `c` and `A1` say otherwise.
[`examples/tdk-ckg45n-metal-frame.json`](../examples/tdk-ckg45n-metal-frame.json) shows a TDK
CKG45N, two chips stacked.

### DO-218 power diodes

`do-218` covers DO-218AB/AC power diodes and TVS (Vishay SM8S and SM6S, Panjit SM5S, Bourns
15KPA-SD). These have a metal heat-sink plate on the underside and one J-bend lead folded under
the other end. Draw the part as the makers do, with the heat sink on the left and the lead on the
right. The origin is the moulding's centre. Pad 1 is the lead and pad 2 the heat sink (Vishay's
Lead 1 and Lead 2); name them through `package.pinout`.

- `E` is the moulding along X, `D` along Y, and `A` the height.
- `H` is the overall length, from the moulding's left end to the lead tip.
- `D2` is the heat sink's width along Y. It may be wider than the moulding, with ears standing
  out of the long sides.
- `E2` is the heat sink's length along X, and `E3` runs from the moulding's left end to the heat
  sink's right end. The heat sink is set in `E3` − `E2` from the left end.
- `b` is the lead's width, and `L` its foot on the board, measured in from the tip.
- `A1` (the moulding's standoff, default 0.1), `A2` (the lead's top where it leaves the body), `c` (lead
  thickness) and `c2` (heat-sink thickness) shape the 3D model only.

The lead's land uses IPC-7351 (2005) Table 3-4 (J leads). The heat sink lies flat on the board
under the body, which the 2005 standard has no table for, so its land uses Table 3-12 (flat lug),
as a `power-tab` tab does. The drawings' tolerances stack worst case from the moulding's centre,
so the lands come out larger than the makers' own patterns. Give `landPatterns.manufacturer` for
theirs.

A bidirectional part has no polarity marks. For a unidirectional one, set `params.polarised`
to `true` and `params.cathode` to `lead` or `heatsink` (from the datasheet). The silkscreen then
draws a bar at the cathode's end, and the 3D model a band there. The 3D model draws the heat
sink with its ears and the J lead; `A2` defaults to 60 % of `A`.
[`examples/vishay-sm8s-do218.json`](../examples/vishay-sm8s-do218.json) shows a Vishay DO-218AC TVS.

### Crystals and oscillators

`crystal-2` (a pad across each end) and `crystal-4` (a pad in each corner) cover ceramic SMD
crystals, oscillators, TCXOs and VCXOs. Enter the datasheet's top view as drawn:

- `L` runs across the drawing, with pins 1 and 2 along its bottom edge and pin 1 at the bottom
  left. `W` runs up the drawing.
- `Lp` and `Wp` are the pad sizes along `L` and `W`.
- `eL` and `eW` are the pads' centre distances. Drawings give the gaps between the pads, so
  each pitch is the gap plus the pad size.
- `R` (corner castellation radius) and `C` (pad 1's index chamfer) shape the 3D model only. So do the
  seal ring's thickness `Ts`, and the lid's thickness `Tl`, inset from the body's edge `Sl` and corner
  radius `Rl`. A drawing seldom gives these four: scale them from its side and top views, or leave
  them out for typical ones. Abracon's ABM8 is about `"Ts": 0.1, "Tl": 0.08, "Sl": 0.12, "Rl": 0.25`.
- `body.colour` paints the ceramic, black by default. The seal ring is gold and the lid nickel.

A four-pad part is turned a quarter turn clockwise into IPC zero orientation: pin 1 at the top
left, with `L` along Y. `orientation.pin1: "bottom-left"` turns it back to the drawing's view.

IPC-7351 (2005) has no table for these packages. `params.terminations` chooses one:

- `no-lead` (Table 3-14): toe only. The default for four pads, whose gaps are too small for a
  heel.
- `bottom-only` (Table 3-8): toe and heel. The default for two pads.
- `castellated` (Table 3-9): pads that reach castellations.

On a four-pad part, `params.mark` is `dot` (the default) or `none`, for crystals with no
pin-1 dot on the lid.
[`examples/abracon-abs07-32768khz.json`](../examples/abracon-abs07-32768khz.json) and
[`examples/abracon-abm8g-25mhz.json`](../examples/abracon-abm8g-25mhz.json) show both.

### Chip size and the IPC lands

IPC-7351 (2005) has two tables of fillet goals for chips, split by size code: Table 3-5 for 1608
(0603) and larger, Table 3-6 for smaller ones. `params.sizeCode` gives the maker's EIA inch code and
so picks the table:

```json
"params": { "sizeCode": "0603" }
```

- Left out, `L` of 1.5 mm nominal or more takes Table 3-5, and anything shorter Table 3-6. That puts
  every usual 0603 in Table 3-5, the 1.55 mm ones too (Stackpole RMCF0603, Vishay RCS0603). Give the
  code for a part its length would put on the wrong side.
- `chip-resistor` (fuses too), `chip-capacitor`, `chip-inductor`, `chip-coil`, `chip-coil-4`,
  `chip-led` and `chip-diode` take it. It changes nothing on terminals under the part only
  (Table 3-8). `chip-array` always takes Table 3-5.
- It is the inch code, not the metric one. A code whose length is far from `L` is an error.

### Wire-wound chip inductors

`chip-coil` covers wire-wound chip inductors (RF chip coils such as Murata LQW and JELF and
Coilcraft CS). The part is a ceramic former with a flange standing on each terminal and the
winding round the barrel between them, usually under a resin coat. Enter the dimension table
as for a chip part:

- `L`, `W` and `H` are the part, and `T` is the terminal length from each end (Murata's e).
- `W1` is the width over the winding, where it stands out beyond the flanges (Murata's W*).
  The silkscreen and courtyard follow it.
- `c` (terminal thickness), `d` (wire diameter), `F` (flange length) and `Hc` (coat thickness,
  0 for an open winding) shape the 3D model only, as does `params.turns`. Each one left out is
  assumed from the part's size, and the report says so.

IPC-7351 (2005) treats chip inductors as chip parts, so the lands come from Tables 3-5 and 3-6
by default. Set `params.terminations: "bottom-only"` for Table 3-8's lands when the terminations
stay under the flanges. A coil's default name, `INDWW 0402_1005 - 0.6MM`, is kept apart from a
multilayer chip inductor's (`chip-inductor`, `IND …`). The 3D model's terminals stay under the
flanges, and its wire ends aren't run out to them.
[`examples/chip-coil-1005.json`](../examples/chip-coil-1005.json) shows a complete part.

`chip-coil-4` covers four-terminal wound chips: baluns, transformers and common-mode chokes
such as TDK ATB and ACM. Each flange carries two terminals, one at each side. Pins 1 and 2 are
on the left flange, pin 1 at the top. Pins 3 and 4 are on the right flange, pin 4 opposite pin 1.

- `L`, `W` and `H` are the part, and `T` is each terminal's length under its flange.
- `b` is each terminal's width across the flange.
- Place the two terminals with their pitch `e` or the gap `g` between them, but not both. With
  neither, they sit flush with the flange's sides.
- `F` (flange length), `T1` (how far the terminals climb the end face), `P` (a ferrite plate
  across the top, as on the ATB), `W1` (width over the winding), `d` (wire diameter) and
  `params.turns` shape the 3D model only.

The lands come from IPC-7351's chip goals (or Table 3-8 with `params.terminations:
"bottom-only"`), two to a side. Each land is cut back where needed so the two on a flange keep
the profile's minimum pad spacing. The default name is `INDWW4 0805_2012 - 1.3MM`.

### Chip fuses

A ceramic chip fuse, or a square end-block fuse such as Bel Fuse 0680L (2410) or 0678L (3912), is a
`chip-resistor` with `"params": { "kind": "fuse" }`. It is described as a chip fuse and named `FUSE`
(`FUSE 6125-N`). Its 3D body is a white ceramic block, rounded on every edge, with flush silver ends
wrapping back `T` along every side. Give `H` as the block's height (W on a square one). The lands are
the chip calculation's.

```json
"package": {
  "family": "chip-resistor",
  "params": { "kind": "fuse" },
  "dims": {
    "L": { "nom": 6.10, "tol": 0.25 }, "W": { "nom": 2.54, "tol": 0.25 },
    "H": { "nom": 2.54, "tol": 0.25 }, "T": { "nom": 1.50, "tol": 0.15 }
  }
}
```

### Chip arrays

`chip-array` covers resistor and capacitor networks with terminations along both long sides.
Draw the part with its rows vertical and pin 1 at the top of the left row.

- `E` is the width across the rows, `D` the length along them, `e` the pitch and `b` the
  termination width.
- `L` is each termination's length on the underside, in from the edge. Use the underside length,
  which the lands need (YAGEO's W1). An optional `L1` gives the length along the top (YAGEO's B)
  for the 3D model.
- `b1` gives the end terminations, the first and last of each row, a width of their own when
  they are wider than the inner ones (CTS D, YAGEO H, Bourns A', Panasonic A1). In the IPC lands
  an end land that would come closer than the minimum gap to its neighbour keeps that gap and
  grows outward, toward the body end, where it has no neighbour. The 3D model draws the end
  terminations at this width too.
- `params.style` is `convex` (the default), `concave` (terminations in half-round notches,
  sized as castellations by Table 3-9) or `flat` (a flat terminal type such as Panasonic
  EXB18V). Convex and flat terminations are sized as chip terminations (Table 3-5), and both
  are modelled as a flat strip round the substrate's straight edge.

The terminations may meet at their tolerance limits: 2 × `L` max may equal `E` min. Where the
datasheet's tolerances stack past each other (CTS 741X083: C 0.25 ±0.20 under E 1.00 ±0.20), the
longest `L` is taken as half the narrowest `E`, with a warning. Terminations that meet at
nominal are refused.

In the 3D model an end termination that reaches past the body's end (pitch × (n − 1) plus the
end width over `D`, as on Panasonic EXB14V) is cut off flush with the end, so the part still
builds.

### SMD aluminium electrolytics (V-chips)

`aluminium-electrolytic` is a can on a seat plate, with a flat terminal out of each side and pin 1
(positive) on the left. `A` is the plate across the terminals, and `B` its length along them when
it isn't square. `C` is the length over the terminals, `W` their width and `P` the gap between
their inner ends.

The can's top has no vent unless `params.vent` asks for one (`cross`, `y` or `k`; `none` is the
default). Give one only where the datasheet or photos show it. The 3D model prints the negative
side of the top beyond a chord a tenth of the radius from the axis; `params.topMarkInset` (mm)
moves the chord out for a narrower mark, as Chemi-Con prints it.

- **Silkscreen.** The seat plate's outline, with both positive corners chamfered (12 % of `A`, as
  the 3D model has them), and the can's circle (`D`) inside it. Each line is centred on the
  body's edge and broken clear of the pads, so nothing reaches past the plate by more than half a
  line width. The negative side is marked by a filled segment of the can, from a tenth of its
  radius out, where the model prints the can's top dark. It is cut back to the pad clearance,
  and a sliver narrower than a line is left out. There is no separate polarity bar. The assembly
  layer draws the chamfered plate and the can.
- **Anti-vibration form.** Set `params.antiVibration` for the anti-vibration version (KEMET code
  V, Panasonic, Nichicon, Würth). The can stands in a taller holder with posts at its corners,
  and has four dummy terminals, one either side of each terminal's outer end. They are soldered
  but not connected.
  - `J` is the dummies' span across one pair (KEMET's J). `Wd` and `Ld` are each dummy's width
    and length, and `Sd` the gap between the pairs' inner ends. Left out, they take the 3D model's
    defaults (see the reference). `Hh` sets the holder's post height, for the model only.
  - The IPC patterns land the dummies as flat lugs, with the profile's toe, heel and side, as pads
    `MP`. A dummy land closer than 0.2 mm to its terminal's land (the dummies often sit 0.15 mm
    beside the terminal) is merged into it, and the terminal's land grows to take it in. An info
    says which happened.
- **Naming.** The default name ends " AV": "CAP ALSMD 10.3X10.8 H10.4 AV" for KEMET A783 MN (a
  plate 10.3 across and 10.8 along is named without units, to fit Altium's 31 characters).

### Ball grid arrays

A `bga` package is a matrix of balls rather than rows of leads. Read the drawing from above,
with ball A1 at the top left:

- Rows are lettered from the top down (A, B, C, … without I, O, Q, S, X and Z; then AA, AB, …).
- Columns are numbered from the left.
- `E` is the body along X (across the columns) and `D` is the body along Y (down the rows). A
  drawing may letter them the other way round, so check it against the top view.
- `params.rows` and `params.columns` give the full matrix. `omit` lists the empty places, as
  names (`"E5"`) or rectangles (`"D4:K11"`).
- `staggered: true` describes a staggered (hexagonal) array: give the grid at the stagger's half
  pitch (`e` across the columns, `eD` down the rows), and balls sit only at alternate places,
  chequerboard fashion from A1 (A1, A3, …, B2, B4, …). `b` is checked against the nearest ball.
  `staggerStart: "A2"` starts it on the other phase, where row A sits on the even columns and
  A1 is empty (A2, A4, …, B1, B3, …; ST WLCSP-208 B0KC).
- The grid is centred on the body. Where the drawing places it off centre, `F` gives column 1's
  centre from the body's left edge and `G` row A's centre from its top edge (ST's F and G); the
  footprint's origin stays at the body centre, so the pads move with the balls.
- `kind: "wafer-level"` models a bare die (WLCSP, DSBGA) instead of a moulded package on a
  substrate. On a die with balls, `A3` is its backside coating over the die (`A2`), as Renesas
  draws it (A3 REF): give it so A1 + A2 + A3 reaches `A`.
- A moulded part's `A2` is its whole body, substrate and mould cap together. Where the drawing
  gives them apart, as ST does (substrate `A2`, mould `A4`), give both: with `A4`, `A2` is the
  substrate alone, and the 3D body stands an `A4` cap on an `A2` substrate.
- `kind: "lidded"` draws a flip chip under a metal lid (FCBGA: TI ALV0441A, AMC0441A) and
  `kind: "bare-die"` one with its silicon bare on the substrate. `Dc` × `Ec` is the cap's, lid's or
  die's foot on the substrate, `Rc` its corner radius in plan and `params.capDraft` its side draft
  (degrees); a moulded cap takes them too (an overmoulded PBGA's cap smaller than the substrate).
  A lid with a stepped flange gives the flange's thickness `Tf`, and optionally its raised top
  `Dt` × `Et`. Left out, each takes the template's typical value, and the report says so.
- A window (board-on-chip) BGA, such as a DDR4 or LPDDR FBGA-96, has an encapsulant strip down
  the underside between its ball fields, over the bond wires: `Ws` is its width, `Hs` how far it
  stands proud of the substrate (under `A1`), `Ls` its length along Y and `Xs` its centre in X.
  Micron FBGA-96: `Ws` 1.8, `Hs` 0.155. These change only the 3D body.
- `terminals: "pillar"` stands the part on copper pillars instead of solder balls, as TI's
  PowerWCSP does. `b` is then the pillar's side, `A1` its height (required), and `R` its corner
  radius (default 0.15 × `b`, 0 for square). IPC-7351's ball lands (Tables 14-3 and 14-5) are
  for collapsing balls, so a pillar part takes the manufacturer's land pattern only: give
  `landPatterns.manufacturer`, for example `padWidth` 0.2 with `shape: "roundrect"` for rounded
  square lands. Where each pillar stands on a solder cap, give the cap's height as `A3`, within
  `A1` (the pillar then rises from the cap to A1), and optionally its diameter as `b1` (default
  `b`). The 3D body draws the caps.
- `terminals: "bump"` is for flat bumps that do not collapse, as on EPC's dies. `b` is the bump's
  width and `A1` its height (required), and the 3D body draws each bump as a low round post, or
  with `bumpShape: "ball"` as a dome: a sphere `b` across resting on the board, cut off at the
  body `A1` up (EPC2040's domed bumps), so `A1` must be no more than `b`.
  IPC-7351 (2005) sizes ball lands for collapsing balls only, and notes non-collapsing
  terminations (14.1.1) without giving them land goals. So a bump part also takes the
  manufacturer's land pattern only.

```json
"package": {
  "family": "bga",
  "name": "UFBGA-64",
  "code": "A019",
  "dims": { "D": 5.0, "E": 5.0, "A": { "max": 0.6 }, "b": { "min": 0.23, "nom": 0.28, "max": 0.33 }, "e": 0.5 },
  "params": { "rows": 8, "columns": 8, "omit": ["D4:E5"] }
}
```

The IPC lands are round, sized from the nominal ball diameter by IPC-7351 (2005) Tables 14-3
and 14-5. The nominal level uses the nominal land. The least and most levels use the land at
least and maximum material condition. A ball the tables don't list takes the nearest listed
ball's reduction, and that ball's spread from its least to its most material land. A land
that would come nearer its neighbour than the profile's minimum pad spacing (0.2 mm) is cut down
to keep it, and the report says so: a 0.26 mm ball at 0.4 mm pitch (NXP 98ASA00676D) takes 0.20
lands at the nominal and most levels rather than 0.21. IPC-7351
gives no courtyard for area arrays, so the profile supplies one (0.25 mm at the nominal level).

### Bumped dies

A `die` is a bare die mounted face down on round bumps and stadium-shaped solder bars, as EPC's
eGaN FETs are. `E` is the die's width (X), `D` its length (Y), `A` the seated height, `A1` the
bump height (required), and `A2` the die's thickness (default A − A1).

Give each terminal in `package.bumps`, in IPC zero orientation from the die centre:
- a round bump: `number`, `x`, `y` and `width` (its diameter);
- a bar: also `length` (overall, its rounded ends included) and `rotation` (degrees
  anticlockwise from lying along X; 90 lies along Y).

Several bumps may share a pad number. Each must lie on the die, clear of the others.
`params.bumpShape` draws the round bumps `flat` (low flat-topped bumps, the default) or as
solder spheres (`ball`); bars are always flat. The 3D body is a plain silicon block on its bumps
and bars. `package.body.pin1Dot: true` paints an orientation dot on its top, at the corner
nearest pad 1, as EPC marks the gate; `params.markPad` names another pad to mark.

IPC-7351 (2005) gives no land goals for bumped dies or solder bars: its area-array lands are for
collapsing balls on a grid. So a die takes the manufacturer's land pattern only. Use explicit
pads, with `obround` pads turned like the bars for stadium lands, and `maskOutline` where the
lands are solder-mask-defined. See
[`examples/epc-epc2215-die.json`](../examples/epc-epc2215-die.json).

```json
"package": {
  "family": "die",
  "dims": { "D": 1.6, "E": 4.6, "A": { "max": 0.675 }, "A1": 0.12, "A2": 0.518 },
  "bumps": [
    { "number": "1", "x": -2.0, "y": 0.5, "width": 0.275, "length": 0.45, "rotation": 90 },
    { "number": "2", "x": -2.0, "y": -0.375, "width": 0.275, "length": 0.70, "rotation": 90 }
  ]
}
```

### Chip LEDs

A `chip-led` is a chip LED: a substrate with terminations at its ends, under a moulded lens.
Read the drawing's top view with the lens up. `L` is the length (X), `W` the width (Y), `A` the
overall height and `T` the length of the terminations underneath. The optional dimensions shape
the 3D body: `S` is the substrate thickness, `T2` the termination length on the lens face, `d`
the end notch diameter, `c` the coat over the lens, `L1` and `L2` the lens's base and top
lengths, `W1` its width, `R` its rounding and `M` the bottom mark's size. `G`, where the drawing
states it, is the gap between the two ends' terminations on the face that solders (the
underside, or the lens face on a reverse-mount part); it sets the IPC lands, as a chip's does.

`params.mounting` says how it sits on the board:

| Mounting | Lands | Notes |
|---|---|---|
| `top` (default) | IPC-7351 chip lands (Table 3-5 or 3-6, [by size](#chip-size-and-the-ipc-lands)), or Table 3-8 for pads underneath only (`wrapRound: false`). | The lens faces up. |
| `reverse` | IPC-7351 has no rule for these. The chip rule is applied to `T2`, the terminations on the lens face, which solder like a chip's do when it is turned over. The report says so. | The lens hangs through a hole in the board: `boardHole` is required and `wrapRound` must be true. |
| `right-angle` | Only the manufacturer's land (`landPatterns.manufacturer`), with a note in the report. IPC-7351 has no rule for parts that solder by the edges of their terminations. | The part stands on its edge, with the lens facing −Y. Only the terminations that reach the board edge get pads. The courtyard covers L × A. |

By default pin 1 is the cathode, on the left, and the pads are named `K` and `A`.
`anodeFirst: true` numbers the anode first (pads `A`, `K`). The cathode's end is marked on the
silkscreen and the assembly drawing whichever side it is on: a bar on a top or reverse-mount
part, the pin-1 dot and chamfer beside the cathode's pad on a right-angle one.

A multi-colour part lists its terminations in `package.terminals`, as drawn. Each one gives:

| Field | Meaning |
|---|---|
| `side` | `left` or `right`: the end it is on. |
| `offset` | Its centre's position along that end (Y). |
| `width` | Its width along the end. |
| `castellation` | `middle` (default), `corner` or `none`: the half-hole in the end the termination is plated into. |
| `number` | Its pad number (default: its place in the list, from 1). |

The terminations take their length from `T` (and `T2`), so they don't give a `length`.
`params.pinFunctions` names each one in pin order (`["A", "R", "G", "B"]`). Distinct short
names become the pad names; otherwise the pads stay numbered and the report says why. Where
the drawing puts pin 1 elsewhere, `params.rotation` (0, 90, 180 or 270, counter-clockwise)
turns the part so pin 1 sits at the top left, as IPC-7351 places it.

```json
"package": {
  "family": "chip-led",
  "dims": {
    "L": { "min": 0.90, "nom": 1.00, "max": 1.10 }, "W": { "min": 0.90, "nom": 1.00, "max": 1.10 },
    "A": 0.65, "T": { "nom": 0.29, "tol": 0.03 }, "S": 0.30, "d": 0.20
  },
  "terminals": [
    { "side": "right", "offset": 0.355, "width": 0.29, "castellation": "corner" },
    { "side": "right", "offset": -0.355, "width": 0.29, "castellation": "corner" },
    { "side": "left", "offset": -0.355, "width": 0.29, "castellation": "corner" },
    { "side": "left", "offset": 0.355, "width": 0.29, "castellation": "corner" }
  ],
  "params": { "pinFunctions": ["A", "R", "G", "B"], "fill": "diffused", "rotation": 90 }
}
```

A reverse-mount part's `boardHole` is the hole the lens hangs through, given as the land pattern
drawing shows it from the top of the board. It is turned with the part. A `custom` part takes
one in the same form.

| Field | Meaning |
|---|---|
| `shape` | `rectangle` (default), `round` or `slot`. |
| `width`, `height` | Its size along X and Y. |
| `x`, `y` | Its centre's offset from the body centre (default 0). |
| `outline` | A shaped hole's corners in order, each `[x, y]` measured from `x`, `y`, in place of `shape`, `width` and `height`. One simple polygon, convex or not (3 to 256 corners, no crossing edges). |

A cut-out that isn't a rectangle, circle or slot is given by its `outline`. JST's PA bottom-entry
headers need a T: a 12.4 × 5.5 rectangle with a 5.5 × 1.5 notch in the middle of the side away
from the pins (BE05B-PASK). It is cut as one region, and pads are checked against its real shape,
so a pad beside the notch is not taken to be in the hole:

```json
"boardHole": { "outline": [[-6.2, -2.75], [6.2, -2.75], [6.2, 2.75], [2.75, 2.75], [2.75, 4.25], [-2.75, 4.25], [-2.75, 2.75], [-6.2, 2.75]] }
```

The hole is cut through the board as an Altium board cutout region, and outlined on the assembly
layer. The courtyard takes it in. The IPC lands are trimmed at the heel so the copper stops at
its edge, as the makers' patterns draw it, and the report says by how much. A manufacturer's
land that reaches into the hole is an error. The 3D body stands with its lens below the board,
at a negative standoff.

Footprint names follow IPC-7351's `LEDC{L}{W}X{A}` pattern, such as `LEDC1608X80`, with `-RV`
for reverse-mount and `-RA` for right-angle parts, and `-3` or `-4` for more than two
terminations.

The examples show each mounting:
[`chip-led-0603.json`](../examples/chip-led-0603.json),
[`chip-led-reverse-3412.json`](../examples/chip-led-reverse-3412.json),
[`chip-led-right-angle-3210.json`](../examples/chip-led-right-angle-3210.json) and
[`chip-led-rgb-1010.json`](../examples/chip-led-rgb-1010.json).

#### Lens colour

An LED's 3D lens takes the colour of its emitters, given as `package.emitters`: one colour per
emitter, from `red`, `orange`, `amber`, `yellow`, `yellow-green`, `green`, `blue`, `violet`, `uv`,
`ir` and `white`. It works on `chip-led` (every mounting), `plcc-led` and a through-hole LED drawn
as a `radial` part.

```json
"package": { "family": "chip-led", "emitters": ["red", "green", "blue"], ... }
```

- With `fill: clear`, the lens is a translucent tint of the colour. With `fill: diffused`, it is
  the same hue, paler and more opaque. In the PcbLib the tinted lens is a 3D body of its own
  (`<model> lens.step`), at opacity 0.5 when clear and 0.75 when diffused, because Altium sets
  opacity per body and ignores a STEP file's transparency. The rest of the part stays one opaque
  body. The standalone STEP file keeps the whole part in one model, for MCAD. A white emitter, or `fill: phosphor`, keeps the phosphor
  yellow, as do white bands in a multi-colour part. `ir` is a dark, nearly black tint, and `uv`
  is violet.
- Different colours stripe the lens, one equal share per emitter, across its longer side in plan:
  from −X to +X, or from +Y down when the lens is longer along Y. Neighbours that look the same
  join into one band, so two greens give a plain lens.
- `package.emitterAxis` (`x` or `y`) sets the axis the bands run along, for a square or round lens
  whose dice sit in a column along the other axis. The order along each axis stays the same:
  from −X to +X, or from +Y down. It needs `package.emitters`.
- List the emitters in the order they sit across the lens. Where the drawing shows no order,
  follow the order of `params.pinFunctions` or `package.terminals`. The list doesn't have to
  match the pins one for one: a common-anode RGB part has four pins and three emitters.
- A `radial` part with emitters is drawn as a plain cylinder in the colour (diffused), not as an
  electrolytic can, even when polarised; `style: electrolytic` with emitters is an error.
- The colours live in the STEP library's palette (`Palette.LedLens`), which a hand-written body
  can use too: `LedLensBands.Split` splits any lens solid into the same bands. Its `axis` argument is the same
  as `emitterAxis`. A supplied model (`package.body.model`) with a translucent lens gets the same
  treatment in the PcbLib: its translucent solids become a body of their own, one per transparency,
  at one less that transparency. A file whose structure can't be split stays one body, and the
  report says why.

### Chip diodes

`chip-diode` covers lead-less chip diodes (KYOCERA AVX SD0805, Comchip CDBU): a laminate or
moulded block with a termination at each end and a cathode band, but no lens. It is read and
landed as a top-mounted `chip-led` is:

- `L`, `W`, `A` and `T` as for a chip LED, with these optional dims:
  - `T2`: the top length.
  - `G`: the drawing's terminal gap.
  - `b`: the termination width across Y, centred (default `W`). The 3D body only: the lands
    still follow IPC's chip rule on `W`.
  - `d`: castellations (default none).
  - `c`: plating.
  - `B`: the cathode band printed across the top (default 0.15 `L`, 0 for none).
  - `B1`: the band's offset from the cathode end (default the top termination plus 0.05). The
    band must end by the middle of the top.
  - `M`: the bottom mark, which `params.bottomMark` turns on (default none).
- IPC-7351's chip rule (Tables 3-5 and 3-6), or Table 3-8 with `params.wrapRound: false`.
- Pin 1 is the cathode on the left, its pads named K and A (`anodeFirst` and `pinFunctions` as
  for a chip LED), with the cathode bar on the silkscreen.

The default name is IPC-7351's `DIOC` (DIOC2012X100 for 2.0 × 1.25 × 1.0), and the footprint
description starts "Chip diode". The 3D body is the STEP library's chip diode: an opaque block with
the terminations and the band. There is no lens, emitter colour, board hole or mounting.

### MELF and MiniMELF

`melf` covers cylindrical end-cap parts (MiniMELF / SOD-80 diodes, MELF resistors): `L` the
overall length, `D` the diameter and `T` each end cap's length, lying along X with pin 1 on the
left. The lands follow IPC-7351 Table 3-7. `params.polarised` makes pin 1 the cathode, marked
on the silkscreen.

The 3D body is the STEP library's MELF: a cylinder with a tin cap at each end and, when
polarised, a cathode band beside pin 1's cap. `B` sets the band's width (default 0.15 `L`); it
must stay in the cathode half, and is ignored, with a warning, on a part that isn't polarised.
`params.material` is `glass` (translucent amber with a black band, the default when polarised)
or `plastic` (opaque, the default otherwise). `body.colour` paints the body, tinting glass, and
`body.stripeColour` paints the band. In the PcbLib, glass becomes a body of its own at 0.6
opacity. Resistor colour rings aren't drawn.

### PLCC and mid-power LEDs

A `plcc-led` is a moulded LED (2016, 2835, 3014, 3030 and their kind): a white or black housing
with a reflector cup in its top, on two lead-frame pads flush with its underside. The two pads
often differ in size, the cathode's usually the larger. Read the drawing's top view with the pads
along X, pin 1 on the left; a bottom view is mirrored left to right.

| Dimension | Meaning |
|---|---|
| `L`, `W`, `A` | The body's length (X), width (Y) and height. |
| `T1`, `b1` | Pin 1's pad (on the left): its length along X from its outer end, and its width along Y. |
| `T2`, `b2` | Pin 2's pad (on the right). They default to `T1` and `b1`. |
| `L1` | The pads' span, outer end to outer end, when they stop short of the body's ends (default `L`). |
| `G` | The gap between the pads, where the drawing states it. It replaces the L1 − T1 − T2 stack where larger. |
| `C`, `C1`, `R`, `H1` | For the 3D body: the cup's opening along X (its diameter when round) and Y, its corner radius or chamfer, and its depth. |
| `c`, `M` | For the 3D body: the lead frame's thickness, and the polarity mark's size. |

The parameters are `anodeFirst` (pin 1 is the anode, so the cathode is on the right), `cavity`
(`rounded`, the default, `round` or `chamfered`), `fill` (`phosphor`, the default, `clear`,
`diffused` or `none`), `housing` (`white` or `black`) and `mark` (`cut`, a cut corner at the
cathode end and the default, `dot` or `none`). The pads are named `K` and `A`.

The pads solder on the underside only, so the IPC lands use the bottom-only rule (Table 3-8). The
standard works a two-terminal part's lands from the gap between its terminals, as if they were
alike. With pads of different lengths the gap is off centre: on a 2835 the cathode pad runs past
the body centre. So each end's lands are worked from the centre of the gap, where the equations
see the real gap at both ends, and the toes still land at the ends of the span. The report notes
it. Table 3-8's heel goals are large: on a gap under about 0.6 mm the lands meet the 0.2 mm floor
at every level, which is the standard's answer, and the manufacturer's pattern is then usually the
better footprint.

The pads run past the body's ends, so the cathode bar beyond the cathode pad would lie outside a
courtyard drawn round the body and pads. This family's courtyard takes in the silkscreen as well
(the profile's `courtyardSilkscreenFamilies`).

Give the package a `name`: IPC-7351 gives these parts no naming pattern. The example
[`plcc-led-2835.json`](../examples/plcc-led-2835.json) is a 2835 with a large cathode pad and
the manufacturer's pattern beside the IPC levels.

### Through-hole parts and connectors

IPC-7351 covers surface-mount land patterns only, so the through-hole `pin-header`, `radial`, `axial`,
`to-220`, `to-92`, `dip` and `custom` families have one footprint: the manufacturer's land
pattern, with no IPC density levels. A `landPatterns.manufacturer` is required, except for
`dip`, `to-220`, `to-92`, `radial`, `axial` and through-hole `pin-header`, which fall back on the
profile's through-hole rule. The rule takes the hole from the lead: its largest diameter (a round
lead) or diagonal (a flat one) plus 0.30 mm. The pad is the hole
plus a 0.35 mm ring on each side, both rounded up to 0.05 mm, with pin 1 square. The report says
when the rule was used.

A profile can give through-hole parts density levels, as surface-mount parts have.
`footprint.throughHoleLevels` lists three levels, `least`, `nominal` and `most` in that order.
Each level gives:

- `holeAllowance`, the hole over the lead's largest size;
- `annularRing`;
- `courtyard`;
- `source`, the document, revision and page its values come from;
- optionally `minAnnularRing` and `grid`.

With the table, every part that falls back on the through-hole rule (`dip`, `to-220`, `to-92`,
`radial`, `axial` and a through-hole `pin-header`) gets `-L`, `-N` and `-M` land patterns. Each
is sized as the rule sizes it, from that level's values. The manufacturer's pattern, when given,
sits beside them under the bare name.

The built-in profile (v100 on) has the table the owner chose, from the PCB-3D.com tutorial "How
to calculate PTH hole and pad diameter sizes according to IPC-7251, IPC-2222 and IPC-2221
standards?" (retrieved 2026-12-22). The project has no copy of those standards, so the values
are not verified against them:

| Level | Page's level | Hole over the lead | Ring each side | Courtyard |
|---|---|---|---|---|
| `least` | C (reduced) | 0.15 | 0.25 | 0.10 |
| `nominal` | B (standard) | 0.20 | 0.30 | 0.25 |
| `most` | A (preferred) | 0.25 | 0.35 | 0.50 |

The page attributes the hole allowance to IPC-2222. Its pad is the hole plus twice a 0.05 mm least
ring plus a fabrication allowance of 0.40, 0.50 or 0.60 mm, which it cites to IPC-2221: the ring
column is half of that sum. The page gives no courtyard, so each level takes IPC-7351's
surface-mount excess. Holes and pads round up to 0.05 mm, and a flat lead's size is its diagonal.
The least ring where pads are narrowed along a pitch is 0.05 mm. A 0.55 mm round lead gets 0.70,
0.75 and 0.80 mm holes with 1.20, 1.35 and 1.50 mm pads. To keep one land pattern, give a profile
with `"throughHoleLevels": null`.

At a fine pitch (1.27 mm TO-92 leads, a 1.27 × 1.27 header grid), a level's round pads too big for
the pitch are narrowed along each crowded axis to the pitch less the profile's pad spacing: obrounds
along a row, smaller round pads on a grid. They keep at least the level's least ring (0.05 mm) around
the hole. A level whose hole leaves less than that takes the least level's holes and pads, keeping its
own courtyard, and the report says so.

A `custom` part takes the levels too when its drilled pads have a lead size: `package.dims.b` (the pin's
largest size, a round pin's diameter or a flat one's diagonal) for every plated round hole, or a
manufacturer pad's own `lead`, which wins over `b`. Each level keeps the maker's pad places and shapes:
a levelled hole is the lead plus the level's allowance, its copper the hole plus the ring each side,
an obround keeping its elongation. An offset hole (`drillOffset`, a pin-in-paste pad) keeps its
offset, and its pad grows where needed to keep the ring round the hole. Surface pads, slots and
pads without a lead stay as the maker gives them. A mixed-mount `pin-header` (surface-mount and through-hole rows together) keeps
the maker's pattern only.

In the 3D body, a through-hole part's leads end 3.0 mm below the board, as they are cut on a
finished board, not at their length as supplied. A shorter given tail is kept, so a DIP with
`L` 3.18-3.81 ends at 3.0 and one with `L` 2.5-2.9 at 2.7. This applies to `radial` and
`custom` (`L`), `axial` (`L1`), `to-220` (`L` - `L1`), `to-92` (`L` from the body's underside,
so the leads end 3.0 mm below the board wherever the body stands) and `dip` (`L`). A
`pin-header`'s tails keep their given length `L`, because a header is made with the tail it
is soldered with.

- **`pin-header`.** Breakaway pin headers (Würth WR-PHD, Samtec TSW/TSM, Harwin M20, Sullins) and straight
  sockets. The 3D model is the STEP library's header: square posts with chamfered ends through an
  insulator notched between columns.
  - `params.pins` is the number of pins in each row. `params.rows` is the number of rows
    (default 1).
  - `params.numbering` is `zigzag` (pins 1 and 2 side by side, the default), `rows` or `dip`.
  - In IPC zero orientation each row runs down Y, with row 1 on the left and pin 1 at its top.
    The origin is the centre of the pin grid. `orientation.rotation` turns the footprint to match
    the drawing (`90` puts pin 1 at the bottom left with pin 2 above it).
  - `e` is the pitch, `eR` the row pitch when it differs, and `b` the square post. `D` is the
    insulator's length along the rows (default pins × `e`). `A1` raises the insulator off the
    board.
  - `params.style` is `vertical` (the default) or `right-angle`:
    - Vertical: `A` is the height to the post tops, `A2` the insulator's top, and `E` the
      insulator's width across the rows (default rows × `eR`).
    - Right angle: the insulator lies to the right of the holes, its posts pointing right. `A` is
      the insulator's top above the board and `E` its depth along the posts (default 2.54).
      `L2` runs from the nearest holes to the insulator's rear (default 1.5), and `L1` is the
      posts' length beyond its front (default 6.0). The holes nearest the insulator are the last
      row, so with two rows pin 1 is in the outer row. The silkscreen and assembly drawings show the
      insulator and each place's posts as seen from above. That is the tail from the farthest row back
      to the insulator's rear, and the mating post from its front to the tip, `b` wide and chamfered
      like the 3D body's. Two rows' posts at one place are drawn once. The silkscreen keeps clear of
      the pads; the assembly drawing is whole. The courtyard takes in the posts' tips as well. A
      vertical header's posts lie within their pads, so it shows only the insulator.
      `R` sets the pins' bend behind the insulator, at their centre line, for the 3D model (default
      the post size, or tighter to land on a foot). It must be over half the post; a vertical header
      refuses it.
  - `params.mount` is `through-hole` (the default) or `smd`:
    - Through-hole: `L` is the tails' length below the board, kept as given. The pads are the
      manufacturer's (`padWidth` the diameter, `drill` the hole), or else the profile's
      through-hole rule sized from the post's diagonal.
    - Surface mount (one or two rows): each post ends in a foot on the board. On a vertical
      header, one row's feet alternate, pin 1's to the right, and two rows' feet run outward.
      `E1` is the span over the feet's tips (default the insulator's width plus 2.0), or give
      `L3`, each foot's length from its post's centre. On a right-angle header, one row's feet
      run left, away from the insulator. Two rows' feet run outward, so the last row's feet run
      toward the insulator and must stop short of its rear. `L3` defaults to 1.0 there. The
      lands are IPC-7351 gull-wing lands at the three density levels. Each foot's flat runs
      from its post's outer face to the tip, and the heel is not clipped at the insulator's
      edge, because the feet start under it. The manufacturer's pads may be given as well:
      `padWidth` along the row, `padLength` out along the foot, and `rowSpacing` between the
      two columns of pads' centres.
    - `params.footDirections` turns each surface-mount row's feet, row 1 first: `left`, `right`
      or (one row only) `alternating`. A single row run to one side, as Sullins VWTD, keeps IPC
      lands on that side. Feet turned in under the header, such as Harwin M22-543's two
      right-angle rows both running away from the insulator, make the footprint the
      manufacturer's pattern only.
    - `Rf` bends each post (or right-angle leg) round into its foot, at the lead's centre line
      (default a sharp corner). It must be over half the post and under the foot's length. A
      vertical header then stands its insulator above the bends: `A1` defaults to b / 2 + `Rf`.
  - `params.rowMounts` gives a mixed header (Samtec -MT, TSM -TM) its mount row by row, row 1
    first, for example `["smd", "through-hole"]`. Give it in place of `params.mount`. Only the
    first and last rows may be `smd`, with their feet running outward. A mixed header's
    footprint is the manufacturer's, given pad by pad in `landPatterns.manufacturer.pads`, with
    a `drill` on each through-hole row's pad.
  - `package.body.matingFinish` and `package.body.tailFinish` plate the posts differently where
    they mate (above the insulator, or in front of a right-angle one) and on the tails, bends and
    feet. Harwin plates gold where its contacts mate and tin on the tails. Each defaults to
    `terminalFinish`, or gold.
  - `package.holes` gives the non-plated holes for the insulator's locating pegs (Harwin M20-875,
    M22-530; Sullins guide posts), and each hole's `peg` (`diameter` at most the hole's, `length`
    below the insulator, optional `tipChamfer`) moulds the peg into the 3D body. The holes appear
    in every land pattern.
  - A vertical header may carry a pick-and-place cap (Harwin M20-877…P). `Dc` is its length
    along the rows, `Ec` its width across them, and `Ac` its top above the insulator's top.
    These three are given together. `Tc` is the plate's thickness (default: down to the post
    tips). `bc` is the width of a T-section stem standing on the insulator (default none). The
    cap's top sets the part's height, and the courtyard takes in the plate.
  - Dimensions that don't fit the kind of header are refused: `A2` on a right-angle header, `L`
    on a surface-mount one, `E1` and `L3` on a through-hole one, `L1` and `L2` on a vertical
    one, and the cap on a right-angle one.
  - [`examples/wurth-wr-phd-61301021121.json`](../examples/wurth-wr-phd-61301021121.json) shows a
    complete header.
- **`radial`.** Cylinders standing on the board, such as electrolytic and film capacitors.
  - The two leads lie along X, `e` apart, with pin 1 on the left.
  - `params.polarised` marks pin 1, which is the positive lead. Its pads are named A and K (see
    [Pads named by letters](#pads-named-by-letters)).
  - The silkscreen and assembly outlines are circles. Where the holes sit at the can's edge, the
    silkscreen circle is broken into arcs clear of the pads.
  - The 3D model of a polarised part is an aluminium electrolytic can: a printed sleeve with a
    stripe over the negative lead (K), a rolled groove near the base and a rubber seal. It has no
    vent in the top unless `params.vent` asks for one (`cross`, `y` or `k`; `none` is the
    default): give one only where the datasheet or photos show it. `Hs` sets how far
    the seal sits up inside the sleeve. `package.body.colour` paints the sleeve and
    `package.body.stripeColour` the stripe. `params.style` is `electrolytic` or `plain` (a plain
    cylinder, the default when not polarised). A bipolar can (`style` electrolytic, not polarised)
    has no stripe; `params.stripe` is `none`, `negative`, `both` (a stripe over each lead, as
    some bipolar cans are marked) or `top` to choose. `top` marks a laminated-case can (Rubycon
    CZH and the like) with a printed segment of its top on the negative side and no stripe;
    `params.topMarkInset` (mm) sets that segment's chord's distance from the axis (default a
    tenth of the radius). `package.body.markColour` paints the segment; `stripeColour` paints only a
    stripe.
  - Through-hole polymer capacitors are bare aluminium cans with no sleeve: give `params.can` as
    `bare`. The can is satin aluminium, with a flat top out to its rounded edge, a crimped neck near
    the base, and below it the can's rolled end with the rubber seal set back inside. A polarised
    one has the printed segment on its top, so `stripe` is `top` (or `none`):

    ```json
    "params": { "polarised": true, "can": "bare", "topMarkInset": 1.0 },
    "body": { "markColour": "#C0282D" }
    ```

    Its sizes follow the diameter, and each can be given in mm: `package.body.topRound` (the edge,
    default 6 % of `D`, from 0.3 to 0.8), `params.crimpDepth` (6 %), `params.crimpHeight` (the
    neck's narrowest part above the base; just over the rolled end), `params.rimWidth` (the rolled
    end seen from below, 9 %) and `Hs` (how far the seal is set back, 6 %). The defaults are
    judged by eye from product photos, so give a size where the drawing has it.
    `package.body.colour` paints the can. `vent` and formed leads work as on a sleeved can.
  - Formed leads (Rubycon TA and the like): give `e` as the formed pitch at the holes, `e1` as the
    pitch where the leads leave the can and `A1` as the can's height above the board. The
    electrolytic model draws the kink; the plain one draws the leads straight.
    The kink sits just under the can unless `H0` gives its height above the board (the clinch
    height on Nichicon TA or CDE SA drawings), with the leads straight from there up to the can.
    The kink leans 45° from vertical where that fits, else as steeply as it must to fit (up to
    85°, as Panasonic's 2.0 to 5.0 mm forms within a 1.5 mm standoff need); `params.joggleAngle`
    (degrees) sets it.
  - [`examples/wurth-wcap-atg5-860020672005.json`](../examples/wurth-wcap-atg5-860020672005.json)
    shows a complete radial part.
- **`axial`.** Cylinders lying on the board, such as resistors and DO-41 diodes.
  - The leads are bent down into holes `e` apart, so `e` must be at least `L + 2b`.
  - `params.polarised` marks pin 1, which is the cathode. The 3D model gets a band at that end,
    and the silkscreen a bold bar across it.
  - `params.polarity: "positive-first"` makes the part a polarised capacitor instead. Pin 1 is
    then the positive lead and its pads are named A and K, with the 3D model's band at the
    negative end.
  - `params.material: "glass"` draws a glass body (DO-35, glass DO-41): translucent amber with a
    black band. `body.colour` tints the glass and `body.stripeColour` paints the band, on either
    material. In the PcbLib the glass becomes a body of its own at 0.6 opacity.
  - [`examples/vishay-1n4007-do-41.json`](../examples/vishay-1n4007-do-41.json) shows a complete
    axial part.
- **`to-220`.** TO-220 and TO-247 power packages standing on their lead shoulders. The
  dimensions use the letters of ST's TO-220 drawings.
  - Seen from above, the leads run down Y with pin 1 at the top and the tab's back toward +X,
    following IPC-7351's zero orientation for TO packages. The origin is the body centre.
  - `J1` places the leads from the tab's back (to their back faces).
  - `L1` is the shoulder height the body sits at, and `L` is the full lead length; the body cuts
    the leads 3.0 mm below the board.
  - `omit` leaves out lead places, for example `[2]` for TO-220AC.
  - Staggered leads (TI's NDH0005D, KV): `R1` to `R4` give each row's hole line from the
    tab's back, and the leads are jogged to their rows `Lj` below the body (default 3.5), dropping
    `Hj` (default 2.0). With two rows the odd places go in row 1 and the even ones in row 2;
    `params.placeRows` gives each place its row (1 to 4) otherwise, omitted places included.
  - `params.mount: "horizontal"` lays the part on its tab (TI's NEB0005E). The leads leave the
    body's end at `-D/2` and bend down through the board `B1` to `B4` from it (default 3.0),
    one per row, `L` then being their length below the board and `L1` not used. The footprint
    origin stays the body's plan centre.
  - Without `landPatterns.manufacturer` the through-hole rule sizes the holes from the lead
    section `b` × `c`.
  - The symbol's designator defaults to the profile's `IC`, as for every family; give
    `symbol.designatorPrefix` (`Q`) for a transistor.
  - [`examples/st-l7805cv-dg-to220.json`](../examples/st-l7805cv-dg-to220.json) shows a complete
    TO-220 part.
- **`to-92`.** TO-92 (JEDEC TO-226) parts: a D-shaped body, flat face and round back, on two or
  three leads in a row.
  - Seen from above, the leads run along X with pin 1 on the left and the flat face toward −Y.
    The origin is the body's plan centre.
  - `E` is the width across the flat face, `D` the depth from the flat face to the round back,
    and `A` the body's height. `A1` is how high formed leads seat the body (default 0 for straight leads, 3 for formed ones).
  - `E1` is the flat face's width where it is narrower than `E`. `D1` places the lead row in from
    the round back (default `E`/2).
  - `e` is the pitch where the leads leave the body. With `"form": "formed"`, the outer leads
    splay out to `e1` at the board; `straight` (the default) keeps them at `e`.
  - The silkscreen and assembly outlines follow the D shape, with pin 1's flat-face corner
    chamfered.
  - Without `landPatterns.manufacturer`, the through-hole rule sizes the holes from `b` × `c`.
    Straight leads at 1.27 mm are too close for the rule's pads, so give the manufacturer's
    pattern for them.
  - [`examples/ti-ua78l09-to92.json`](../examples/ti-ua78l09-to92.json) shows a complete TO-92
    part with formed leads.
- **`to-can`.** Metal cans (TO-18, TO-46, TO-5, TO-39, TO-99): a round header with a key tab and a
  can on it, and round leads on a circle running straight down through the board.
  - The origin is the centre of the lead circle. `D` is the can's diameter, `D1` the header's, `A`
    the height from the header's underside to the can's top and `A1` the header's underside above
    the board (default 0). `e` is the lead circle's diameter, `b` the lead diameter and `L` the
    leads' length below the header.
  - Enter the leads seen from above. Drawings usually show a bottom view, which mirrors them: a
    TO-46 drawn with pin 2 above pins 1 and 3 has it below them seen from above. Pin 1 lies at
    `pin1Angle` (default 180°, on −X). The rest follow counter-clockwise `leadSpacing` apart
    (default 90° for three leads, else evenly round the circle). `leads` is the count (default 3).
  - `k` and `k1` give the key tab: its width and how far it reaches past the header. `tabAngle`
    turns it (default half a lead spacing clockwise from pin 1).
  - Without `landPatterns.manufacturer`, the through-hole rule sizes the holes from `b`. Where
    pin 1's square pad would come nearer a diagonal neighbour than the pad spacing, pin 1 is
    round like the others and the note says so.

  ```json
  "package": {
    "family": "to-can", "name": "TO-46", "code": "NDV0003H",
    "dims": {
      "D": { "min": 4.55, "max": 4.95 }, "D1": { "min": 5.32, "max": 5.56 }, "A": { "min": 2.41, "max": 2.67 },
      "e": 2.54, "b": { "min": 0.407, "max": 0.483 }, "L": { "min": 12.7, "max": 14.0 },
      "k": { "min": 0.92, "max": 1.16 }, "k1": { "min": 0.72, "max": 1.22 }
    }
  }
  ```
- **`dip`.** Dual in-line packages (PDIP, JEDEC MS-001 and MS-011), with the letters of the
  JEDEC drawings: `D` and `E1` the body, `A2` its thickness on the standoff `A1`, `e` the pitch,
  `eA` the row spacing (7.62 or 15.24), `b` the lead below the shoulder, `b1` the shoulder (`b2`
  on some drawings), `c` the lead thickness and `L` the lead below the seating plane.
  - Where the drawing gives no `c` (Winbond PDIP-8 "DA"), JEDEC MS-001's 0.20-0.36 mm (0.25
    nominal, as drawings that comply with it give C) is taken with a warning; it sizes the holes.
  - `b3` gives the end leads (pins 1, N, N+1 and 2N) their own shoulder width where the drawing
    draws them narrower (TI NFG0016E); it changes only the 3D body.
  - `params.pinsPerSide` is the number of lead places on each side. The rows run down Y with pin
    1 at the top of the left row, numbered down the left and up the right.
  - `omit` leaves out lead places. The other pins keep their place numbers, as DIP drawings
    number them: a DIP-8 with `[6]` has pins 1 to 5, 7 and 8.
  - A wide lead form (Toshiba 11-5B202S) leaves the body at one spacing and meets the board at a
    wider one: give `eA` at the board, where the holes go, and `eF` at the body (7.62 and 10.16).
    The 3D leads bend down at `eF` and splay out on a dogleg to `eA`. `eF` must lie between `E1`
    and `eA`.
  - `body.pin1Bevel` bevels the top edge along pin 1's side at 45°, as on Toshiba's DIP4, with the
    end notch or a dimple.
  - Without `landPatterns.manufacturer` (TI's PDIP drawings give no hole pattern), the
    profile's through-hole rule makes the footprint. Each hole is the lead tail's diagonal, at
    the maximum `b` and `c`, plus `footprint.throughHoleAllowance` (0.3 mm). The pad is the hole
    plus `footprint.throughHoleAnnularRing` (0.35 mm) on each side. Both are rounded up to
    `footprint.throughHoleGrid` (0.05 mm). The pads are round and pin 1 is square. This is a
    house default, not IPC-7251. A 0.53 × 0.25 mm lead gets a 0.9 mm hole and a 1.6 mm pad.
    Where round pads would come closer than `footprint.minPadSpacing` (0.2 mm) along the pitch,
    they are narrowed along it into obrounds, the ring across it unchanged, so long as the ring
    along it stays at least `footprint.throughHoleMinAnnularRing` (0.15 mm); otherwise the
    footprint is an error. A φ4 radial at 1.5 mm pitch with 0.45 mm leads gets 0.75 mm holes and
    1.3 × 1.45 mm pads. The report says when it narrows them.
  - [`examples/pdip-8-ms-001.json`](../examples/pdip-8-ms-001.json) shows a complete PDIP-8.
- **`custom`.** Any other part: give the body outline (`D`, `E`, `A`, optional standoff `A1`)
  and the manufacturer's explicit pads.
  - A pad with a `drill` is a through-hole pin; the 3D model puts a pin there, `L` long below the
    board.
  - A pad without one gets a thin terminal under it.
  - A part that mounts over a hole in the board, such as a reverse-mount PLCC LED shining down
    through it, gives `package.boardHole` as a reverse-mount `chip-led` does (see that family). It
    is cut and kept out the same way, and a pad that reaches into it is an error.
  - A pad with `drill` and `slotLength` has a slotted plated hole: `drill` is the slot's width and
    `slotLength` its overall length, round-ended, along the pad's long side. A tall pad (E-Switch
    EG1206's 1.4 × 2.9 frame legs) is written turned 90° with its sides swapped, because Altium
    keeps a slot along its pad's X.
    The slot must be longer than it is wide and fit inside the pad. Use it for flat pins (Laird
    CM5441's 3.07 × 0.97 pins), and for a rectangular hole on the drawing (E-Switch EG1248). The
    3D model puts a flat pin in it.
  - `drillOffset` `{ "x", "y" }` moves a pad's hole off the pad's centre, in the pad's own frame
    before its `rotation`. Use it for a pin-in-paste pin that goes through its SMD pad near one end
    (C&K PTS840's pins 3 and 4). It needs `drill`, and the whole hole must lie inside the pad.
    Altium places the pad at its hole, with the copper offset from it. The 3D pin stands in the
    hole.
  - `package.holes` lists non-plated holes for the part's pegs and locating posts (a tactile
    switch's pegs). Each hole has `x` and `y` from the body centre and a `diameter`. A slot adds
    `slotLength` (round-ended, along X) and an optional `rotation`. They go into every land pattern
    as unnumbered, unplated pads with no copper beyond the hole. The 3D model puts no pin in them,
    and the silkscreen keeps clear of them.
  - A rear-adjust trimmer's access hole is a `package.boardHole` under the wiper (Bourns PVG3K,
    mounted rotor-down): round, a rectangle or a slot, cut through the board with no copper.
  - `package.outline` is the part as the board sees it: the body's plan view, with the terminals
    and actuators that stand out past it (a tactile switch's gull wings, a ground tab). List its
    corners in order, each `[x, y]` from the body centre. The assembly outline and the silkscreen
    follow it, the silkscreen kept clear of the pads, and the courtyard takes it in. The 3D body
    is still the `D` x `E` box, so keep the box on the housing and let the outline reach the
    actuator. A `pin-header` takes `package.outline` the same way, in place of its insulator
    outline. An outline takes 3 to 1024 corners, enough to follow every pin of a long header.
  - With `package.silkscreenClipping: "shape"` the silkscreen outline is kept clear of each pad's
    and hole's true shape, not its bounding rectangle. Use it where round pads or peg holes sit just
    inside the outline and take most of it away (C&K PTS820J 15P). It also applies to `pin-header`.
    Left out, or `"box"`, the outline is clipped as before.
  - `package.silkscreenOutline: false` leaves the body outline off silkscreen, for a part whose
    outline lies on its lands or in an area the maker wants clear. To leave off only part of it, list
    `package.silkscreenClearAreas`: rectangles (`width`, `height`, centred at `x`, `y`) or an `outline`
    of corners, as in `package.keepouts`. Silkscreen lines stop at the edge of each area: the body
    outline, inner outlines, a header's leads and the board edge. The pin-1 mark and the assembly layer
    are never changed by either. Both also apply to `pin-header`. For the open channel through a Cinch
    142-0711-201 jack's ground lands: `"silkscreenClearAreas": [ { "width": 2.413, "height": 7.112 } ]`.
  - Pad 1 is marked with a silkscreen dot and an assembly-layer chamfer. Set `params.polarised`
    to `false` for a part with no polarity, such as a bidirectional TVS, to leave both off. For a
    diode, `params.polarityMark: "bar"` draws a cathode bar across the body's end at pad 1 in
    place of the dot: on the body's edge where it is clear of the pads, else just beyond pad 1.
  - `package.silkscreenPin1Dot` says where the dot goes, for a part whose usual spot is far from pad 1,
    under a lead or between two pads: its centre from the body centre, `{ "x": 4.2, "y": -3.51 }`, as
    the pads are given (before `orientation.rotation` turns the footprint). Every footprint has it there. Where a pad or hole comes within the silkscreen
    clearance (the IPC lands grow from L to M), it moves to the nearest clear place, within 1 mm, and the
    report says how far. `package.silkscreenPin1Triangle` gives the corner of the `E` × `D` body the
    filled triangle goes to (`"top-left"`, `"top-right"`, `"bottom-left"` or `"bottom-right"`), in place of
    the one nearest pad 1, or `"none"`. The assembly layer's pin-1 mark stays as it is, and so does the
    courtyard. Both also apply to `pin-header`.
  - A surface pad may give its `foot`, the terminal's foot on the board, for IPC-7351 least, nominal
    and most lands: see [Feet of a custom part](#feet-of-a-custom-part).

#### Feet of a custom part

Many connectors have dimensioned feet and no published land pattern. Give such a pad's foot in
`landPatterns.manufacturer.pads[].foot`, and each IPC level sizes its land from the foot:

```json
{ "number": "1", "foot": { "leadType": "gull-wing", "toe": 90, "at": "toe",
  "x": 4.75, "y": { "nom": 5.10, "tol": 0.13 }, "width": 0.20, "length": { "nom": 1.12, "tol": 0.13 } } }
```

| Field | Meaning |
|---|---|
| `leadType` | The table of solder fillet goals and courtyard excess: `gull-wing` (Tables 3-2 and 3-3, by the pitch to the next foot), `j-lead` (3-4), `chip` (3-5), `chip-small` (3-6), `melf` (3-7), `bottom-only` (3-8), `castellated` (3-9), `butt` (3-10), `inward-l` (3-11), `flat-lug` (3-12), `flat-no-lead` (3-13), `small-outline-no-lead` (3-14) |
| `toe` | The direction the foot's outer end points: 0 (+X), 90 (+Y), 180 (-X) or 270 (-Y) degrees |
| `x`, `y` | The foot's centre, or the middle of its toe end with `"at": "toe"`. `offsetX` and `offsetY` apply. The one along the toe's direction may have a tolerance |
| `width`, `length` | The foot's size across and along the toe's direction, with tolerances |

- **Which patterns are made.** With the maker's `x`, `y`, `width` and `height` beside each foot, the
  maker's pattern is made as well as the three levels. With no pad size on any foot there is no
  maker's pattern: only `-L`, `-N` and `-M`, and N is the symbol's current footprint. Give the sizes
  for every foot or for none.
- **Other pads** in the list stay as given at every level, except that a drilled pad with a lead
  size takes the through-hole levels. The courtyard excess is the largest any of the lands calls for.
- **The calculation** is the one the families use. Each foot is measured from the body centre along
  its toe's direction, so feet at a SOIC's places get a SOIC's lands. Rows whose toes point the same
  way work too (Samtec LSHM-DH).
- **Gull-wing feet and the body.** As in the families, a foot whose heel reaches the body (`D`, `E`)
  takes the tables' smaller heel goals, and one wholly outside the body gets no copper under it.
- **The board edge.** With `package.boardEdge`, no land of a foot of any type goes past the edge: what
  runs over it is cut off, and the report says so. The board is on the side of the edge where most of
  the feet are. A foot on the other side is warned about, and its land is left whole. Lands you give
  yourself are never cut.
- **Close feet.** Lands are narrowed to keep the profile's 0.2 mm between neighbours, and cut back,
  no further than their feet, where two in line would come closer than that. If even the least
  level's side fillet doesn't fit, a warning says that the lead type may not suit the feet. Table 3-10
  (butt joints) adds 0.6 to 1.0 mm at each end, so it soon outgrows small faces at a fine pitch.
- A land that comes too near another pad, a plated hole or one of `package.holes` is warned about.
  One that reaches into `package.boardHole` is an error.
- The pad is a plain surface pad: it takes no `drill`, `rotation`, `corners`, `outline`,
  `exposedPad` or mask opening. The 3D body box has a terminal of the foot's own size.

## landPatterns.manufacturer

The datasheet's recommended land pattern becomes the footprint without a suffix, beside the
three IPC levels. It is given in IPC zero orientation: pin 1 at the top left, with the rows
vertical (left and right) for dual-row parts. Its courtyard is 0.2 mm from every pad's bounding box
and from the largest body, not moved out to the courtyard grid. A paste opening that reaches past the
courtyard takes it out that far.

Uniform pads, the usual case:

```json
"landPatterns": {
  "manufacturer": {
    "source": "TI DBV0006A package outline 4214840/G, example board layout",
    "padLength": 1.1,
    "padWidth": 0.6,
    "rowSpacing": 2.6,
    "shape": "roundrect",
    "cornerRatio": 0.0833
  }
}
```

`shape` is `rect`, `roundrect`, `obround`, `circle`, `d-shaped` or `octagon`. A `d-shaped` land is
square at its outer end and rounded across its inner end, the end toward the body centre, as
Skyworks draws its QFN lands (Si5332, Si5344). It is written as an Altium custom-shape pad, with
the round in 16 straight steps. An `octagon` land has flats across its width and height and 45°
corners, each cut back by the shorter side ÷ (2 + √2), so a square one is a regular octagon, as EPC
draws some bump lands. It is also written as a custom-shape pad: Altium's own octagonal pad cuts its
corners by an amount that is not documented.

For through-hole parts:

- `drill` gives the uniform pads a plated hole, and `pin1Shape` marks pin 1 (often `rect`).
- A `drill` with no `padWidth`, `padLength` or `pads` is the maker's hole alone (Omron's DIP4
  gives a 0.8 mm hole and no pad). Each pad is then that hole plus the profile's annular ring, round
  with pin 1 square, narrowed where neighbours crowd it, as the house through-hole rule draws them.
  A given `shape` or `pin1Shape` still applies. A hole smaller than the lead tail is warned about.
- An explicit pad takes its own `drill`.
- `offsetX` and `offsetY` move explicit pads and paste apertures from the drawing's origin
  (often pin 1) to the body centre.

For a ball grid, `padWidth` alone is the land diameter (Dpad), placed at every ball:
`{ "padWidth": 0.28 }`. See [`examples/st-ufbga64-a019.json`](../examples/st-ufbga64-a019.json)
and [`examples/st-wlcsp25.json`](../examples/st-wlcsp25.json).
Where the drawing gives the mask opening (Dsm) or stencil opening apart from Dpad, `maskExpansion`
and `pasteExpansion` set them for every uniform pad: ST WLCSP-68 B0JP's Dpad 0.200, Dsm 0.275 and
0.275 stencil are `{ "padWidth": 0.200, "maskExpansion": 0.0375, "pasteExpansion": 0.0375 }`. An
explicit pad's own values win. They apply to any uniform pattern, not only a ball grid. A
solder-mask-defined ball land, its copper larger than the mask opening, takes a negative
`maskExpansion`: TI YCJ0008's 0.18 opening over 0.25 copper is `{ "padWidth": 0.25, "maskExpansion":
-0.035 }`.

Where a ball grid's stencil openings have their own shape or pitch, give `ballStencil`. Each ball
land's own paste is then turned off, and one opening of `width` × `height` is drawn for it, with
corners rounded by `cornerRatio`. With `pitchX` or `pitchY`, the openings spread from the centre of
the balls' extent at that pitch instead of the lands'. Without a pitch, each opening is centred on
its land. The pitches are in the drawing's frame, as the pads are. EPC2216's 250 µm rounded
squares (R60), 200 µm apart across the die and 175 along it, over 200 µm lands at 0.40:

```json
"manufacturer": { "padWidth": 0.20, "maskExpansion": 0,
  "ballStencil": { "width": 0.25, "height": 0.25, "cornerRatio": 0.24, "pitchX": 0.45, "pitchY": 0.425 } }
```

`rowSpacing` is the centre-to-centre distance between the left and right pad rows (C), and
`rowSpacingY` the distance between the top and bottom rows of a quad package. Explicit `pads`
replace uniform pads of the same number (each uniform pad once: more pads of one number, such as
four `MP` corner pads, are all added), or describe the whole pattern: give each pad's
`number`, centre (`x`, `y`), `width` and `height`, and optionally `shape`, `exposedPad`,
`paste`, `pasteExpansion` and `maskExpansion`. `pasteApertures` draws a windowpane stencil for an
exposed pad, each aperture a rectangle (`x`, `y`, `width`, `height`); `cornerRatio` rounds its
corners, as on a pad (the radius as a fraction of the shorter side, up to 0.5 for round ends). Without
`pasteApertures`, an exposed pad gets one paste opening over the whole pad. Set `exposedPadPaste:
"profile"` to give it the profile's windowpane array instead, as the IPC patterns have. On a
`polygon` pad the array is laid over the outline's bounds, and only the apertures that lie wholly on
the copper are kept. A pad with
its own `paste`, `pasteExpansion` or mask-defined opening keeps those. [`examples/ti-vson-10-drc0010k.json`](../examples/ti-vson-10-drc0010k.json) and
[`examples/diodes-sot-89.json`](../examples/diodes-sot-89.json) show both.

An aperture that is not a rectangle takes an `outline` in place of `width`, `height` and
`cornerRatio`: its corners in order, each `[x, y]`, relative to the aperture's `x` and `y`. Give a
curved edge as short straight segments, up to 256 corners. The outline may reach past the copper and
over a hole, as a paste-in-hole overprint does. Samtec's QSH -RT1 stencil has four of these round
each retention post, each a quarter of a ring. This one is drawn coarsely, with two segments an arc:

```json
"pasteApertures": [
  { "x": 14.34, "y": 0, "outline": [[3.159, 0.32], [2.245, 2.245], [0.32, 3.159], [0.32, 1.557], [1.124, 1.124], [1.557, 0.32]] }
]
```

Where paste is printed on both sides of the board, as for Samtec IP5's paste-in-hole pins, give the
apertures of the bottom stencil `"side": "bottom"`. Their `x`, `y` and `outline` are still as seen from
the top:

```json
{ "x": 0.99, "y": -0.99, "width": 1.04, "height": 1.04, "side": "bottom" }
```

The courtyard takes in the paste of both sides. Where an opening reaches past it, as an overprint can,
the courtyard goes out just far enough to hold it, and the report says so.

One land may carry several pad numbers, as when a datasheet draws one cathode land over a tab and
the exposed pad it is joined to. Give `numbers` (two or more) in place of `number`. The land is one
pad, numbered with the lowest of them, carrying the land's paste (see one pad per land):

```json
{ "numbers": ["4", "1"], "x": 1.12, "y": 0, "width": 4.86, "height": 3.36, "exposedPad": true }
```

Some makers open the solder mask as one strip over each row of pads, which leaves no mask web
between them (gang relief: NXP's HVQFN reflow lands, ADI's HMC520ALC4). Give each strip in the
manufacturer pattern's `maskOpenings` as `x`, `y`, `width`, `height` and optional `cornerRatio`.
Each pad whose copper lies within a strip has its own opening closed. A strip over no whole pad,
or over only part of one, is warned about.

```json
"maskOpenings": [ { "x": -1.4, "y": 0, "width": 0.7, "height": 2.35 } ]
```

Some thermal lands are solder-mask-defined: the copper is larger than the mask opening over it.
TI's PowerPAD lands are drawn this way. Give the pad's copper as `width` and `height`, and the
opening as `maskWidth` and `maskHeight`, centred on the pad. Altium gives a pad one mask
expansion for all four edges, so the generator closes the pad's own opening and draws the
opening on the top solder mask layer instead. The paste covers the opening, not the copper.
`pasteExpansion` grows or shrinks it, and `"paste": false` leaves it out.

When the opening is not a rectangle, give it as `maskOutline` instead: its corners in order, each
`[x, y]`, relative to the pad's `x` and `y`, turned with the pad. EPC's PQFN lands are drawn this
way, as a comb-shaped opening over a plain copper bar. The outline must be a simple polygon that
lies within the pad's copper. As with `maskWidth`, the pad's own opening is closed and the outline
drawn on the top solder mask. The paste covers the opening as drawn, and `"paste": false` leaves
it out. A pad with a `maskOutline` takes no `maskWidth`, `maskHeight`, `maskExpansion`,
`pasteExpansion` or `drill`. For a stencil of another shape, set `"paste": false` and give
`pasteApertures`.

```json
{ "number": "1", "x": 0, "y": 0, "width": 2.94, "height": 4.89,
  "maskOutline": [[-1.2, -2.0], [1.2, -2.0], [1.2, 2.0], [0.8, 2.0], [0.8, -1.5], [0.2, -1.5],
                  [0.2, 2.0], [-0.2, 2.0], [-0.2, -1.5], [-0.8, -1.5], [-0.8, 2.0], [-1.2, 2.0]] }
```

`vias` adds thermal vias: give each one's centre (`x`, `y`) and `drill`, and optionally its
`diameter` (default the drill plus 0.3 mm). Each via is a plated through-hole pad with the number
of the exposed pad it sits in, so Altium connects it to that pad's net. Give `number` for a via
outside every exposed pad.

```json
"pads": [
  { "number": "9", "x": 0, "y": 0, "width": 2.94, "height": 4.89, "exposedPad": true,
    "maskWidth": 2.13, "maskHeight": 3.0 }
],
"vias": [
  { "x": -0.6, "y": 1.0, "drill": 0.3 }, { "x": 0.6, "y": 1.0, "drill": 0.3 },
  { "x": -0.6, "y": 0, "drill": 0.3 }, { "x": 0.6, "y": 0, "drill": 0.3 },
  { "x": -0.6, "y": -1.0, "drill": 0.3 }, { "x": 0.6, "y": -1.0, "drill": 0.3 }
]
```

A land that is not a rectangle, such as an L with an arm and a stub, is a `polygon` pad. Give its
`outline`: its corners in order, each `[x, y]`, relative to the pad's `x` and `y`. That point is
the pad's anchor and must lie inside the outline. Leave out `width` and `height`, because the
size comes from the outline. A polygon pad is a surface pad: it takes no `drill`, `maskWidth`,
`maskOutline` or `cornerRatio`. The outline must be a simple polygon, with no edges crossing or doubling back, and
at most 256 corners. `rotation` turns it about the anchor.

A part that reaches round the edge of the board, such as an edge-mount SMA jack, has legs under it
too. Give the pads for those legs `"side": "bottom"`. Their copper, solder mask and paste are then on
the bottom layers. Every other property works as on a top pad, except that a bottom pad takes no
`drill`, because a drilled pad is on both sides already.

```json
"pads": [
  { "number": "1", "x": 0, "y": -2.54, "width": 2.286, "height": 5.08 },
  { "number": "2", "x": -4.3815, "y": -2.54, "width": 2.413, "height": 5.08 },
  { "number": "2", "x": 4.3815, "y": -2.54, "width": 2.413, "height": 5.08 },
  { "number": "2", "x": -4.3815, "y": -2.54, "width": 2.413, "height": 5.08, "side": "bottom" },
  { "number": "2", "x": 4.3815, "y": -2.54, "width": 2.413, "height": 5.08, "side": "bottom" }
]
```

- `x`, `y`, `rotation` and `outline` are as seen from the top, as for every other pad.
- A bottom pad may share its number and its place with a top pad. The two stay separate pads.
- Pads on opposite sides are never too close or overlapping, and bottom pads don't break the top
  silkscreen. The courtyard, on the top as always, covers the pads of both sides.
- `maskOpenings` are on the top. A paste aperture has a `side` of its own.
- At least one pad must be on the top or drilled. A part wholly on the bottom is an ordinary part that
  is moved to the other side when it is placed.
- `ocgen preview` draws a second picture of the bottom side, because the top pads can hide the bottom
  ones. It does the same for paste apertures on the bottom.

Altium keeps such a land as a custom-shape pad: a 1 mil pad at the anchor, with a copper region
of the outline linked to it. The footprint keeps one pad per pin. Altium makes the pad's solder
mask and paste from the outline, using the pad's own `maskExpansion` and `pasteExpansion`.
`"paste": false` with `pasteApertures` gives a stencil that opens only part of the land.
[`examples/microchip-ftdfn-4-l-pads.json`](../examples/microchip-ftdfn-4-l-pads.json) shows a
Microchip FTDFN-4, whose four L-shaped lands get their paste from the arm only:

```json
{ "number": "1", "x": -0.31, "y": 0.205, "shape": "polygon", "paste": false,
  "outline": [[-0.22, -0.115], [0.22, -0.115], [0.22, 0.325], [-0.01, 0.325], [-0.01, 0.115], [-0.22, 0.115]] }
```

A rectangular pad whose corners are shaped takes `corners`, in place of an outline. Use it for an
exposed pad with a pin-1 notch, or one with rounded corners. Each corner has:

- `corner`: `top-left`, `top-right`, `bottom-left` or `bottom-right`, in the pad's own frame
  before its `rotation`;
- `shape`: `chamfer`, `round` or `notch` (a quarter circle centred on the corner, cut out);
- `size`: the chamfer's leg or the radius;
- `sizeY`: a chamfer's leg along Y, where it differs from `size`.

The pad becomes a polygon pad, its arcs drawn as eight chords a quarter. A shaped corner fits
inside the pad: a radius is at most half the smaller side, and a chamfer or notch at most the
smaller side. Skyworks SKYA21003's exposed pad, with its R0.20 pin-1 notch:

```json
{ "number": "17", "x": 0, "y": 0, "width": 1.7, "height": 1.7, "exposedPad": true,
  "corners": [{ "corner": "top-left", "shape": "notch", "size": 0.2 }] }
```

## orientation

```json
"orientation": { "pin1": "bottom-left" }
```

A footprint's 0° is the part as it sits in its tape pocket or tray. The machine frame has
X across the machine front, feeders loaded from the front, and the tape's sprocket holes on the
left. Trays sit with their long side along X. `pin1` says which corner pin 1 is at in that frame
(`top-left`, `top-right`, `bottom-left`, `bottom-right`), or for two-terminal parts which side
(`left`, `right`, `top`, `bottom`). The tape drawing in the datasheet's packaging section shows
it. `rotation` (degrees counter-clockwise from IPC zero orientation) may be given instead.

## Running it

```bash
ocgen validate part.json                         # check without generating
ocgen generate part.json -o out/                 # write the requested files
ocgen generate symbol.json --footprints lib.PcbLib  # check a symbol against an existing footprint
ocgen batch definitions/ -o library/             # regenerate every definition under a folder
ocgen families                                   # list the package families
ocgen reference                                  # the reference, as Markdown
ocgen schema                                     # the JSON Schema
ocgen preview part.json -o out/                  # SVG/PNG pictures of the outputs
ocgen inspect out/part.PcbLib                    # dump a generated library
ocgen import STM32G071RBTx.xml -o definitions/    # start definitions from a vendor pin file
```

The exit code is 0 on success, 1 for a usage or file error, and 2 when a definition has errors.
`--json` prints machine-readable results. The report (`*.report.txt`) shows every IPC
calculation, classification and decision behind the output.

To start from a vendor pin tool's file or another library rather than typing the pins, see
[Importing pins](importing-pins.md).
