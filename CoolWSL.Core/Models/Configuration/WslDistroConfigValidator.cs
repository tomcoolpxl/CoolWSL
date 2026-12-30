using CoolWSL.Core.Models;
using System.Text.RegularExpressions;

namespace CoolWSL.Core.Models.Configuration;

public static class WslDistroConfigValidator
{
    private static readonly Regex OctalRegex = new("^[0-7]{1,4}$", RegexOptions.Compiled);
    // A hostname that WSL uses as it stands: up to 64 characters, at most one dot, and no hyphen at an end or next to a dot or hyphen.
    private static readonly Regex HostnameRegex = new(@"^(?=.{1,64}$)[a-zA-Z0-9]+(-[a-zA-Z0-9]+)*(\.[a-zA-Z0-9]+(-[a-zA-Z0-9]+)*)?$", RegexOptions.Compiled);
    private static readonly Regex UsernameRegex = new("^[a-z_][a-z0-9_-]*[$]?$", RegexOptions.Compiled);
    // Linux cannot have a user name with these characters, whatever its naming style.
    private static readonly Regex ImpossibleUsernameRegex = new(@"^$|[\s:/]", RegexOptions.Compiled);

    public static WslConfigValidationResult Validate(IniDocument document, WslDistroCapabilityContext capabilities)
    {
        var issues = new List<WslConfigValidationIssue>();
        var seenSections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenKeysBySection = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in document.Nodes)
        {
            if (node is IniMalformedLine malformed)
            {
                issues.Add(CreateMalformedIssue(malformed));
                continue;
            }

            if (node is IniSection section)
            {
                if (!seenSections.Add(section.Name))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"Duplicate section [{section.Name}]: WSL adds its keys to the first [{section.Name}], and keys already set there are ignored by WSL.", section.LineNumber));
                }

                if (!seenKeysBySection.TryGetValue(section.Name, out var seenKeys))
                {
                    seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    seenKeysBySection[section.Name] = seenKeys;
                }

                foreach (var child in section.Body)
                {
                    if (child is IniMalformedLine cm)
                    {
                        issues.Add(CreateMalformedIssue(cm));
                    }
                    else if (child is IniEntry entry)
                    {
                        if (!seenKeys.Add(entry.Key))
                        {
                            issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"Duplicate key '{entry.Key}': WSL keeps the first value, and this later duplicate is ignored by WSL.", entry.LineNumber));
                        }

                        ValidateEntry(section.Name, entry, capabilities, issues);
                    }
                }
            }
        }

        return new WslConfigValidationResult(issues);
    }

    private static WslConfigValidationIssue CreateMalformedIssue(IniMalformedLine malformed)
        => malformed.Raw.TrimStart().StartsWith(';')
            ? new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, "WSL does not treat ';' as a comment and will reject this line. Use '#' for comments.", malformed.LineNumber)
            : new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Malformed line: {malformed.Reason}", malformed.LineNumber);

    /// <summary>
    /// Checks one entry's value against its schema key, without capability or duplicate checks.
    /// </summary>
    public static IReadOnlyList<WslConfigValidationIssue> ValidateValue(WslConfigKey schemaKey, IniEntry entry)
    {
        var issues = new List<WslConfigValidationIssue>();
        if (!HasControlCharacterIssue(entry, issues))
        {
            ValidateValue(schemaKey, entry, issues);
        }

        return issues;
    }

    private static bool HasControlCharacterIssue(IniEntry entry, List<WslConfigValidationIssue> issues)
    {
        if (entry.IsEdited && entry.EffectiveValue.Any(char.IsControl))
        {
            issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, "Value cannot contain line breaks or other control characters.", entry.LineNumber));
            return true;
        }

        return false;
    }

    private static void ValidateEntry(string sectionName, IniEntry entry, WslDistroCapabilityContext capabilities, List<WslConfigValidationIssue> issues)
    {
        if (HasControlCharacterIssue(entry, issues))
        {
            return;
        }

        var schemaKey = WslDistroConfigSchema.Current.FirstOrDefault(k => 
            string.Equals(k.Section, sectionName, StringComparison.OrdinalIgnoreCase) && 
            string.Equals(k.Key, entry.Key, StringComparison.OrdinalIgnoreCase));

        if (schemaKey == null)
        {
            if (WslDistroConfigSchema.Current.Any(k => string.Equals(k.Section, sectionName, StringComparison.OrdinalIgnoreCase)))
            {
                issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"Unknown key '{entry.Key}' in known section [{sectionName}].", entry.LineNumber));
            }
            else
            {
                issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"Unknown section [{sectionName}] with key '{entry.Key}'.", entry.LineNumber));
            }
            return;
        }

        entry.IsKnown = true;

        if (schemaKey.Capability.HasFlag(WslConfigCapabilityRequirement.Wsl2Required) && capabilities.DistroWslVersion == 1)
        {
            issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Information, $"Setting requires WSL 2, but this distro is WSL 1. It will be ignored.", entry.LineNumber));
        }
        if (schemaKey.Capability.HasFlag(WslConfigCapabilityRequirement.Windows11Plus) && capabilities.WindowsBuild < 22000)
        {
            issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Information, $"Setting requires Windows 11. It will be ignored.", entry.LineNumber));
        }

        ValidateValue(schemaKey, entry, issues);
    }

    private static void ValidateValue(WslConfigKey schemaKey, IniEntry entry, List<WslConfigValidationIssue> issues)
    {
        var value = entry.EffectiveValue;
        switch (schemaKey.ValueType)
        {
            case WslConfigValueType.Boolean:
                if (IniParser.ParseBoolean(value) is null)
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Value must be 'true' or 'false'.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.Integer:
                if (!uint.TryParse(value, out _))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Value must be a non-negative integer.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.OctalMask:
                if (!OctalRegex.IsMatch(value))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Value must be 1 to 4 octal digits.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.LinuxPath:
                if (!value.StartsWith("/"))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Value must be an absolute Linux path starting with '/'.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.Hostname:
                if (!HostnameRegex.IsMatch(value))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"WSL changes this hostname: it keeps at most 64 letters, digits, single hyphens and one dot.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.LinuxUsername:
                if (ImpossibleUsernameRegex.IsMatch(value))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Value is not a valid Linux username.", entry.LineNumber));
                }
                else if (!UsernameRegex.IsMatch(value) || value.Length > 32)
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"Unusual Linux username. Check that this user exists in the distro.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.Enum:
                if (schemaKey.AllowedValues == null || !schemaKey.AllowedValues.Contains(value, StringComparer.OrdinalIgnoreCase))
                {
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"Value must be one of: {string.Join(", ", schemaKey.AllowedValues ?? Array.Empty<string>())}.", entry.LineNumber));
                }
                break;
            case WslConfigValueType.DrvFsOptions:
                ValidateDrvFsOptions(entry, issues);
                break;
            case WslConfigValueType.FreeText:
                break;
        }
    }

    private static void ValidateDrvFsOptions(IniEntry entry, List<WslConfigValidationIssue> issues)
    {
        var tokens = entry.EffectiveValue.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            var parts = token.Split('=', 2);
            var key = parts[0];
            var val = parts.Length > 1 ? parts[1] : null;

            switch (key)
            {
                case "metadata":
                    if (val != null) issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"DrvFs option 'metadata' is a flag and should not have a value.", entry.LineNumber));
                    break;
                case "uid":
                case "gid":
                    if (val == null || !uint.TryParse(val, out _)) issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"DrvFs option '{key}' requires an integer value.", entry.LineNumber));
                    break;
                case "umask":
                case "fmask":
                case "dmask":
                    if (val == null || !OctalRegex.IsMatch(val)) issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"DrvFs option '{key}' requires an octal mask value (1-4 digits).", entry.LineNumber));
                    break;
                case "case":
                    if (val == null || (val != "off" && val != "dir" && val != "force")) issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Error, $"DrvFs option 'case' must be 'off', 'dir', or 'force'.", entry.LineNumber));
                    break;
                default:
                    issues.Add(new WslConfigValidationIssue(WslConfigValidationSeverity.Warning, $"Unknown DrvFs option '{key}'.", entry.LineNumber));
                    break;
            }
        }
    }
}
