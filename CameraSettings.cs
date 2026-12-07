using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record CameraSettings
{
    public double HorizontalSensitivity { get; init; } = 1;
    public double VerticalSensitivity { get; init; } = 1;
    public bool HorizontalEnabled { get; init; } = true;
    public bool VerticalEnabled { get; init; } = true;
    public bool InvertHorizontal { get; init; }
    public bool InvertVertical { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<Keys>))]
    public Keys TrackingKey { get; init; } = Keys.F10;

    public static readonly Keys[] Bindings = Enumerable.Range((int)Keys.F1, 24)
        .Where(value => value != (int)Keys.F8)
        .Concat(Enumerable.Range((int)Keys.A, 26))
        .Concat(Enumerable.Range((int)Keys.D0, 10))
        .Concat(Enumerable.Range((int)Keys.NumPad0, 10))
        .Select(value => (Keys)value)
        .Concat(new[] { Keys.Space, Keys.Insert, Keys.Delete, Keys.Home, Keys.End, Keys.PageUp,
            Keys.PageDown, Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Back, Keys.Tab })
        .ToArray();

    public double Horizontal(double yaw) => HorizontalEnabled ? yaw * 12 * HorizontalSensitivity * (InvertHorizontal ? -1 : 1) : 0;
    public double Vertical(double pitch) => VerticalEnabled ? -pitch * 12 * VerticalSensitivity * (InvertVertical ? -1 : 1) : 0;

    public void Save()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "settings.json");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
        } finally { File.Delete(temporary); }
    }

    public static CameraSettings Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "settings.json");
        if (!File.Exists(path)) return new();
        var options = new JsonSerializerOptions {
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        var settings = JsonSerializer.Deserialize<CameraSettings>(File.ReadAllText(path), options);
        if (settings is null || !Valid(settings.HorizontalSensitivity) || !Valid(settings.VerticalSensitivity))
            throw new InvalidDataException("Each sensitivity must be a number between 0 and 5.");
        // Older releases shared F8 with Dirt Town's debug dump.
        if (settings.TrackingKey == Keys.F8) settings = settings with { TrackingKey = Keys.F10 };
        if (!Bindings.Contains(settings.TrackingKey)) throw new InvalidDataException("Unsupported tracking key in settings.json.");
        return settings;
    }

    static bool Valid(double value) => double.IsFinite(value) && value >= 0 && value <= 5;
}



