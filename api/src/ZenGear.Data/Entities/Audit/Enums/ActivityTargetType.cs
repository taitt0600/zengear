using System.Text.Json.Serialization;

namespace ZenGear.Data.Entities.Audit.Enums;

/// <summary><c>activity_events.target_type</c>: the kind of row an action targets, an open set each feature extends.</summary>
public enum ActivityTargetType
{
    [JsonStringEnumMemberName("user")]
    User,

    [JsonStringEnumMemberName("role")]
    Role,
}
