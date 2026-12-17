using System.Drawing;
using System.Windows.Forms;
using APS.Controls.Theme;
using Xunit;

namespace APS.Controls.Tests.Theme;

public sealed class DarkModeButtonTests
{
    private sealed class TestButton : Button
    {
        protected override void OnPaint(PaintEventArgs pevent)
        {
            using var brush = new SolidBrush(Color.FromArgb(0, 180, 0));
            pevent.Graphics.FillRectangle(brush, ClientRectangle);
        }
    }

    private static Bitmap Render(Control control)
    {
        control.CreateControl();
        var bmp = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(bmp, new Rectangle(0, 0, control.Width, control.Height));
        return bmp;
    }

    [Fact]
    public void FixControls_PlainButton_UsesPanelFieldAndCrispThemeBorder()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            using var form = new Form { Size = new Size(300, 120), BackColor = SystemColors.Control };
            var btnYes = new Button { Text = "Yes", Bounds = new Rectangle(10, 10, 100, 32) };
            var btnNo = new Button { Text = "No", Bounds = new Rectangle(120, 10, 100, 32) };
            form.Controls.Add(btnYes);
            form.Controls.Add(btnNo);
            form.AcceptButton = btnYes;
            form.CancelButton = btnNo;

            DarkModeHelper.FixControls(form);
            form.CreateControl();

            Assert.Equal(FlatStyle.Flat, btnNo.FlatStyle);
            Assert.Equal(VacuumTheme.PanelField, btnNo.BackColor);

            using var bmpNo = Render(btnNo);
            Assert.Equal(VacuumTheme.PanelField.ToArgb(), bmpNo.GetPixel(4, 4).ToArgb());
            Assert.Equal(Color.FromArgb(40, 60, 90).ToArgb(), bmpNo.GetPixel(10, 0).ToArgb());
            Assert.Equal(Color.FromArgb(40, 60, 90).ToArgb(), bmpNo.GetPixel(0, 0).ToArgb());

            using var bmpYes = Render(btnYes);
            Assert.Equal(Color.FromArgb(72, 169, 254).ToArgb(), bmpYes.GetPixel(10, 0).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }

    [Fact]
    public void FixControls_CustomColoredFlatButton_PreservesCallerColorsAndBorder()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            var customFill = Color.FromArgb(180, 0, 0);
            var customBorder = Color.FromArgb(220, 60, 60);
            using var form = new Form { Size = new Size(200, 100) };
            var btn = new Button
            {
                Text = "Reset",
                Bounds = new Rectangle(10, 10, 100, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = customFill,
                ForeColor = Color.White,
            };
            btn.FlatAppearance.BorderColor = customBorder;
            btn.FlatAppearance.BorderSize = 1;
            form.Controls.Add(btn);

            DarkModeHelper.FixControls(form);
            form.CreateControl();

            using var bmp = Render(btn);
            Assert.Equal(customFill.ToArgb(), bmp.GetPixel(4, 4).ToArgb());
            Assert.Equal(customBorder.ToArgb(), bmp.GetPixel(10, 0).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }

    [Fact]
    public void FixControls_BorderlessAndGlyphOnlyFlatButtons_KeepCallerPaint()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            var marker1 = Color.FromArgb(12, 200, 150);
            var marker2 = Color.FromArgb(210, 140, 20);
            using var form = new Form { Size = new Size(240, 120) };

            var borderless = new Button
            {
                Text = "Nav",
                Bounds = new Rectangle(10, 10, 80, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(13, 27, 42),
            };
            borderless.FlatAppearance.BorderSize = 0;
            borderless.Paint += (_, e) =>
            {
                using var b = new SolidBrush(marker1);
                e.Graphics.FillRectangle(b, 0, 5, 4, 15);
            };

            var glyphOnly = new Button
            {
                Text = "",
                Bounds = new Rectangle(100, 10, 40, 40),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 30, 48),
            };
            glyphOnly.FlatAppearance.BorderSize = 1;
            glyphOnly.Paint += (_, e) =>
            {
                using var b = new SolidBrush(marker2);
                e.Graphics.FillRectangle(b, 12, 12, 10, 10);
            };

            form.Controls.Add(borderless);
            form.Controls.Add(glyphOnly);

            DarkModeHelper.FixControls(form);
            form.CreateControl();

            using var bmp1 = Render(borderless);
            Assert.Equal(marker1.ToArgb(), bmp1.GetPixel(1, 10).ToArgb());

            using var bmp2 = Render(glyphOnly);
            Assert.Equal(marker2.ToArgb(), bmp2.GetPixel(15, 15).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }

    [Fact]
    public void FixControls_ButtonSubclass_IsNotOverpainted()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            using var form = new Form { Size = new Size(200, 100) };
            var custom = new TestButton { Text = "Led", Bounds = new Rectangle(10, 10, 90, 30) };
            form.Controls.Add(custom);

            DarkModeHelper.FixControls(form);
            form.CreateControl();

            Assert.Equal(FlatStyle.Flat, custom.FlatStyle);
            Assert.False(custom.UseVisualStyleBackColor);

            using var bmp = Render(custom);
            Assert.Equal(Color.FromArgb(0, 180, 0).ToArgb(), bmp.GetPixel(4, 4).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }

    [Fact]
    public void TryApplyButtonFaceColor_TintsDefaultButtonAndSkipsCustomButton()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            var face = Color.FromArgb(10, 42, 42);
            var customBg = Color.FromArgb(80, 30, 30);

            using var form = new Form { Size = new Size(240, 100) };
            var defaultBtn = new Button { Text = "Settings", Bounds = new Rectangle(10, 10, 90, 30) };
            var customBtn = new Button
            {
                Text = "Stop",
                Bounds = new Rectangle(110, 10, 90, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = customBg,
            };
            customBtn.FlatAppearance.BorderSize = 1;
            form.Controls.Add(defaultBtn);
            form.Controls.Add(customBtn);

            DarkModeHelper.FixControls(form);

            Assert.True(DarkModeHelper.TryApplyButtonFaceColor(defaultBtn, face));
            Assert.False(DarkModeHelper.TryApplyButtonFaceColor(customBtn, face));

            // Re-running FixControls must remain idempotent and keep the tinted face.
            DarkModeHelper.FixControls(form);
            form.CreateControl();

            Assert.Equal(face, defaultBtn.BackColor);
            Assert.Equal(customBg, customBtn.BackColor);

            using var bmp = Render(defaultBtn);
            Assert.Equal(face.ToArgb(), bmp.GetPixel(4, 4).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }

    [Fact]
    public void FixControls_DisabledButton_RendersMutedFill()
    {
        bool? prevForceDark = VacuumTheme.ForceDark;
        VacuumTheme.ForceDark = true;
        try
        {
            using var form = new Form { Size = new Size(200, 100) };
            var btn = new Button { Text = "Run", Bounds = new Rectangle(10, 10, 90, 30), Enabled = false };
            form.Controls.Add(btn);

            DarkModeHelper.FixControls(form);
            form.CreateControl();

            var expected = VacuumTheme.LerpColor(VacuumTheme.PanelField, Color.FromArgb(13, 27, 42), 0.5f);
            using var bmp = Render(btn);
            Assert.Equal(expected.ToArgb(), bmp.GetPixel(4, 4).ToArgb());
        }
        finally
        {
            VacuumTheme.ForceDark = prevForceDark;
        }
    }
}
