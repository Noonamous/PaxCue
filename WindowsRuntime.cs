using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

// Linked into the two executable projects only. The host normally rejects an old
// patch from the runtimeconfig before Main. Recheck what actually loaded in case
// a direct invocation used different host options. No WPF dispatcher is started.
internal static class WindowsRuntime
{
    private const int MinimumPatch = 16;

    internal static bool IsSupported()
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
            Environment.ProcessPath is not string host ||
            !string.Equals(Path.GetFileName(host), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            var shared = Path.Combine(Path.GetDirectoryName(host)!, "shared");
            var core = ResolvedVersion(typeof(object).Assembly.Location, shared, "Microsoft.NETCore.App");
            var desktop = ResolvedVersion(typeof(System.Windows.Application).Assembly.Location,
                shared, "Microsoft.WindowsDesktop.App");
            if (core == null || desktop == null || core < desktop || core != Environment.Version)
                return false;

            // A newer serviced Core can coexist with the matching desktop pair.
            // Never accept just two unrelated, incomplete framework directories.
            return core == desktop || MatchesInstall(Path.Combine(shared, "Microsoft.NETCore.App",
                desktop.ToString()), desktop, "System.Private.CoreLib.dll");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or
            ArgumentException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static Version? ResolvedVersion(string file, string shared, string framework)
    {
        if (string.IsNullOrEmpty(file) || Path.GetDirectoryName(file) is not string directory)
            return null;
        var name = Path.GetFileName(directory);
        if (!Version.TryParse(name, out var version) || version.Major != 10 || version.Minor != 0 ||
            version.Build < MinimumPatch || version.Revision != -1 || version.ToString() != name ||
            !string.Equals(directory, Path.Combine(shared, framework, name), StringComparison.OrdinalIgnoreCase))
            return null;
        return MatchesInstall(directory, version, Path.GetFileName(file)) ? version : null;
    }

    private static bool MatchesInstall(string directory, Version version, string assembly)
    {
        var stamp = File.ReadAllLines(Path.Combine(directory, ".version"));
        string expected = version.ToString();
        if (stamp.Length == 0 || stamp[^1].Trim() != expected) return false;
        string? product = FileVersionInfo.GetVersionInfo(Path.Combine(directory, assembly)).ProductVersion;
        // Microsoft stable servicing binaries can carry "-servicing.<build>"
        // metadata. A preview directory or a renamed older image is not a match.
        return product == expected || product?.StartsWith(expected + "+", StringComparison.Ordinal) == true ||
            product?.StartsWith(expected + "-servicing.", StringComparison.Ordinal) == true;
    }

    internal static int Refuse()
    {
        // Stdout is reserved for worker protocols. Never put a dialog in a pipe.
        try
        {
            Console.Error.WriteLine("PaxCue needs the official Microsoft .NET 10 Desktop Runtime for Windows x64, " +
                $"stable 10.0.{MinimumPatch} or a later supported 10.0 patch. " +
                "https://dotnet.microsoft.com/download/dotnet/10.0");
        }
        catch (IOException) { }
        return 3;
    }
}
