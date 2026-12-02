using System.Text.Json.Serialization;

namespace ZenGear.Data.Entities.Audit.Enums;

/// <summary><c>activity_events.area</c>: the group of an action, the filter "Khu vực" of SCR-STF-03 (DEC-158 (4)).</summary>
public enum ActivityArea
{
    [JsonStringEnumMemberName("auth")]
    Auth,

    [JsonStringEnumMemberName("account")]
    Account,

    [JsonStringEnumMemberName("staff")]
    Staff,

    [JsonStringEnumMemberName("role")]
    Role,
}
