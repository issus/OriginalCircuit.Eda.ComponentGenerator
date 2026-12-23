using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using static OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols.SymbolGeneratorTests;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// The order and blank rows of a flip-flop's control pins above the logic layout's channel rows
/// (symbol.controlPins; request 20261223-0905): set, a row, reset or output enable, a row, clock,
/// with the clock directly above the first data row.
/// </summary>
public class ControlPinTests
{
    private static readonly string[] s_order = ["PRE", "|", "CLR", "|", "OE", "|", "CLK"];

    /// <summary>Each part's rows from the top: "left", "left=right", "=right", or "" for a blank row.</summary>
    private static List<string> Rows(string pins, string[]? controlPins, out IssueList issues, string layout = "logic", bool channels = false)
    {
        var list = new List<object>();
        int number = 1;
        foreach (string name in pins.Split(' '))
        {
            string bare = name.Trim('~', '1', '2');
            string role = bare switch
            {
                "VCC" => "power.in",
                "GND" => "ground",
                "CLK" => "clock.in",
                "PRE" or "CLR" or "OE" => "control.other",
                _ => name.Contains('Q', StringComparison.Ordinal) ? "signal.out" : "signal.in",
            };
            string text = (number++).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string pin = name.Replace("~", "", StringComparison.Ordinal);
            string? channel = channels && char.IsAsciiDigit(pin[0]) ? pin[..1] : null;
            list.Add(new { number = text, name = pin, activeLow = name.StartsWith('~'), role, channel });
        }

        issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(Definition(list, new { layout, controlPins }), new StyleProfile(), issues);
        var rows = new List<string>();
        foreach (SymbolPart part in r?.Symbol.Parts ?? [])
        {
            for (double y = part.Pins.Max(p => p.Location.Y); y >= part.Pins.Min(p => p.Location.Y) - 1; y -= 100)
            {
                string At(SymbolSide side) => part.Pins.SingleOrDefault(p => p.Side == side && Math.Abs(p.Location.Y - y) < 1) is { } pin
                    ? (pin.Name.Contains('\\', StringComparison.Ordinal) ? "~" : "") + PinNames.Plain(pin.Name) : "";
                string right = At(SymbolSide.Right);
                rows.Add(At(SymbolSide.Left) + (right.Length > 0 ? "=" + right : ""));
            }
        }

        return rows;
    }

    [Fact]
    public void An_octal_register_stands_its_clock_on_its_first_data_row()
    {
        List<string> rows = Rows("~OE 1Q 1D 2D 2Q 3Q 3D 4D 4Q GND CLK 5Q 5D 6D 6Q 7Q 7D 8D 8Q VCC", s_order, out IssueList issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["VCC", "", "~OE", "", "CLK", "1D=1Q", "2D=2Q", "3D=3Q", "4D=4Q", "5D=5Q", "6D=6Q", "7D=7Q", "8D=8Q", "", "GND"], rows);
    }

    [Fact]
    public void A_single_flip_flop_has_q_and_its_inverse_at_the_top_right_as_the_approved_symbols()
    {
        Assert.Equal(["VCC", "", "~PRE=Q", "=~Q", "~CLR", "", "CLK", "D", "", "GND"], Rows("CLK D ~Q GND Q ~CLR VCC ~PRE", s_order, out _));
    }

    [Theory]
    [InlineData("~PRE CLK D Q VCC GND", "VCC,,~PRE=Q,,CLK,D,,GND")]
    [InlineData("~CLR CLK D Q VCC GND", "VCC,,~CLR=Q,,CLK,D,,GND")]
    [InlineData("CLK D Q VCC GND", "VCC,,CLK=Q,D,,GND")]
    public void Pins_the_device_lacks_leave_no_extra_blank_row(string pins, string expected)
    {
        Assert.Equal(expected.Split(','), Rows(pins, s_order, out _));
    }

    [Fact]
    public void Each_channel_of_a_dual_flip_flop_has_its_own_controls()
    {
        const string Pins = "~1CLR 1D 1CLK ~1PRE 1Q ~1Q GND ~2Q 2Q ~2PRE 2CLK 2D ~2CLR VCC";
        string[] second = ["~2PRE=2Q", "=~2Q", "~2CLR", "", "2CLK", "2D"];
        Assert.Equal(["VCC", "", "~1PRE=1Q", "=~1Q", "~1CLR", "", "1CLK", "1D", "", .. second, "", "GND"], Rows(Pins, s_order, out _));

        // The same on a part each.
        Assert.Equal(["VCC", "", "~1PRE=1Q", "=~1Q", "~1CLR", "", "1CLK", "1D", "", "GND", .. second], Rows(Pins, s_order, out _, channels: true));
    }

    [Fact]
    public void A_quad_register_on_one_clock_keeps_each_q_level_with_its_data()
    {
        // SN74HC175: each bit has Q and Q-bar, and the controls above belong to all four.
        Assert.Equal(["VCC", "", "~CLR", "", "CLK", "1D=1Q", "=~1Q", "", "2D=2Q", "=~2Q"], Rows("~CLR 1Q ~1Q 1D 2D ~2Q 2Q GND CLK VCC", s_order, out _).Take(10));
    }

    [Fact]
    public void Flip_flops_sharing_a_clock_keep_their_own_set_and_q_level()
    {
        Assert.Equal(["VCC", "", "CLK", "~1PRE=1Q", "1D=~1Q", "", "~2PRE=2Q", "2D=~2Q", "", "GND"], Rows("CLK ~1PRE 1D 1Q ~1Q ~2PRE 2D 2Q ~2Q VCC GND", ["CLK", "PRE"], out _).Take(10));
    }

    [Fact]
    public void A_jk_flip_flops_outputs_stand_at_the_top_and_a_shift_registers_do_not()
    {
        Assert.Equal(["VCC", "", "~CLR=Q", "=~Q", "CLK", "J", "K"], Rows("~CLR J K CLK Q ~Q VCC GND", s_order, out _).Take(7));
        Assert.Equal(["VCC", "", "CLK", "A=QH", "B=~QH", "C"], Rows("CLK A B C QH ~QH VCC GND", s_order, out _).Take(6));
    }

    [Fact]
    public void Two_enables_for_all_the_bits_stand_above_them_all()
    {
        Assert.Equal(["VCC", "", "~OE1", "~OE2", "", "CLK", "D0=Q0", "D1=Q1", "D2=Q2", "", "GND"], Rows("~OE1 D0 D1 D2 GND CLK Q2 Q1 Q0 ~OE2 VCC", s_order, out _));
    }

    [Fact]
    public void The_list_takes_roles_and_a_blank_row_at_its_end()
    {
        Assert.Equal(["VCC", "", "CLK=Q", "", "", "D", "", "GND"], Rows("D CLK Q VCC GND", ["clock.in", "|", "|"], out _));
    }

    [Fact]
    public void Without_the_list_the_layout_is_as_it_was()
    {
        // The rows the request found: the channel rows keep their gap below the clock.
        List<string> rows = Rows("~OE CLK 1D 1Q 2D 2Q VCC GND", null, out _);
        Assert.Equal(["1D=1Q", "", "2D=2Q", "", "GND"], rows.TakeLast(5));
        Assert.Equal("", rows[^6]);
    }

    [Fact]
    public void A_list_that_cannot_be_used_is_reported()
    {
        const string Pins = "CLK D Q VCC GND";
        foreach ((string[] list, string layout) in new[] { (s_order, "rectangle"), (["|"], "logic"), (["CLK", "clk"], "logic"), (["CLK", " "], "logic") })
        {
            Assert.Empty(Rows(Pins, list, out IssueList issues, layout));
            Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "symbol.controlPins");
        }

        Rows(Pins, ["LE"], out IssueList none);
        Assert.Contains(none.All, i => i.Severity == IssueSeverity.Warning && i.Path == "symbol.controlPins");
    }
}
