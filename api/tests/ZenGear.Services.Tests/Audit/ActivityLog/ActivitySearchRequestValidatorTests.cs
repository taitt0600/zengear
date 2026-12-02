using FluentValidation.TestHelper;
using Shouldly;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Common.Validators;

namespace ZenGear.Services.Tests.Audit.ActivityLog;

/// <summary>R-SEC-17, DEC-134 (2): the range is required and at most 92 days; the page size and the cursor are checked.</summary>
public class ActivitySearchRequestValidatorTests
{
    private static readonly DateTimeOffset From = new(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly ActivitySearchRequestValidator _validator = new();

    [Test]
    public void R_SEC_17_a_range_of_92_days_passes() =>
        _validator.TestValidate(new ActivitySearchRequest(From, From.AddDays(92))).ShouldNotHaveAnyValidationErrors();

    [Test]
    public void R_SEC_17_from_is_required() =>
        Codes(new ActivitySearchRequest(null, From)).ShouldBe([ActivitySearchRequestValidator.FromRequired]);

    [Test]
    public void R_SEC_17_to_is_required() =>
        Codes(new ActivitySearchRequest(From, null)).ShouldBe([ActivitySearchRequestValidator.ToRequired]);

    [TestCase(0)]
    [TestCase(-1)]
    public void R_SEC_17_to_must_be_after_from(int days) =>
        Codes(new ActivitySearchRequest(From, From.AddDays(days))).ShouldBe([ActivitySearchRequestValidator.RangeInvalid]);

    [Test]
    public void R_SEC_17_a_range_longer_than_92_days_is_refused() =>
        Codes(new ActivitySearchRequest(From, From.AddDays(92).AddTicks(1)))
            .ShouldBe([ActivitySearchRequestValidator.RangeTooLong]);

    [TestCase(0)]
    [TestCase(ActivitySearchRequest.MaxPageSize + 1)]
    public void R_SEC_17_page_size_outside_1_to_100_is_refused(int pageSize) =>
        Codes(new ActivitySearchRequest(From, From.AddDays(1), PageSize: pageSize))
            .ShouldBe([PageRequestValidator.PageSizeOutOfRange]);

    [TestCase("not a cursor")]
    [TestCase("AAAA")]
    [TestCase("")]
    public void R_SEC_17_a_cursor_the_api_did_not_give_is_refused(string cursor) =>
        Codes(new ActivitySearchRequest(From, From.AddDays(1), Cursor: cursor))
            .ShouldBe([ActivitySearchRequestValidator.CursorInvalid]);

    [Test]
    public void R_SEC_17_every_error_carries_the_rule_and_not_the_value()
    {
        var errors = _validator.TestValidate(new ActivitySearchRequest(null, null, Cursor: "x", PageSize: 0)).Errors;

        errors.ShouldNotBeEmpty();
        errors.ShouldAllBe(e => (string)e.CustomState == ActivitySearchRequestValidator.RuleId);
    }

    private string[] Codes(ActivitySearchRequest request) =>
        [.. _validator.TestValidate(request).Errors.Select(e => e.ErrorCode)];
}
