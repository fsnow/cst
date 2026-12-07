using System;
using System.IO;
using Xunit;

namespace CST.Avalonia.Tests;

/// <summary>
/// Where the installed corpus is: <c>CST_XML_DIR</c>, else the app's own XML directory.
/// </summary>
internal static class InstalledCorpus
{
    public static string Directory =>
        Environment.GetEnvironmentVariable("CST_XML_DIR")
        ?? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "Library/Application Support/CSTReader/xml");

    public static bool Present => System.IO.Directory.Exists(Directory);

    public const string Missing = "The installed corpus is not present (set CST_XML_DIR to run this).";
}

/// <summary>
/// A <see cref="FactAttribute"/> that reports SKIPPED when the installed corpus is missing, instead of passing.
/// For the reason <see cref="WindowsFactAttribute"/> gives: an early <c>return</c> leaves a green test that
/// checked nothing. (#1193)
/// </summary>
public sealed class CorpusFactAttribute : FactAttribute
{
    public CorpusFactAttribute()
    {
        if (!InstalledCorpus.Present) Skip = InstalledCorpus.Missing;
    }
}

/// <summary>The <see cref="TheoryAttribute"/> twin of <see cref="CorpusFactAttribute"/>.</summary>
public sealed class CorpusTheoryAttribute : TheoryAttribute
{
    public CorpusTheoryAttribute()
    {
        if (!InstalledCorpus.Present) Skip = InstalledCorpus.Missing;
    }
}
