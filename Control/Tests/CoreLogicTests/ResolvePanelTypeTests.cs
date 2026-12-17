using APS.Controls.Generic;
using APS.SystemControl;

namespace CoreLogicTests;

public class ResolvePanelTypeTests
{
    [Fact]
    public void MissingType_ReturnsNullAndLogsWarning()
    {
        var warnings = new List<(string Source, string Message)>();
        var result = FrmMain.ResolvePanelType(
            typeof(ChamberProcessPanel).Assembly,
            "Process",
            "APS.Controls.Generic.MissingPanel",
            "APS.Controls.Generic.dll",
            (src, msg) => warnings.Add((src, msg)));

        Assert.Null(result);
        var warning = Assert.Single(warnings);
        Assert.Equal("Panels", warning.Source);
        Assert.Contains("Process", warning.Message);
        Assert.Contains("APS.Controls.Generic.MissingPanel", warning.Message);
        Assert.Contains("APS.Controls.Generic.dll", warning.Message);
    }

    [Fact]
    public void ExistingType_ReturnsTypeWithoutWarning()
    {
        var warnings = new List<(string Source, string Message)>();
        var result = FrmMain.ResolvePanelType(
            typeof(ChamberProcessPanel).Assembly,
            "Process",
            typeof(ChamberProcessPanel).FullName,
            "APS.Controls.Generic.dll",
            (src, msg) => warnings.Add((src, msg)));

        Assert.Equal(typeof(ChamberProcessPanel), result);
        Assert.Empty(warnings);
    }
}
