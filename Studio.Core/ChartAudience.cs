using System.Text;
using System.Text.RegularExpressions;

namespace Studio.Core;

/// <summary>
/// Unstructured charts do not tell us whether (words) are a sung response or
/// an instruction. Apply this boundary only to incoming text and new edits.
/// Saved slide text and the explicit lyric field of a .stagechart are trusted.
/// A held phrase uses existing chord-mark notation. No workspace migration.
/// </summary>
public static class ChartAudience
{
    public const string Guidance = "Words in parentheses stay on stage. In Chart, choose Review lyrics to include a sung response.";
    static readonly Regex mark = new(@"\[[^\[\]\r\n]+\]", RegexOptions.CultureInvariant);
    static readonly Regex note = new(@"\[(\([^()\[\]\r\n]{1,62}\))\]", RegexOptions.CultureInvariant);
    static readonly Regex modifier = new(@"^[A-G][#b]?(?:maj|min|m|sus|dim|aug|add|M|[0-9])*\((?:add|maj|min|sus|no|omit|[#b0-9,+-])+\)(?:/[A-G][#b]?)?$", RegexOptions.CultureInvariant);

    // Only a decision for this phrase can admit it. Stage directions and
    // rehearsal marks are never promoted by a blanket "approve" callback.
    public static string Protect(string line, Action<string>? held = null, Func<string,bool>? approved = null)
    {
        if (line.IndexOfAny(['(', ')', '（', '）']) < 0) return line;
        if (line.Length > 6000 || ChartMusic.BadBrackets(line))
            throw new InvalidDataException("Check the chart brackets and split lines longer than 6,000 characters.");
        var result = new StringBuilder(line.Length);
        int start = 0, opening = -1;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '[') { i = line.IndexOf(']', i + 1); continue; }
            if (line[i] is '(' or '（')
            {
                if (opening >= 0) throw InvalidAside(line);
                opening = i;
                continue;
            }
            if (line[i] is not (')' or '）')) continue;
            if (opening < 0) throw InvalidAside(line);
            int from = opening;
            opening = -1;
            // A chord alteration, e.g. G7(b9), belongs to its chord.
            if (from > 0 && !char.IsWhiteSpace(line[from-1]))
            {
                int a = from, b = i + 1;
                while (a > 0 && !char.IsWhiteSpace(line[a-1]) && from-a <= 72) a--;
                while (b < line.Length && !char.IsWhiteSpace(line[b]) && b-i <= 72) b++;
                if (modifier.IsMatch(line[a..b])) continue;
            }
            var raw = line[from..(i+1)];
            var phrase = "(" + mark.Replace(raw[1..^1], "") + ")";
            bool uncertain = !ChartNames.IsDirection(phrase);
            if (uncertain && approved?.Invoke(phrase) == true) continue;
            if (phrase.Length > 64) throw new InvalidDataException(
                "Shorten the stage note to 62 characters or split it into separate [notes]. Nothing was imported.");
            if (uncertain) held?.Invoke(phrase);

            // Leave exactly one gap between surrounding words. Chords inside a
            // held echo remain stage marks and cannot become literal slide text.
            int end = from;
            if (i + 1 == line.Length || char.IsWhiteSpace(line[i+1]))
                while (end > start && char.IsWhiteSpace(line[end-1])) end--;
            result.Append(line, start, end - start);
            foreach (Match chord in mark.Matches(raw)) result.Append(chord.Value);
            result.Append('[').Append(phrase).Append(']');
            start = i + 1;
        }
        if (opening >= 0) throw InvalidAside(line);
        return start == 0 ? line : result.Append(line, start, line.Length - start).ToString();
    }

    static InvalidDataException InvalidAside(string line) => new(
        "Check unmatched or nested parentheses. Put each private note in [brackets]. " + line[..Math.Min(80, line.Length)]);

    /// <summary>Unresolved stage notes that can be explicitly marked as lyrics in a draft.</summary>
    public static IEnumerable<Match> Reviewable(string line) =>
        note.Matches(line).Where(m => !ChartNames.IsDirection(m.Groups[1].Value) && m.Groups[1].Value.Any(char.IsLetter));

    // An explicit, per-line list may accompany a new text-set backup. An old
    // file without it supplies no evidence that parenthetical text is sung.
    public static string[] SungIn(string row)
    {
        var allowed = new List<string>();
        try { Protect(row, approved: phrase => { allowed.Add(phrase); return true; }); }
        catch (InvalidDataException) { return []; }
        return allowed.ToArray();
    }

    /// <summary>Reuse only the original number of approved occurrences when a line is edited.</summary>
    public static Func<string,bool> ApprovedIn(IEnumerable<string> original)
    {
        var counts = new Dictionary<string,int>(StringComparer.Ordinal);
        foreach (var phrase in original.SelectMany(SungIn))
            counts[phrase] = counts.GetValueOrDefault(phrase) + 1;
        return phrase =>
        {
            if (counts.GetValueOrDefault(phrase) < 1) return false;
            counts[phrase]--;
            return true;
        };
    }
}
