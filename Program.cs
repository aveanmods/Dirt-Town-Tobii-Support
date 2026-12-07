using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Tobii.GameIntegration.Net;
using Api = Tobii.GameIntegration.Net.TobiiGameIntegrationApi;

internal static class Program
{
    static readonly string Hub = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TobiiGameHub", "current");

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);
    [DllImport("kernel32")] static extern bool AttachConsole(uint processId);
    [DllImport("user32")] static extern IntPtr GetDesktopWindow();

    [STAThread]
    static int Main(string[] args)
    {
        bool diagnose = args.Contains("--diagnose");
        if (diagnose) AttachConsole(uint.MaxValue);
        ApplicationConfiguration.Initialize();
        try {
            AssemblyLoadContext.Default.Resolving += (ctx, name) => name.Name == "Tobii.GameIntegration.Net"
                ? ctx.LoadFromAssemblyPath(Path.Combine(Hub, name.Name + ".dll")) : null;
            if (!File.Exists(Path.Combine(Hub, "Tobii.GameIntegration.Net.dll")) || !SetDllDirectory(Hub))
                throw new FileNotFoundException("Install Tobii Game Hub for this Windows account before starting the mod.");
            using var singleInstance = new Mutex(true, @"Local\DirtTownTobii" + (diagnose ? "Probe" : "Camera"), out bool first);
            if (!first) throw new InvalidOperationException("Dirt Town Tobii Support is already running.");
            return Run(diagnose);
        } catch (Exception e) {
            if (diagnose) Console.Error.WriteLine(e.GetBaseException().Message);
            else MessageBox.Show(e.GetBaseException().Message, "Dirt Town Tobii Support", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static int Run(bool diagnose)
    {
        Api.SetApplicationName("Dirt Town Tobii Support");
        try {
            Api.TrackWindow(GetDesktopWindow());
            var settings = Api.GetDefaultExtendedViewSettings();
            settings.GazeHeadMix.Enabled.Value = true;
            // The SDK defaults all three gaze limits to zero, even when gaze is enabled.
            settings.GazeHeadMix.GazeYawLimitDegrees.Value = 30f;
            settings.GazeHeadMix.GazePitchUpLimitDegrees.Value = 20f;
            settings.GazeHeadMix.GazePitchDownLimitDegrees.Value = -20f;
            settings.HeadTracking.Enabled.Value = true;
            if (!Api.UpdateExtendedViewSettings(settings)) throw new IOException("Tobii rejected Extended View settings.");
            if (diagnose) return Diagnose();
            using var form = new ControlWindow();
            Application.Run(form);
            return 0;
        } finally { Api.Shutdown(); }
    }

    static int Diagnose()
    {
        var clock = Stopwatch.StartNew();
        long gazeStamp = -1, headStamp = -1;
        int gazeSamples = 0, headSamples = 0, changes = 0;
        Rotation last = default;
        while (clock.Elapsed.TotalSeconds < 12) {
            Api.Update();
            if (Api.TryGetLatestGazePoint(out var gaze) && gaze.TimeStampMicroSeconds != gazeStamp) {
                gazeStamp = gaze.TimeStampMicroSeconds;
                gazeSamples++;
            }
            if (Api.TryGetLatestHeadPose(out var head) && head.TimeStampMicroSeconds != headStamp) {
                headStamp = head.TimeStampMicroSeconds;
                headSamples++;
            }
            var view = Api.GetExtendedViewTransformation().Rotation;
            if (view.YawDegrees != last.YawDegrees || view.PitchDegrees != last.PitchDegrees) changes++;
            last = view;
            Thread.Sleep(10);
        }
        Console.WriteLine($"Distinct samples: gaze {gazeSamples}, head {headSamples}, changing camera poses {changes}.");
        return gazeSamples == 0 || changes == 0 ? 2 : 0;
    }
}

