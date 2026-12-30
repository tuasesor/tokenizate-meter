using System.Globalization;

namespace Tokenizate;

/// <summary>
/// Textos de la interfaz en español e inglés. Para agregar un idioma: un diccionario más en <see cref="Tables"/>,
/// su cultura en <see cref="Culture"/> y su opción en el menú "Idioma / Language".
/// </summary>
public static class L
{
    public const string Es = "es";
    public const string En = "en";
    public static readonly string[] Available = [Es, En];

    /// <summary>Idioma activo ("es" o "en").</summary>
    public static string Lang { get; set; } = Default();

    /// <summary>Español si Windows está en español; si no, inglés.</summary>
    public static string Default() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Es ? Es : En;

    public static string Normalize(string? lang) => lang is not null && Available.Contains(lang) ? lang : Default();

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Lang == En ? "en-US" : "es-MX");

    /// <summary>Nombre del idioma en su propio idioma, para el menú.</summary>
    public static string NativeName(string lang) => lang == En ? "English" : "Español";

    public static string T(string key) =>
        Tables.TryGetValue(Lang, out var t) && t.TryGetValue(key, out var s) ? s
        : Tables[Es].TryGetValue(key, out var es) ? es : key;

    public static string T(string key, params object[] args) => string.Format(Culture, T(key), args);

    // ---------- Formatos de hora ----------

    public static string Time(DateTimeOffset t) => t.ToString("h:mm tt", Culture);
    public static string Day(DateTimeOffset t) => t.ToString("ddd", Culture);

    /// <summary>"4:40 a. m." hoy o "lun 4:40 a. m." otro día.</summary>
    public static string ShortReset(DateTimeOffset r) => r.Date == DateTimeOffset.Now.Date ? Time(r) : $"{Day(r)} {Time(r)}";

    /// <summary>"Se reinicia a las 4:40 a. m." / "Resets at 4:40 AM" (con el día si no es hoy).</summary>
    public static string Resets(DateTimeOffset r) =>
        r.Date == DateTimeOffset.Now.Date ? T("resets.today", Time(r)) : T("resets.day", Day(r), Time(r));

    // ---------- Nombres que vienen de los datos ----------

    /// <summary>Nombre visible de un límite: los de sesión y semana se traducen; los de modelo vienen de la API.</summary>
    public static string LimitName(UsageLimit l) => l.Name switch
    {
        UsageClient.SessionName => T("limit.session"),
        UsageClient.WeeklyName => T("limit.weekly"),
        UsageClient.ModelName => T("limit.model"),
        _ => l.Name,
    };

    public static string ShareName(UsageShare s) => s.Key == "other" || s.Name == "Other" ? T("share.other") : s.Name;

    private static readonly Dictionary<string, Dictionary<string, string>> Tables = new()
    {
        [Es] = new()
        {
            ["updated"] = "Actualizado {0}",
            ["nodata"] = "Sin datos",
            ["waiting"] = "Esperando la primera lectura…",
            ["measuring"] = "MIDIENDO: {0}",
            ["tag.session"] = "5 H",
            ["tag.weekly"] = "SEMANA",
            ["label.session"] = "Sesión 5 h",
            ["label.weekly"] = "Semanal",
            ["limit.session"] = "Sesión de 5 h",
            ["limit.weekly"] = "Semanal",
            ["limit.week"] = "Semana",
            ["limit.model"] = "Modelo",
            ["of.session"] = "de la sesión actual",
            ["of.weekly"] = "de la semana",
            ["left"] = "Te queda {0} % {1}",
            ["status.full"] = "Límite alcanzado",
            ["status.near"] = "Cerca del límite",
            ["status.ok"] = "Vas bien",
            ["status.moderate"] = "Uso moderado",
            ["reached"] = "Llegaste al límite",
            ["resets.today"] = "Se reinicia a las {0}",
            ["resets.day"] = "Se reinicia el {0} a las {1}",
            ["resets.short"] = "reinicia {0}",
            ["breakdown"] = "En qué lo usas · esta semana",
            ["projects"] = "Por proyecto · hoy",
            ["projects.none"] = "Sin uso de Claude Code hoy",
            ["models"] = "Por modelo · esta semana (Claude Code)",
            ["models.note"] = "Proporción de tokens de Claude Code, no % de tu cuota",
            ["remote.offline"] = "{0} sin conexión",
            ["share.other"] = "Otros",
            ["mood"] = "Ánimo: {0} ({1} % {2})",
            ["mood.0"] = "Dormido: casi no lo has usado",
            ["mood.10"] = "Muy relajado",
            ["mood.20"] = "Tranquilo",
            ["mood.30"] = "Atento",
            ["mood.40"] = "Preocupado",
            ["mood.50"] = "Aguantando",
            ["mood.60"] = "Agobiado",
            ["mood.70"] = "Agotado",
            ["mood.80"] = "Enojado: cerca del límite",
            ["mood.95"] = "Furioso: en el límite",
            ["btn.refresh"] = "Actualizar",
            ["btn.quit"] = "Salir",
            ["btn.hide"] = "Ocultar widget",
            ["btn.show"] = "Mostrar widget",
            ["measure"] = "Medir:",
            ["white"] = "Widget en modo blanco",
            ["transparency"] = "Transparencia del widget",
            ["menu.open"] = "Abrir detalle",
            ["menu.refresh"] = "Actualizar ahora",
            ["menu.measure.session"] = "Medir: Sesión de 5 h",
            ["menu.measure.weekly"] = "Medir: Semanal",
            ["menu.pin"] = "Fijar widget al frente",
            ["menu.startup"] = "Iniciar con Windows",
            ["menu.lang"] = "Idioma / Language",
            ["pin.on"] = "Fijado al frente · clic para enviarlo al fondo",
            ["pin.off"] = "Fijar al frente",
            ["link.tip"] = "Abrir www.tecnologiasinformaticas.com",
            ["tray.loading"] = "cargando…",
            ["ratelimit"] = "Anthropic pidió esperar. Reintento a las {0}",
            ["error.generic"] = "No pude consultar el uso. Reviso de nuevo en unos minutos.",
            ["error.nologin"] = "No encontré tu sesión de Claude Code. Abre una terminal y corre: claude auth login",
            ["error.expired"] = "Tu sesión de Claude Code expiró. Corre: claude auth login",
            ["error.http"] = "Anthropic respondió {0}. Reintento en el siguiente ciclo.",
            ["error.ratelimit"] = "Anthropic pidió esperar antes de volver a consultar.",
            ["alert.full.title"] = "Llegaste al límite de Claude",
            ["alert.full.body"] = "Límite alcanzado.",
            ["alert.title"] = "Llevas {0} % de tu límite de Claude",
            ["alert.95"] = "Estás muy cerca del límite.",
            ["alert.80"] = "Vas en naranja: modera el uso.",
            ["pace.within"] = "Dentro del ritmo",
            ["pace.slight"] = "Un poco arriba del ritmo",
            ["pace.over"] = "Arriba del ritmo",
            ["pace.s.within"] = "dentro",
            ["pace.s.slight"] = "un poco arriba",
            ["pace.s.over"] = "arriba",
            ["pace.title"] = "Ritmo semanal: {0} · día {1} de 7",
            ["pace.detail"] = "Permitido hasta hoy {0:0.#} % · llevas {1:0.#} %",
            ["pace.detail2"] = "Te quedan {0:0.#} % hoy · promedio {1:0.#} %/día (meta {2:0.#} %)",
            ["pace.short"] = "Ritmo: {0} ({1:0.#} / {2:0.#} %)",
            ["pace.tray"] = "Ritmo: {0}",
            ["menu.pacealert"] = "Avisar si voy arriba del ritmo",
            ["alert.pace.title"] = "Vas arriba del ritmo semanal",
            ["alert.pace.body"] = "Día {0} de 7: llevas {1:0.#} % y lo permitido hasta hoy es {2:0.#} %.",
            ["widget.sub"] = "Uso de Claude · {0}",
            ["age.nodata"] = "sin datos",
            ["age.now"] = "ahora",
            ["age.1"] = "hace 1 min",
            ["age.n"] = "hace {0} min",
            ["win.settings"] = "Ajustes de Tokenízate-meter",
            ["set.metric"] = "Qué medir",
            ["set.mode"] = "Modo",
            ["mode.basic"] = "Básico",
            ["mode.full"] = "Completo",
            ["set.theme"] = "Tema",
            ["theme.dark"] = "Oscuro",
            ["theme.light"] = "Claro",
            ["theme.contrast"] = "Alto contraste",
            ["set.transparency"] = "Transparencia del fondo",
            ["set.language"] = "Idioma",
            ["set.sections"] = "Secciones",
            ["set.sections.note"] = "Orden y visibilidad en el modo completo",
            ["set.up"] = "Subir",
            ["set.down"] = "Bajar",
            ["sec.sessions"] = "Sesión, semana y ritmo",
            ["sec.models"] = "Por modelo",
            ["sec.breakdown"] = "En qué lo usas",
            ["sec.projects"] = "Por proyecto",
            ["menu.show"] = "Mostrar ventana",
            ["menu.hide"] = "Ocultar ventana",
            ["menu.mode.basic"] = "Modo básico",
            ["menu.mode.full"] = "Modo completo",
            ["menu.pin.top"] = "Fijar al frente",
            ["menu.settings"] = "Ajustes…",
            ["btn.mode.basic"] = "Ver modo básico",
            ["btn.mode.full"] = "Ver modo completo",
            ["btn.settings"] = "Ajustes",
        },
        [En] = new()
        {
            ["updated"] = "Updated {0}",
            ["nodata"] = "No data",
            ["waiting"] = "Waiting for the first reading…",
            ["measuring"] = "MEASURING: {0}",
            ["tag.session"] = "5 H",
            ["tag.weekly"] = "WEEK",
            ["label.session"] = "5-h session",
            ["label.weekly"] = "Weekly",
            ["limit.session"] = "5-hour session",
            ["limit.weekly"] = "Weekly",
            ["limit.week"] = "Week",
            ["limit.model"] = "Model",
            ["of.session"] = "of the current session",
            ["of.weekly"] = "of the week",
            ["left"] = "{0} % {1} left",
            ["status.full"] = "Limit reached",
            ["status.near"] = "Near the limit",
            ["status.ok"] = "On track",
            ["status.moderate"] = "Moderate use",
            ["reached"] = "You hit the limit",
            ["resets.today"] = "Resets at {0}",
            ["resets.day"] = "Resets {0} at {1}",
            ["resets.short"] = "resets {0}",
            ["breakdown"] = "What you use it for · this week",
            ["projects"] = "By project · today",
            ["projects.none"] = "No Claude Code usage today",
            ["models"] = "By model · this week (Claude Code)",
            ["models.note"] = "Share of Claude Code tokens, not % of your quota",
            ["remote.offline"] = "{0} offline",
            ["share.other"] = "Other",
            ["mood"] = "Mood: {0} ({1} % {2})",
            ["mood.0"] = "Asleep: barely used",
            ["mood.10"] = "Very relaxed",
            ["mood.20"] = "Calm",
            ["mood.30"] = "Alert",
            ["mood.40"] = "Worried",
            ["mood.50"] = "Holding on",
            ["mood.60"] = "Overwhelmed",
            ["mood.70"] = "Exhausted",
            ["mood.80"] = "Angry: near the limit",
            ["mood.95"] = "Furious: at the limit",
            ["btn.refresh"] = "Refresh",
            ["btn.quit"] = "Quit",
            ["btn.hide"] = "Hide widget",
            ["btn.show"] = "Show widget",
            ["measure"] = "Measure:",
            ["white"] = "White widget mode",
            ["transparency"] = "Widget transparency",
            ["menu.open"] = "Open details",
            ["menu.refresh"] = "Refresh now",
            ["menu.measure.session"] = "Measure: 5-hour session",
            ["menu.measure.weekly"] = "Measure: Weekly",
            ["menu.pin"] = "Pin widget on top",
            ["menu.startup"] = "Start with Windows",
            ["menu.lang"] = "Idioma / Language",
            ["pin.on"] = "Pinned on top · click to send it to the back",
            ["pin.off"] = "Pin on top",
            ["link.tip"] = "Open www.tecnologiasinformaticas.com",
            ["tray.loading"] = "loading…",
            ["ratelimit"] = "Anthropic asked to wait. Retrying at {0}",
            ["error.generic"] = "Couldn't check usage. Trying again in a few minutes.",
            ["error.nologin"] = "Couldn't find your Claude Code login. Open a terminal and run: claude auth login",
            ["error.expired"] = "Your Claude Code login expired. Run: claude auth login",
            ["error.http"] = "Anthropic answered {0}. Retrying next cycle.",
            ["error.ratelimit"] = "Anthropic asked to wait before checking again.",
            ["alert.full.title"] = "You hit your Claude limit",
            ["alert.full.body"] = "Limit reached.",
            ["alert.title"] = "You've used {0} % of your Claude limit",
            ["alert.95"] = "You're very close to the limit.",
            ["alert.80"] = "You're in the orange: ease up.",
            ["pace.within"] = "On track",
            ["pace.slight"] = "Slightly over pace",
            ["pace.over"] = "Over pace",
            ["pace.s.within"] = "on track",
            ["pace.s.slight"] = "slightly over",
            ["pace.s.over"] = "over",
            ["pace.title"] = "Weekly pace: {0} · day {1} of 7",
            ["pace.detail"] = "Allowed so far {0:0.#} % · used {1:0.#} %",
            ["pace.detail2"] = "{0:0.#} % left today · average {1:0.#} %/day (target {2:0.#} %)",
            ["pace.short"] = "Pace: {0} ({1:0.#} / {2:0.#} %)",
            ["pace.tray"] = "Pace: {0}",
            ["menu.pacealert"] = "Alert me if I'm over pace",
            ["alert.pace.title"] = "You're over your weekly pace",
            ["alert.pace.body"] = "Day {0} of 7: you've used {1:0.#} % and the allowance so far is {2:0.#} %.",
            ["widget.sub"] = "Claude usage · {0}",
            ["age.nodata"] = "no data",
            ["age.now"] = "now",
            ["age.1"] = "1 min ago",
            ["age.n"] = "{0} min ago",
            ["win.settings"] = "Tokenízate-meter settings",
            ["set.metric"] = "Measure",
            ["set.mode"] = "Mode",
            ["mode.basic"] = "Basic",
            ["mode.full"] = "Full",
            ["set.theme"] = "Theme",
            ["theme.dark"] = "Dark",
            ["theme.light"] = "Light",
            ["theme.contrast"] = "High contrast",
            ["set.transparency"] = "Background transparency",
            ["set.language"] = "Language",
            ["set.sections"] = "Sections",
            ["set.sections.note"] = "Order and visibility in full mode",
            ["set.up"] = "Move up",
            ["set.down"] = "Move down",
            ["sec.sessions"] = "Session, week and pace",
            ["sec.models"] = "By model",
            ["sec.breakdown"] = "What you use it for",
            ["sec.projects"] = "By project",
            ["menu.show"] = "Show window",
            ["menu.hide"] = "Hide window",
            ["menu.mode.basic"] = "Basic mode",
            ["menu.mode.full"] = "Full mode",
            ["menu.pin.top"] = "Pin on top",
            ["menu.settings"] = "Settings…",
            ["btn.mode.basic"] = "Switch to basic mode",
            ["btn.mode.full"] = "Switch to full mode",
            ["btn.settings"] = "Settings",
        },
    };

    // ---------- Marca ----------

    public const string DevelopedBy = "Developed by: ";
    public const string Company = "Del-Angel Tecnologías Informáticas";
    public const string CompanyUrl = "https://www.tecnologiasinformaticas.com";

    public static void OpenCompanySite()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(CompanyUrl) { UseShellExecute = true }); }
        catch (Exception) { /* sin navegador predeterminado */ }
    }
}
