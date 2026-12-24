# Definition reference

Generated from the code by `ocgen reference`; do not edit by hand. See
[definition-format.md](definition-format.md) for how a definition is put together.

## Package families

Dimensions are in millimetres, each a number (a basic or nominal value) or an object with any
of `min`, `nom`, `max` and `tol`, as the drawing gives them.

| Family | Package |
|---|---|
| [`chip-resistor`](#chip-resistor) | Chip resistor |
| [`chip-capacitor`](#chip-capacitor) | Chip capacitor (MLCC) |
| [`chip-inductor`](#chip-inductor) | Chip inductor / ferrite bead |
| [`chip-coil`](#chip-coil) | Wire-wound chip inductor (chip coil) |
| [`chip-coil-4`](#chip-coil-4) | Four-terminal wire-wound chip (balun, common-mode choke) |
| [`soic`](#soic) | SOIC |
| [`sop`](#sop) | SOP / SSOP / TSSOP / MSOP / TSOP-II |
| [`sot-23`](#sot-23) | SOT-23 / SC-70 / SC-88 |
| [`sot-flat-lead`](#sot-flat-lead) | Flat-lead SOT (SOT-563, SOT-723, SOT-23F) |
| [`cfp`](#cfp) | CFP (ceramic dual flatpack) |
| [`flat-lead`](#flat-lead) | Flat-lead power package (PowerDI, CFP, SMPC) |
| [`micro-x`](#micro-x) | Micro-X (ceramic body, one flat lead on each side) |
| [`rf-transformer`](#rf-transformer) | RF transformer (ferrite core and wire on a base) |
| [`sot-143`](#sot-143) | SOT-143 / SOT-343 |
| [`sot-223`](#sot-223) | SOT-223 |
| [`qfp`](#qfp) | QFP / LQFP / TQFP |
| [`qfn`](#qfn) | QFN |
| [`dfn`](#dfn) | DFN / SON |
| [`sod`](#sod) | SOD-123 / SOD-323 / SOD-523 |
| [`do-214`](#do-214) | DO-214 (SMA / SMB / SMC) |
| [`moulded-capacitor`](#moulded-capacitor) | Moulded capacitor (tantalum / polymer) |
| [`melf`](#melf) | MELF / MiniMELF |
| [`sot-89`](#sot-89) | SOT-89 |
| [`power-tab`](#power-tab) | DPAK / D²PAK (TO-252 / TO-263) |
| [`do-218`](#do-218) | DO-218 (heat-sink plate and one J-bend lead) |
| [`metal-frame-capacitor`](#metal-frame-capacitor) | Metal-frame MLCC (single or stacked) |
| [`chip-array`](#chip-array) | Chip array (resistor / capacitor network) |
| [`aluminium-electrolytic`](#aluminium-electrolytic) | Aluminium electrolytic capacitor (V-chip) |
| [`wound-inductor`](#wound-inductor) | Wire-wound power inductor |
| [`lga`](#lga) | LGA (perimeter lands) |
| [`crystal-2`](#crystal-2) | Ceramic SMD crystal, two pads |
| [`crystal-4`](#crystal-4) | Ceramic SMD crystal or oscillator, four pads |
| [`soj`](#soj) | SOJ (J-lead small outline) |
| [`plcc`](#plcc) | PLCC (J-lead chip carrier) |
| [`lccc`](#lccc) | LCCC (leadless ceramic chip carrier) |
| [`to-can`](#to-can) | Metal-can transistor outline (TO-18, TO-46, TO-5, TO-39) |
| [`bga`](#bga) | BGA (ball grid array) |
| [`die`](#die) | Bumped die (flip-chip, solder bars) |
| [`radial`](#radial) | Radial leaded (through-hole) |
| [`axial`](#axial) | Axial leaded (through-hole) |
| [`to-220`](#to-220) | TO-220 / TO-247 (vertical through-hole) |
| [`to-92`](#to-92) | TO-92 / TO-226 (through-hole, leads in line) |
| [`pin-header`](#pin-header) | Pin header |
| [`dip`](#dip) | DIP / PDIP (dual in-line, through-hole) |
| [`chip-led`](#chip-led) | Chip LED |
| [`chip-diode`](#chip-diode) | Chip diode |
| [`plcc-led`](#plcc-led) | PLCC / mid-power LED |
| [`custom`](#custom) | Custom outline (manufacturer land pattern) |

### chip-resistor

Chip resistor. Rectangular two-terminal chip (EIA 01005 to 2512). Drawn with the terminals at the left and right ends, pin 1 on the left. Take L, W, H and the termination length T from the manufacturer's dimension table, with their tolerances.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminations, along the terminal axis |
| `W` | yes | Width, across the terminal axis |
| `H` | yes | Height above the board (T on some datasheets) |
| `T` | yes | Termination length from each end, on the underside (a, l1 or L2 on some datasheets) |
| `G` | no | The space between the two terminations under the body, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T tolerance stack in the IPC calculation where larger |
| `T1` | no | The top electrode's length from each end, when it differs from the underside's T (c on KOA drawings, where T is d): for the 3D body |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `kind` | string | no | What the chip is: resistor (the default) or fuse, a ceramic chip fuse or square end-block fuse (Bel 0680L 2410, 0678L 3912), described as a chip fuse, named FUSE and drawn as a white ceramic block with flush silver ends One of: `resistor`, `fuse`. |
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |

### chip-capacitor

Chip capacitor (MLCC). Rectangular two-terminal chip (EIA 01005 to 2512). Drawn with the terminals at the left and right ends, pin 1 on the left. Take L, W, H and the termination length T from the manufacturer's dimension table, with their tolerances.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminations, along the terminal axis |
| `W` | yes | Width, across the terminal axis |
| `H` | yes | Height above the board (T on some datasheets) |
| `T` | yes | Termination length from each end, on the underside (a, l1 or L2 on some datasheets) |
| `G` | no | The space between the two terminations under the body, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T tolerance stack in the IPC calculation where larger |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |

### chip-inductor

Chip inductor / ferrite bead. Rectangular two-terminal chip (EIA 01005 to 2512). Drawn with the terminals at the left and right ends, pin 1 on the left. Take L, W, H and the termination length T from the manufacturer's dimension table, with their tolerances.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminations, along the terminal axis |
| `W` | yes | Width, across the terminal axis |
| `H` | yes | Height above the board (T on some datasheets) |
| `T` | yes | Termination length from each end, on the underside (a, l1 or L2 on some datasheets) |
| `G` | no | The space between the two terminations under the body, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T tolerance stack in the IPC calculation where larger |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |

### chip-coil

Wire-wound chip inductor (chip coil). Wire-wound chip inductor: a ceramic former with a flange on each terminal and the winding round the barrel between them (Murata LQW and JELF, Coilcraft CS). Drawn with the terminals at the left and right ends, pin 1 on the left. L, W, H the part, T the terminal length from each end; W1 the width over the winding when it stands out beyond the flanges.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminals, along the terminal axis |
| `W` | yes | Width of the former and terminals, across the terminal axis |
| `H` | yes | Height above the board (T on Murata drawings) |
| `T` | yes | Terminal length from each end, on the underside (e on Murata drawings) |
| `W1` | no | Width over the winding, when it stands out beyond the flanges (W* on Murata drawings; default W) |
| `c` | no | Terminal thickness under the flange, for the 3D body (default 0.2 × H) |
| `d` | no | Wire diameter, for the 3D body (default 0.1 × W) |
| `F` | no | Flange length along the terminal axis, for the 3D body (default T) |
| `Hc` | no | Thickness of the resin coat across the top, for the 3D body (default 0.25 × H; 0 for none: the flanges stand to the full height) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `terminations` | string | no | Which IPC-7351 lands: wraparound (the default: Tables 3-5 and 3-6, chip lands, for terminations that run up the flange ends) or bottom-only (Table 3-8, for terminations under the flanges only) One of: `wraparound`, `bottom-only`. |
| `turns` | integer | no | The number of turns drawn on the 3D body (default as many as fit) |
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |

### chip-coil-4

Four-terminal wire-wound chip (balun, common-mode choke). Wire-wound chip with two terminals on each flange: a ferrite drum core wound between its flanges, with an optional ferrite plate across the top (TDK ATB and ACM, Murata DLW). Drawn with the flanges at the left and right, pin 1 top left, numbered counter-clockwise: 1 and 2 down the left, 3 and 4 up the right. L, W, H the part; T each terminal's length under its flange from the end, b its width; e the pitch between a flange's two terminals or g the gap between them (default: flush with the sides).

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the flanges, along X |
| `W` | yes | Width of the flanges, across them (Y) |
| `H` | yes | Height above the board, over the top plate where there is one |
| `T` | yes | Each terminal's length under its flange, from the end |
| `b` | yes | Each terminal's width, across the flange (Y) |
| `e` | no | The centre-to-centre pitch of a flange's two terminals (give e or g; default the terminals flush with the sides, W - b) |
| `g` | no | The gap between a flange's two terminals, in place of e |
| `F` | no | Flange length along X, from the end, for the 3D body (default T) |
| `T1` | no | How far the terminals climb the end face, for the 3D body (default 0.25 × H) |
| `P` | no | Thickness of the ferrite plate across the top, for the 3D body (default 0: no plate) |
| `W1` | no | Width over the winding, for the 3D body (default W) |
| `d` | no | Wire diameter, for the 3D body (default 0.06 × W) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `terminations` | string | no | Which IPC-7351 lands: wraparound (the default: Tables 3-5 and 3-6, chip lands, for terminations that run up the flange ends) or bottom-only (Table 3-8, for terminations under the flanges only) One of: `wraparound`, `bottom-only`. |
| `turns` | integer | no | The number of turns drawn on the 3D body (default as many as fit) |
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |

### soic

SOIC. Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). Take D, E1, E, A, e, b and L from the package drawing with their tolerances. A thermal pad (PowerPAD, EPAD, HSOIC, HTSSOP) takes D2 and E2, and exposedPadNumber if it is not numbered after the leads.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows |
| `E1` | yes | Body width across the rows (without leads) |
| `E` | yes | Overall span from lead tip to lead tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the body's underside |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length: from the lead tip to the gauge plane (JEDEC L); for flat leads, the length on the board |
| `A2` | no | Body thickness, for the 3D body: without A1, the standoff is A - A2 (both maxima; ST HTSSOP-38: A 1.2, A2 0.8 to 1.05) |
| `b1` | no | Gull-wing lead width at the shoulder, from the body down the drop, for the 3D body: it narrows to b at the lower bend (Coto CS128: b1 1.2, b 0.5; default b) |
| `D2` | no | Exposed (thermal) pad length along Y, the rows |
| `E2` | no | Exposed (thermal) pad width along X, across the rows |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right) |
| `numbering` | string | no | How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16) One of: `sequence`, `places`. |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |
| `draft` | number | no | The moulding's side draft in degrees, for the 3D body (default the template's, 7 to 12 by package; 0 for vertical sides, as Mini-Circuits CD542). With draftBelow, the draft above the parting line |
| `draftBelow` | number | no | The side draft below the parting line in degrees, for the 3D body, where the drawing gives it apart from the upper draft (Coto C338S: draft 10, draftBelow 2; default draft) |
| `leadAngle` | number | no | The gull-wing lead's drop to the board in degrees, 20 to 90, for the 3D body (Toshiba LF4: 45; default the template's, about 80). A shallow drop needs room between E1 and E: a span too tight for it is an error |

### sop

SOP / SSOP / TSSOP / MSOP / TSOP-II. Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). Take D, E1, E, A, e, b and L from the package drawing with their tolerances. A thermal pad (PowerPAD, EPAD, HSOIC, HTSSOP) takes D2 and E2, and exposedPadNumber if it is not numbered after the leads.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows |
| `E1` | yes | Body width across the rows (without leads) |
| `E` | yes | Overall span from lead tip to lead tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the body's underside |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length: from the lead tip to the gauge plane (JEDEC L); for flat leads, the length on the board |
| `A2` | no | Body thickness, for the 3D body: without A1, the standoff is A - A2 (both maxima; ST HTSSOP-38: A 1.2, A2 0.8 to 1.05) |
| `b1` | no | Gull-wing lead width at the shoulder, from the body down the drop, for the 3D body: it narrows to b at the lower bend (Coto CS128: b1 1.2, b 0.5; default b) |
| `D2` | no | Exposed (thermal) pad length along Y, the rows |
| `E2` | no | Exposed (thermal) pad width along X, across the rows |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right) |
| `numbering` | string | no | How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16) One of: `sequence`, `places`. |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |
| `kind` | string | no | The package family name, for the 3D model One of: `SOP`, `SSOP`, `TSSOP`, `MSOP`, `TSOP`. |
| `draft` | number | no | The moulding's side draft in degrees, for the 3D body (default the template's, 7 to 12 by package; 0 for vertical sides, as Mini-Circuits CD542). With draftBelow, the draft above the parting line |
| `draftBelow` | number | no | The side draft below the parting line in degrees, for the 3D body, where the drawing gives it apart from the upper draft (Coto C338S: draft 10, draftBelow 2; default draft) |
| `leadAngle` | number | no | The gull-wing lead's drop to the board in degrees, 20 to 90, for the 3D body (Toshiba LF4: 45; default the template's, about 80). A shallow drop needs room between E1 and E: a span too tight for it is an error |

### sot-23

SOT-23 / SC-70 / SC-88. Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). Take D, E1, E, A, e, b and L from the package drawing with their tolerances.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows |
| `E1` | yes | Body width across the rows (without leads) |
| `E` | yes | Overall span from lead tip to lead tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the body's underside |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length: from the lead tip to the gauge plane (JEDEC L); for flat leads, the length on the board |
| `b1` | no | Gull-wing lead width at the shoulder, from the body down the drop, for the 3D body: it narrows to b at the lower bend (Coto CS128: b1 1.2, b 0.5; default b) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right) |
| `numbering` | string | no | How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16) One of: `sequence`, `places`. |
| `kind` | string | no | The package family name, for the 3D model One of: `SOT-23`, `SC-70`, `SC-88`, `SOT-26`, `SOT-363`, `TSOT-23`. |
| `draft` | number | no | The moulding's side draft in degrees, for the 3D body (default the template's, 7 to 12 by package; 0 for vertical sides, as Mini-Circuits CD542). With draftBelow, the draft above the parting line |
| `draftBelow` | number | no | The side draft below the parting line in degrees, for the 3D body, where the drawing gives it apart from the upper draft (Coto C338S: draft 10, draftBelow 2; default draft) |
| `leadAngle` | number | no | The gull-wing lead's drop to the board in degrees, 20 to 90, for the 3D body (Toshiba LF4: 45; default the template's, about 80). A shallow drop needs room between E1 and E: a span too tight for it is an error |

### sot-flat-lead

Flat-lead SOT (SOT-563, SOT-723, SOT-23F). Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). Take D, E1, E, A, e, b and L from the package drawing with their tolerances.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows |
| `E1` | yes | Body width across the rows (without leads) |
| `E` | yes | Overall span from lead tip to lead tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the body's underside |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length: from the lead tip to the gauge plane (JEDEC L); for flat leads, the length on the board |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right) |
| `numbering` | string | no | How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16) One of: `sequence`, `places`. |
| `kind` | string | no | The package family name, for the 3D model One of: `SOT-563`, `SOT-666`, `SOT-723`, `SOT-23F`, `SC-89`, `SOT-FL`. |
| `draft` | number | no | The moulding's side draft in degrees, for the 3D body (default the template's, 7 to 12 by package; 0 for vertical sides, as Mini-Circuits CD542). With draftBelow, the draft above the parting line |
| `draftBelow` | number | no | The side draft below the parting line in degrees, for the 3D body, where the drawing gives it apart from the upper draft (Coto C338S: draft 10, draftBelow 2; default draft) |

### cfp

CFP (ceramic dual flatpack). Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). Take D, E1, E, A, e, b and L from the package drawing with their tolerances. A CFP's leads come straight out of its sides and are formed for the board by the user: E and L are the formed gull-wing leads, which the lands are for. params.leads straight draws the 3D body as shipped instead, Es the span over the straight leads' tips and Ae their centre line above the seating plane.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows |
| `E1` | yes | Body width across the rows (without leads) |
| `E` | yes | Overall span from lead tip to lead tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the body's underside |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length: from the lead tip to the gauge plane (JEDEC L); for flat leads, the length on the board |
| `Es` | no | params.leads straight: the span over the straight leads' tips, as shipped, for the 3D body (E1 plus twice the leads' length out of the body) |
| `Ae` | no | params.leads straight: the straight leads' centre line above the seating plane, for the 3D body (default 40 % up the body) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right) |
| `numbering` | string | no | How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16) One of: `sequence`, `places`. |
| `leads` | string | no | The 3D body's leads: formed (the default), gull-wings on the board as E and L give them, or straight, out of the sides in the air as shipped (Es, Ae) One of: `formed`, `straight`. |

### flat-lead

Flat-lead power package (PowerDI, CFP, SMPC). Flat leads standing out of the left and right ends of a moulding, flush with its underside, their exposed undersides running in under it. Draw it with the leads at the left and right. E1 is the moulding along X, D along Y, E the overall length over the lead tips, L each lead's exposed underside from its tip (so it runs L − (E − E1)/2 in under the moulding). Give leftLeads and rightLeads at pitch e (b the left leads' width, b2 the right's), or place the terminals one by one with package.terminals (left and right sides only). An exposed pad (D2 and E2, or package.exposedPads) may join a lead or tab it is one piece with.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Moulding length along Y |
| `E1` | yes | Moulding length along X, between the lead ends |
| `E` | yes | Overall length over the lead tips (X) |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the moulding's underside (default 0: flush with the leads) |
| `c` | no | Lead frame thickness (for the 3D body) |
| `L` | no | Each lead's exposed underside, from its tip (required unless package.terminals is given) |
| `e` | no | Lead pitch (with more than one lead on a side) |
| `b` | no | The left leads' width (required unless package.terminals is given) |
| `b2` | no | The right leads' width, a tab's (default b) |
| `D2` | no | Exposed pad length along Y, centred |
| `E2` | no | Exposed pad width along X, centred |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `leftLeads` | integer | no | Leads on the left side (required unless package.terminals is given) |
| `rightLeads` | integer | no | Leads on the right side (required unless package.terminals is given) |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |
| `draft` | number | no | The draft of the moulding's sides in degrees, for the 3D body (Diodes PowerDI5: 10) |

### micro-x

Micro-X (ceramic body, one flat lead on each side). A small ceramic RF package with one flat strip lead out of each of its four sides, in a cross, flush with the body's underside (Qorvo/RFMD Micro-X). Draw it with pin 1 the left lead; the others follow counter-clockwise (2 the bottom, 3 the right, 4 the top). E is the span over the left and right lead tips, D over the top and bottom ones (default E), E1 the body across its flats (or its diameter), b the width of leads 1 and 3, b2 of leads 2 and 4 (default b).

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `E` | yes | Span over the left and right lead tips (X) (NBB-300: 5.08) |
| `D` | no | Span over the top and bottom lead tips (Y) (default E) |
| `E1` | yes | The body across its flats, or its diameter for a round body (NBB-300: 1.78) |
| `A` | yes | Overall height (maximum) (NBB-300: 1.40) |
| `b` | yes | Width of leads 1 and 3, left and right (NBB-300's RF leads: 0.51) |
| `b2` | no | Width of leads 2 and 4, bottom and top (NBB-300's ground leads: 1.02; default b) |
| `L` | no | Each lead's exposed underside from its tip (default the lead's length out of the body, (E − E1)/2) |
| `c` | no | Lead thickness, for the 3D body (NBB-300: 0.13) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `bodyShape` | string | no | The body's plan, for the 3D body and the outlines: octagon (the default, as the NBB-300 drawing shows) or round One of: `octagon`, `round`. |

### rf-transformer

RF transformer (ferrite core and wire on a base). A wound RF transformer, balun or power splitter: a ferrite core (binocular or ring) glued on a base, its wire run to terminals in two rows at the base's edges (Mini-Circuits TC, TCM and TCP; MACOM MABA, MAPD and ETC). Draw it with the rows on the left and right, pin 1 at the top left, numbered down the left and up the right; a part numbered clockwise (most of these datasheets: pin 1 at the top left, 1-2-3 along the top) takes params.clockwise true and is laid out with its rows along the top and bottom, as drawn. D is the base along the rows, E the width over the terminals across them, E1 the base across them, b the terminals' width, L their length on the underside from their outer edge, e the pitch. terminalStyle says how the terminals are made, and sets the IPC goals: wrapped (a strip folded round the base's edge and under it, Table 3-5), castellated (plated half-holes in a laminate base, Table 3-9) or gull-wing (Tables 3-2/3-3). The core, glue and wire are cosmetic and default to fill the space the lands leave; params size them where a side view or photograph shows them.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | The base's length along the rows (DB714: B 3.81) |
| `E` | yes | The width over the terminals, across the rows (DB714: A 4.06) |
| `E1` | no | The base's width across the rows: E on a castellated base, E − 2c on a wrapped one (either may be given; c defaults to 0.1), required with gull-wing leads |
| `A` | yes | Overall height, the drawing's maximum (DB714: C 4.06) |
| `A1` | no | Stand-off of a gull-wing base's underside (default 0.1) |
| `b` | yes | The terminals' width (DB714: G 0.71) |
| `L` | yes | The terminals' length on the underside, from their outer edge; a gull-wing's foot (DB714: E 1.02) |
| `c` | no | Terminal thickness: the wrapped strip, the castellated plating or the gull-wing lead, for the 3D body (defaults: 0.1, 0.035, 0.15) |
| `e` | no | Pitch along the rows (DB714: D 1.27); needed with more than one terminal a side |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `terminalStyle` | string | no | How the terminals are made, which sets the land goals: wrapped (the default: a strip folded round the base's edge and back under it, Mini-Circuits' plastic bases), castellated (plated half-holes in a laminate base, MACOM MAPD and MABA) or gull-wing (leads out of a moulded base) One of: `wrapped`, `castellated`, `gull-wing`. |
| `pinsPerSide` | integer | no | Terminal places on each side, including empty ones (default 3) |
| `omit` | integer list | no | Empty places, numbered as if every place were filled |
| `numbering` | string | no | With empty places: sequence (the default: 1, 2, 3, … in order) or places (each terminal keeps its place's number) One of: `sequence`, `places`. |
| `clockwise` | boolean | no | Number clockwise, as most of these datasheets do: pin 1 at the top left, along the top and back along the bottom, the rows laid out along the top and bottom |
| `unwired` | string list | no | Terminals with no wire to them (a not-connected pin), by number, for the 3D body |
| `topLength` | number | no | 3D body: the terminal's land on the base's top, from its edge, mm (default L; 0.15 E1 for gull-wing leads) |
| `castellationDiameter` | number | no | 3D body: a castellated terminal's half-hole, mm (default 0.6 b) |
| `leadExitHeight` | number | no | 3D body: a gull-wing lead's centre where it leaves the base, mm (default halfway up the base) |
| `baseThickness` | number | no | 3D body: the base's thickness, mm (default 0.17 A; 0.3 A for gull-wing leads) |
| `core` | string | no | 3D body: the ferrite core, binocular (the default: two holes, lying on its side) or ring (one hole, standing on its edge) One of: `binocular`, `ring`. |
| `coreAxis` | string | no | 3D body: the core's holes across the rows (the default, each mouth facing a row) or along them One of: `across`, `along`. |
| `coreLength` | number | no | 3D body: the core's length along its holes, mm (default: to fill the space the lands leave) |
| `coreWidth` | number | no | 3D body: the core's width across its holes, mm |
| `coreRound` | number | no | 3D body: the rounding of the core's long edges, mm |
| `holeDiameter` | number | no | 3D body: a binocular core's holes, mm |
| `holeSpacing` | number | no | 3D body: a binocular core's holes centre to centre, mm |
| `ringWall` | number | no | 3D body: a ring core's wall thickness, mm |
| `glueThickness` | number | no | 3D body: the glue under the core, mm (default 0.05; 0 for none) |
| `glueSpread` | number | no | 3D body: how far the glue spreads past the core, mm |
| `glueColour` | string | no | 3D body: the glue's colour, #RRGGBB (default red epoxy) |
| `wireDiameter` | number | no | 3D body: the magnet wire's diameter, mm |
| `turns` | integer | no | 3D body: turns on each binocular wall, or over a ring's top (default as many as fit; 0 for none) |
| `wireColours` | string list | no | 3D body: the colours the turns and wires take in turn, #RRGGBB (default copper, red and green enamel) |
| `topHatThickness` | number | no | 3D body: a flat pick-and-place cap on the core, mm (default none); it carries the pin-1 mark |
| `topHatLength` | number | no | 3D body: the top hat across the rows, mm |
| `topHatWidth` | number | no | 3D body: the top hat along the rows, mm |
| `topHatColour` | string | no | 3D body: the top hat's colour, #RRGGBB |

### sot-143

SOT-143 / SOT-343. Four gull-wing leads, one wide. Draw it with pins 1 (top) and 2 on the left, 3 (bottom) and 4 on the right; the narrow pins sit at ±e/2 and the wide one (pin 1, or pin 2 with widePin 2) is e1 from the other left pin.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the leads |
| `E1` | yes | Body width (without leads) |
| `E` | yes | Overall span from lead tip to lead tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff |
| `e` | yes | Pitch between pins 3 and 4 (and between the narrow left pin and the centre line, doubled) |
| `e1` | no | Pitch from the narrow left pin to the wide one (default: the wide lead flush with the outer edge of the lead across from it, e + (b - b1)/2, as SOT343 drawings that give no e1 show it) |
| `b` | yes | Lead width |
| `b1` | yes | Width of the wide pin |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length (JEDEC L) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `widePin` | integer | no | Which left pin is the wide one: 1 (the default, JEDEC SOT-143) or 2 (Infineon SOT343, whose wide lead is pin 2 at the bottom left) |

### sot-223

SOT-223. Gull-wing leads on one side and a wide tab lead opposite. Draw it with the leads on the left (pin 1 at the top) and the tab on the right; the tab is pin pinsPerSide + 1.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the leads |
| `E1` | yes | Body width (without leads) |
| `E` | yes | Overall span from lead tip to tab tip |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `b2` | yes | Tab lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length (JEDEC L) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Leads on the left side (3 for SOT-223, 5 for SOT-223-5) |

### qfp

QFP / LQFP / TQFP. Gull-wing leads on four sides. Draw it with pin 1 at the top of the left side, numbered counter-clockwise. D and E are the spans over the leads, D1 and E1 the body. Give D2 and E2 for an exposed pad.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Overall length over the leads, along Y (the left and right rows) |
| `D1` | yes | Body length along Y |
| `E` | yes | Overall width over the leads, along X (the top and bottom rows) |
| `E1` | yes | Body width along X |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length (JEDEC L) |
| `D2` | no | Exposed pad length along Y |
| `E2` | no | Exposed pad width along X |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `nd` | integer | yes | Leads on each of the left and right sides (JEDEC ND) |
| `ne` | integer | yes | Leads on each of the top and bottom sides (JEDEC NE) |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top of the left side, down the left, along the bottom, up the right, along the top) |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |
| `kind` | string | no | The package family name, for the 3D model One of: `QFP`, `LQFP`, `TQFP`, `MQFP`, `VQFP`, `HTQFP`. |

### qfn

QFN. Terminals on four sides of a no-lead body. Draw it with pin 1 at the top of the left side, numbered counter-clockwise. E is the body along X, D along Y; D2 and E2 the exposed pad.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along Y |
| `E` | yes | Body width along X |
| `A` | yes | Height (maximum) |
| `A1` | no | Terminal standoff |
| `A3` | no | Lead frame thickness (for the 3D body) |
| `e` | no | Terminal pitch (required unless package.terminals is given) |
| `b` | no | Terminal width (required unless package.terminals is given) |
| `L` | no | Terminal length, from its outer end in (required unless package.terminals is given) |
| `L1` | no | Terminal pull-back: how far the terminals' outer ends sit in from the body edge (TQFN, pull-back QFN; default 0) |
| `L3` | no | How far each terminal's plating climbs the end face it exits by, from the underside, for the 3D body (Comchip CDBU0240's L-shaped terminals; default none). Over A3 and under A. With L1, a strip b3 wide joins the pulled-back terminal to the end face |
| `b3` | no | The width of the strip a terminal climbs the end face by (L3), centred on the terminal, for the 3D body (Nexperia SOD1608's narrower side pads; default the terminal's width) |
| `D2` | no | Exposed pad length along Y |
| `E2` | no | Exposed pad width along X |
| `Ab` | no | Lidded body: the base's top above the seating plane. The base is the full D × E; a lid drafted by params.lidDraft stands on it up to A, Dl × El at its top (MACOM AQFN). For the 3D body; give Ab, Dl and El together |
| `Dl` | no | Lidded body: the lid's top length along Y |
| `El` | no | Lidded body: the lid's top width along X |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `nd` | integer | no | Leads on each of the left and right sides (JEDEC ND) (required unless package.terminals is given) |
| `ne` | integer | no | Leads on each of the top and bottom sides (JEDEC NE) (required unless package.terminals is given) |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top of the left side, down the left, along the bottom, up the right, along the top) |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |
| `exposedPadChamfer` | number | no | A 45° chamfer on the D2 × E2 exposed pad's pin-1 corner, in mm, for the 3D body (a pad in exposedPads gives its own chamfer); the land stays rectangular |
| `exposedPadChamferCorner` | string | no | The corner of the D2 × E2 pad that exposedPadChamfer cuts, in top view: top-left (pin 1's, the default), top-right, bottom-left or bottom-right, or all four (all: NXP QFN48 98ASA00616D) One of: `top-left`, `top-right`, `bottom-left`, `bottom-right`, `all`. |
| `cornerPadSize` | number | no | Square mechanical pads in the body's four corners (TI RGE0024P A1-A4): each pad's side, in mm. They are soldered and connected to nothing: pads MP in every land pattern, and terminals on the 3D body. Give cornerPadInset with it |
| `cornerPadInset` | number | no | How far each corner pad's centre is in from the body's sides, both ways, in mm (TI RGE0024P: 0.25), with cornerPadSize |
| `pullBackLands` | string | no | With L1, how the IPC lands of the pulled-back terminals are sized: ipc (the default: the no-lead goals from the terminals' outer ends) or pad (each land the terminal at its nominal size at every density level, as Bourns advises for its TBU packages: no larger than the pad). IPC-7351 (2005) gives no goals for pulled-back terminals. One of: `ipc`, `pad`. |
| `kind` | string | no | The package family name, for the 3D model One of: `QFN`, `VQFN`, `WQFN`, `UQFN`, `TQFN`, `XQFN`, `VFQFPN`, `MLF`, `LFCSP`, `PQFN`, `PowerFLAT`, `LCC`. |
| `lidDraft` | number | no | A lidded body's lid side draft, in degrees, from its top outward down to the base (default 10; with Ab, Dl and El) |

### dfn

DFN / SON. Terminals on the left and right of a no-lead body. Draw it with the rows vertical, pin 1 at the top of the left row, numbered down the left and up the right. E is the body across the rows (X), D along them (Y); D2 and E2 the exposed pad.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along Y |
| `E` | yes | Body width along X |
| `A` | yes | Height (maximum) |
| `A1` | no | Terminal standoff |
| `A3` | no | Lead frame thickness (for the 3D body) |
| `e` | no | Terminal pitch (required unless package.terminals is given) |
| `b` | no | Terminal width (required unless package.terminals is given) |
| `L` | no | Terminal length, from its outer end in (required unless package.terminals is given) |
| `L1` | no | Terminal pull-back: how far the terminals' outer ends sit in from the body edge (TQFN, pull-back QFN; default 0) |
| `L3` | no | How far each terminal's plating climbs the end face it exits by, from the underside, for the 3D body (Comchip CDBU0240's L-shaped terminals; default none). Over A3 and under A. With L1, a strip b3 wide joins the pulled-back terminal to the end face |
| `b3` | no | The width of the strip a terminal climbs the end face by (L3), centred on the terminal, for the 3D body (Nexperia SOD1608's narrower side pads; default the terminal's width) |
| `D2` | no | Exposed pad length along Y |
| `E2` | no | Exposed pad width along X |
| `Ab` | no | Lidded body: the base's top above the seating plane. The base is the full D × E; a lid drafted by params.lidDraft stands on it up to A, Dl × El at its top (MACOM AQFN). For the 3D body; give Ab, Dl and El together |
| `Dl` | no | Lidded body: the lid's top length along Y |
| `El` | no | Lidded body: the lid's top width along X |
| `G` | no | The gap between the two rows' terminals under the body, when the drawing states it: the IPC lands' inner ends stop at the terminals', this far apart, rather than run in by the tolerances of E and the lengths. For two opposite rows with no exposed pad (TTM C6N50Z4) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | no | Terminal places on each side, including empty places (required unless package.terminals is given) |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top of the left side, down the left, along the bottom, up the right, along the top) |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |
| `exposedPadChamfer` | number | no | A 45° chamfer on the D2 × E2 exposed pad's pin-1 corner, in mm, for the 3D body (a pad in exposedPads gives its own chamfer); the land stays rectangular |
| `exposedPadChamferCorner` | string | no | The corner of the D2 × E2 pad that exposedPadChamfer cuts, in top view: top-left (pin 1's, the default), top-right, bottom-left or bottom-right, or all four (all: NXP QFN48 98ASA00616D) One of: `top-left`, `top-right`, `bottom-left`, `bottom-right`, `all`. |
| `cornerPadSize` | number | no | Square mechanical pads in the body's four corners (TI RGE0024P A1-A4): each pad's side, in mm. They are soldered and connected to nothing: pads MP in every land pattern, and terminals on the 3D body. Give cornerPadInset with it |
| `cornerPadInset` | number | no | How far each corner pad's centre is in from the body's sides, both ways, in mm (TI RGE0024P: 0.25), with cornerPadSize |
| `pullBackLands` | string | no | With L1, how the IPC lands of the pulled-back terminals are sized: ipc (the default: the no-lead goals from the terminals' outer ends) or pad (each land the terminal at its nominal size at every density level, as Bourns advises for its TBU packages: no larger than the pad). IPC-7351 (2005) gives no goals for pulled-back terminals. One of: `ipc`, `pad`. |
| `kind` | string | no | The package family name, for the 3D model One of: `DFN`, `SON`, `VSON`, `WSON`, `USON`, `TDFN`, `UDFN`, `WDFN`, `XDFN`, `VDFN`, `WQFN`, `TQFN`, `XSON`, `X2SON`, `TDSON`, `TSDSON`, `QFN`, `LFCSP`, `PQFN`, `PowerFLAT`, `MicroSMP`. |
| `polarised` | boolean | no | Whether pin 1 is marked (default true). false for a two-terminal part with no polarity, such as a bidirectional ESD diode: no pin-1 mark on the silkscreen, no chamfer on the assembly outline, and no dot or band on the body unless package.body asks for one |
| `lidDraft` | number | no | A lidded body's lid side draft, in degrees, from its top outward down to the base (default 10; with Ab, Dl and El) |

### sod

SOD-123 / SOD-323 / SOD-523. Moulded diode with a lead at each end, gull-wing (SOD-123) or flat (SOD-123F, SOD-323F). Draw it with the leads at the left and right, pin 1 (cathode) on the left.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `E1` | yes | Body length between its ends (X) |
| `D` | yes | Body width (Y) |
| `E` | yes | Overall length from lead end to lead end (X) |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Lead contact length on the board, from its outer end |
| `G` | no | The space between the two leads' contacts under the body, when the drawing states it (REF or TYP taken as exact): it replaces the E − 2 × L tolerance stack in the IPC calculation where larger |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `form` | string | no | Lead form: gull-wing (default) or flat One of: `gull-wing`, `flat`. |
| `kind` | string | no | The package name for the 3D model ("SOD-123") |
| `polarised` | boolean | no | Whether the part has a cathode: default true. false for a bidirectional TVS or other unpolarised part: the footprints then carry no polarity mark, and the body no band unless package.body.pin1Band asks for one (a bidirectional part printed with a band) |

### do-214

DO-214 (SMA / SMB / SMC). Moulded diode with J-bend leads folded under the body (SMA, SMB, SMC). Draw it with the leads at the left and right, pin 1 (cathode) on the left. L is the lead's contact length under the body, from its outer end.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `E1` | yes | Body length between its ends (X) |
| `D` | yes | Body width (Y) |
| `E` | yes | Overall length from lead end to lead end (X) |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Lead contact length on the board, from its outer end |
| `G` | no | The space between the two leads' contacts under the body, when the drawing states it (REF or TYP taken as exact): it replaces the E − 2 × L tolerance stack in the IPC calculation where larger |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `kind` | string | no | The package name for the 3D model ("SMA") |
| `polarised` | boolean | no | Whether the part has a cathode: default true. false for a bidirectional TVS or other unpolarised part: the footprints then carry no polarity mark, and the body no band unless package.body.pin1Band asks for one (a bidirectional part printed with a band) |

### moulded-capacitor

Moulded capacitor (tantalum / polymer). Moulded-body capacitor with terminations folded under each end. Draw it with the terminations at the left and right, pin 1 (anode, +) on the left. L, W, H the body, F the termination width, S its contact length under the body from the end.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Overall length over the terminations (X) |
| `W` | yes | Body width (Y) |
| `H` | yes | Height (maximum) |
| `F` | yes | Termination width |
| `S` | yes | Termination contact length under the body, from the end |
| `c` | no | Termination thickness, for the 3D body (default 0.10; undertab plates are often thinner; plated caps 0.05; a stack's frame 0.15) |
| `B` | no | terminations l-shape: the width (Y) of the notch at the outer edge of each plate under the body, for the 3D body; give D too |
| `D` | no | terminations l-shape: the notch's depth inward from the end, for the 3D body; give B too |
| `G` | no | The space between the two terminations under the body, when the drawing states it (AVX's "S min"): it replaces the L − 2 × S tolerance stack in the IPC calculation |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `dielectric` | string | no | Sets the 3D body's colours: tantalum (default), polymer or niobium One of: `tantalum`, `polymer`, `niobium`. |
| `caseCode` | string | no | The EIA case code ("3528-21") |
| `terminations` | string | no | wraparound (default): terminations run down the ends and fold under the body (IPC-7351 Table 3-11). bottom-only: undertab plates under the body only, flush with its ends (KYOCERA AVX TCT, KEMET T597, Vishay MicroTan; Table 3-8). plated-cap: a leadframeless square-edged block with plated caps S long over each end, as an MLCC's (Vishay T54/T59 EE). l-shape: a leadframeless block with an L-shaped plate F wide up each end face and S under it (Vishay EL, M1). Both leadframeless forms keep the Table 3-11 lands One of: `wraparound`, `bottom-only`, `plated-cap`, `l-shape`. |
| `rows` | integer | no | A stack of chips held in an end frame at each end (Vishay T54 M2, E2…6E): how many chips high (default 1). The frame is F wide, folded S under the bottom and over the top |
| `columns` | integer | no | A stack: how many chips across W (default 1) |
| `chips` | string | no | A stack's chips: plated-cap (default; EE chips with their own plated caps) or plain (M1 chips, their plates under the frame) One of: `plated-cap`, `plain`. |

### melf

MELF / MiniMELF. Cylindrical part with an end cap at each end. Draw it lying along X, pin 1 on the left. Set polarised for diodes (pin 1 = cathode).

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Overall length (X) |
| `D` | yes | Diameter |
| `T` | yes | End cap length |
| `B` | no | Cathode band width, by pin 1's cap (polarised; for the 3D body; default 0.15 L) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `polarised` | boolean | no | Whether pin 1 is marked (diodes); default false |
| `material` | string | no | The body, for the 3D model: glass (translucent amber with a black band; the default when polarised) or plastic (opaque; the default otherwise) One of: `glass`, `plastic`. |

### sot-89

SOT-89. Flat leads on one side, the centre lead running under the body to a tab on the other. Draw it with the leads on the left (pin 1 at the top) and the tab on the right. E is the overall length from lead tips to tab end, E1 the body, L how far the leads stand out of the body.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the row of leads (Y) |
| `E1` | yes | Body width from the lead side to the tab side (X) |
| `E` | yes | Overall length from the lead tips to the tab end (X; HE) |
| `A` | yes | Height (maximum) |
| `e` | yes | Lead pitch |
| `b` | yes | Outer lead width |
| `b1` | yes | Centre lead width |
| `b2` | yes | Tab width (D1 on some drawings) |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | How far the leads stand out of the body |
| `L1` | no | The tab land's contact length from the tab end inwards, including the paddle under the body (default: the tab protrusion plus three quarters of E1) |
| `L2` | no | How far the tab stands out of the body, with leads on the tab side (default L3) |
| `L3` | no | How far the tab-side leads stand out of the body, with leads on the tab side (default L; Nisshinbo SOT-89-5: 0.85 against L 1.0) |
| `R` | no | The radius of the tab's two outer corners in plan, for the 3D body (Diodes SOT89-5: R0.2; default square) |
| `b3` | no | The width of the tab beyond the body edge, where it steps down to a stub, for the 3D body (Nisshinbo SOT-89-5: 0.4 against b2 1.6; default b2) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `leads` | integer | no | Number of leads (odd; the centre one carries the tab); default 3 |
| `tabSideLeads` | boolean | no | Two more leads on the tab side, either side of the tab and opposite the outer leads, numbered on counter-clockwise (SOT-89-5: 4 at the bottom right, 5 at the top right). E is then the overall length over the leads, and sets their tip-to-tip span; they stand out L3 (default L), the tab L2 (default L3). Three leads only |

### power-tab

DPAK / D²PAK (TO-252 / TO-263). Gull-wing leads on one side and a heat-sink tab on the other. Draw it with the leads on the left (place 1 at the top) and the tab on the right. D is the body length from the lead side to the tab side, H the overall length from lead tips to tab end (or L1 the leads' length from the body), L3 how far the tab stands out of the body, D1 the tab's exposed underside.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length from the lead side to the tab side (X) |
| `E` | yes | Body width along the row of leads (Y) |
| `H` | no | Overall length from the lead tips to the tab end (X). Give H or L1, or both without L3 |
| `L1` | no | The leads' length from the body edge to their tips, instead of H, where the drawing gives that (LTC DD-Pak: .143 +.012/-.020 in). The lead tips are then D/2 + L1 from the centre |
| `A2` | no | Height of the leads' centre line where they leave the body, for the 3D body (LTC DD-Pak: .095-.115 in; default 40 % of A) |
| `A` | yes | Height (maximum) |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `c` | no | Lead thickness (for the 3D body) |
| `L` | yes | Foot length (JEDEC L) |
| `b3` | yes | Tab width (Y; E1 on some drawings) |
| `c2` | no | Tab thickness (for the 3D body) |
| `E2` | no | The tab's width where it leaves the body, where it is wider than its exposed underside b3, for the 3D body (TI KTT: about the body's width, 9.65-10.67, against b3 6.22; default b3) |
| `b4` | no | The width of the tab's end, where its corners are chamfered, for the 3D body (LTC DD-Pak: .256 in, 15° chamfers; default E2, square; the corners are chamfered at 15° to the end edge) |
| `L3` | no | How far the tab stands out of the body. Left out when H and L1 are both given, it is H − D − L1 (Nexperia LFPAK56: the drawing gives the leads from the body and H overall) |
| `D1` | yes | Length of the tab's exposed underside, from its end inwards |
| `L2` | no | How far a cut lead's stub stands out of the body, for the 3D body (ST D2PAK: 1.30-1.75; default 1 mm or less) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `leads` | integer | yes | Number of lead places, including a cut one |
| `cutLead` | integer | no | The place (1 at the top) whose lead is cut to a stub, if any |
| `tabPin` | string | no | The tab's pin number (default: the cut lead's number, else one past the last lead) |
| `kind` | string | no | The package name for the 3D model One of: `TO-252`, `TO-263`, `TO-268`, `DPAK`, `D2PAK`, `D3PAK`. |

### do-218

DO-218 (heat-sink plate and one J-bend lead). Power diodes and TVS in DO-218AB/AC: a heat-sink plate under the body, set in from the left end and possibly wider than the moulding, and one J-bend lead folded under the right end. Pad 1 is the lead, pad 2 the heat sink. Name them through package.pinout (A1/A2, or A/K).

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `E` | yes | Moulding length along X (Vishay 13.3-13.7) |
| `D` | yes | Moulding width along Y (Vishay 8.3-8.7) |
| `A` | yes | Height (maximum) |
| `H` | yes | Overall length from the moulding's left (heat-sink) end to the lead tip (Vishay 15.0-16.0) |
| `D2` | yes | Heat-sink width along Y; may be wider than the moulding (Vishay 9.5-10.5) |
| `E2` | yes | Heat-sink length along X (Vishay 8.7-9.3) |
| `E3` | yes | From the moulding's left end to the heat sink's right end (Vishay 9.7-10.3): the heat sink is set in E3 − E2 from the left end |
| `b` | yes | Lead width (Y) (Vishay 2.4-3.0) |
| `L` | yes | The J lead's foot on the board, from its tip inwards (Vishay 1.5-2.5) |
| `A1` | no | Moulding standoff above the seating plane, for the 3D body (Vishay 0.10 nominal; default 0.1) |
| `A2` | no | Height of the lead's top where it leaves the body, for the 3D body (Vishay 2.5-3.5; default 60 % of A) |
| `c` | no | Lead thickness, for the 3D body (default 0.5) |
| `c2` | no | Heat-sink thickness, for the 3D body (default 40 % of A) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `polarised` | boolean | no | Whether the part is unidirectional, its cathode marked (a bar on the silkscreen, a band on the body); default false, as for bidirectional TVS |
| `cathode` | string | no | Which terminal is the cathode on a polarised part (required with polarised): lead (pad 1) or heatsink (pad 2) One of: `lead`, `heatsink`. |

### metal-frame-capacitor

Metal-frame MLCC (single or stacked). Ceramic capacitor of one or two stacked chips held between two metal frames, each frame's foot bent inward under the body (TDK CKG, KEMET KPS, Murata KRM). Draw it with the frames at the left and right, pin 1 on the left. L, W, T the part over its frames, E each foot's length under the body from the end.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Overall length over the frames (X) |
| `W` | yes | Width (Y) |
| `T` | yes | Height (maximum), from the board |
| `E` | yes | Frame foot length under the body, from the outer end (TDK's "metal-frame width") |
| `F` | no | Frame foot width across the part (Y; default W) |
| `c` | no | Frame thickness, for the 3D body |
| `A1` | no | The chips' standoff above the board, for the 3D body |
| `G` | no | The space between the two terminations under the body, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × E tolerance stack in the IPC calculation where larger |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `stack` | integer | no | Chips between the frames: 1 (default) or 2 stacked (TDK CKG..N) |

### chip-array

Chip array (resistor / capacitor network). Chip array with terminations along both long sides. Draw it with the rows vertical, pin 1 at the top of the left row. E is the width across the rows (X), D the length along them (Y), L how far each termination reaches in from the edge on the underside.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Length along the rows (Y) |
| `E` | yes | Width across the rows (X) |
| `A` | yes | Height (maximum) |
| `e` | yes | Termination pitch |
| `b` | yes | Termination width |
| `L` | yes | Termination length on the underside, in from the edge |
| `b1` | no | Width of the end terminations, the first and last of each row (default b) |
| `L1` | no | Termination length along the top, for the 3D body (default L) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Terminations on each side |
| `style` | string | no | convex (default: terminations wrap the straight edge), concave (terminations in half-round notches) or flat (a flat terminal type, sized and drawn as convex) One of: `convex`, `concave`, `flat`. |

### aluminium-electrolytic

Aluminium electrolytic capacitor (V-chip). Can on a square seat plate with a flat terminal out of each side. Draw it with the terminals at the left and right, pin 1 (positive) on the left. D the can diameter, H the height, A the plate side, C the length over the terminals, W the terminal width, P the gap between the terminals' inner ends. An anti-vibration can (params.antiVibration) stands on a taller holder with four dummy terminals, one each side of each terminal: J their span, Wd and Ld each one's width and length, Sd the gap between the pairs.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Can diameter |
| `H` | yes | Overall height |
| `A` | yes | Seat plate width across the terminals (Y); its side when square |
| `B` | no | Seat plate length along the terminals (X), when not square (default A). Anti-vibration plates are often longer: KEMET's H |
| `C` | yes | Overall length over the terminals (X) |
| `W` | yes | Terminal width |
| `P` | yes | Gap between the terminals' inner ends: the IPC calculation takes the gap between the lands (S) from it |
| `Wv` | no | Width of the vent score's arms, for the 3D body (default 0.03 × D, 0.1 to 0.4) |
| `J` | no | Anti-vibration: the dummy terminals' span, outer edge to outer edge across the pair beside one terminal (Y) (default W + 0.3 + 2 × Wd) |
| `Wd` | no | Anti-vibration: each dummy terminal's width (Y) (default from J, 0.15 clear of the terminal) |
| `Ld` | no | Anti-vibration: each dummy terminal's length along the terminals (X) (default 0.07 × B, at least 0.5) |
| `Sd` | no | Anti-vibration: the gap between the inner ends of the dummies at the two ends (X) (default 0.8 × B less two dummy lengths) |
| `Hh` | no | Anti-vibration: the holder's corner posts' height above the board, for the 3D body (default 0.4 × H) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `vent` | string | no | The safety vent stamped into the can's top, on the 3D body: none (the default), cross, y or k. Give one only where the datasheet or photos show it One of: `none`, `cross`, `y`, `k`. |
| `topMarkInset` | number | no | The 3D body's printed negative segment on the can's top: its chord's distance from the can's axis, in mm (default a tenth of the radius); larger draws a narrower mark |
| `antiVibration` | boolean | no | The anti-vibration form: a taller holder with corner posts and four dummy terminals, soldered but unconnected, landed as pads MP |

### wound-inductor

Wire-wound power inductor. Power inductor with a terminal under each end, shielded (ferrite block), unshielded (drum core) or semi-shielded (a drum with round-cornered square flanges and the winding sealed in resin between them, as Bourns SRN). Draw it with the terminals at the left and right. L the length over the terminals, W the width, H the height, b the terminal width, T the terminal length under the body from each end.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminals (X) |
| `W` | yes | Width (Y) |
| `H` | yes | Height (maximum) |
| `b` | yes | Terminal width |
| `T` | yes | Terminal length under the body, from each end |
| `G` | no | The space between the two terminations under the body, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T tolerance stack in the IPC calculation where larger |
| `R` | no | Semi-shielded: the radius about the centre that rounds the flanges' corners, between half the longer side and half the diagonal (Bourns SRN6045: about 3.4 on a 6.0 square), for the 3D body |
| `H1` | no | Semi-shielded: the bottom flange's height, for the 3D body (default 0.30 H) |
| `H2` | no | Semi-shielded: the top flange's height, for the 3D body (default 0.22 H) |
| `S` | no | Semi-shielded: the width of the wire slot in the middle of each terminal side, for the 3D body (default none) |
| `S1` | no | Semi-shielded: the wire slot's depth, for the 3D body (default the smaller of 0.3 and 0.2 W; needs S) |
| `N` | no | Semi-shielded: the width along X of a square notch cut out of each flange corner where the wire leaves, for the 3D body (default none) |
| `N1` | no | Semi-shielded: the corner notch's depth along Y, for the 3D body (default N; needs N) |
| `L2` | no | Semi-shielded: the top flange's length (X) where smaller than the bottom one's, for the 3D body (default L) |
| `W2` | no | Semi-shielded: the top flange's width (Y) where smaller than the bottom one's, for the 3D body (default W) |
| `R2` | no | Semi-shielded: the top flange's corner radius, for the 3D body (default R scaled to the top flange) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `style` | string | no | shielded (default), unshielded or semi-shielded One of: `shielded`, `unshielded`, `semi-shielded`. |
| `notchFlanges` | string | no | Semi-shielded: which flanges the corner notches (N) cut: both (default), bottom or top One of: `both`, `bottom`, `top`. |
| `terminations` | string | no | How the terminals sit, for the IPC fillets: wraparound (up the end faces, toe fillets as a chip's; the shielded default) or bottom-only (under the body only, IPC-7351 Table 3-8; the unshielded and semi-shielded default) One of: `wraparound`, `bottom-only`. |

### lga

LGA (perimeter lands). Lands on the underside along the edges, stopping short of them. Draw it with pin 1 at the top of the left side, numbered counter-clockwise; nd lands on each of the left and right sides, ne on the top and bottom (0 for two rows). L1 is how far the lands stop short of the edge. At the corners the rows may interleave, the side lands reaching past the end lands' inner ends, as long as they are apart across (the 14-land 2.5 × 3 mm IMUs).

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along Y |
| `E` | yes | Body width along X |
| `A` | yes | Height (maximum) |
| `e` | yes | Land pitch |
| `b` | yes | Land width |
| `L` | yes | Land length |
| `L1` | no | How far the lands stop short of the body edge |
| `D2` | no | Central pad length along Y |
| `E2` | no | Central pad width along X |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `nd` | integer | yes | Lands on each of the left and right sides |
| `ne` | integer | no | Lands on each of the top and bottom sides (0 for none) |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top of the left side, down the left, along the bottom, up the right, along the top) |
| `exposedPadNumber` | string | no | The exposed pad's pin number (default: one more than the last lead) |

### crystal-2

Ceramic SMD crystal, two pads. Ceramic crystal with a pad across each end. Enter the drawing's top view: L along the pads' axis, W across it. Lp and Wp are the pad sizes along L and W, eL the pads' centre distance (the gap between them plus Lp).

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Body length, across the drawing's top view (the side with pins 1 and 2) |
| `W` | yes | Body width, up the drawing's top view |
| `A` | yes | Height, from the pads' undersides to the top of the lid (a drawing usually gives only a maximum) |
| `A1` | no | How far the pads stand proud of the ceramic (default 0.02) |
| `Lp` | yes | Pad size along L |
| `Wp` | yes | Pad size along W |
| `eL` | yes | Pad centre pitch along L: the gap between the pads plus Lp |
| `R` | no | Radius of the plated quarter-round castellations in the base's corners (0 for none; default proportional, 3D model only) |
| `C` | no | Chamfer on the index pad's inner corner, seen from below (3D model only; default a quarter of the smaller pad side on four-pad parts; 0 for none) |
| `Ts` | no | Thickness of the seal ring between the ceramic and the lid (3D model only; default min(0.12, 0.1 A)) |
| `Tl` | no | Thickness of the lid (3D model only; default min(0.10, 0.08 A)) |
| `Sl` | no | How far the lid stops short of the body's edge, all round (3D model only; default 6 % of the smaller body side, 0.12 to 0.35) |
| `Rl` | no | Radius of the lid's corners in plan (3D model only; default 8 % of the lid's smaller side, or more to clear the castellations; 0 for square) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `terminations` | string | no | Which IPC-7351 fillet goals the lands use: no-lead (Table 3-14: toe only, no heel), bottom-only (Table 3-8: toe and heel) or castellated (Table 3-9). Default bottom-only. One of: `no-lead`, `bottom-only`, `castellated`. |

### crystal-4

Ceramic SMD crystal or oscillator, four pads. Ceramic crystal, oscillator, TCXO or VCXO with a pad in each corner. Enter the drawing's top view: L across it with pins 1 and 2 along the bottom edge, pin 1 at the bottom left, W up it. Lp and Wp are the pad sizes along L and W, eL and eW the pads' centre distances (each gap plus the pad). The footprint is in IPC zero orientation, the drawing turned a quarter turn clockwise: pin 1 at the top left, L along Y.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Body length, across the drawing's top view (the side with pins 1 and 2) |
| `W` | yes | Body width, up the drawing's top view |
| `A` | yes | Height, from the pads' undersides to the top of the lid (a drawing usually gives only a maximum) |
| `A1` | no | How far the pads stand proud of the ceramic (default 0.02) |
| `Lp` | yes | Pad size along L |
| `Wp` | yes | Pad size along W |
| `eL` | yes | Pad centre pitch along L: the gap between the pads plus Lp |
| `eW` | yes | Pad centre pitch along W: the gap between the pads plus Wp |
| `R` | no | Radius of the plated quarter-round castellations in the base's corners (0 for none; default proportional, 3D model only) |
| `C` | no | Chamfer on the index pad's inner corner, seen from below (3D model only; default a quarter of the smaller pad side on four-pad parts; 0 for none) |
| `Ts` | no | Thickness of the seal ring between the ceramic and the lid (3D model only; default min(0.12, 0.1 A)) |
| `Tl` | no | Thickness of the lid (3D model only; default min(0.10, 0.08 A)) |
| `Sl` | no | How far the lid stops short of the body's edge, all round (3D model only; default 6 % of the smaller body side, 0.12 to 0.35) |
| `Rl` | no | Radius of the lid's corners in plan (3D model only; default 8 % of the lid's smaller side, or more to clear the castellations; 0 for square) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `terminations` | string | no | Which IPC-7351 fillet goals the lands use: no-lead (Table 3-14: toe only, no heel), bottom-only (Table 3-8: toe and heel) or castellated (Table 3-9). Default no-lead. One of: `no-lead`, `bottom-only`, `castellated`. |
| `mark` | string | no | The pin-1 mark on the lid: dot (default) or none (most four-pad crystals) One of: `dot`, `none`. |
| `chamferedPad` | integer | no | The pad whose inner corner carries the index chamfer C (default 1; ECS ECX-1637B chamfers pad 4), for the 3D model |

### soj

SOJ (J-lead small outline). J leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. E is the span over the leads; T is each lead's contact with the board, measured inwards from its outer face.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows |
| `E1` | yes | Body width across the rows |
| `E` | yes | Overall span over the leads |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff from the seating plane to the body's underside |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `T` | yes | Terminal length: the lead's contact with the board, from its outer face inwards (IPC-7351 T) |
| `b1` | no | The lead's width from the body down to its underside (B or b1 on drawings), for the 3D model (default b) |
| `c` | no | Lead thickness, for the 3D model (default 0.22) |
| `Ae` | no | params.leads formed-under: the lead's centre line where it leaves the body's side, for the 3D model (ADI 21-0382: 0.926, its top 1.016 less c/2; default 40 % up the body) |
| `R` | no | params.leads formed-under: the bends' radius on the lead's centre line, for the 3D model (default about c) |
| `Ej` | no | The spacing of the J curls' inner legs, centre line to centre line, for the 3D model (E on drawings that call the span over the leads E2; default E − c − 1.6) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `leads` | string | no | The lead form: j (J curls under the body, the default) or formed-under (TSOC: out of the side level, down the outside at E and in under the body as a flat foot T long, for a low standoff; ADI/Maxim 21-0382). The lands are the J-lead ones either way One of: `j`, `formed-under`. |
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right) |

### plcc

PLCC (J-lead chip carrier). J leads on four sides. Draw it with pin 1 at the centre of the top side, numbered counter-clockwise. D and E are the spans over the leads, D1 and E1 the body; T is each lead's contact with the board, measured inwards from its outer face. ne (leads on the top and bottom) must be odd.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Overall length over the leads, along Y (the left and right rows) |
| `D1` | yes | Body length along Y |
| `E` | yes | Overall width over the leads, along X (the top and bottom rows) |
| `E1` | yes | Body width along X |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width |
| `T` | yes | Terminal length: the lead's contact with the board, from its outer face inwards (IPC-7351 T) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `nd` | integer | yes | Leads on each of the left and right sides (JEDEC ND) |
| `ne` | integer | yes | Leads on each of the top and bottom sides (JEDEC NE) |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the centre of the top side, counter-clockwise) |

### lccc

LCCC (leadless ceramic chip carrier). Castellated terminals on four sides of a ceramic body, the pads L in from its edge on the underside. Draw it with pin 1 at the centre of the top side, numbered counter-clockwise (TI FK: 3 2 1 20 19 along the top). D and E are the body, along Y and X; nd and ne the terminals on the left and right, and on the top and bottom, sides (ne odd).

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along Y (the left and right sides) |
| `E` | yes | Body width along X (the top and bottom sides) |
| `A` | yes | Seated height, to the lid's top (maximum) |
| `A1` | no | How far the pads stand proud of the ceramic's underside, for the 3D model (default 0.03) |
| `e` | yes | Terminal pitch |
| `b` | yes | Pad width along its side |
| `L` | yes | Pad length in from the body's edge on the underside |
| `d` | no | The castellations' diameter, for the 3D model (default 0.7 × b) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `nd` | integer | yes | Leads on each of the left and right sides (JEDEC ND) |
| `ne` | integer | yes | Leads on each of the top and bottom sides (JEDEC NE) |
| `omit` | integer list | no | Empty terminal places, numbered as if every place were filled (1 at the centre of the top side, counter-clockwise) |

### to-can

Metal-can transistor outline (TO-18, TO-46, TO-5, TO-39). A round header (flange) with a key tab, a can on it, and round leads on a circle running straight down through the board. Enter the leads seen from above: drawings usually show a bottom view, which mirrors them. Pin 1 lies at pin1Angle (default 180°, on −X), the others counter-clockwise from it, leadSpacing apart (default 90° for three leads, else evenly round the circle). The footprint is the manufacturer's (landPatterns.manufacturer), or else the profile's through-hole levels from the lead diameter b.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | The can's diameter |
| `D1` | yes | The header's (flange's) diameter, at least the can's |
| `A` | yes | Height from the header's underside to the can's top |
| `A1` | no | The header's underside above the board (default 0, resting on it) |
| `e` | yes | The diameter of the circle the leads' centres lie on |
| `b` | yes | Lead diameter |
| `L` | yes | The leads' length below the header, for the 3D model |
| `k` | no | The key tab's width (default none: no tab) |
| `k1` | no | How far the key tab reaches out past the header's edge (with k) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `leads` | integer | no | The number of leads (default 3) |
| `leadSpacing` | number | no | The angle between neighbouring leads in degrees (default 90 for three leads, else 360 / leads) |
| `pin1Angle` | number | no | Pin 1's direction seen from above, degrees counter-clockwise from +X (default 180, on −X) |
| `tabAngle` | number | no | The key tab's direction seen from above, degrees counter-clockwise from +X (default half a lead spacing clockwise from pin 1) |

### bga

BGA (ball grid array). Ball grid arrays, including fine-pitch BGAs and wafer-level chip-scale packages (WLCSP, DSBGA). Read the drawing from above, with ball A1 at the top left: rows are lettered from the top down (A, B, C, … without I, O, Q, S, X and Z; then AA, AB, …) and columns numbered from the left. Give the full matrix (rows × columns) and list the empty places in omit.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along Y (the rows' direction, A to the last row) |
| `E` | yes | Body width along X (the columns' direction) |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Ball height: from the seating plane to the package underside (a pillar's or flat bump's height; required for them) |
| `A2` | no | Body thickness (substrate and mould; the substrate alone when A4 is given), for the 3D body (ST VFBGA: 0.51-0.62; default A - A1) |
| `b` | yes | Ball diameter, or a pillar's side (terminals: pillar) |
| `e` | yes | Ball pitch |
| `eD` | no | Row pitch along Y, when it differs from e |
| `F` | no | From the body's left edge to column 1's centre, where the grid is off centre (ST WLCSP: F; default centred) |
| `G` | no | From the body's top edge (row A's side) to row A's centre, where the grid is off centre (ST WLCSP-180: G 0.477; default centred) |
| `R` | no | A pillar's corner radius, for the 3D model (default 0.15 × b; 0 for square corners) |
| `A3` | no | A pillar's solder cap height, for the 3D model: the cap between the pillar and the board, within A1 (TI PowerWCSP; default none). On a wafer-level part with balls, the die's backside coating over A2 (Renesas CS16-11A's A3 REF; default none) |
| `b1` | no | The pillars' solder cap diameter, with A3 (default the pillar's side, b) |
| `A4` | no | The mould cap's thickness over the substrate, as ST draws it (request 20261222-0230 item 11): with A4, A2 is the substrate alone, and the body A2 + A4. Not on wafer-level parts |
| `Dc` | no | The cap's, lid's or die's foot along Y, on the substrate, for the 3D body (default: a moulded cap fills the substrate; a lid stops short of its edge; a bare die is about 40 % of it) |
| `Ec` | no | The cap's, lid's or die's foot along X (default as Dc) |
| `Rc` | no | The cap's or lid's corner radius in plan, for the 3D body (default 0 for a moulded cap, proportional for a lid) |
| `Tf` | no | kind lidded: a stepped lid's flange thickness above the substrate; the flange covers Dc x Ec and the lid's raised top Dt x Et stands on it (default a plain plate) |
| `Dt` | no | kind lidded, with Tf: the lid's raised top along Y (default the lid less max(1.0, 10 % of its smaller side) each side) |
| `Et` | no | kind lidded, with Tf: the lid's raised top along X (default as Dt) |
| `Ws` | no | Window BGA: the width of the encapsulant strip down the underside between the ball fields, over the bond wires (Micron FBGA-96: 1.8) |
| `Hs` | no | Window BGA: how far the strip stands proud of the substrate's underside, less than A1 (Micron: 0.155; default min(0.1, A1 / 3)) |
| `Ls` | no | Window BGA: the strip's length along Y (default the ball field's length less one pitch) |
| `Xs` | no | Window BGA: the strip's centre in X from the body centre (default 0) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `rows` | integer | yes | Rows of balls in the full matrix (A, B, C, …) |
| `columns` | integer | yes | Columns of balls in the full matrix (1, 2, 3, …) |
| `staggered` | boolean | no | A staggered (hexagonal) array: give the grid at the stagger's half pitch, and only alternate places hold balls, chequerboard fashion, A1 included (ST WLCSP68 B0JP: 15 rows A-R by 9 columns) |
| `staggerStart` | string | no | With staggered: the corner place that holds row A's first ball, A1 (the default) or A2, where row A sits on the even columns and A1 is empty (ST WLCSP-208 B0KC) One of: `A1`, `A2`. |
| `omit` | string list | no | Empty ball places: names ("E5") or rectangles of places from one corner to the other ("D4:K11") |
| `kind` | string | no | The construction, for the 3D model: a moulded package on a substrate (moulded, the default), a flip chip under a metal lid (lidded: FCBGA), a flip chip with its die bare on the substrate (bare-die), or a bare die with balls (wafer-level) One of: `moulded`, `lidded`, `bare-die`, `wafer-level`. |
| `capDraft` | number | no | The cap's side draft in degrees, for the 3D body (default 10 for a moulded cap smaller than the substrate, else none) |
| `terminals` | string | no | The terminals: solder balls (ball, the default), copper pillars (pillar: rounded-square posts, as TI's PowerWCSP) or flat bumps that do not collapse (bump: low round bumps, as on EPC's dies, b wide and A1 high); a pillar or bump part takes the manufacturer's land pattern One of: `ball`, `pillar`, `bump`. |
| `bumpShape` | string | no | With terminals: bump, the bumps' shape for the 3D model: flat (low round posts, the default) or ball (domes: a solder sphere b across resting on the board, cut off at the body A1 up, as EPC draws its bumps) One of: `flat`, `ball`. |

### die

Bumped die (flip-chip, solder bars). A bare die mounted face down on round bumps and stadium-shaped solder bars, as EPC's eGaN FETs: give each terminal in package.bumps (its number, centre, width, and for a bar its length and rotation). The 3D model is a plain silicon block on its bumps and bars. IPC-7351 gives no land pattern for bumped dies, so give landPatterns.manufacturer (explicit pads: obround pads turned as the bars for stadium lands).

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Die length along Y |
| `E` | yes | Die width along X |
| `A` | yes | Seated height: from the board to the top of the die (maximum) |
| `A1` | yes | Bump height: from the board to the die's underside |
| `A2` | no | Die thickness, a backside coating included, for the 3D model (default A - A1) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `bumpShape` | string | no | The round bumps' shape, for the 3D model: flat (low flat-topped bumps, as EPC's; the default) or ball (solder spheres). Bars are always flat. One of: `flat`, `ball`. |
| `markPad` | string | no | With package.body.pin1Dot: the pad whose corner of the die's top carries the orientation dot, as EPC marks the gate (default pad 1; the top-left corner without one) |

### radial

Radial leaded (through-hole). Cylindrical parts standing on the board with two leads out of the bottom: aluminium electrolytic, film and disc capacitors. The leads lie along X, pin 1 on the left (the positive lead when polarised). The footprint is the manufacturer's (landPatterns.manufacturer with padWidth, padLength and drill), or else the profile's through-hole rule from the lead diameter b.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body diameter |
| `A` | yes | Height above the seating plane (body top, including any sleeve) |
| `A1` | no | Standoff: from the seating plane to the body's underside (default 0) |
| `e` | yes | Lead spacing at the holes (F or P on most datasheets; with formed leads, the formed pitch) |
| `e1` | no | Formed leads: the lead spacing where the leads leave the can (the bulk pitch, before forming). Needs A1, the can's height above the board; the electrolytic model draws the kink |
| `H0` | no | Formed leads: the height above the board where the kink ends and the leads run straight down (the clinch height). Left out, the kink sits just under the can, the can resting on it |
| `b` | yes | Lead diameter (d on most datasheets) |
| `L` | no | Lead length below the seating plane, for the 3D model |
| `Hs` | no | Electrolytic style: how far the rubber seal sits up inside the sleeve's bottom lip, for the 3D model (default min(0.3, 0.04 × the body length)), or inside a bare can's rolled end (default 6 % of D) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `polarised` | boolean | no | Whether pin 1 is marked (electrolytic capacitors: pin 1 is the positive lead; diodes: pin 1 is the cathode); default false |
| `style` | string | no | The 3D model: electrolytic (an aluminium can: printed sleeve, a stripe over the negative lead, a rolled groove, a rubber seal and a vented top; the default when polarised) or plain (a cylinder; the default otherwise, and for a through-hole LED that lists package.emitters, whose body takes their colour) One of: `plain`, `electrolytic`. |
| `vent` | string | no | Electrolytic style: the vent stamped into the top, none (the default), cross, y or k. Give one only where the datasheet or photos show it One of: `none`, `cross`, `y`, `k`. |
| `stripe` | string | no | Electrolytic style: the polarity mark, none, negative (a stripe down the sleeve over pin 2), both (a stripe over each lead, as some bipolar cans are marked) or top (a printed segment of the can's top on pin 2's side and no stripe, as laminated-case cans are marked). Default negative when polarised, none when not (a bipolar can) One of: `none`, `negative`, `both`, `top`. |
| `topMarkInset` | number | no | Electrolytic style with stripe top, or a bare can: the top mark's chord's distance from the can's axis, in mm (default a tenth of the radius); larger draws a narrower mark |
| `can` | string | no | Electrolytic style: the can, sleeved (the default) or bare, as through-hole polymer capacitors are: satin aluminium, a flat top out to a rounded edge (body.topRound, default 6 % of D), the polarity printed on the top (stripe top, its default when polarised; none leaves it off), and a crimped neck above a rolled end with the seal set back inside. body.colour paints the can and body.markColour the mark One of: `sleeved`, `bare`. |
| `crimpDepth` | number | no | Bare can: how deep the crimped neck near the base is, in mm (default 6 % of D) |
| `crimpHeight` | number | no | Bare can: the height of the neck's narrowest part above the can's base, in mm (default just over the rolled end) |
| `rimWidth` | number | no | Bare can: how wide the can's rolled end is round the seal, seen from below, in mm (default 9 % of D) |
| `joggleAngle` | number | no | Formed leads: the kink's lean from vertical, in degrees (over 0, at most 85). Left out, 45 where that fits between H0 (or the board) and the can, else the least that fits |

### axial

Axial leaded (through-hole). Cylindrical parts lying on the board with a lead out of each end, bent down into the holes: resistors and DO-35/DO-41 diodes. The body lies along X, pin 1 on the left (the cathode when polarised). e is the hole spacing the leads are formed to. The footprint is the manufacturer's (landPatterns.manufacturer with padWidth and drill), or else the profile's through-hole rule from the lead diameter b.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Body length |
| `D` | yes | Body diameter |
| `A1` | no | Gap from the seating plane to the body's underside (default 0) |
| `e` | yes | Hole spacing the leads are bent to |
| `b` | yes | Lead diameter (d on most datasheets) |
| `L1` | no | Lead length below the seating plane, for the 3D model |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `polarised` | boolean | no | Whether pin 1 is marked (electrolytic capacitors: pin 1 is the positive lead; diodes: pin 1 is the cathode); default false |
| `polarity` | string | no | What pin 1 is on a polarised part: cathode-first (the default: a diode, pin 1 its banded cathode) or positive-first (a polarised capacitor, pin 1 its positive lead, the band at the negative end; implies polarised) One of: `cathode-first`, `positive-first`. |
| `material` | string | no | What the body is, for the 3D model: moulded (the default, opaque) or glass (translucent amber, a black band: DO-35, glass DO-41); body.colour and body.stripeColour override either One of: `moulded`, `glass`. |

### to-220

TO-220 / TO-247 (vertical through-hole). Power packages standing on the board: a moulded body on a metal tab with a mounting hole, and a row of leads out of the bottom. Seen from above the leads run down Y with pin 1 at the top and the tab's back toward +X. J1 is the distance from the tab's back to the leads. The footprint is the manufacturer's (landPatterns.manufacturer with padWidth, padLength and drill), or else the profile's through-hole rule from the lead section b × c.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `A` | yes | Overall thickness, from the tab's back to the body's front |
| `D` | yes | Height from the body's underside to the tab's top |
| `E` | yes | Width |
| `F` | yes | Tab thickness |
| `H1` | yes | Height of the bare tab above the moulding |
| `J1` | yes | From the tab's back to the leads' back faces |
| `Q` | no | From the tab's top to the mounting hole's centre |
| `P` | no | Mounting hole diameter (ØP) |
| `e` | yes | Lead pitch |
| `b` | yes | Lead width (the part through the board) |
| `b1` | no | Lead width at the shoulder, under the body |
| `c` | yes | Lead thickness |
| `L` | yes | Lead length from the body's underside to the lead end; lying (params.mount horizontal), the leads' length below the board |
| `L1` | no | Shoulder length below the body: the body sits this high when the shoulders rest on the board (jogged leads without shoulders: the jogs' end, Lj + Hj). Standing parts only |
| `R1` | no | Vertical, staggered rows: row 1's hole line from the tab's back. A row off the leads' own line (J1 + c/2) has its leads jogged to it (TI NDH0005D: 8.24 to 8.70 and 4.24 to 4.70); default the leads' own line |
| `R2` | no | Vertical: row 2's hole line from the tab's back |
| `R3` | no | Vertical: row 3's hole line from the tab's back |
| `R4` | no | Vertical: row 4's hole line from the tab's back |
| `Lj` | no | Vertical, jogged rows: the straight run below the body before the jog, for the 3D body (default 3.5) |
| `Hj` | no | Vertical, jogged rows: the jog's drop, for the 3D body (default 2.0) |
| `B1` | no | Horizontal (params.mount horizontal): row 1's bend distance, from the body's lead end to the leads' run down through the board (TI NEB0005E: 2.36 and 6.48; default 3.0) |
| `B2` | no | Horizontal: row 2's bend distance from the body's lead end |
| `B3` | no | Horizontal: row 3's bend distance from the body's lead end |
| `B4` | no | Horizontal: row 4's bend distance from the body's lead end |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pins` | integer | no | Lead places, including empty ones (default 3) |
| `omit` | integer list | no | Empty lead places, numbered from the top as if every place were filled (TO-220AC: [2]) |
| `mount` | string | no | vertical (the default: standing on the board, tab upright) or horizontal (lying tab-down, the leads bent down through the board B1 to B4 from the body) One of: `vertical`, `horizontal`. |
| `placeRows` | integer list | no | Each lead place's row (1 to 4), omitted places included, where the leads are staggered over several hole rows (default: one row; with two rows, odd places in row 1 and even ones in row 2) |

### to-92

TO-92 / TO-226 (through-hole, leads in line). A D-shaped moulded body, flat face and round back, on two or three leads in a row. Seen from above the leads run along X with pin 1 on the left and the flat face toward -Y. Straight leads stand at the pitch e; formed leads splay out to e1 at the board. The footprint is the manufacturer's (landPatterns.manufacturer), or else the profile's through-hole rule from the lead section b × c.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `E` | yes | Body width, across the flat face and along the row of leads (X) |
| `D` | yes | Body depth, from the flat face to the round back (Y) |
| `A` | yes | Body height, from its underside to its top |
| `A1` | no | Height of the body's underside above the board: where formed leads seat it (TI LP0003A: 4 max; default 0 for straight leads, 3 for formed ones) |
| `E1` | no | Width of the flat face, where it is narrower than E (TI LP0003A: 3.43 min; default E) |
| `D1` | no | From the round back to the row of leads (TI LP0003A: 2.03-2.67; default E/2, the leads under the round back's centre) |
| `e` | yes | Lead pitch where the leads leave the body |
| `e1` | no | Lead pitch at the board with formed leads (TI LP0003A: 2.4-2.9) |
| `b` | yes | Lead width |
| `c` | yes | Lead thickness |
| `L` | yes | Lead length, from the body's underside to the lead ends |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `leads` | integer | no | Number of leads: 3 (default) or 2 |
| `form` | string | no | straight (default): the leads run down at the pitch e; formed: the outer leads splay out to e1 at the board One of: `straight`, `formed`. |

### pin-header

Pin header. Breakaway pin headers in one or more rows: through-hole, surface mount (params.mount) or mixed row by row (params.rowMounts), vertical or right angle (params.style), with an optional pick-and-place cap (Dc, Ec, Ac). In IPC zero orientation each row runs down Y and row 1 is on the left, with pin 1 at its top; a right-angle header's insulator lies to the right of its rows. Through-hole holes and pads are the manufacturer's (landPatterns.manufacturer with padWidth and drill), or else the profile's through-hole rule from the post size b. Surface-mount headers get IPC-7351 gull-wing lands from their feet (L/N/M), and the manufacturer's pads when given. A mixed-mount header takes the manufacturer's pattern.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `e` | yes | Pitch along a row |
| `eR` | no | Row pitch, when it differs from e |
| `b` | yes | Post size (square) |
| `A` | yes | Vertical: overall height above the seating plane, to the post tops. Right angle: the insulator's top above the board |
| `A1` | no | The insulator's underside above the board (default 0; vertical with any surface-mount row, the post size b, on the feet) |
| `A2` | no | Vertical: the insulator's top above the seating plane (required for vertical headers) |
| `L` | no | Through-hole rows: tail length below the seating plane (required where any row is through-hole) |
| `D` | no | Insulator length along the rows (default pins × e) |
| `E` | no | Vertical: insulator width across the rows (default rows × eR). Right angle: the insulator's depth along the posts (default 2.54) |
| `E1` | no | Surface mount, vertical, every row surface mount: the span over the feet's tips across the rows (default the insulator's width plus 2.0; or give L3) |
| `L3` | no | Surface-mount rows: each foot's length from its post's centre line, outward (right angle default 1.0; vertical default from E1) |
| `L1` | no | Right angle: the posts' length beyond the insulator's front (default 6.0) |
| `L2` | no | Right angle: from the centre of the row nearest the insulator to its rear face (default 1.5) |
| `Rf` | no | Surface-mount rows: the radius where each post (or right-angle leg) turns into its foot, at the lead's centre line, for the 3D model (default a sharp corner; over half the post and under the foot's length) |
| `R` | no | Right angle: the radius of each pin's bend behind the insulator, at its centre line, for the 3D model (default the post's size, or tighter to land on a foot) |
| `Dc` | no | Pick-and-place cap: its length along the rows (vertical headers; with Ec and Ac) |
| `Ec` | no | Pick-and-place cap: its width across the rows |
| `Ac` | no | Pick-and-place cap: its top above the insulator's top |
| `Tc` | no | Pick-and-place cap: the plate's thickness (default: down to the post tips, or 1.0 on a stem) |
| `bc` | no | Pick-and-place cap: the width of a T-section stem from the insulator up to the plate (default none: the plate rests on the posts) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pins` | integer | yes | Pins in each row |
| `rows` | integer | no | Rows (default 1; surface mount, 1 or 2) |
| `numbering` | string | no | How pins are numbered across rows: zigzag (1 and 2 side by side, the usual for headers), rows (row 1 top to bottom, then row 2) or dip (down row 1, back up the last row) One of: `zigzag`, `rows`, `dip`. |
| `mount` | string | no | through-hole (default) or smd: each post ends in a foot on the board. Vertical, one row's feet alternate, pin 1's to the right, and two rows' feet run outward; right angle, one row's feet run left, away from the insulator, and two rows' outward One of: `through-hole`, `smd`. |
| `rowMounts` | string list | no | Mixed mount (Samtec -MT, -TM): through-hole or smd for each row, row 1 (the left) first, in place of mount. Only the first and last rows may be smd, their feet running outward |
| `style` | string | no | vertical (default) or right-angle: the posts run along the board to the right, the tails or legs bent down behind the insulator One of: `vertical`, `right-angle`. |
| `footDirections` | string list | no | Surface-mount rows: which way each row's feet run, row 1 (the left) first: left, right or alternating (one row only; pin 1's to the right). Default: one vertical row alternates, one right-angle row runs left (away from the insulator), and two rows run outward. Feet turned in under the header (Harwin M22-543's second row) make its footprint the manufacturer's pattern only. Through-hole rows' entries are ignored |

### dip

DIP / PDIP (dual in-line, through-hole). Dual in-line through-hole packages. Draw it with the rows vertical, pin 1 at the top of the left row, numbered down the left and up the right; an empty place (omit) keeps its number, so a DIP-8 without pin 6 has pins 1 to 5, 7 and 8, as the drawings number them. The footprint is the manufacturer's when landPatterns.manufacturer gives padWidth and drill; otherwise the profile's through-hole rule sizes each hole from the lead's tail (b × c) and the pad from the hole (not IPC-7351, which covers surface mount only).

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along the rows (Y) |
| `E1` | yes | Body width across the rows (X) |
| `A` | yes | Seated height (maximum) |
| `A1` | no | Standoff: from the seating plane to the body's underside (default 0.51 for the 3D body) |
| `A2` | yes | Body thickness |
| `e` | yes | Lead pitch along a row |
| `eA` | yes | Row spacing at the board, lead centre to lead centre through the holes (7.62 or 15.24 with the leads straight) |
| `eF` | no | Row spacing at the body, where the leads are formed out to a wider eA at the board (Toshiba 11-5B202S: eF 7.62, eA 10.16), for the 3D body; the holes stay at eA (default eA: straight leads) |
| `b` | yes | Lead width below the shoulder, through the board |
| `b1` | yes | Shoulder width, from the body down to the seating plane (b2 on some drawings) |
| `b3` | no | The end leads' shoulder width (pins 1, N, N+1 and 2N), where it differs from b1: TI NFG0016E's narrower end leads; for the 3D body (default b1) |
| `c` | no | Lead thickness (default JEDEC MS-001's 0.20-0.36, 0.25 nominal, with a warning, where the drawing gives none: Winbond PDIP-8 DA) |
| `L` | yes | Lead length below the seating plane |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `pinsPerSide` | integer | yes | Lead places on each side, including empty places |
| `omit` | integer list | no | Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right); the other pins keep their place numbers |
| `kind` | string | no | The package name for the 3D model (default PDIP) |

### chip-led

Chip LED. Chip LED: a substrate with terminations at its ends under a moulded lens, mounted top-emitting, reverse-mount (through a hole in the board) or right-angle (side view). Drawn as built flat, the terminations at the left and right ends: by default two as wide as the part, pin 1 the cathode on the left (anodeFirst numbers the anode 1). A multi-colour part lists its terminations in package.terminals, in pin order, with params.pinFunctions; with three or four, orientation.pin1 is a corner.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminations (X) |
| `W` | yes | Width (Y) |
| `A` | yes | Height built flat: the substrate and the lens |
| `T` | yes | Termination length along the underside, from each end |
| `T2` | no | Termination length along the top (the lens face), from each end: a reverse-mount part solders by these (default T) |
| `G` | no | The space between the two terminations on the face that solders (the underside, or the lens face on a reverse-mount part), when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T (T2) tolerance stack in the IPC calculation where larger. Top or reverse mounting |
| `S` | no | Substrate thickness (the drawing's PC board; for the 3D body and a reverse-mount part's height; default min(0.5, 0.4 A)) |
| `d` | no | Castellation diameter (for the 3D body; 0 for plain ends) |
| `c` | no | Plating thickness (for the 3D body) |
| `L1` | no | Lens length along X where it meets the substrate (for the 3D body) |
| `L2` | no | Block lens length along X at its top (for the 3D body) |
| `W1` | no | Lens width along Y (for the 3D body; default W) |
| `R` | no | Radius rounding a block lens's top edges (for the 3D body; 0 for sharp) |
| `M` | no | Bottom mark size: the bar's width, the triangle's length or the tab's side (for the 3D body) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `mounting` | string | no | How it sits on the board: top (top-emitting, the default), reverse (the lens through a hole in the board) or right-angle (standing on an edge, the lens facing -Y) One of: `top`, `reverse`, `right-angle`. |
| `anodeFirst` | boolean | no | Whether pin 1 is the anode (on the left), as some makers number them; default false (pin 1 the cathode). For the default two terminations only |
| `pinFunctions` | string list | no | What each pin is, in pin order (default K, A; A, K with anodeFirst), such as ["A", "R", "G", "B"]: the pads take them as designators when they are distinct, 1 to 6 letters or digits |
| `wrapRound` | boolean | no | Whether the terminations wrap round the ends (default true); otherwise they are pads on the underside only |
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |
| `lens` | string | no | The lens's shape, for the 3D body: block (the default) or dome One of: `block`, `dome`. |
| `fill` | string | no | What the lens is, for the 3D body: clear (the default), diffused or phosphor One of: `clear`, `diffused`, `phosphor`. |
| `bottomMark` | string | no | The polarity mark on the underside, for the 3D body: bar (the default), triangle, tab or none One of: `none`, `bar`, `triangle`, `tab`. |
| `rotation` | integer | no | Degrees counter-clockwise (0, 90, 180 or 270) that turn a multi-colour part, as its drawing shows it, into IPC zero orientation with pin 1 at the top left |

### chip-diode

Chip diode. Lead-less chip diode: a block with a termination at each end and a cathode band, no lens. Drawn with the terminations at the left and right ends, pin 1 the cathode on the left (anodeFirst numbers the anode 1).

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Length over the terminations (X) |
| `W` | yes | Width (Y) |
| `A` | yes | Height |
| `T` | yes | Termination length along the underside, from each end |
| `T2` | no | Termination length along the top, from each end (for the 3D body; default T) |
| `G` | no | The space between the two terminations on the underside, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T tolerance stack in the IPC calculation where larger |
| `d` | no | Castellation diameter (for the 3D body; 0 for plain ends) |
| `c` | no | Plating thickness (for the 3D body) |
| `b` | no | Termination width across Y, centred, where narrower than the body (for the 3D body; the lands follow IPC's chip rule on W; default W) |
| `B` | no | Width of the cathode band printed across the top at the cathode end (for the 3D body; default 0.15 L, 0 for none) |
| `B1` | no | The cathode band's offset: from the cathode end of the body to the band's near edge (for the 3D body; default the top termination plus 0.05) |
| `M` | no | Bottom mark size: the bar's width, the triangle's length or the tab's side (for the 3D body) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `anodeFirst` | boolean | no | Whether pin 1 is the anode (on the left), as some makers number them; default false (pin 1 the cathode) |
| `pinFunctions` | string list | no | What each pin is, in pin order (default K, A; A, K with anodeFirst): the pads take them as designators when they are distinct, 1 to 6 letters or digits |
| `wrapRound` | boolean | no | Whether the terminations wrap round the ends (default true); otherwise they are pads on the underside only |
| `sizeCode` | string | no | The maker's EIA inch size code, such as "0603" (1608 metric), which picks IPC-7351's chip table by the standard's own line: 0603 and larger take Table 3-5, smaller ones Table 3-6. Left out, a nominal length of 1.5 mm or more takes Table 3-5, which covers every usual 0603; give the code for a part its length would put on the wrong side |
| `bottomMark` | string | no | The polarity mark on the underside, for the 3D body: bar, triangle, tab or none (the default) One of: `none`, `bar`, `triangle`, `tab`. |
| `polarised` | boolean | no | Whether the cathode is marked (default true). false for a part with no polarity, such as a bidirectional ESD diode: no bar on the silkscreen, no chamfer on the assembly outline, and no band on the body unless package.body.pin1Band asks for one (the bottom mark is as bottomMark gives it) |

### plcc-led

PLCC / mid-power LED. PLCC and mid-power LEDs (2016, 2835, 3014, 3030 and their kind): a moulded housing with a reflector cup, on two lead-frame pads flush with its underside, often of different sizes. Drawn from the top, the pads along X: pin 1 (the cathode, unless anodeFirst) on the left, T1 by b1, pin 2 on the right, T2 by b2. The IPC lands use the bottom-only rule, each pad's worked from the gap between them.

Two-terminal: orientation.pin1 is a side (left, right, top, bottom).

| Dimension | Required | Meaning |
|---|---|---|
| `L` | yes | Body length (X) |
| `W` | yes | Body width (Y) |
| `A` | yes | Height from the seating plane to the top of the housing |
| `T1` | yes | Pin 1's (left) pad length along X, from its outer end |
| `b1` | yes | Pin 1's pad width along Y |
| `T2` | no | Pin 2's (right) pad length along X, from its outer end (default T1) |
| `b2` | no | Pin 2's pad width along Y (default b1) |
| `L1` | no | The pads' overall span along X, outer end to outer end, when they stop short of the body's ends (default L) |
| `G` | no | The gap between the two pads, when the drawing states it (REF or TYP taken as exact): it replaces the L1 − T1 − T2 tolerance stack in the IPC calculation where larger |
| `C` | no | The reflector cup's opening along X, its diameter when round (for the 3D body; default in proportion to the body) |
| `C1` | no | The cup's opening along Y (for the 3D body; default in proportion to the body) |
| `R` | no | The corner radius (rounded cup) or chamfer (chamfered cup) of the cup's opening (for the 3D body) |
| `H1` | no | The cup's depth from the top (for the 3D body) |
| `c` | no | The lead frame's thickness under the pads (for the 3D body; default min(0.2, 0.3 A)) |
| `M` | no | The polarity mark's size: the cut corner's leg or the dot's diameter (for the 3D body) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `anodeFirst` | boolean | no | Whether pin 1 (on the left) is the anode, as some makers number them; default false (pin 1 the cathode) |
| `cavity` | string | no | The cup's plan shape, for the 3D body: rounded (a rounded rectangle, the default), round or chamfered One of: `rounded`, `round`, `chamfered`. |
| `fill` | string | no | What fills the cup, for the 3D body: phosphor (a white LED, the default), clear, diffused or none One of: `phosphor`, `clear`, `diffused`, `none`. |
| `housing` | string | no | The housing's colour, for the 3D body: white (the default) or black One of: `white`, `black`. |
| `mark` | string | no | The polarity mark on the top at the cathode end, for the 3D body: cut (a cut corner, the default), dot or none One of: `cut`, `dot`, `none`. |

### custom

Custom outline (manufacturer land pattern). Connectors, modules and other parts without a standard terminal geometry: the body outline from the drawing, and the pads from landPatterns.manufacturer (explicit pads, with drill for through-hole pins). The origin is the body centre; use offsetX and offsetY when the drawing dimensions the pads from pin 1 or another datum. The 3D model is the body box with a pin or terminal at each pad.

orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).

| Dimension | Required | Meaning |
|---|---|---|
| `D` | yes | Body length along Y |
| `E` | yes | Body width along X |
| `A` | yes | Height above the seating plane |
| `A1` | no | Standoff: from the seating plane to the body's underside (default 0) |
| `L` | no | Through-hole pin length below the seating plane, for the 3D model |
| `b` | no | Through-hole pin size, its largest across (a round pin's diameter, a flat one's diagonal), for the 3D model (default 0.7 × the drill) and the profile's through-hole levels: with it, every plated round hole gets least, nominal and most land patterns beside the maker's (a pad's lead overrides it) |

| Parameter | Type | Required | Meaning |
|---|---|---|---|
| `polarised` | boolean | no | Whether pin 1 is marked (default true): false for a part with no polarity, such as a bidirectional TVS, leaves off the silkscreen mark and the assembly chamfer |
| `polarityMark` | string | no | The silkscreen's pin-1 mark: dot (default), or bar, a diode's cathode bar across the body's end at pad 1 One of: `dot`, `bar`. |

## Pin roles

A pin's `role` decides where the symbol puts it. Bus roles may name the signal (`bus.spi.sck`,
`bus.i2c.sda`), which orders the bus's pins canonically. A pin without a role is classified
from its name; the report lists every such decision, and a name the classifier cannot
settle is an error asking for the role.

| Role | Side | Zone | Meaning |
|---|---|---|---|
| `power.in` | left | upper | Supply input (VIN, VDD, VCC) |
| `power.in.analog` | left | upper | Analog supply input (AVDD, VDDA) |
| `power.in.io` | left | upper | I/O supply input (VDDIO, VIO) |
| `power.core` | left | upper | Core regulator capacitor of a microcontroller (VCAP, DECOUPLE, VDDCORE); v2 puts 523 of 527 VCAP pins here |
| `power.ref` | left | upper | Reference voltage input (VREF, REFIN) |
| `analog.current` | left | middle | Current path of a current sensor (IP+, IP−; Allegro ACS, LEM): at the top of the left side's middle, every IP+ then every IP−, kept together however many there are |
| `control.enable` | left | middle | Enable or shutdown (EN, SHDN, CE); one that enables, sleeps or shuts down the whole chip (EN, CE, SHDN, STB, SLP, SLEEP, PD, ENABLE, with or without an active-low N) goes first below the supplies, after one blank row |
| `control.enable.chip` | left | middle | Whole-chip enable, standby, sleep or shutdown whatever its name, drawn first below the supplies, after one blank row |
| `control.reset` | left | middle | Reset (RST, NRST, MR) |
| `control.other` | left | middle | Other control input (WAKE, LATCH, LE) |
| `signal.in` | left | middle | Digital input |
| `analog.in` | left | middle | Analog input (AIN, IN+, IN−, SENSE) |
| `rf.in` | left | middle | RF input (RFIN, LNA_IN) |
| `clock.in` | left | middle | Clock input (CLKIN, SYNC) |
| `clock.xtal` | left | middle | Crystal connection (XIN, XOUT, OSC_IN) |
| `config.mode` | left | lower | Mode select (MODE, BOOT0) |
| `config.strap` | left | lower | Configuration strap or setting component (ADDR, ILIM, RT, SS, COMP) |
| `power.ref.low` | left | lower | Low or negative reference input (VREF−, VREFL, VREFN, ADREFLO, AREF−): a reference, not a ground, on the left directly above the ground block, one blank row between. A pin that is also an analog ground (VSSA/VREF−, ADREFLO/VSSAD) is a ground |
| `ground` | left | lower | Ground (GND, VSS) |
| `ground.analog` | left | lower | Analog ground (AGND, VSSA) |
| `ground.power` | left | lower | Power ground (PGND) |
| `power.negative` | left | lower | Negative supply (VEE, V−) |
| `thermal` | left | lower | Exposed or thermal pad (EP, PAD) |
| `power.out` | right | upper | Supply output (VOUT, OUT) |
| `power.switch` | right | upper | Switch node (SW, LX, PH) |
| `power.boot` | right | upper | Bootstrap capacitor (BOOT, BST, CB); placed above its switch node, one empty row between |
| `power.discharge` | right | upper | Quick output discharge (QOD): connects, directly or through a resistor, to the output it discharges; placed directly below that output |
| `power.gate` | right | upper | Gate drive output of a switching controller (PGATE, DR, OUT, GATE, AUX; a synchronous controller's high-side HO, HDRV, UG): above feedback, the high side between its bootstrap and switch node, two rows between each in a synchronous stage |
| `power.gate.low` | right | upper | Low-side gate drive of a synchronous controller (LO, LDRV, LG): below its switch node, two rows between |
| `power.sense` | right | upper | Current-sense input of a switching controller (ISENSE, ISEN, CS, CSP and CSN, CSG): below the gate drives and switch node, above feedback; a pair positive first, a ground return (CSG) below its sense pin |
| `feedback.sense` | right | upper | Output sense of a regulator that connects straight to the output (VOUT or VSNS as a sense input, OUTS): one row below the switch node or supply output, two rows above feedback; a remote-sense pair stays together |
| `feedback` | right | upper | Feedback or output sense (FB, VSENSE, VOS) |
| `signal.out` | right | middle | Digital output |
| `analog.out` | right | middle | Analog output (AOUT, DAC) |
| `analog.ref.out` | right | middle | Reference output (REFOUT, VREFOUT, VZCR): below the analog outputs, one blank row between (VIOUT, a row, VZCR) |
| `signal.bidir` | right | middle | Bidirectional signal |
| `rf` | right | middle | RF port or output (ANT, RFOUT, RFIO) |
| `io.port` | right | middle | General-purpose I/O port pin (PA0, P1_3, GPIO5) |
| `clock.out` | right | middle | Clock output (CLKOUT, MCO) |
| `bus.spi` | right | middle | SPI, stacked CS, SCLK, MOSI, MISO: name the signal as bus.spi.cs, .sck, .mosi (or .sdi), .miso (or .sdo); a plain bus.spi pin takes it from its name (CS, nCS, SS, NSS, FS and SYNC are the select). Each port (CS_AUX, SDO_AUX) stays together |
| `bus.qspi` | right | middle | Quad SPI (CLK, IO0–IO3, CS) |
| `bus.i2c` | right | middle | I²C / SMBus (SCL, SDA) |
| `bus.uart` | right | middle | UART (TX, RX, RTS, CTS) |
| `bus.usb` | right | middle | USB (D+, D−, VBUS, ID) |
| `bus.can` | right | middle | CAN (CANH, CANL, TXD, RXD); on a transceiver (a part with CANH or CANL) TXD and RXD are the logic side, on the left |
| `bus.lin` | right | middle | LIN transceiver: TXD and RXD on the left as one pair, LIN on the right level with TXD; INH on the right and WAKE on the left, each after a gap |
| `bus.rs485` | right | middle | RS-485 or RS-422 transceiver: the line (A, B, Y, Z) on the right, A above B; the logic side on the left, its enables (RE, DE) on top and its data (RO, DI) below |
| `bus.rs232` | right | middle | RS-232 transceiver: the line (TxOUT, RxIN) on the right; the logic side (TxIN, RxOUT) on the left |
| `bus.lvds` | right | middle | LVDS or another differential line driver or receiver (LVPECL, CML): the line pairs (Y, Z driven; A, B received) on the right, positive above negative; the logic side (D or DI, R or RO, DE, RE) on the left, each driver input level with its pair |
| `bus.i2s` | right | middle | I²S / audio serial (BCLK, LRCLK, SDIN, SDOUT, MCLK) |
| `bus.other` | right | middle | Another serial or parallel bus |
| `debug` | right | middle | Debug and programming (SWDIO, SWCLK, TCK, TMS) |
| `status.out` | right | middle | Status or interrupt output (PG, FAULT, INT, ALERT) |
| `power.decouple` | right | lower | Decoupling or noise-reduction capacitor of a regulator or reference (BYP, NR, CAP) |
| `power.pump` | right | lower | Charge-pump capacitor or rail (C1+, C1−, C2+, C2−, V+, V− of an RS-232 transceiver) |
| `nc` | right | lower | Not connected (NC, DNC) |

## Symbol layouts

| Layout | Draws |
|---|---|
| `auto` | The same as rectangle. |
| `rectangle` | A rectangular body: supplies top left, grounds and straps bottom left, inputs left, outputs right. Parts with more pins than symbol.maxPinsPerSide on a side are split, the system pins on part 1 and I/O ports on further parts. |
| `logic` | A rectangle in which each gate's inputs sit level with its outputs, gates one under another. A gate's inputs read by name (A above B), whatever their pin numbers; a placement order wins. A gate is a pin's group, or the number in its name (1A, A1, 1Y). On a logic part A–F are read as inputs, Y and Q as outputs and OE and G as output enables. symbol.controlPins puts the control pins (set, reset, output enable, clock) in order above the rows. |
| `opamp` | One triangle per amplifier: + above −, the output at the apex, the supplies on part 1's slopes, a second supply pin 100 mil toward the apex from the first. The triangle is always v2's, 800 mil tall: long supply names come closer to the slopes (50 mil in, down to 30), and names too long to meet across it are a warning. Inputs are found by + or − in the name (IN+, +INA, IN1−, VIN−, "-In A") or INP/INN; outputs by OUT (OUTA, 1OUT, "Out A"). A pin's channel (or else its group) says which amplifier it belongs to; otherwise the name does (A in +INA and OUTA, 1 in 1IN+). Not-connected pins are hidden. One other pin goes on its amplifier's triangle (by its channel or group), or the first: a shutdown, enable or chip select (or a pin placed on the top) on the upper slope beside the positive supply, on every amplifier's part at the same place, with a second negative supply moved a step toward the apex to clear its name; anything else (a latch, or a pin placed on the left) at the left edge between the inputs. Offset-null pins (NULL, OFFSET NULL, BAL, TRIM, or any pin placed on the bottom), up to three an amplifier, go on its lower slope left of the negative supply, 100 mil apart from x = −100, with their names hidden as datasheets draw them; the negative supplies move toward the apex past them (TI THS4041: NULL at −100 and 0, V− at 100). Any more other pins go on a last, rectangular part. |
| `comparator` | The same as opamp. |
