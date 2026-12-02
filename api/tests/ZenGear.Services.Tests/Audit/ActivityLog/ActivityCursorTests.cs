using Shouldly;
using ZenGear.Services.Audit.ActivityLog;

namespace ZenGear.Services.Tests.Audit.ActivityLog;

/// <summary>R-SEC-17, DEC-134 (2): the cursor carries the sort key of the last event of a page.</summary>
public class ActivityCursorTests
{
    [Test]
    public void R_SEC_17_a_cursor_reads_back_as_written()
    {
        var cursor = new ActivityCursor(new DateTimeOffset(2026, 9, 29, 9, 30, 0, 123, TimeSpan.Zero).AddTicks(4567),
            Guid.CreateVersion7());

        ActivityCursor.TryParse(cursor.Encode(), out var read).ShouldBeTrue();

        read.ShouldBe(cursor);
    }

    [Test]
    public void R_SEC_17_a_cursor_is_url_safe() =>
        new ActivityCursor(DateTimeOffset.MaxValue, Guid.AllBitsSet).Encode().ShouldNotContain('+');

    [TestCase(null)]
    [TestCase("")]
    [TestCase("%%%")]
    public void R_SEC_17_a_string_the_api_did_not_write_is_not_a_cursor(string? value) =>
        ActivityCursor.TryParse(value, out _).ShouldBeFalse();

    [Test]
    public void R_SEC_17_ticks_outside_the_dates_are_not_a_cursor()
    {
        var bytes = new byte[24];
        Array.Fill(bytes, (byte)0xFF); // ticks -1

        ActivityCursor.TryParse(Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'), out _)
            .ShouldBeFalse();
    }
}
