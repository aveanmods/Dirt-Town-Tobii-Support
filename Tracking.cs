using System.Diagnostics;
using System.Runtime.InteropServices;
using Api = Tobii.GameIntegration.Net.TobiiGameIntegrationApi;

internal sealed class Tracking
{
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public uint type; public MouseData mouse; }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseData { public int dx, dy; public uint data, flags, time; public UIntPtr extra; }
    [DllImport("user32", EntryPoint="SendInput", SetLastError=true)]
    static extern uint SendMouse(uint count, ref Input input, int size);

    public bool Enabled { get; private set; }
    public bool GameOpen => window != IntPtr.Zero;
    public string Status { get; private set; } = "Checking tracker…";
    public string Device { get; private set; } = "Connecting…";
    IntPtr window;
    bool baseline, keyDown, wasFocused;
    long lastScan = -1000, lastFresh = -1000, gazeStamp = -1, headStamp = -1;
    double previousX, previousY, fractionX, fractionY;
    readonly Stopwatch clock = Stopwatch.StartNew();

    public void Toggle() { Enabled = !Enabled; baseline = false; }
    public void ResetBaseline() => baseline = false;

    static IntPtr FindWindow()
    {
        foreach (var process in Process.GetProcessesByName("dirttown"))
            using (process) {
                try { if (process.MainWindowHandle != IntPtr.Zero) return process.MainWindowHandle; }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        return IntPtr.Zero;
    }

    public void Update(CameraSettings settings)
    {
        long now = clock.ElapsedMilliseconds;
        Api.Update();
        bool connected = Api.IsTrackerConnected();
        if (now - lastScan >= 750) {
            lastScan = now;
            Device = connected ? Api.GetTrackerInfo().ModelName : "Disconnected";
            var current = FindWindow();
            if (window != current) {
                if (GameOpen) Enabled = false;
                baseline = false;
                window = current;
                if (GameOpen) Api.TrackWindow(window);
            }
        }
        bool focused = GameOpen && GetForegroundWindow() == window;
        bool down = GetAsyncKeyState((int)settings.TrackingKey) < 0;
        if ((wasFocused && !focused) || (focused && GetAsyncKeyState(0x1b) < 0)) Enabled = false;
        else if (focused && down && !keyDown) Toggle();
        wasFocused = focused;
        keyDown = down;
        bool freshGaze = Api.TryGetLatestGazePoint(out var gaze) && gaze.TimeStampMicroSeconds != gazeStamp;
        bool freshHead = Api.TryGetLatestHeadPose(out var head) && head.TimeStampMicroSeconds != headStamp;
        if (freshGaze) gazeStamp = gaze.TimeStampMicroSeconds;
        if (freshHead) headStamp = head.TimeStampMicroSeconds;
        bool stale = now - lastFresh > 200;
        if (stale) baseline = false;
        if (freshGaze || freshHead) lastFresh = now;
        bool held = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
        Status = !Enabled ? "Tracking off" : !GameOpen ? "Waiting for Dirt Town" :
            !focused ? "Ready · switch to Dirt Town" : !connected ? "Waiting for tracker" :
            held ? "Paused · mouse button held" : now - lastFresh > 200 ? "Waiting for tracking data" : "Tracking on";
        if (!Enabled || !focused || !connected || held) { baseline = false; return; }
        if (!freshGaze && !freshHead) return;
        var rotation = Api.GetExtendedViewTransformation().Rotation;
        double x = settings.Horizontal(rotation.YawDegrees), y = settings.Vertical(rotation.PitchDegrees);
        if (!double.IsFinite(x) || !double.IsFinite(y)) { baseline = false; return; }
        if (baseline) {
            fractionX += x - previousX;
            fractionY += y - previousY;
            int dx = (int)fractionX, dy = (int)fractionY;
            fractionX -= dx;
            fractionY -= dy;
            if ((dx != 0 || dy != 0) && GetForegroundWindow() == window) {
                var input = new Input { mouse = new MouseData { dx=dx, dy=dy, flags=1 } };
                if (SendMouse(1, ref input, Marshal.SizeOf<Input>()) != 1)
                    throw new IOException("Windows rejected camera input. Run the game and companion at the same permission level.");
            }
        } else { fractionX = fractionY = 0; }
        previousX = x; previousY = y; baseline = true;
    }
}

