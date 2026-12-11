using LibraryManagementSystem.Helpers;
using Xunit;

namespace LibraryManagementSystem.Tests.Unit;

public class DateTimeExtensionsTests
{
    [Fact]
    public void EnsureUtc_PreservesUtc_ConvertsLocal_AndMarksUnspecifiedAsUtc()
    {
        var utc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(utc, utc.EnsureUtc());
        Assert.Equal(DateTimeKind.Utc, utc.EnsureUtc().Kind);

        var local = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Local);
        var converted = local.EnsureUtc();
        Assert.Equal(DateTimeKind.Utc, converted.Kind);
        Assert.Equal(local.ToUniversalTime(), converted);

        var unspecified = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Unspecified);
        var specifiedUtc = unspecified.EnsureUtc();
        Assert.Equal(DateTimeKind.Utc, specifiedUtc.Kind);
        Assert.Equal(unspecified.Ticks, specifiedUtc.Ticks);
    }

    [Fact]
    public void NormalizeLocalInputToUtc_PreservesUtc_AndConvertsUnspecifiedOrLocalAsLocalToUtc()
    {
        var utc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(utc, utc.NormalizeLocalInputToUtc());
        Assert.Equal(DateTimeKind.Utc, utc.NormalizeLocalInputToUtc().Kind);

        var unspecified = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Unspecified);
        var expected = DateTime.SpecifyKind(unspecified, DateTimeKind.Local).ToUniversalTime();
        var actual = unspecified.NormalizeLocalInputToUtc();
        Assert.Equal(DateTimeKind.Utc, actual.Kind);
        Assert.Equal(expected, actual);

        var local = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Local);
        Assert.Equal(local.ToUniversalTime(), local.NormalizeLocalInputToUtc());
    }

    [Fact]
    public void ToLocalDisplay_PreservesLocal_AndConvertsUtcOrUnspecifiedToLocal()
    {
        var local = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Local);
        Assert.Equal(local, local.ToLocalDisplay());
        Assert.Equal(DateTimeKind.Local, local.ToLocalDisplay().Kind);

        var utc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var expected = utc.ToLocalTime();
        var actual = utc.ToLocalDisplay();
        Assert.Equal(DateTimeKind.Local, actual.Kind);
        Assert.Equal(expected, actual);

        var unspecified = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Unspecified);
        Assert.Equal(DateTime.SpecifyKind(unspecified, DateTimeKind.Utc).ToLocalTime(), unspecified.ToLocalDisplay());
    }

    [Fact]
    public void ToLocalDateString_HandlesNonNullAndNullableFallbacks()
    {
        var utc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(utc.ToLocalDisplay().ToShortDateString(), utc.ToLocalDateString());

        DateTime? nullDate = null;
        Assert.Equal("-", nullDate.ToLocalDateString());
        Assert.Equal("N/A", nullDate.ToLocalDateString("N/A"));

        DateTime? someDate = utc;
        Assert.Equal(utc.ToLocalDisplay().ToShortDateString(), someDate.ToLocalDateString());
    }

    [Fact]
    public void ToLocalDateTimeString_FormatsWithGeneralShortTime()
    {
        var utc = new DateTime(2026, 6, 1, 12, 30, 0, DateTimeKind.Utc);
        Assert.Equal(utc.ToLocalDisplay().ToString("g"), utc.ToLocalDateTimeString());
    }
}
