using Shouldly;
using ZenGear.Services.Identity.StaffAccounts;

namespace ZenGear.Services.Tests.Identity.StaffAccounts;

/// <summary>The input of PUT /staff/{id}/roles (STF-11): the role list rules of the creation.</summary>
public class StaffRolesUpdateRequestValidatorTests
{
    private static readonly StaffRolesUpdateRequestValidator Validator = new();

    [Test]
    public void R_USR_20_a_list_of_roles_is_valid()
    {
        Validator.Validate(new StaffRolesUpdateRequest([Guid.NewGuid(), Guid.NewGuid()])).IsValid.ShouldBeTrue();
    }

    [Test]
    public void R_SEC_01_an_empty_list_is_left_to_the_service()
    {
        Validator.Validate(new StaffRolesUpdateRequest([])).IsValid.ShouldBeTrue();
    }

    [Test]
    public void R_USR_20_a_missing_list_is_required()
    {
        ShouldFailOn(new StaffRolesUpdateRequest(null), "RoleIds", StaffCreateRequestValidator.RoleIdsRequired);
    }

    [Test]
    public void R_USR_20_at_most_20_roles_and_no_empty_id()
    {
        ShouldFailOn(new StaffRolesUpdateRequest([.. Enumerable.Range(0, 21).Select(_ => Guid.NewGuid())]), "RoleIds",
            StaffCreateRequestValidator.RoleIdsTooMany);
        ShouldFailOn(new StaffRolesUpdateRequest([Guid.Empty]), "RoleIds[0]", StaffCreateRequestValidator.RoleIdEmpty);
    }

    private static void ShouldFailOn(StaffRolesUpdateRequest request, string property, string code)
    {
        var failure = Validator.Validate(request).Errors.ShouldHaveSingleItem();
        failure.PropertyName.ShouldBe(property);
        failure.ErrorCode.ShouldBe(code);
    }
}
