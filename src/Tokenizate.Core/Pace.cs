using System.Drawing;

namespace Tokenizate;

public enum PaceState { Within, SlightlyOver, Over }

/// <summary>
/// Ritmo semanal: si repartes la cuota semanal en 7 días iguales, cuánto te "toca" hasta hoy.
/// </summary>
/// <param name="Day">Día de la semana de uso, 1–7. Los días cortan a la hora del reinicio semanal, no a medianoche.</param>
/// <param name="Allowed">Tope permitido hasta hoy: Day × 100/7 %.</param>
/// <param name="Used">% semanal usado.</param>
/// <param name="Remaining">Lo que queda para hoy sin pasarte del ritmo (mínimo 0).</param>
/// <param name="DailyAverage">Promedio diario: Used / Day.</param>
public sealed record PaceInfo(int Day, double Allowed, double Used, double Remaining, double DailyAverage, PaceState State,
    DateTimeOffset WeekStart);

public static class Pace
{
    /// <summary>Cuota diaria: 100 % / 7 ≈ 14.29 %.</summary>
    public const double DailyQuota = 100.0 / 7;

    /// <summary>Puntos por arriba del tope que todavía cuentan como "un poco arriba".</summary>
    public const double Tolerance = 5;

    /// <summary>Ritmo del límite semanal en el momento dado, o null si no se sabe cuándo se reinicia.</summary>
    public static PaceInfo? For(UsageLimit? weekly, DateTimeOffset now)
    {
        if (weekly?.ResetsAt is not { } reset) return null;
        var start = reset - TimeSpan.FromDays(7);
        int day = Math.Clamp((int)Math.Floor((now - start).TotalHours / 24) + 1, 1, 7);
        double allowed = day * DailyQuota;
        double used = weekly.Percent;
        var state = used <= allowed ? PaceState.Within
            : used <= allowed + Tolerance ? PaceState.SlightlyOver
            : PaceState.Over;
        return new PaceInfo(day, allowed, used, Math.Max(0, allowed - used), used / day, state, start);
    }

    public static Color ColorFor(PaceState s) => s switch
    {
        PaceState.Within => Color.FromArgb(80, 200, 120),
        PaceState.SlightlyOver => Color.FromArgb(245, 150, 50),
        _ => Color.FromArgb(240, 80, 70),
    };

    /// <summary>"Dentro del ritmo" / "Un poco arriba del ritmo" / "Arriba del ritmo".</summary>
    public static string Name(PaceState s) => L.T(s switch
    {
        PaceState.Within => "pace.within",
        PaceState.SlightlyOver => "pace.slight",
        _ => "pace.over",
    });

    /// <summary>Versión corta: "dentro" / "un poco arriba" / "arriba".</summary>
    public static string ShortName(PaceState s) => L.T(s switch
    {
        PaceState.Within => "pace.s.within",
        PaceState.SlightlyOver => "pace.s.slight",
        _ => "pace.s.over",
    });

    /// <summary>Pruebas de la fórmula (Tokenizate.exe --selftest). Devuelve los fallos.</summary>
    public static List<string> SelfTest()
    {
        var fails = new List<string>();
        void Check(bool ok, string what) { if (!ok) fails.Add(what); }

        // Semana que arranca el sábado a las 6:00 a. m.; reinicio el sábado siguiente a la misma hora.
        var start = new DateTimeOffset(2026, 12, 26, 6, 0, 0, TimeSpan.FromHours(-6));
        var reset = start.AddDays(7);
        PaceInfo P(double used, DateTimeOffset now) => For(new UsageLimit(UsageClient.WeeklyName, used, reset), now)!;

        var monday = start.AddDays(2).AddHours(4); // lunes 10:00 a. m. → día 3
        Check(P(35, monday).Day == 3, "lunes 10 a. m. = día 3");
        Check(Math.Abs(P(35, monday).Allowed - 42.857) < 0.01, "día 3: tope 42.86 %");
        Check(P(35, monday).State == PaceState.Within, "día 3, 35 % → dentro");
        Check(Math.Abs(P(35, monday).Remaining - 7.857) < 0.01, "día 3, 35 %: quedan 7.86 % para hoy");
        Check(Math.Abs(P(35, monday).DailyAverage - 11.667) < 0.01, "día 3, 35 %: promedio 11.67 %");
        Check(P(43, monday).State != PaceState.Within, "día 3, 43 % → arriba");
        Check(P(43, monday).State == PaceState.SlightlyOver, "día 3, 43 % → un poco arriba");
        Check(P(48, monday).State == PaceState.Over, "día 3, 48 % → arriba");
        Check(P(50, monday).Remaining == 0, "arriba del tope: quedan 0");

        // Los días cortan a la hora del reinicio, no a medianoche.
        Check(P(10, start.AddHours(23.9)).Day == 1, "23.9 h = día 1");
        Check(P(10, start.AddHours(24)).Day == 2, "24 h = día 2");
        Check(P(10, start.AddDays(2).AddHours(-1)).Day == 2, "lunes 5 a. m. = día 2");
        Check(P(10, start.AddDays(6.5)).Day == 7, "día 7");
        Check(P(10, start.AddDays(9)).Day == 7, "después del reinicio se queda en 7");
        Check(P(10, start.AddDays(-1)).Day == 1, "antes del inicio = día 1");
        Check(P(100, start.AddDays(6.5)).State == PaceState.Within, "día 7, 100 % → dentro");
        Check(For(new UsageLimit(UsageClient.WeeklyName, 30, null), monday) is null, "sin fecha de reinicio → sin ritmo");
        return fails;
    }
}
