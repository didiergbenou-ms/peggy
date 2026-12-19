namespace Peggy.Core;

public static class AlertDayPolicy
{
    private static readonly TimeSpan ArchiveRetention =
        TimeSpan.FromDays(PeggyDefaults.AlertArchiveRetentionDays);

    public static bool IsPreviousDay(
        AlertRecord alert,
        DateTimeOffset nowUtc,
        TimeZoneInfo? timeZone = null)
        => IsPreviousDay(
            GetAlertActivityUtc(alert),
            nowUtc,
            timeZone);

    public static bool IsPreviousDay(
        DateTimeOffset activityUtc,
        DateTimeOffset nowUtc,
        TimeZoneInfo? timeZone = null)
    {
        var zone = timeZone ?? TimeZoneInfo.Local;
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(activityUtc, zone).DateTime) <
               DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(nowUtc, zone).DateTime);
    }

    public static int ClearPreviousDays(
        PeggyStateDocument state,
        DateTimeOffset nowUtc,
        TimeZoneInfo? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var archived = 0;
        foreach (var alert in state.Alerts)
        {
            if (alert.Status is not (AlertStatus.Active or AlertStatus.Snoozed) ||
                !IsPreviousDay(alert, nowUtc, timeZone))
            {
                continue;
            }

            alert.Status = AlertStatus.Archived;
            alert.SnoozedUntilUtc = null;
            alert.UpdatedUtc = nowUtc;
            archived++;
        }
        PruneArchivedAlerts(state, nowUtc, timeZone);
        return archived;
    }

    public static int PruneArchivedAlerts(
        PeggyStateDocument state,
        DateTimeOffset nowUtc,
        TimeZoneInfo? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var zone = timeZone ?? TimeZoneInfo.Local;
        var cutoff = nowUtc - ArchiveRetention;
        var removed = 0;
        state.Alerts.RemoveAll(alert =>
        {
            if (alert.Status != AlertStatus.Archived)
            {
                return false;
            }

            var archivedAt = TimeZoneInfo.ConvertTime(alert.UpdatedUtc, zone);
            if (archivedAt >= cutoff)
            {
                return false;
            }

            removed++;
            return true;
        });
        return removed;
    }

    private static DateTimeOffset GetAlertActivityUtc(AlertRecord alert)
        => alert.FirstSeenUtc > alert.LastActivityUtc
            ? alert.FirstSeenUtc
            : alert.LastActivityUtc;
}
