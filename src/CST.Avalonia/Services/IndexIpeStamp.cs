using System.IO;
using CST.Conversion;

namespace CST.Avalonia.Services
{
    /// <summary>
    /// Records which IPE version and which tokenizer version built the search index, as "2.2", in a small file
    /// beside the Lucene segments. An index with no stamp, or a different one, holds terms that queries no longer
    /// match and has to be rebuilt (#1049, #1172). Indexes built before the stamp existed have none, and those
    /// from Beta 9 to 11 have the IPE version alone, so each is rebuilt once.
    /// </summary>
    public static class IndexIpeStamp
    {
        public const string FileName = "ipe-version";

        private static string Current => $"{IpeVersion.Current}.{DevaXmlTokenizer.Version}";

        public static bool IsCurrent(string indexDirectory)
        {
            try
            {
                var path = Path.Combine(indexDirectory, FileName);
                return File.Exists(path)
                       && File.ReadAllText(path).Trim() == Current;
            }
            catch (IOException) { return false; }
        }

        public static void Write(string indexDirectory)
        {
            Directory.CreateDirectory(indexDirectory);
            File.WriteAllText(Path.Combine(indexDirectory, FileName), Current);
        }
    }
}
