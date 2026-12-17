using System.Drawing;
using System.Windows.Forms;
using APS.Controls.Theme;
using APS.SystemControl;
using APS.SystemControl.Controls.General;

namespace CoreLogicTests;

public sealed class ApplyButtonFaceColorTests
{
    [Fact]
    public void ApplyButtonFaceColor_TintsDefaultButtonsAndLedButtons_SkipsHardcodedFaces()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            var face = Color.FromArgb(10, 42, 42);
            var stopBg = Color.FromArgb(80, 30, 30);

            using var panel = new Panel();
            var ledDefault = new LedButton { Text = "Out" };
            var ledHardcoded = new LedButton { Text = "Open", FaceColor = Color.Red };
            var settingsBtn = new Button { Text = "Settings" };
            var stopBtn = new Button
            {
                Text = "Stop",
                FlatStyle = FlatStyle.Flat,
                BackColor = stopBg,
            };
            stopBtn.FlatAppearance.BorderSize = 1;

            panel.Controls.Add(ledDefault);
            panel.Controls.Add(ledHardcoded);
            panel.Controls.Add(settingsBtn);
            panel.Controls.Add(stopBtn);

            DarkModeHelper.FixControls(panel);
            FrmMain.ApplyButtonFaceColor(panel, face);

            Assert.Equal(face, ledDefault.FaceColor);
            Assert.Equal(Color.Red, ledHardcoded.FaceColor);
            Assert.Equal(face, settingsBtn.BackColor);
            Assert.Equal(stopBg, stopBtn.BackColor);
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }
}
