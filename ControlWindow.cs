using System.Diagnostics;

internal sealed class ControlWindow : Form
{
    readonly Tracking tracking = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    readonly Label state = new(), devices = new(), saveStatus = new();
    readonly Button toggle = new(), launch = new();
    readonly TrackBar horizontal = new(), vertical = new();
    readonly Label horizontalValue = new(), verticalValue = new();
    readonly CheckBox enableX = new(), enableY = new();
    readonly CheckBox invertX = new(), invertY = new();
    readonly ComboBox binding = new();
    readonly Label hint = new();
    static readonly Color paper = Color.FromArgb(242, 233, 204);
    static readonly Color line = Color.FromArgb(193, 179, 137);
    static readonly Color ink = Color.FromArgb(56, 46, 28);
    readonly Font mono = new("Consolas", 10);
    Panel section;
    CameraSettings settings = new();
    bool syncing;
    long launchRequested;

    public ControlWindow()
    {
        Text = "Dirt Town Tobii Support";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Segoe UI", 10);
        ForeColor = ink;
        BackColor = Color.FromArgb(230, 217, 172);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(574, 488);

        Section("TRACKING", 10, 135);
        state.Font = new Font(Font.FontFamily, 13, FontStyle.Bold);
        Place(state, 19, 32, 238, 30);
        devices.Font = mono;
        Place(devices, 19, 63, 515, 24);
        Place(toggle, 19, 89, 245, 32);
        toggle.Click += (_, _) => { tracking.Toggle(); RefreshStatus(); };
        launch.Text = "Launch Dirt Town";
        Place(launch, 279, 89, 245, 32);
        launch.Click += (_, _) => {
            try {
                Process.Start(new ProcessStartInfo("steam://rungameid/5275590") { UseShellExecute = true });
                launchRequested = Environment.TickCount64;
                RefreshStatus();
            } catch (Exception e) { ShowError(e); }
        };

        Section("CAMERA", 153, 156);
        AddAxis("Horizontal", enableX, horizontal, horizontalValue, 36);
        Rule(74);
        AddAxis("Vertical", enableY, vertical, verticalValue, 83);
        enableX.CheckedChanged += (_, _) => Edit(settings with { HorizontalEnabled = enableX.Checked });
        enableY.CheckedChanged += (_, _) => Edit(settings with { VerticalEnabled = enableY.Checked });
        Rule(119);
        invertX.Text = "Invert horizontal";
        invertY.Text = "Invert vertical";
        Place(invertX, 19, 122, 235, 28);
        Place(invertY, 279, 122, 235, 28);
        invertX.CheckedChanged += (_, _) => Edit(settings with { InvertHorizontal = invertX.Checked });
        invertY.CheckedChanged += (_, _) => Edit(settings with { InvertVertical = invertY.Checked });
        Section("KEY BINDINGS", 317, 108);
        Place(new Label { Text = "Toggle tracking" }, 19, 41, 170, 26);
        binding.DropDownStyle = ComboBoxStyle.DropDownList;
        binding.FlatStyle = FlatStyle.Flat;
        binding.Font = mono;
        binding.BackColor = paper;
        binding.AccessibleName = "Toggle tracking key";
        foreach (var key in CameraSettings.Bindings) binding.Items.Add(key);
        binding.FormattingEnabled = true;
        binding.Format += (_, e) => { if (e.ListItem is Keys key) e.Value = KeyName(key); };
        Place(binding, 220, 37, 200, 28);
        Place(new Panel { BackColor = line }, 220, 65, 200, 1);
        binding.SelectedIndexChanged += (_, _) => {
            if (binding.SelectedItem is Keys key) Edit(settings with { TrackingKey = key });
        };
        Place(hint, 19, 77, 520, 26);
        section = null;
        var reset = new Button { Text = "Restore defaults" };
        Place(reset, 29, 440, 175, 33);
        reset.Click += (_, _) => { Edit(new()); DisplaySettings(); };
        Place(saveStatus, 224, 447, 320, 25);

        string loadError = null;
        try { settings = CameraSettings.Load(); }
        catch (Exception e) { loadError = e.Message; }
        DisplaySettings();
        RefreshStatus();
        timer.Tick += (_, _) => {
            try { tracking.Update(settings); RefreshStatus(); }
            catch (Exception e) { timer.Stop(); toggle.Enabled = false; state.Text = "Tracking stopped"; ShowError(e); }
        };
        Shown += (_, _) => {
            if (loadError != null) MessageBox.Show(this, $"Using defaults for this session. Check settings.json.\n\n{loadError}", Text);
            timer.Start();
        };
    }

    static string KeyName(Keys key) => new KeysConverter().ConvertToString(key);

    void Section(string title, int y, int height)
    {
        var panel = new Panel { BackColor = paper };
        panel.SetBounds(10, y, 554, height);
        panel.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, panel.ClientRectangle, line, ButtonBorderStyle.Solid);
        Controls.Add(panel);
        section = panel;
        var heading = new Label { Text = title, Font = new Font(Font.FontFamily, 10, FontStyle.Bold) };
        Place(heading, 19, 8, 510, 23);
    }

    void Rule(int y) => Place(new Panel { BackColor = Color.FromArgb(221, 211, 178) }, 18, y, 517, 1);

    void Place(Control control, int x, int y, int width, int height)
    {
        control.SetBounds(x, y, width, height);
        if (control is Button button) {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = line;
            button.BackColor = paper;
            button.ForeColor = ink;
        }
        ((Control)section ?? this).Controls.Add(control);
    }

    void AddAxis(string name, CheckBox enabled, TrackBar slider, Label value, int y)
    {
        enabled.Text = name;
        enabled.AccessibleName = name + " tracking";
        Place(enabled, 19, y - 3, 137, 28);
        slider.Minimum = 0;
        slider.Maximum = 100;
        slider.TickFrequency = 20;
        slider.LargeChange = 5;
        slider.AccessibleName = name + " sensitivity";
        slider.AutoSize = false;
        Place(slider, 164, y - 3, 282, 35);
        slider.BackColor = paper;
        slider.TickStyle = TickStyle.None;
        value.Font = mono;
        value.TextAlign = ContentAlignment.TopRight;
        Place(value, 450, y, 74, 28);
        slider.ValueChanged += (_, _) => {
            double gain = slider.Value / 20.0;
            Edit(slider == horizontal ? settings with { HorizontalSensitivity = gain } : settings with { VerticalSensitivity = gain });
        };
    }

    void Edit(CameraSettings next)
    {
        if (syncing) return;
        settings = next;
        tracking.ResetBaseline();
        DisplayValues();
        try { settings.Save(); saveStatus.Text = "Settings saved"; }
        catch (Exception e) { saveStatus.Text = "Session only · save failed"; ShowError(e); }
    }

    void DisplaySettings()
    {
        syncing = true;
        horizontal.Value = (int)Math.Round(settings.HorizontalSensitivity * 20);
        vertical.Value = (int)Math.Round(settings.VerticalSensitivity * 20);
        binding.SelectedItem = settings.TrackingKey;
        enableX.Checked = settings.HorizontalEnabled;
        enableY.Checked = settings.VerticalEnabled;
        invertX.Checked = settings.InvertHorizontal;
        invertY.Checked = settings.InvertVertical;
        DisplayValues();
        syncing = false;
    }

    void DisplayValues()
    {
        hint.Text = $"{KeyName(settings.TrackingKey)} toggles tracking in game. Esc or switching windows pauses it.";
        horizontal.Enabled = invertX.Enabled = settings.HorizontalEnabled;
        vertical.Enabled = invertY.Enabled = settings.VerticalEnabled;
        horizontalValue.Text = $"{settings.HorizontalSensitivity:0.00}×";
        verticalValue.Text = $"{settings.VerticalSensitivity:0.00}×";
    }

    void RefreshStatus()
    {
        state.Text = tracking.Status;
        devices.Text = $"Tracker  ·  {tracking.Device}        Game  ·  {(tracking.GameOpen ? "Connected" : "Closed")}";
        toggle.Text = tracking.Enabled ? "Disable tracking" : "Enable tracking";
        bool starting = launchRequested != 0 && Environment.TickCount64 - launchRequested < 15000;
        launch.Enabled = !tracking.GameOpen && !starting;
        launch.Text = tracking.GameOpen ? "Dirt Town is running" : starting ? "Starting Dirt Town…" : "Launch Dirt Town";
    }

    void ShowError(Exception e) => MessageBox.Show(this, e.GetBaseException().Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); mono.Dispose(); }
        base.Dispose(disposing);
    }
}


