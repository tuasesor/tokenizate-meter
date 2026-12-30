namespace Tokenizate.Ui;

/// <summary>Tramo de % con imagen propia. Llega hasta donde empieza el siguiente.</summary>
public sealed class LevelImage
{
    public int From { get; set; }
    /// <summary>Nombre del archivo en custom/; vacío = el emoji de siempre.</summary>
    public string Image { get; set; } = "";
}

/// <summary>Reglas de los tramos: ordenados, sin repetir inicio y el primero siempre en 0 (así no hay huecos ni traslapes).</summary>
public static class Levels
{
    public const int Max = 20;

    /// <summary>Los de la escala de ánimo.</summary>
    public static List<LevelImage> Default() => MoodScale.Levels.Select(l => new LevelImage { From = l.Min }).ToList();

    /// <summary>Lista vacía = los tramos por defecto, sin imágenes.</summary>
    public static List<LevelImage> Effective(List<LevelImage> list) => list.Count > 0 ? list : Default();

    public static List<LevelImage> Normalize(IEnumerable<LevelImage?>? list)
    {
        var result = (list ?? []).OfType<LevelImage>()
            .Select(x => new LevelImage { From = Math.Clamp(x.From, 0, 100), Image = x.Image ?? "" })
            .OrderBy(x => x.From).DistinctBy(x => x.From).Take(Max).ToList();
        if (result.Count > 0) result[0].From = 0;
        return result;
    }

    public static LevelImage For(List<LevelImage> list, double percent)
    {
        var all = Effective(list);
        return all.LastOrDefault(l => percent >= l.From) ?? all[0];
    }

    /// <summary>Cambia el inicio de un tramo sin pasar por encima de sus vecinos; devuelve el valor que quedó.</summary>
    public static int SetFrom(List<LevelImage> list, int index, int value)
    {
        if (index <= 0) return list[0].From = 0;
        int min = list[index - 1].From + 1;
        int max = index + 1 < list.Count ? list[index + 1].From - 1 : 100;
        return list[index].From = Math.Clamp(value, min, max);
    }

    /// <summary>Agrega un tramo a la mitad del hueco más ancho; false si ya no cabe.</summary>
    public static bool Add(List<LevelImage> list)
    {
        if (list.Count == 0 || list.Count >= Max) return false;
        var (index, width) = list.Select((l, i) => (i, (i + 1 < list.Count ? list[i + 1].From : 101) - l.From))
            .MaxBy(x => x.Item2);
        if (width < 2) return false;
        list.Insert(index + 1, new LevelImage { From = list[index].From + width / 2 });
        return true;
    }

    /// <summary>El primer tramo no se quita.</summary>
    public static void Remove(List<LevelImage> list, int index)
    {
        if (index > 0 && index < list.Count) list.RemoveAt(index);
    }
}
