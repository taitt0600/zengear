using Shouldly;
using ZenGear.Data.Entities.Audit.Enums;
using ZenGear.Services.Audit.ActivityLog;

namespace ZenGear.Services.Tests.Audit.ActivityLog;

/// <summary>R-SEC-17, DEC-158 (4): the area of an action is its group, so the filter by area matches the drawing.</summary>
public class ActivityCatalogTests
{
    [Test]
    public void R_SEC_17_every_action_has_the_area_of_its_group()
    {
        foreach (var action in Enum.GetValues<ActivityAction>())
        {
            var group = action.ToString() switch
            {
                var name when name.StartsWith("Auth", StringComparison.Ordinal) => ActivityArea.Auth,
                var name when name.StartsWith("Account", StringComparison.Ordinal) => ActivityArea.Account,
                var name when name.StartsWith("Staff", StringComparison.Ordinal) => ActivityArea.Staff,
                _ => ActivityArea.Role,
            };

            ActivityCatalog.AreaOf(action).ShouldBe(group, action.ToString());
        }
    }

    [Test]
    public void R_SEC_17_an_action_outside_the_catalog_has_no_area() =>
        Should.Throw<ArgumentOutOfRangeException>(() => ActivityCatalog.AreaOf((ActivityAction)999));
}
