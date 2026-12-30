namespace CoolWSL.App.Models;

/// <summary>
/// The outcome of saving /etc/wsl.conf: <see cref="IsSuccess"/> is true only when the file of
/// <see cref="DistroName"/> holds the edited text, either written now or by the last save with no edits since.
/// </summary>
public sealed record DistroSettingsSaveResult(string? DistroName, bool IsSuccess);
