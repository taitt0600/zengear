using Shouldly;
using ZenGear.Services.Identity.StaffAccounts;

namespace ZenGear.Services.Tests.Identity.StaffAccounts;

/// <summary>The input of PATCH /staff/{id} (STF-11): the rules of the creation on name, joined date and work phone.</summary>
public class StaffUpdateRequestValidatorTests
{
    private static readonly StaffUpdateRequestValidator Validator = new();

    private static readonly StaffUpdateRequest Valid = new("Trần Thị Bình", new DateOnly(2026, 10, 15), "0901234567");

    [Test]
    public void R_USR_20_a_complete_request_is_valid_and_the_work_phone_may_be_cleared()
    {
        Validator.Validate(Valid).IsValid.ShouldBeTrue();
        Validator.Validate(Valid with { WorkPhone = null }).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void R_USR_20_a_name_is_required(string? name)
    {
        ShouldFailOn(Valid with { Name = name }, "Name", StaffCreateRequestValidator.NameRequired);
    }

    [Test]
    public void R_USR_20_a_name_of_more_than_100_characters_is_invalid()
    {
        ShouldFailOn(Valid with { Name = new string('a', 101) }, "Name", StaffCreateRequestValidator.NameTooLong);
    }

    [Test]
    public void R_USR_24_a_name_without_a_letter_is_refused()
    {
        // STF-16 regenerates the username from the current name (DEC-161): it must keep giving a valid one.
        ShouldFailOn(Valid with { Name = "12345" }, "Name", StaffCreateRequestValidator.NameNoLetter);
    }

    [Test]
    public void R_USR_24_a_name_giving_a_username_over_64_is_refused()
    {
        ShouldFailOn(Valid with { Name = "Nguyễn " + new string('a', 56) }, "Name", StaffCreateRequestValidator.NameUsernameTooLong);
    }

    [Test]
    public void R_USR_20_a_joined_date_is_required()
    {
        ShouldFailOn(Valid with { JoinedDate = default }, "JoinedDate", StaffCreateRequestValidator.JoinedDateRequired);
    }

    [TestCase(1999, 12, 31)]
    [TestCase(2100, 1, 1)]
    public void R_USR_24_a_joined_year_outside_2000_to_2099_is_refused(int year, int month, int day)
    {
        ShouldFailOn(Valid with { JoinedDate = new DateOnly(year, month, day) }, "JoinedDate",
            StaffCreateRequestValidator.JoinedDateOutOfRange);
    }

    [TestCase("090-123-4567")]
    [TestCase("1234567")]
    public void R_USR_20_a_work_phone_is_digits_only(string phone)
    {
        ShouldFailOn(Valid with { WorkPhone = phone }, "WorkPhone", StaffCreateRequestValidator.WorkPhoneInvalid);
    }

    private static void ShouldFailOn(StaffUpdateRequest request, string property, string code)
    {
        var failure = Validator.Validate(request).Errors.ShouldHaveSingleItem();
        failure.PropertyName.ShouldBe(property);
        failure.ErrorCode.ShouldBe(code);
    }
}
