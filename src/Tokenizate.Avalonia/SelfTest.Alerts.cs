namespace Tokenizate.Ui;

internal static partial class SelfTest
{
    private static List<string> AlertTests()
    {
        var fails = new List<string>();
        void Check(bool ok, string what) { if (!ok) fails.Add(what); }
        var reset = new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);
        var now = reset.AddDays(-0.5); // día 7: cualquier % está dentro del ritmo
        UsageSnapshot Snap(double session, double week) => new(new UsageLimit(UsageClient.SessionName, session, reset),
            new UsageLimit(UsageClient.WeeklyName, week, reset), [], [], now);
        var s = new AppSettings();
        int Count(double session, double week, DateTimeOffset at) => Alerts.Next(Snap(session, week), s, at, out _).Count;

        Check(Count(79, 10, now) == 0, "79 %: sin aviso");
        Check(Count(80, 10, now) == 1 && s.LastAlert == 80, "80 %: avisa");
        Check(Count(85, 10, now) == 0, "no repite el de 80");
        Check(Count(96, 10, now) == 1 && Count(100, 10, now) == 1 && Count(100, 100, now) == 0, "95 y 100: uno cada uno");
        Check(Count(5, 10, now) == 0 && s.LastAlert == 0 && Count(100, 10, now) == 1, "al reiniciarse se rearma y salta directo a 100");
        s = new AppSettings { LimitAlerts = false };
        Check(Count(99, 10, now) == 0, "avisos de límite apagados");

        s = new AppSettings();
        var day2 = reset.AddDays(-5.5);
        Check(Count(0, 28, day2) == 0, "dentro del ritmo: sin aviso");
        Check(Count(0, 40, day2) == 1 && Count(0, 45, day2.AddHours(1)) == 0, "ritmo: uno por día");
        Check(Count(0, 60, day2.AddDays(1)) == 1, "ritmo: vuelve a avisar al día siguiente");
        s = new AppSettings { PaceAlert = false };
        Check(Count(0, 60, day2) == 0, "aviso de ritmo apagado");

        Check(Autostart.Desktop("/home/a b/50%/$x").Contains("Exec=\"/home/a b/50%%/\\\\$x\"\n"), "arranque Linux: escapa la ruta");
        Check(System.Xml.Linq.XDocument.Parse(Autostart.Plist("/Apps/A & <B>").Replace("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">", ""))
            .Descendants("array").Single().Value == "/Apps/A & <B>", "arranque macOS: escapa la ruta");
        return fails;
    }
}
