namespace Tokenizate.Ui;

internal sealed record Alert(string Title, string Body, bool Warning);

/// <summary>Qué avisar en cada lectura (misma regla que la 1.x) y qué ya se avisó, guardado en los ajustes para no repetir al reabrir.</summary>
internal static class Alerts
{
    /// <summary>Avisos que tocan ahora. Actualiza <c>LastAlert</c> y <c>LastPaceAlert</c>; <paramref name="changed"/> indica si hay que guardar.</summary>
    public static List<Alert> Next(UsageSnapshot snap, AppSettings s, DateTimeOffset now, out bool changed)
    {
        var list = new List<Alert>();
        var (lastBefore, paceBefore) = (s.LastAlert, s.LastPaceAlert);

        var worst = snap.Worst;
        int threshold = worst >= 100 ? 100 : worst >= 95 ? 95 : worst >= 80 ? 80 : 0;
        if (threshold == 0) s.LastAlert = 0; // al reiniciarse el límite, se rearman
        else if (s.LimitAlerts && threshold > s.LastAlert)
        {
            s.LastAlert = threshold;
            var tight = (snap.SevenDay?.Percent ?? 0) > (snap.FiveHour?.Percent ?? 0) ? snap.SevenDay : snap.FiveHour;
            list.Add(threshold == 100
                ? new(L.T("alert.full.title"), L.T("alert.full.body") + Reset(tight), true)
                : new(L.T("alert.title", Math.Round(worst)), L.T(threshold == 95 ? "alert.95" : "alert.80") + Reset(tight), threshold == 95));
        }

        // Ritmo: uno por día de la semana de uso.
        if (s.PaceAlert && Pace.For(snap.SevenDay, now) is { State: not PaceState.Within } p)
        {
            var key = $"{p.WeekStart:yyyyMMddHH}-{p.Day}";
            if (key != s.LastPaceAlert)
            {
                s.LastPaceAlert = key;
                list.Add(new(L.T("alert.pace.title"), L.T("alert.pace.body", p.Day, p.Used, p.Allowed) + Reset(snap.SevenDay), true));
            }
        }
        changed = lastBefore != s.LastAlert || paceBefore != s.LastPaceAlert;
        return list;
    }

    private static string Reset(UsageLimit? l) => l?.ResetsAt is { } r ? " " + L.Resets(r) + "." : "";

    /// <summary>La 1.x abierta ya avisa: la 2 se queda callada para no duplicar.</summary>
    public static bool Version1Running()
    {
        if (!OperatingSystem.IsWindows()) return false;
        if (!Mutex.TryOpenExisting("Tokenizate-meter-single-instance", out var m)) return false;
        m.Dispose();
        return true;
    }
}
