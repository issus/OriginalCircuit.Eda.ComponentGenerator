using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

/// <summary>
/// The manufacturer as names write it: the profile's short form, found with or without a
/// trailing company suffix (request 20261211-0610: the catalogue's "Monolithic Power Systems Inc."
/// spelled out in full ran past Altium's 31 characters).
/// </summary>
public class ManufacturerNameTests
{
    private static readonly NamingStyle s_naming = new StyleProfile().Naming;

    [Theory]
    [InlineData("Monolithic Power Systems", "MPS")]
    [InlineData("Monolithic Power Systems Inc.", "MPS")]
    [InlineData("Monolithic Power Systems, Inc.", "MPS")]
    [InlineData("monolithic power systems inc", "MPS")]
    [InlineData("Infineon Technologies AG", "INFINEON")]
    [InlineData("Torex Semiconductor Co., Ltd.", "TOREX")]
    [InlineData("Texas Instruments Incorporated", "TI")]
    [InlineData("Diodes Incorporated", "DIODES INC")]
    [InlineData("Rohm Semiconductor", "ROHM")]
    [InlineData("Taiwan Semiconductor", "TSC")]
    [InlineData("ROHM Semiconductor", "ROHM")]
    [InlineData("Bourns Inc.", "BOURNS")]
    [InlineData("Bourns", "BOURNS")]
    [InlineData("CTS Resistor Products", "CTS")]
    [InlineData("CTS Corporation", "CTS")]
    [InlineData("AIDE CAPACITOR", "AIDE")]
    [InlineData("Fujie Electric", "FUJIE ELECTRIC")]
    [InlineData("Fujie Electric Co., Ltd.", "FUJIE ELECTRIC")]
    [InlineData("TTM Technologies, Inc.", "TTM")]
    [InlineData("TTM Technologies", "TTM")]
    [InlineData("Winbond Electronics Corp.", "WINBOND")]
    [InlineData("Allegro MicroSystems, LLC", "ALLEGRO")]
    [InlineData("Allegro MicroSystems", "ALLEGRO")]
    [InlineData("GigaDevice Semiconductor Inc.", "GIGADEVICE")]
    [InlineData("Integrated Silicon Solution, Inc.", "ISSI")]
    [InlineData("Alliance Memory, Inc.", "ALLIANCE")]
    [InlineData("Samsung Electronics", "SAMSUNG")]
    [InlineData("Micron Technology, Inc.", "MICRON")]
    public void A_company_suffix_does_not_hide_the_short_form(string manufacturer, string expected)
    {
        Assert.Equal(expected, Names.Manufacturer(manufacturer, s_naming));
        Assert.False(Names.LacksShortForm(manufacturer, s_naming));
    }

    [Theory]
    [InlineData("Acme Widgets Inc.", "ACME WIDGETS INC.")]
    [InlineData("AG", "AG")]
    [InlineData("Inc.", "INC.")]
    public void A_name_without_a_short_form_is_written_whole(string manufacturer, string expected) =>
        Assert.Equal(expected, Names.Manufacturer(manufacturer, s_naming));
}
