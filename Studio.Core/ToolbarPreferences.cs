namespace Studio.Core;

/// <summary>Control placement only. Store stable command IDs, never localized captions or actions.</summary>
public sealed record ToolbarPreferences(string Position = "Top", string[]? Buttons = null)
{
    public static string[] Defaults(bool classic) => classic
        ? ["Search","Themes","Show","Edit","Reflow","Bible","Chart","More","Media"]
        : ["Show","Edit","Reflow","Chart","Bible","Library","Media","Plan","More","Help","Settings"];

    public ToolbarPreferences Normalize(bool classic)
    {
        // Only known commands may be moved. A newly introduced tool is always
        // reachable, even on a profile from another version of the app.
        var known = Defaults(classic);
        return new(Position is "Left" or "Right" or "Bottom" ? Position : "Top",
            (Buttons ?? []).Where(id => known.Contains(id)).Concat(known).Distinct().ToArray());
    }

    public bool SameAs(ToolbarPreferences other) =>
        Position == other.Position && (Buttons ?? []).SequenceEqual(other.Buttons ?? []);
}
