namespace DroidManager.Core;

/// <summary>
/// Parses the human-readable output of <c>adb devices -l</c>.
/// This parser deliberately preserves device states such as offline and unauthorized.
/// </summary>
public static class AdbDevicesParser
{
    public static IReadOnlyList<AndroidDevice> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var devices = new List<AndroidDevice>();
        using var reader = new StringReader(output);
        string? line;

        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 ||
                trimmed.StartsWith("List of devices attached", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("* daemon", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var index = 2; index < parts.Length; index++)
            {
                var separator = parts[index].IndexOf(':');
                if (separator <= 0 || separator == parts[index].Length - 1)
                {
                    continue;
                }

                var key = parts[index][..separator];
                var value = parts[index][(separator + 1)..];
                values[key] = value;
            }

            devices.Add(new AndroidDevice(
                Serial: parts[0],
                State: parts[1],
                Product: Get(values, "product"),
                Model: Get(values, "model"),
                DeviceName: Get(values, "device"),
                TransportId: Get(values, "transport_id")));
        }

        return devices;
    }

    private static string? Get(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var value) ? value : null;
}
