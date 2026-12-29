using System.Text.RegularExpressions;

namespace Dofleche;

public sealed record Step(int X, int Y, string Note)
{
    public override string ToString() => $"[{X},{Y}]";

    /// <summary>Commande à coller dans le chat du jeu, sans la note.</summary>
    public string TravelCommand => $"/travel {X} {Y}";
}

/// <summary>Écart entre deux cartes. Dans Dofus, X augmente vers l'est et Y vers le sud.</summary>
public readonly record struct Heading(int Dx, int Dy)
{
    public bool IsZero => Dx == 0 && Dy == 0;

    /// <summary>Nombre de cartes à traverser, sans compter les détours.</summary>
    public int Distance => Math.Abs(Dx) + Math.Abs(Dy);

    /// <summary>Rotation horaire en degrés d'une flèche dessinée vers la droite.</summary>
    public double Angle => Math.Atan2(Dy, Dx) * 180 / Math.PI;

    /// <summary>La direction seule : « ← », ou « ← ↑ » pour un trajet dans les deux sens.</summary>
    public string Arrows
    {
        get
        {
            var x = Dx > 0 ? "→" : Dx < 0 ? "←" : "";
            var y = Dy > 0 ? "↓" : Dy < 0 ? "↑" : "";
            return IsZero ? "●" : $"{x} {y}".Trim();
        }
    }

    public string Text
    {
        get
        {
            var parts = new List<string>();
            if (Dx != 0) parts.Add($"{(Dx > 0 ? "→" : "←")} {Math.Abs(Dx)}");
            if (Dy != 0) parts.Add($"{(Dy > 0 ? "↓" : "↑")} {Math.Abs(Dy)}");
            return parts.Count == 0 ? "Sur place" : string.Join("   ", parts);
        }
    }
}

public sealed class Route
{
    public IReadOnlyList<Step> Steps { get; }
    public int Index { get; private set; }

    public Route(IReadOnlyList<Step> steps, int index = 0)
    {
        if (steps.Count < 2) throw new ArgumentException("Il faut au moins deux positions.", nameof(steps));
        Steps = steps;
        Index = Math.Clamp(index, 0, steps.Count - 1);
    }

    public Step Current => Steps[Index];
    public Step? Target => Index + 1 < Steps.Count ? Steps[Index + 1] : null;
    public bool Finished => Target is null;
    public Heading Heading => Finished ? default : HeadingFrom(Index);

    /// <summary>La position actuelle, suivie de la destination si elle est à plus d'une carte.</summary>
    public string PositionText => Heading.Distance > 1 ? $"{Current} → {Target}" : $"{Current}";

    /// <summary>
    /// Direction et note de la prochaine étape : « 1 ↑ 2 sauges ». Pour la carte voisine, le trajet reste affiché même sans note ;
    /// au-delà, il a sa propre ligne et seule sa direction est rappelée ici.
    /// </summary>
    public string NextNoteText =>
        Target is not { } target ? ""
        : Heading.Distance == 1 ? $"1 {Heading.Arrows} {target.Note}".TrimEnd()
        : target.Note.Length > 0 ? $"{Heading.Arrows} {target.Note}" : "";

    /// <summary>
    /// Rang du déplacement en cours parmi les déplacements d'une carte qui se suivent dans la même direction :
    /// (2, 5) pour le 2e sur 5. (0, 0) si la prochaine étape n'est pas la carte voisine.
    /// </summary>
    public (int Rank, int Total) Streak
    {
        get
        {
            if (Heading.Distance != 1) return (0, 0);
            int first = Index, last = Index;
            while (first > 0 && HeadingFrom(first - 1) == Heading) first--;
            while (last + 2 < Steps.Count && HeadingFrom(last + 1) == Heading) last++;
            return (Index - first + 1, last - first + 1);
        }
    }

    private Heading HeadingFrom(int index) => new(Steps[index + 1].X - Steps[index].X, Steps[index + 1].Y - Steps[index].Y);

    /// <summary>
    /// Passe à l'étape suivante, ou revient à la première après l'arrivée. Renvoie la position où aller ensuite,
    /// ou null à l'arrivée : après une boucle, c'est le départ, sauf si la dernière étape y ramenait déjà.
    /// </summary>
    public Step? Advance()
    {
        var last = Current;
        var loops = Finished;
        Index = loops ? 0 : Index + 1;
        return loops && (last.X, last.Y) != (Current.X, Current.Y) ? Current : Target;
    }

    public void Back() { if (Index > 0) Index--; }
}

public static partial class RouteParser
{
    [GeneratedRegex(@"^(?:/travel\s+)?\[?\s*(-?\d{1,3})(?:\s*[,;]\s*|\s+)(-?\d{1,3})(?:\s*\]|(?=\s|$))\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Line();

    private static bool IsIgnored(string line) => line.Length == 0 || line[0] == '#';

    /// <summary>Pour chaque ligne du texte, son numéro d'étape (à partir de 1), ou null si elle est ignorée.</summary>
    public static List<int?> NumberLines(string text)
    {
        var number = 0;
        return text.Split('\n').Select(line => IsIgnored(line.Trim()) ? (int?)null : ++number).ToList();
    }

    /// <summary>Numéro (à partir de 0) de la ligne d'une étape, ou null si le texte a changé et ne contient plus cette étape à cette place.</summary>
    public static int? LineOf(string text, int index, Step step)
    {
        var line = NumberLines(text).IndexOf(index + 1);
        if (line < 0) return null;
        var m = Line().Match(text.Split('\n')[line].Trim());
        return m.Success && int.Parse(m.Groups[1].Value) == step.X && int.Parse(m.Groups[2].Value) == step.Y ? line : null;
    }

    /// <summary>Une position par ligne ; les lignes vides et celles commençant par # sont ignorées.</summary>
    public static (List<Step> Steps, List<string> Errors) Parse(string text)
    {
        var steps = new List<Step>();
        var errors = new List<string>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (IsIgnored(line)) continue;
            var m = Line().Match(line);
            if (m.Success)
                steps.Add(new(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                    m.Groups[3].Value.TrimStart('-', '–', ':', ' ')));
            else
                errors.Add($"Ligne {i + 1} illisible : {line}");
        }
        if (errors.Count == 0 && steps.Count < 2) errors.Add("Il faut au moins deux positions : le départ et une étape.");
        return (steps, errors);
    }
}
