namespace DroidManager.Core;

/// <summary>
/// One permission entry reported by Android Package Manager.
/// Requested, install-time and runtime entries are kept distinct.
/// A null grant state means Android did not report a grant value.
/// </summary>
public sealed record InstalledPackagePermission(
    string PermissionName,
    string GrantCategory,
    bool IsRequested,
    bool? IsGranted,
    int? AndroidUserId,
    IReadOnlyList<string> Flags)
{
    public string RequestedDisplay => IsRequested ? "Yes" : "No";

    public string GrantStateDisplay => IsGranted switch
    {
        true => "Granted",
        false => "Not granted",
        null => "No grant entry reported"
    };

    public string AndroidUserDisplay => AndroidUserId is int userId
        ? $"User {userId}"
        : "Not reported";

    public string FlagsDisplay => Flags.Count == 0
        ? "No flags reported"
        : string.Join(", ", Flags);
}
