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

    [Fact]
    public void LedButton_DefaultsToFlatStyleAndPaintsFaceAndLed()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            var face = Color.FromArgb(255, 98, 60);
            var led = new LedButton
            {
                Text = "Output",
                Bounds = new Rectangle(10, 10, 100, 30),
                FaceColor = face,
                LedEnabled = true,
            };

            Assert.Equal(FlatStyle.Flat, led.FlatStyle);
            Assert.False(led.UseVisualStyleBackColor);

            using var form = new Form { Size = new Size(160, 80) };
            form.Controls.Add(led);
            DarkModeHelper.FixControls(form);
            form.CreateControl();
            led.CreateControl();

            using var bmp = new Bitmap(led.Width, led.Height);
            led.DrawToBitmap(bmp, new Rectangle(0, 0, led.Width, led.Height));

            Assert.Equal(face.ToArgb(), bmp.GetPixel(30, 5).ToArgb());
            Assert.NotEqual(face.ToArgb(), bmp.GetPixel(9, 15).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }
}
