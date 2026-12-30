namespace Tokenizate;

/// <summary>Un nivel de ánimo: desde qué %, su emoji y el nombre de su imagen Fluent.</summary>
public sealed record MoodLevel(int Min, string Glyph, string File)
{
    /// <summary>Qué significa, en el idioma activo.</summary>
    public string Meaning => L.T($"mood.{Min}");
}

/// <summary>Emoticón de "ánimo" según el % usado (0 = dormido, 100 = furioso). Escala elegida por el usuario.</summary>
public static class MoodScale
{
    public static readonly IReadOnlyList<MoodLevel> Levels =
    [
        new(0, "\U0001F634", "sleeping_face"),
        new(10, "\U0001F924", "drooling_face"),
        new(20, "\U0001F62A", "sleepy_face"),
        new(30, "\U0001F928", "face_with_raised_eyebrow"),
        new(40, "\U0001F61F", "worried_face"),
        new(50, "\U0001F623", "persevering_face"),
        new(60, "\U0001F616", "confounded_face"),
        new(70, "\U0001F62B", "tired_face"),
        new(80, "\U0001F621", "pouting_face"),
        new(95, "\U0001F92C", "face_with_symbols_on_mouth"),
    ];

    public static MoodLevel For(double percent)
    {
        var p = Math.Clamp(percent, 0, 100);
        return Levels.Last(l => p >= l.Min);
    }
}
