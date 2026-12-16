using System.Windows.Forms;
using APS.SystemControl.Core.Classes;
using APS.SystemControl.Forms;
using APS.SystemControl.Hosting;
using Xunit;

namespace CoreLogicTests;

public class FrmSourcesHeadlessTests
{
    private sealed class StubMountExtension : ISourceMountExtension
    {
        public ISourceMountPanel? CreatePanel(APS.SystemControl.Core.Core? core, bool readOnly) => new StubMountPanel();
        public IReadOnlyDictionary<Guid, MountedSourceStatus> GetMountStatus() => new Dictionary<Guid, MountedSourceStatus>();
    }

    private sealed class StubMountPanel : ISourceMountPanel
    {
        public Control View { get; } = new Panel();
        public MountedTargetGeometry? CurrentTarget => null;
        public event EventHandler? MountChanged { add { } remove { } }
        public void ShowFor(SourceMountSelection? selection) { }
        public void RefreshLive() { }
        public double? TakeLastMountZeroDistanceMm() => null;
    }

    [Fact]
    public void WithoutMountExtension_DistanceShowsDash()
    {
        var sm = new SourceManager(6);
        var s1 = sm.GetSource(1)!;
        s1.ZeroDistanceMm = 80;
        s1.LiftPositionMm = 10;
        using var f = new frmSources(sm);
        Assert.Equal("—", f.DistanceLabelTextForTest);
    }

    [Fact]
    public void DefaultSize_FitsAllConfigRowsWithoutVerticalScroll()
    {
        var sm = new SourceManager(6);
        var s1 = sm.GetSource(1)!;
        s1.Chamber = "C1";
        s1.ShutterId = "SH1";

        using var f = new frmSources(sm, new StubMountExtension());
        f.CreateControl();
        f.PerformLayout();

        var grid = f.ConfigGridForTest;
        float requiredHeight = 0;
        foreach (RowStyle row in grid.RowStyles)
            requiredHeight += row.Height;

        Assert.True(grid.ClientSize.Height >= requiredHeight,
            $"Config grid height {grid.ClientSize.Height} is smaller than required {requiredHeight}.");
    }
}
