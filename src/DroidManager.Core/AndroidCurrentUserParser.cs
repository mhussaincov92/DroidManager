namespace DroidManager.Core;

/// <summary>
/// Parses the output of Android's "am get-current-user" command.
/// Refuses extra text rather than guessing which number is the active user.
/// </summary>
public static class AndroidCurrentUserParser
{
    public static bool TryParse(string? output, out int userId)
    {
        userId = -1;
        if (string.IsNullOrWhiteSpace(output))
        {
            return false;
        }

        var lines = output
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return lines.Length == 1
            && int.TryParse(
                lines[0],
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out userId)
            && userId >= 0;
    }
}
