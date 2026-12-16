using System.Globalization;
using APS.Controls.Theme;

namespace APS.Controls.Dialogs;

public enum MfcFlowAction { Cancel, Set, TurnOff }

public class MfcFlowDialog : Form
{
    private readonly TextBox _txtFlow;
    private readonly Label _lblPrompt;
    private readonly Label _lblError;

    public MfcFlowAction Action { get; private set; } = MfcFlowAction.Cancel;
    public float? FlowSccm { get; private set; }

    public MfcFlowDialog(string deviceId, string gas, float currentFlow, float? lastNonZeroSetpoint = null)
    {
        Text = string.IsNullOrWhiteSpace(gas) ? $"MFC {deviceId}" : $"MFC {deviceId} ({gas})";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(DpiScale.Px(356), DpiScale.Px(142));

        _lblPrompt = new Label
        {
            AutoSize = true,
            Location = new Point(DpiScale.Px(12), DpiScale.Px(10)),
            Text = $"Flow setpoint (sccm). Current: {currentFlow.ToString("F2", CultureInfo.InvariantCulture)} sccm",
        };

        string initialText = currentFlow > 0f
            ? currentFlow.ToString("0.##", CultureInfo.InvariantCulture)
            : lastNonZeroSetpoint is > 0f
                ? lastNonZeroSetpoint.Value.ToString("0.##", CultureInfo.InvariantCulture)
                : "";

        _txtFlow = new TextBox
        {
            Location = new Point(DpiScale.Px(15), DpiScale.Px(34)),
            Size = new Size(DpiScale.Px(326), DpiScale.Px(23)),
            Text = initialText,
        };

        _lblError = new Label
        {
            AutoSize = true,
            Location = new Point(DpiScale.Px(15), DpiScale.Px(61)),
            ForeColor = Color.Red,
            Text = "",
        };

        var btnOff = NewButton("Turn Off", 15, 96, 84, InvokeTurnOff);
        var btnSet = NewButton("Set", 183, 96, 75, InvokeSet);
        var btnCancel = NewButton("Cancel", 266, 96, 75, InvokeCancel);

        AcceptButton = btnSet;
        CancelButton = btnCancel;

        Controls.AddRange(new Control[] { _lblPrompt, _txtFlow, _lblError, btnOff, btnSet, btnCancel });

        DarkModeHelper.FixControls(this);
    }

    private static Button NewButton(string text, int x, int y, int width, Action onClick)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(DpiScale.Px(x), DpiScale.Px(y)),
            Size = new Size(DpiScale.Px(width), DpiScale.Px(28)),
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _txtFlow.Focus();
        _txtFlow.SelectAll();
    }

    internal void InvokeTurnOff()
    {
        Action = MfcFlowAction.TurnOff;
        FlowSccm = 0f;
        DialogResult = DialogResult.OK;
        if (Visible) Close();
    }

    internal void InvokeSet()
    {
        if (TryParseFlow(_txtFlow.Text, out float sccm))
        {
            _lblError.Text = "";
            Action = MfcFlowAction.Set;
            FlowSccm = sccm;
            DialogResult = DialogResult.OK;
            if (Visible) Close();
        }
        else
        {
            _lblError.Text = "Enter a non-negative flow value (sccm).";
            _txtFlow.Focus();
            _txtFlow.SelectAll();
        }
    }

    internal void InvokeCancel()
    {
        Action = MfcFlowAction.Cancel;
        FlowSccm = null;
        DialogResult = DialogResult.Cancel;
        if (Visible) Close();
    }

    public static bool TryParseFlow(string? input, out float sccm)
    {
        sccm = 0f;
        if (!FloatInputDialog.TryParseFloat(input, out float value))
            return false;
        if (value < 0f || !float.IsFinite(value))
            return false;

        sccm = value;
        return true;
    }
}
