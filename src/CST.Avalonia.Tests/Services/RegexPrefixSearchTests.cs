using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Conversion;
using CST.Lucene;
using Lucene.Net.Documents;
using Lucene.Net.Index;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace CST.Avalonia.Tests.Services;

/// <summary>
/// A regex that starts with ^ reads only the index terms that begin with its first letters. It must still find every
/// word the results list, which reads them all. (#1281)
/// </summary>
public class RegexPrefixSearchTests : IDisposable
{
    private const string BookFile = "s0101m.mul.xml";
    private const string Text = "dhammassa dhammāssa dhamma deva kamma";

    private readonly string _path = Path.Combine(Path.GetTempPath(), "cst-regex-" + Guid.NewGuid().ToString("N"));
    private readonly SearchService _service;

    public RegexPrefixSearchTests()
    {
        System.IO.Directory.CreateDirectory(_path);
        using (var dir = FSDirectory.Open(_path))
        using (var analyzer = new DevaXmlAnalyzer(LuceneVersion.LUCENE_48))
        using (var writer = new IndexWriter(dir, new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer)))
        {
            var type = new FieldType(TextField.TYPE_NOT_STORED)
                { IndexOptions = IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS };
            writer.AddDocument(new Document
                { new StringField("file", BookFile, Field.Store.YES), new Field("text", ScriptConverter.Convert(Text, Script.Latin, Script.Devanagari), type) });
            writer.Commit();
        }
        var settings = new Mock<ISettingsService>();
        settings.SetupGet(s => s.Settings).Returns(new Settings { IndexDirectory = _path });
        var script = new Mock<IScriptService>();
        script.SetupGet(s => s.CurrentScript).Returns(Script.Latin);
        _service = new SearchService(NullLogger<SearchService>.Instance, new Mock<IIndexingService>().Object,
            script.Object, settings.Object);
    }

    public void Dispose()
    {
        _service.Dispose();
        try { System.IO.Directory.Delete(_path, recursive: true); } catch { }
    }

    [Theory]
    [InlineData("^dhammaṃ?$", "dhamma")]
    [InlineData("^dhammaā*ssa", "dhammassa")]
    [InlineData("^dhammaā{0,1}ssa", "dhammassa")]
    [InlineData("^dhammā+ssa", "dhammāssa")]
    [InlineData("^d?kamma", "kamma")]
    [InlineData("^deva|kamma", "deva|kamma")]
    [InlineData("^deva|[(]|kamma", "deva|kamma")]
    [InlineData("^dhammaṃ(?#x)?$", "dhamma")]
    [InlineData("^de(va|vo)$", "deva")]
    [InlineData("^dhamma$", "dhamma")]
    public async Task Every_word_the_results_list_has_hits_in_the_book(string pattern, string words)
    {
        var listed = (await _service.SearchAsync(new SearchQuery { QueryText = pattern, Mode = SearchMode.Regex }))
            .Terms.Select(t => t.Term).OrderBy(t => t, StringComparer.Ordinal).ToList();
        var hits = await _service.GetMultiWordPositionsAsync(BookFile, pattern, SearchMode.Regex, 1);
        var inBook = hits.Select(h => h.Single().Position).OrderBy(x => x);

        Assert.Equal(words.Split('|').Select(w => Any2Ipe.Convert(w)).OrderBy(t => t, StringComparer.Ordinal), listed);
        Assert.Equal(Text.Split(' ').Select((w, n) => (w, n)).Where(x => words.Split('|').Contains(x.w)).Select(x => x.n),
            inBook);
    }
}
