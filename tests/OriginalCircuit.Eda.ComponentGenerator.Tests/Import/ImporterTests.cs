using System.Text;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Import;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Import;

/// <summary>
/// Each importer against a small hand-made file in its format (the structure the vendor tool
/// writes, with made-up content), checking detection, numbers, names and functions.
/// </summary>
public class ImporterTests
{
    private static ImportFile File(string name, string text) => new(name, Encoding.UTF8.GetBytes(text));

    private static ImportedPart Single(ImportResult result, string importer)
    {
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal(importer, result.Importer);
        return Assert.Single(result.Parts);
    }

    private static ImportedPin Pin(ImportedPart part, string number) => part.Pins.Single(p => p.Number == number);

    [Fact]
    public void CubeMX_reads_pins_and_signals_without_GPIO()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8" standalone="no"?>
            <Mcu ClockTree="STM32G0" DBVersion="V3.0" Family="STM32G0" Package="LQFP64" RefName="STM32G071R(6-8-B)Tx" xmlns="http://mcd.rou.st.com/modules.php?name=mcu">
              <Pin Name="VDD/VDDA" Position="13" Type="Power"/>
              <Pin Name="PA9" Position="44" Type="I/O">
                <Signal Name="USART1_TX"/>
                <Signal Name="TIM1_CH2"/>
                <Signal Name="GPIO"/>
              </Pin>
              <Pin Name="PB8" Position="61" Type="I/O"><Signal Name="I2C1_SCL"/></Pin>
            </Mcu>
            """;
        ImportedPart part = Single(PinImporters.Import(File("STM32G071R(6-8-B)Tx.xml", xml)), "cubemx");
        Assert.Equal("STM32G071R(6-8-B)Tx", part.PartNumber);
        Assert.Equal("STMicroelectronics", part.Manufacturer);
        Assert.Equal("LQFP64", part.Package);
        Assert.Equal(["USART1_TX", "TIM1_CH2"], Pin(part, "44").AlternateFunctions);
        Assert.Equal("PA9", Pin(part, "44").Name);
        // A slash in a name splits off alternates, as CelestialPinArranger did.
        Assert.Equal("VDD", Pin(part, "13").Name);
        Assert.Equal(["VDDA"], Pin(part, "13").AlternateFunctions);
    }

    [Fact]
    public void MCUXpresso_reads_part_package_and_pins()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <pinsmodel:signal_configuration xmlns:pinsmodel="http://swtools.freescale.net/Pins/PinsModel" version="1.0">
              <part_information>
                <part_number id="MKL25Z128VLK4"><package>LQFP80</package></part_number>
              </part_information>
              <pins>
                <pin name="PTA1" coords="27"/>
                <pin name="VDD" coords="5"/>
              </pins>
            </pinsmodel:signal_configuration>
            """;
        ImportedPart part = Single(PinImporters.Import(File("signal_configuration.xml", xml)), "mcuxpresso");
        Assert.Equal("MKL25Z128VLK4", part.PartNumber);
        Assert.Equal("LQFP80", part.Package);
        Assert.Equal("PTA1", Pin(part, "27").Name);
        Assert.Equal(2, part.Pins.Count);
    }

    [Fact]
    public void ATDF_gives_a_part_per_variant_with_module_signals()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <avr-tools-device-file schema-version="4.0">
              <variants>
                <variant ordercode="ATtiny1616-SNR" package="SOIC20" pinout="SOIC20"/>
                <variant ordercode="ATtiny1616-MNR" package="VQFN20" pinout="VQFN20"/>
              </variants>
              <devices><device name="ATtiny1616"><peripherals>
                <module name="USART"><instance name="USART0"><signals>
                  <signal group="TXD" function="default" pad="PB2"/>
                </signals></instance></module>
                <module name="PORT"><instance name="PORTB"><signals>
                  <signal group="P" index="2" pad="PB2"/>
                </signals></instance></module>
                <module name="TCA"><instance name="TCA0"><signals>
                  <signal group="WO" index="2" pad="PB2"/>
                </signals></instance></module>
              </peripherals></device></devices>
              <pinouts>
                <pinout name="SOIC20"><pin position="1" pad="VDD"/><pin position="9" pad="PB2"/></pinout>
                <pinout name="VQFN20"><pin position="4" pad="VDD"/><pin position="12" pad="PB2"/></pinout>
              </pinouts>
            </avr-tools-device-file>
            """;
        ImportResult result = PinImporters.Import(File("ATtiny1616.atdf", xml));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal(["ATtiny1616-SNR", "ATtiny1616-MNR"], result.Parts.Select(p => p.PartNumber));
        ImportedPart vqfn = result.Parts[1];
        Assert.Equal("VQFN20", vqfn.Package);
        Assert.Equal(["USART0_TXD", "TCA0_WO2"], Pin(vqfn, "12").AlternateFunctions);
    }

    [Fact]
    public void SPaCWiz_reads_selected_choices()
    {
        const string xml = """
            <?xml version="1.0" encoding="shift-jis"?>
            <device>
              <library>MCU-Info</library>
              <displayName>S6E1A12C0A</displayName>
              <parameters>
                <parameter name="packageType"><values><value>LQFP</value></values></parameter>
                <parameter name="numberOfPins"><values><value>48</value></values></parameter>
              </parameters>
              <functionGroups>
                <functionGroup name="PinAssignments"><functions>
                  <function name="2"><choices><choice name="SelectedChoice"><values>
                    <value>P50</value><value>SIN3_1</value><value>false</value>
                  </values></choice></choices></function>
                </functions></functionGroup>
              </functionGroups>
            </device>
            """;
        ImportedPart part = Single(PinImporters.Import(File("S6E1A12C0A.xml", xml)), "spacwiz");
        Assert.Equal("LQFP-48", part.Package);
        Assert.Equal("P50", Pin(part, "2").Name);
        Assert.Equal(["SIN3_1"], Pin(part, "2").AlternateFunctions);
    }

    [Fact]
    public void Renesas_pin_mappings_strip_the_pin_from_function_ids()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <pinMappings xmlns="http://www.tasking.com/schema/pinmappings/v1.1">
              <device name="R7FA2E1A92DFM">
                <package name="LQFP64">
                  <pinLayout>
                    <pin name="10" ref="p101"/>
                  </pinLayout>
                </package>
              </device>
              <alts>
                <alt id="SCI0.TXD0.P101" name="P101"/>
                <alt id="P101.P101" name="P101"/>
              </alts>
            </pinMappings>
            """;
        ImportedPart part = Single(PinImporters.Import(File("R7FA2E1A92DFM.xml", xml)), "renesas");
        Assert.Equal("LQFP64", part.Package);
        Assert.Equal("P101", Pin(part, "10").Name);
        Assert.Equal(["SCI0_TXD0"], Pin(part, "10").AlternateFunctions);
    }

    [Fact]
    public void Simplicity_Studio_takes_functions_from_PORTIO_and_adds_the_ground_pad()
    {
        const string device = """
            <?xml version="1.0" encoding="UTF-8"?>
            <device:Device xmlns:device="http://www.silabs.com/ss/hwconfig/device.ecore">
              <mcu label="EFR32BG22C224F512IM40">
                <pinOut description="QFN40, 5x5" padDescription="GND">
                  <pin number="1" defaultLabel="PC0" portBankIndex="2" pinIndex="0"/>
                  <pin number="2" defaultLabel="VDD"/>
                </pinOut>
              </mcu>
            </device:Device>
            """;
        const string portio = """
            <?xml version="1.0" encoding="UTF-8"?>
            <portio:Portio xmlns:portio="http://www.silabs.com/ss/hwconfig/portio.ecore">
              <module name="USART0"><selector><route name="TX"><location portBankIndex="2" pinIndex="0"/></route></selector></module>
            </portio:Portio>
            """;
        ImportResult result = PinImporters.Import(File("EFR32BG22C224F512IM40.device", device), [File("PORTIO.portio", portio)]);
        ImportedPart part = Single(result, "simplicity");
        Assert.Equal("QFN40 5x5", part.Package);
        Assert.Equal(["USART0_TX"], Pin(part, "1").AlternateFunctions);
        Assert.Equal("thermal", Pin(part, "3").Role);

        ImportResult without = PinImporters.Import(File("EFR32BG22C224F512IM40.device", device));
        Assert.True(without.Success);
        Assert.Contains(without.Issues, i => i.Message.Contains("PORTIO", StringComparison.Ordinal));
    }

    [Fact]
    public void SysConfig_gives_a_part_per_package_with_mux_functions()
    {
        const string json = """
            {
              "devicePins": { "1": { "name": "PA0" }, "2": { "name": "VDD" } },
              "peripheralPins": { "pp1": { "name": "UART0_TX", "description": "", "interfacePinID": "i1" } },
              "interfacePins": { "i1": { "name": "TX", "description": "" } },
              "muxes": [ { "devicePinID": "1", "muxSetting": [ { "peripheralPinID": "pp1" } ] } ],
              "packages": {
                "p1": { "id": "p1", "name": "LQFP-64(PM)", "packagePin": [ { "devicePinID": "1", "ball": "33" }, { "devicePinID": "2", "ball": "5" } ] },
                "p2": { "id": "p2", "name": "VQFN-32(RHB)", "packagePin": [ { "devicePinID": "1", "ball": "1" } ] }
              }
            }
            """;
        ImportResult result = PinImporters.Import(File("MSPM0G350X.json", json));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal(["LQFP-64 PM", "VQFN-32 RHB"], result.Parts.Select(p => p.Package));
        Assert.All(result.Parts, p => Assert.Equal("MSPM0G350X", p.PartNumber));
        Assert.Equal(["UART0_TX"], Pin(result.Parts[0], "33").AlternateFunctions);
    }

    [Fact]
    public void Xilinx_pinout_reads_the_device_and_skips_the_total_line()
    {
        const string text = """
            Device/Package xc7a35tcsg324 10/24/2017 09:08:44

            Pin,Pin Name,Memory Byte Group,Bank,VCCAUX Group,Super Logic Region,I/O Type,No-Connect
            A1,IO_L1N_T0_AD0N_35,0,35,NA,NA,HR,NA
            B2,GND,NA,NA,NA,NA,NA,NA
            Total Number of Pins, 2
            """;
        ImportedPart part = Single(PinImporters.Import(File("xc7a35tcsg324pkg.csv", text)), "xilinx");
        Assert.Equal("xc7a35tcsg324", part.PartNumber);
        Assert.Equal(2, part.Pins.Count);
        Assert.Equal("IO_L1N_T0_AD0N_35", Pin(part, "A1").Name);
    }

    [Fact]
    public void Xilinx_text_pinout_with_space_columns_is_read()
    {
        const string text = """
            Device/Package xc7a35tcsg324

            Pin   Pin Name             Memory Byte Group  Bank
            A1    IO_L1N_T0_AD0N_35    0                  35
            B2    GND                  NA                 NA
            """;
        ImportedPart part = Single(PinImporters.Import(File("xc7a35tcsg324pkg.txt", text)), "xilinx");
        Assert.Equal("GND", Pin(part, "B2").Name);
    }

    [Fact]
    public void Celestial_common_json_is_read()
    {
        const string json = """{"Id":"x","Name":"MCU1","Package":0,"Pins":[{"Designator":"1","Name":"PA0","AlternativeFunctions":["ADC_IN0"]}]}""";
        ImportedPart part = Single(PinImporters.Import(File("mcu1.cljson", json)), "cljson");
        Assert.Equal("MCU1", part.PartNumber);
        Assert.Equal(["ADC_IN0"], Pin(part, "1").AlternateFunctions);
    }

    [Fact]
    public void Eagle_gives_a_pin_per_pad_and_drops_repeat_suffixes()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <eagle version="9.6.2"><drawing><library>
              <devicesets>
                <deviceset name="LDO*" prefix="U">
                  <devices>
                    <device name="DBV" package="SOT23-5">
                      <connects>
                        <connect gate="G$1" pin="GND@1" pad="2"/>
                        <connect gate="G$1" pin="IN" pad="1 3"/>
                      </connects>
                    </device>
                  </devices>
                </deviceset>
              </devicesets>
            </library></drawing></eagle>
            """;
        ImportedPart part = Single(PinImporters.Import(File("ldo.lbr", xml)), "eagle");
        Assert.Equal("LDODBV", part.PartNumber);
        Assert.Equal("SOT23-5", part.Package);
        Assert.Equal("GND", Pin(part, "2").Name);
        Assert.Equal("IN", Pin(part, "1").Name);
        Assert.Equal("IN", Pin(part, "3").Name);
    }

    [Fact]
    public void KiCad_symbol_library_reads_units_types_overbars_and_extends()
    {
        const string text = """
            (kicad_symbol_lib (version 20211014) (generator kicad_symbol_editor)
              (symbol "BASE" (in_bom yes)
                (property "Reference" "U" (id 0) (at 0 0 0))
                (property "Footprint" "Package_TO_SOT_SMD:SOT-23-5" (id 2) (at 0 0 0))
                (symbol "BASE_0_1" (rectangle (start -5 5) (end 5 -5)))
                (symbol "BASE_1_1"
                  (pin power_in line (at -7.62 2.54 0) (length 2.54) (name "VIN" (effects (font (size 1.27 1.27)))) (number "1" (effects (font (size 1.27 1.27)))))
                  (pin input line (at -7.62 0 0) (length 2.54) (name "~{SHDN}" (effects (font (size 1.27 1.27)))) (number "3" (effects (font (size 1.27 1.27)))))
                  (pin bidirectional line (at 7.62 0 180) (length 2.54) (name "PA0" (effects (font (size 1.27 1.27)))) (number "4" (effects (font (size 1.27 1.27))))
                    (alternate "UART_TX" output line))
                  (pin no_connect line (at 7.62 -2.54 180) (length 2.54) hide (name "NC" (effects (font (size 1.27 1.27)))) (number "5" (effects (font (size 1.27 1.27)))))
                )
              )
              (symbol "DERIVED" (extends "BASE") (property "Reference" "U" (id 0) (at 0 0 0)))
            )
            """;
        ImportResult result = PinImporters.Import(File("ldo.kicad_sym", text));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal("kicad", result.Importer);
        Assert.Equal(["BASE", "DERIVED"], result.Parts.Select(p => p.PartNumber));
        ImportedPart part = result.Parts[1];
        Assert.Equal("SOT-23-5", part.Package);
        Assert.Equal(PinElectrical.Power, Pin(part, "1").Electrical);
        Assert.Equal("SHDN", Pin(part, "3").Name);
        Assert.True(Pin(part, "3").ActiveLow);
        Assert.Equal(["UART_TX"], Pin(part, "4").AlternateFunctions);
        Assert.Equal("nc", Pin(part, "5").Role);
    }

    [Fact]
    public void KiCad_5_library_resets_pins_per_symbol()
    {
        const string text = """
            EESchema-LIBRARY Version 2.4
            #encoding utf-8
            DEF OPA1 U 0 40 Y Y 1 F N
            F0 "U" 0 0 50 H V C CNN
            F2 "Package_SO:SOIC-8" 0 0 50 H I C CNN
            DRAW
            X ~ 1 -300 0 100 R 50 50 1 1 O
            X ~RST 2 -300 100 100 R 50 50 1 1 I
            X V+ 8 0 300 100 D 50 50 1 1 W
            ENDDRAW
            ENDDEF
            DEF OPA2 U 0 40 Y Y 1 F N
            DRAW
            X IN 1 -300 0 100 R 50 50 1 1 I
            ENDDRAW
            ENDDEF
            #End Library
            """;
        ImportResult result = PinImporters.Import(File("amps.lib", text));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal("kicad5", result.Importer);
        ImportedPart first = result.Parts[0];
        Assert.Equal("SOIC-8", first.Package);
        // Pin 1 has no name (~): it is skipped, as a definition pin needs one.
        Assert.Equal(["2", "8"], first.Pins.Select(p => p.Number));
        Assert.True(Pin(first, "2").ActiveLow);
        Assert.Equal("RST", Pin(first, "2").Name);
        Assert.Equal(PinElectrical.Power, Pin(first, "8").Electrical);
        Assert.Single(result.Parts[1].Pins);
    }

    [Fact]
    public void IBIS_reads_components_and_reserved_models()
    {
        const string text = """
            [IBIS Ver]   5.0
            [File Name]  part.ibs
            [Component]  PART1
            [Manufacturer] Example Semiconductor
            [Package]
            | variable  typ  min  max
            R_pkg  0.1  0.05  0.2
            [Pin]  signal_name  model_name  R_pin  L_pin  C_pin
            | comment
            1  VCC  POWER
            2  GND  GND
            3  DATA  io_model  0.1  1nH  1pF
            4  NC  NC
            [Model]  io_model
            [END]
            """;
        ImportedPart part = Single(PinImporters.Import(File("part.ibs", text)), "ibis");
        Assert.Equal("PART1", part.PartNumber);
        Assert.Equal("Example Semiconductor", part.Manufacturer);
        Assert.Equal(4, part.Pins.Count);
        Assert.Equal(PinElectrical.Power, Pin(part, "1").Electrical);
        Assert.Equal("ground", Pin(part, "2").Role);
        Assert.Equal("nc", Pin(part, "4").Role);
        Assert.Null(Pin(part, "3").Role);
    }

    [Fact]
    public void CSV_with_a_number_column_is_one_part_with_its_extra_columns()
    {
        const string text = """
            Pin,Name,Type,Description,Alternate
            1,VIN,Power,"Supply input, 2.5 V to 5.5 V",
            2,PA0,I/O,,UART_TX/TIM2_CH1
            """;
        ImportedPart part = Single(PinImporters.Import(File("TLV1.csv", text)), "csv");
        Assert.Equal("TLV1", part.PartNumber);
        Assert.Equal(PinElectrical.Power, Pin(part, "1").Electrical);
        Assert.Equal("Supply input, 2.5 V to 5.5 V", Pin(part, "1").Description);
        Assert.Equal(PinElectrical.Bidirectional, Pin(part, "2").Electrical);
        Assert.Equal(["UART_TX", "TIM2_CH1"], Pin(part, "2").AlternateFunctions);
    }

    [Fact]
    public void CSV_with_package_columns_is_a_part_per_package()
    {
        const string text = """
            Name	SOT-23	SC-70
            VIN	1	4
            GND	2	2, 5
            EN	3	-
            """;
        ImportResult result = PinImporters.Import(File("LDO1.tsv", text));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal(["SOT-23", "SC-70"], result.Parts.Select(p => p.Package));
        Assert.All(result.Parts, p => Assert.Equal("LDO1", p.PartNumber));
        Assert.Equal(["1", "2", "3"], result.Parts[0].Pins.Select(p => p.Number));
        Assert.Equal(["4", "2", "5"], result.Parts[1].Pins.Select(p => p.Number));
    }

    [Fact]
    public void Unknown_and_malformed_files_are_errors_not_exceptions()
    {
        ImportResult unknown = PinImporters.Import(File("part.xyz", "nothing"));
        Assert.False(unknown.Success);
        Assert.Null(unknown.Importer);

        ImportResult broken = PinImporters.Import(File("x.xml", "<Mcu xmlns=\"http://mcd.rou.st.com/modules.php?name=mcu\"><Pin"));
        Assert.False(broken.Success);
        Assert.Equal("cubemx", broken.Importer);

        ImportResult dtd = PinImporters.Import(File("x.lbr", "<?xml version=\"1.0\"?><!DOCTYPE eagle [<!ENTITY x \"y\">]><eagle/>"));
        Assert.False(dtd.Success);

        ImportResult noImporter = PinImporters.Import(File("x.csv", "Name,Pin\nA,1"), importerId: "nope");
        Assert.False(noImporter.Success);
    }

    [Fact]
    public void A_BXL_file_that_claims_a_huge_size_is_refused_before_decoding()
    {
        ImportResult result = PinImporters.Import(new ImportFile("x.bxl", [0xFF, 0xFF, 0xFF, 0x7F, 0x00, 0x00]));
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Message.Contains("allowed", StringComparison.Ordinal));
    }

    [Fact]
    public void BXL_text_components_give_numbers_names_and_types()
    {
        const string text = """
            Component "TLV1DBVR"
                PatternName "DBV5"
                OriginalName "TLV1DBVR"
                SourceLibrary "Example"
                RefDesPrefix "U"
                NumberofPins 3
                NumParts 1
                Composition HOMOGENEOUS
                AltIEEE False
                AltDeMorgan False
                PatternPins 3
                Revision Level "0"
                Revision Note "none"
                CompPins: 3
                    CompPin 1 "IN" (PartNum 1) (SymPinNum 1) (GateEq 0) (PinEq 0) (PinType Power) (Side Left) (Group 1)
                    CompPin 2 "GND" (PartNum 1) (SymPinNum 2) (GateEq 0) (PinEq 0) (PinType Ground) (Side Left) (Group 1)
                    CompPin 3 "EN" (PartNum 1) (SymPinNum 3) (GateEq 0) (PinEq 0) (PinType Input) (Side Left) (Group 1)
                EndCompPins
                CompData: 1
                    Attribute (Layer Unknown) (Origin 0, 0) (Attr "Manufacturer_Name" "Texas Instruments") (Justify Center)
                EndCompData
                AttachedSymbols: 0
                EndAttachedSymbols
                PinMap: 0
                EndPinMap
            EndComponent
            """;
        ImportResult result = PinImporters.Import(File("TLV1DBVR.xlr", text));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        ImportedPart part = Assert.Single(result.Parts);
        Assert.Equal("TLV1DBVR", part.PartNumber);
        Assert.Equal("DBV5", part.Package);
        Assert.Equal("Texas Instruments", part.Manufacturer);
        Assert.Equal(PinElectrical.Input, Pin(part, "3").Electrical);
        Assert.Equal("ground", Pin(part, "2").Role);
    }
}
