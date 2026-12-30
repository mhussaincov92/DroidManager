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
        ? "Unknown Android device"
        : Model.Replace('_', ' ');

    public string ProductDisplay => string.IsNullOrWhiteSpace(Product) ? "Not reported" : Product;
    public string ConnectionStateDisplay => IsAuthorised ? "Authorised" : (string.IsNullOrWhiteSpace(State) ? "Not reported" : State);
    public string AccessibleSummary => $"{DisplayModel}. {ConnectionStateDisplay}.";
    public string AccessibleHelpText => $"Device model: {DisplayModel}. Connection state: {ConnectionStateDisplay}. Serial: {Serial}. Product: {ProductDisplay}. Transport ID: {TransportId ?? "Not reported"}.";
    public override string ToString() => AccessibleSummary;
}
