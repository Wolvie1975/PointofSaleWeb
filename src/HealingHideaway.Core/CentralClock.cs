namespace HealingHideaway.Core;

public static class CentralClock
{
    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    public static DateTimeOffset Now(TimeProvider timeProvider) =>
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone);

    public static DateOnly Today(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(Now(timeProvider).DateTime);
}
