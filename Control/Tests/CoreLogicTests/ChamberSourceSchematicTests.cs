using APS.SystemControl.Controls.General;
using Xunit;

namespace CoreLogicTests;

public class ChamberSourceSchematicTests
{
    private static ChamberSourceSchematic.FlangeView FV(int flange, string? chamber) =>
        new(flange, chamber, "", null, false, null, 0.8, null);

    [Fact]
    public void Single_chamber_config_has_no_chamber_tabs()
        => Assert.Empty(ChamberSourceSchematic.DistinctChambers([FV(1, null), FV(2, null)]));

    [Fact]
    public void Cluster_chambers_are_distinct_in_flange_order()
    {
        var chambers = ChamberSourceSchematic.DistinctChambers(
            [FV(5, "C1"), FV(1, "C1"), FV(2, "C2"), FV(3, "C2")]);
        Assert.Equal(new[] { "C1", "C2" }, chambers);
    }

    [Fact]
    public void ComputeFlangeRadius_grows_with_ring_and_exceeds_legacy_size()
    {
        float small = ChamberSourceSchematic.ComputeFlangeRadius(6, 200f, 20f, 110f);
        float large = ChamberSourceSchematic.ComputeFlangeRadius(6, 308f, 20f, 110f);
        Assert.True(large > 80f);
        Assert.True(large > small);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(12)]
    public void ComputeFlangeRadius_prevents_adjacent_overlap(int flangeCount)
    {
        float ringR = 308f;
        float r = ChamberSourceSchematic.ComputeFlangeRadius(flangeCount, ringR, 20f, 110f);
        double centerDistance = 2.0 * (ringR - r) * Math.Sin(Math.PI / flangeCount);
        Assert.True(centerDistance > 2.0 * r);
    }

    [Fact]
    public void ComputeFlangeRadius_clamps_to_min_and_max()
    {
        Assert.Equal(20f, ChamberSourceSchematic.ComputeFlangeRadius(6, 0f, 20f, 110f));
        Assert.Equal(20f, ChamberSourceSchematic.ComputeFlangeRadius(6, -10f, 20f, 110f));
        Assert.Equal(110f, ChamberSourceSchematic.ComputeFlangeRadius(2, 1000f, 20f, 110f));
    }
}
