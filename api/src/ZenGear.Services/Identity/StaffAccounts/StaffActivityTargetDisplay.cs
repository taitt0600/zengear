using System.Text.Json.Serialization;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>How the target of an event is shown to its reader (DEC-158 (5)).</summary>
public enum StaffActivityTargetDisplay
{
    /// <summary>The account being viewed (on /me, the caller): "Tài khoản này".</summary>
    [JsonStringEnumMemberName("self")]
    Self,

    /// <summary>Shown by name, with its id.</summary>
    [JsonStringEnumMemberName("named")]
    Named,

    /// <summary>The reader may not see its name: its type only, no id, no name.</summary>
    [JsonStringEnumMemberName("hidden")]
    Hidden,

    /// <summary>No longer exists: no id; a deleted role keeps the name recorded with <c>role.deleted</c>.</summary>
    [JsonStringEnumMemberName("deleted")]
    Deleted,
}
