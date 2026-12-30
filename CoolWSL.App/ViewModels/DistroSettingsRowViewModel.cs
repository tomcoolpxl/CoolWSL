using System.ComponentModel;
using System.Runtime.CompilerServices;
using CoolWSL.Core.Models.Configuration;

namespace CoolWSL.App.ViewModels;

public sealed class DistroSettingsRowViewModel : INotifyPropertyChanged
{
    private readonly WslConfigKey schema;
    private readonly Action<WslConfigKey, string?> updateAction;
    
    private string? currentValue;
    private bool isModified;
    private bool isGated;
    private bool isEditingAllowed;
    private string? capabilityWarning;

    public DistroSettingsRowViewModel(WslConfigKey schema, Action<WslConfigKey, string?> updateAction)
    {
        this.schema = schema;
        this.updateAction = updateAction;
        KeyId = $"{schema.Section}.{schema.Key}";
        Label = schema.Key; 
        Description = schema.Description;
        IsBoolean = schema.ValueType == WslConfigValueType.Boolean;
        IsString = schema.ValueType != WslConfigValueType.Boolean;
    }

    public string KeyId { get; }
    public string Label { get; }
    public string Description { get; }
    public bool IsBoolean { get; }
    public bool IsString { get; }

    /// <summary>
    /// The key's value in the file, or null when the key is not set. Setting the value the row already shows
    /// (as a control does when it writes a refreshed value back) changes nothing; an empty string removes the key.
    /// </summary>
    public string? Value
    {
        get => currentValue;
        set
        {
            var isUnchanged = string.IsNullOrEmpty(value)
                ? string.IsNullOrEmpty(currentValue)
                : string.Equals(value, currentValue, StringComparison.Ordinal);
            if (isUnchanged)
            {
                return;
            }

            currentValue = string.IsNullOrEmpty(value) ? null : value;
            RaiseValueChanged();
            updateAction(schema, currentValue);
        }
    }

    /// <summary>The value shown by a toggle: the file's value, or WSL's default when the key is not set.</summary>
    public bool BooleanValue
    {
        get => currentValue is null
            ? schema.Default is true
            : string.Equals(currentValue, "true", StringComparison.OrdinalIgnoreCase);
        set
        {
            if (value != BooleanValue)
            {
                Value = value ? "true" : "false";
            }
        }
    }

    /// <summary>True when the key is not set in the file, so WSL's default applies.</summary>
    public bool IsDefault => currentValue is null;

    /// <summary>WSL's default for a text key, shown while the key is not set.</summary>
    public string PlaceholderText => schema.Default?.ToString() ?? string.Empty;

    public bool IsModified
    {
        get => isModified;
        set { if (isModified != value) { isModified = value; OnPropertyChanged(); } }
    }

    public bool IsGated
    {
        get => isGated;
        private set 
        { 
            if (isGated != value) 
            { 
                isGated = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(IsEditable));
            }
        }
    }

    public bool IsEditable => !IsGated && isEditingAllowed;

    /// <summary>Set by the editor: rows can be edited only while a readable file is loaded and nothing is running.</summary>
    public void SetEditingAllowed(bool allowed)
    {
        if (isEditingAllowed != allowed)
        {
            isEditingAllowed = allowed;
            OnPropertyChanged(nameof(IsEditable));
        }
    }

    public string? CapabilityWarning
    {
        get => capabilityWarning;
        private set { if (capabilityWarning != value) { capabilityWarning = value; OnPropertyChanged(); } }
    }

    public void Refresh(IniDocument document, WslDistroCapabilityContext capabilities)
    {
        ProbeResult = null;
        var entry = document.Entry(schema.Section, schema.Key);
        currentValue = entry?.EffectiveValue;
        IsModified = false;

        RaiseValueChanged();

        IsGated = false;
        CapabilityWarning = null;
        if (schema.Capability.HasFlag(WslConfigCapabilityRequirement.Windows11Plus) && capabilities.WindowsBuild < 22000)
        {
            IsGated = true;
            CapabilityWarning = "Requires Windows 11.";
        }
        else if (schema.Capability.HasFlag(WslConfigCapabilityRequirement.Wsl2Required) && capabilities.DistroWslVersion == 1)
        {
            IsGated = true;
            CapabilityWarning = "Requires WSL 2.";
        }
        else if (schema.Capability.HasFlag(WslConfigCapabilityRequirement.Systemd067_6Plus) && capabilities.WslVersion == "0.0.0.0") // simplification
        {
            // simplified gating check
        }
    }

    private WslConfigProbeResult? probeResult;

    public WslConfigProbeResult? ProbeResult
    {
        get => probeResult;
        private set 
        { 
            if (probeResult != value) 
            { 
                probeResult = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(HasProbeResult));
                OnPropertyChanged(nameof(ProbeStatusText));
                OnPropertyChanged(nameof(HasProbeEvidence));
                OnPropertyChanged(nameof(ProbeEvidenceText));
            } 
        }
    }

    public bool HasProbeResult => probeResult != null;

    public string ProbeStatusText => ProbeResult?.Status switch
    {
        WslConfigProbeStatus.Effective => "Verified in the current distro session.",
        WslConfigProbeStatus.NotEffective => "Not active in the current distro session yet. Restart the distro if you just changed this setting.",
        WslConfigProbeStatus.Skipped => "Verification was skipped for this setting.",
        WslConfigProbeStatus.Unknown => "Verification could not confirm this setting.",
        _ => string.Empty,
    };

    public bool HasProbeEvidence =>
        ProbeResult is { Evidence.Length: > 0 } &&
        !string.Equals(ProbeResult.Evidence, "(no output)", StringComparison.Ordinal);

    public string ProbeEvidenceText => ProbeResult?.Evidence ?? string.Empty;

    public void ApplyProbeResult(WslConfigProbeResult? result)
    {
        ProbeResult = result;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void RaiseValueChanged()
    {
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(IsDefault));
        if (IsBoolean) OnPropertyChanged(nameof(BooleanValue));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
