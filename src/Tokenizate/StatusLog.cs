namespace Tokenizate;

/// <summary>
/// Bitácora corta de las consultas de uso en %APPDATA%\Tokenizate\status.log (fecha y resultado: ok, 429 o el error).
/// Sirve para saber por qué la lectura está vieja. Nunca contiene tokens ni datos de la cuenta.
/// </summary>
public static class StatusLog
{
    private const int MaxLines = 200;

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tokenizate", "status.log");

    public static void Write(string what)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath).ToList() : [];
            lines.Add($"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}  {what.ReplaceLineEndings(" ")}");
            if (lines.Count > MaxLines) lines.RemoveRange(0, lines.Count - MaxLines);
            File.WriteAllLines(FilePath, lines);
        }
        catch (Exception) { /* no es crítico */ }
    }
}
