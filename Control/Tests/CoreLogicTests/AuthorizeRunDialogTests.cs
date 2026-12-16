using APS.SystemControl.Core.Evidence;
using APS.SystemControl.Forms.Evidence;
using Xunit;

namespace CoreLogicTests;

public class AuthorizeRunDialogTests
{
    [Fact]
    public void FormatSourceLabel_includes_serial_when_present()
    {
        var src = new DepositionSource { Material = "Si", TargetSerial = "INV-13" };
        Assert.Equal("Si / INV-13", AuthorizeRunDialog.FormatSourceLabel(src));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FormatSourceLabel_omits_serial_when_absent_or_whitespace(string? serial)
    {
        var src = new DepositionSource { Material = "Si", TargetSerial = serial };
        Assert.Equal("Si", AuthorizeRunDialog.FormatSourceLabel(src));
    }

    [Fact]
    public void BuildSummary_includes_serial_only_for_sources_that_have_one()
    {
        var conditions = new DepositionConditions
        {
            Recipe = new DepositionRecipe { Name = "Test", Format = "rcpx" },
            Signature = new DepositionSignature { Name = "op", Intent = "authorized" },
            Sources =
            [
                new DepositionSource
                {
                    Flange = 1,
                    Material = "Si",
                    Format = "4\" round",
                    MagnetronModel = "MAG-4",
                    TargetSerial = "INV-13",
                },
                new DepositionSource
                {
                    Flange = 2,
                    Material = "Cu",
                    Format = "4\" round",
                    MagnetronModel = "MAG-4",
                    TargetSerial = "   ",
                },
            ],
        };

        string summary = AuthorizeRunDialog.BuildSummary(conditions, hasGeometry: false);

        Assert.Contains("flange 1: Si / INV-13 / 4\" round / MAG-4", summary);
        Assert.Contains("flange 2: Cu / 4\" round / MAG-4", summary);
    }
}
