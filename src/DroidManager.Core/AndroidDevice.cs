namespace DroidManager.Core;

/// <summary>
/// A device row returned by <c>adb devices -l</c>.
/// States other than "device" are retained so the UI can explain
/// offline and unauthorised connections instead of hiding them.
/// </summary>
public sealed record AndroidDevice(
    string Serial,
    string State,
    string? Product,
    string? Model,
    string? DeviceName,
    string? TransportId)
{
    public bool IsAuthorised => string.Equals(State, "device", StringComparison.OrdinalIgnoreCase);

    public string DisplayModel => string.IsNullOrWhiteSpace(Model)
        ? "Not reported"
        : Model.Replace('_', ' ');
}
