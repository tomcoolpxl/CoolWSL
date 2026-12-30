using CoolWSL.Core.Models;

namespace CoolWSL.Core.Models.Configuration;

/// <param name="Existed">True when /etc/wsl.conf was read; false when it is missing or could not be read.</param>
/// <param name="ReadError">Set when the file's state could not be established (permission, timeout, distro not starting).
/// The document is then empty and must not be saved over the real file; <see cref="Existed"/> is false but does not mean missing.</param>
public sealed record WslDistroConfigDocument(
    string DistroName,
    IniDocument Document,
    string OriginalContent,
    bool Existed,
    DateTimeOffset LoadedAt,
    WslConfigValidationResult Validation,
    WslCommandError? ReadError = null)
{
    public bool ReadFailed => ReadError is not null;
}
