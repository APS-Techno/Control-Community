using System.Globalization;
using System.Windows.Forms;
using APS.Controls.Dialogs;
using Xunit;

namespace APS.Controls.Tests.Dialogs;

public class MfcFlowDialogTests
{
    [Theory]
    [InlineData("0", 0f)]
    [InlineData("12", 12f)]
    [InlineData("12.5", 12.5f)]
    [InlineData(" 3.25 ", 3.25f)]
    public void TryParseFlow_AcceptsNonNegativeNumbers(string text, float expected)
    {
        Assert.True(MfcFlowDialog.TryParseFlow(text, out float sccm));
        Assert.Equal(expected, sccm, precision: 5);
    }

    [Fact]
    public void TryParseFlow_AcceptsLocaleCommaDecimal()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            Assert.True(MfcFlowDialog.TryParseFlow("1,5", out float sccm));
            Assert.Equal(1.5f, sccm, precision: 5);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("-0.01")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    public void TryParseFlow_RejectsInvalidOrNegativeInputs(string text)
    {
        Assert.False(MfcFlowDialog.TryParseFlow(text, out _));
    }

    [Fact]
    public void TurnOff_SucceedsWithZero_EvenWhenInputIsEmptyOrInvalid()
    {
        using var dlg = new MfcFlowDialog("Ar1", "Ar", currentFlow: 0f);
        var txt = dlg.Controls.OfType<TextBox>().Single();
        txt.Text = "bad";

        dlg.InvokeTurnOff();

        Assert.Equal(DialogResult.OK, dlg.DialogResult);
        Assert.Equal(MfcFlowAction.TurnOff, dlg.Action);
        Assert.Equal(0f, dlg.FlowSccm);
    }

    [Fact]
    public void TurnOffButton_RemainsEnabled_WhenCurrentFlowIsZero()
    {
        using var dlg = new MfcFlowDialog("Ar1", "Ar", currentFlow: 0f);
        var btn = dlg.Controls.OfType<Button>().Single(b => b.Text == "Turn Off");
        Assert.True(btn.Enabled);
    }

    [Fact]
    public void Set_WithValidFlow_SetsActionAndFlow()
    {
        using var dlg = new MfcFlowDialog("Ar1", "Ar", currentFlow: 0f);
        var txt = dlg.Controls.OfType<TextBox>().Single();
        txt.Text = "25.5";

        dlg.InvokeSet();

        Assert.Equal(DialogResult.OK, dlg.DialogResult);
        Assert.Equal(MfcFlowAction.Set, dlg.Action);
        Assert.Equal(25.5f, dlg.FlowSccm);
    }

    [Fact]
    public void Set_WithNegativeOrInvalidFlow_ShowsInlineErrorAndDoesNotAccept()
    {
        using var dlg = new MfcFlowDialog("Ar1", "Ar", currentFlow: 10f);
        var txt = dlg.Controls.OfType<TextBox>().Single();
        var err = dlg.Controls.OfType<Label>().Single(l => l.ForeColor == System.Drawing.Color.Red);
        txt.Text = "-5";

        dlg.InvokeSet();

        Assert.Equal(DialogResult.None, dlg.DialogResult);
        Assert.Equal(MfcFlowAction.Cancel, dlg.Action);
        Assert.Null(dlg.FlowSccm);
        Assert.False(string.IsNullOrEmpty(err.Text));
    }

    [Theory]
    [InlineData(15.5f, 30f, "15.5")]
    [InlineData(0f, 30f, "30")]
    [InlineData(0f, null, "")]
    public void Prefill_UsesCurrentFlow_OrFallsBackToLastNonZeroSetpoint(
        float currentFlow, float? lastNonZeroSetpoint, string expectedText)
    {
        using var dlg = new MfcFlowDialog("Ar1", "Ar", currentFlow, lastNonZeroSetpoint);
        var txt = dlg.Controls.OfType<TextBox>().Single();
        Assert.Equal(expectedText, txt.Text);
    }

    [Theory]
    [InlineData("Ar1", "Ar", "MFC Ar1 (Ar)")]
    [InlineData("Ar1", "", "MFC Ar1")]
    public void Title_IncludesGasWhenPresent_OmitsParensWhenEmpty(
        string deviceId, string gas, string expectedTitle)
    {
        using var dlg = new MfcFlowDialog(deviceId, gas, currentFlow: 0f);
        Assert.Equal(expectedTitle, dlg.Text);
    }
}
