using System;

namespace LibraryManagementSystem.Helpers
{
    public static class DateTimeExtensions
    {
        public static DateTime EnsureUtc(this DateTime dt) =>
            dt.Kind == DateTimeKind.Utc
                ? dt
                : dt.Kind == DateTimeKind.Local
                    ? dt.ToUniversalTime()
                    : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

        public static DateTime NormalizeLocalInputToUtc(this DateTime dt) =>
            dt.Kind == DateTimeKind.Utc
                ? dt
                : DateTime.SpecifyKind(dt, DateTimeKind.Local).ToUniversalTime();

        public static DateTime ToLocalDisplay(this DateTime dt) =>
            dt.Kind == DateTimeKind.Local
                ? dt
                : DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();

        public static string ToLocalDateString(this DateTime dt) =>
            dt.ToLocalDisplay().ToShortDateString();

        public static string ToLocalDateString(this DateTime? dt, string fallback = "-") =>
            dt.HasValue ? dt.Value.ToLocalDisplay().ToShortDateString() : fallback;

        public static string ToLocalDateTimeString(this DateTime dt) =>
            dt.ToLocalDisplay().ToString("g");
    }
}
