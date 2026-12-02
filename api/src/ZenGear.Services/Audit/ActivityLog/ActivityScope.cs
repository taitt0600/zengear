using System.Text.Json.Serialization;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>Which events of an account a search returns (DEC-134 (2)).</summary>
public enum ActivityScope
{
    /// <summary>Done by the account or on it.</summary>
    [JsonStringEnumMemberName("all")]
    All,

    /// <summary>Done by the account.</summary>
    [JsonStringEnumMemberName("by")]
    By,

    /// <summary>Done on the account (its target).</summary>
    [JsonStringEnumMemberName("on")]
    On,
}
