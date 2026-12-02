using FluentValidation;
using ZenGear.Services.Common.Validators;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// Input of <see cref="ActivitySearchRequest"/> (400, R-SEC-17, DEC-134 (2)). Each check has its own code (DEC-117 (2))
/// and carries the rule as its state; the value sent is never written back. An unknown action, area or scope is refused
/// by the JSON binding.
/// </summary>
public sealed class ActivitySearchRequestValidator : AbstractValidator<ActivitySearchRequest>
{
    public const string RuleId = "R-SEC-17";

    public const string FromRequired = "FROM_REQUIRED";

    public const string ToRequired = "TO_REQUIRED";

    public const string RangeInvalid = "RANGE_INVALID";

    public const string RangeTooLong = "RANGE_TOO_LONG";

    public const string CursorInvalid = "CURSOR_INVALID";

    public ActivitySearchRequestValidator()
    {
        RuleFor(r => r.From).NotNull().WithErrorCode(FromRequired).WithState(_ => RuleId);
        RuleFor(r => r.To).NotNull().WithErrorCode(ToRequired).WithState(_ => RuleId);
        RuleFor(r => r.To)
            .Must((r, to) => to > r.From).WithErrorCode(RangeInvalid).WithState(_ => RuleId)
            .When(r => r.From is not null && r.To is not null);
        RuleFor(r => r.To)
            .Must((r, to) => to - r.From <= ActivitySearchRequest.MaxRange).WithErrorCode(RangeTooLong).WithState(_ => RuleId)
            .When(r => r.From is not null && r.To > r.From);
        RuleFor(r => r.Cursor)
            .Must(c => ActivityCursor.TryParse(c, out _)).WithErrorCode(CursorInvalid).WithState(_ => RuleId)
            .When(r => r.Cursor is not null);
        RuleFor(r => r.PageSize)
            .InclusiveBetween(1, ActivitySearchRequest.MaxPageSize)
            .WithErrorCode(PageRequestValidator.PageSizeOutOfRange).WithState(_ => RuleId);
    }
}
