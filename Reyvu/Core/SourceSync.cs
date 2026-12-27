namespace Reyvu.Core;

public static class SourceSyncFormatter
{
    public static string FormatLastSync(DateTimeOffset? lastSyncUtc, DateTimeOffset nowLocal)
    {
        if (lastSyncUtc is null)
            return Strings.Get("rail.sync_never");

        var local = lastSyncUtc.Value.ToOffset(nowLocal.Offset);
        if (nowLocal - local < TimeSpan.FromMinutes(1))
            return Strings.Get("rail.sync_just_now");

        if (local.Date == nowLocal.Date)
            return Strings.Format("rail.sync_today", local.ToString("HH:mm", Strings.CurrentCulture));

        return Strings.Format("rail.sync_date", local.ToString("dd MMM HH:mm", Strings.CurrentCulture));
    }
}
