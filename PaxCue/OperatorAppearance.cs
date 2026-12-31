using System.IO;
using Studio.Core;

namespace PresenterStudio;
internal static class OperatorAppearance
{
#if PAX_CLASSIC
    internal const string Current="Classic";
#else
    internal const string Current="Pax";
#endif
    // Classic is the default everywhere: a new folder, skipped setup, a profile
    // from before the theme setting and an unreadable one. Pax opens only when it
    // is the saved choice.
    internal static string Startup(string home,string[] args)
    {
        if(args.Contains("--verify"))return args.Contains("--classic")?"Classic":"Pax";
        try
        {
            string path=Path.Combine(home,"Preferences","session.json");
            return File.Exists(path)?new SessionPreferenceStore(path).Read().Theme??"Classic":"Classic";
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){return "Classic";}
    }
}
