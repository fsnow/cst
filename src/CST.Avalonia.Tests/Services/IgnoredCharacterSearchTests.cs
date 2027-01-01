using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Search;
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
/// Search ignores hyphens inside words (#1172). [fsnow, 2026-12-02] "hyphen should be treated like intra-word
/// quotes. Hyphens are only used to make compounds clearer". A query can hold the curly quotes the text has
/// inside words, or straight apostrophes typed for them (#1183). Each search runs on a real index of the text below.
/// </summary>
public class IgnoredCharacterSearchTests : IDisposable
{
    private const string BookFile = "s0101m.mul.xml";

    // A hyphenated compound; the same compound whole; a word split over two lines; two words with a hyphen
    // between them; a hyphen before a word; a stop and an h on
    // either side of a hyphen (vak-hito); and words with curly quotes around and inside them, one after a bare consonant.
    private static readonly string Text =
        Deva("vicitta") + "-" + Deva("vāneyya") + "-" + Deva("vaṭaṃsakānaṃ") + " \u0964 "
        + Deva("vicittavāneyyavaṭaṃsakānaṃ") + " "
        + Deva("jana") + "- " + Deva("sukhaṃ") + " "
        + Deva("eko") + " - " + Deva("dve") + " "
        + "-" + Deva("kāro") + " "
        + Deva("vak") + "-" + Deva("hito") + " "
        + "\u2018\u2018" + Deva("bhavissatī") + "\u2019\u2019" + Deva("ti") + " "
        + "\u201C" + Deva("vakkhāmī") + "\u201D" + Deva("ti") + " "
        + Deva("yad") + "\u2019\u2019" + Deva("ti");

    private readonly string _path = Path.Combine(Path.GetTempPath(), "cst-hyphen-" + Guid.NewGuid().ToString("N"));
    private readonly SearchService _service;

    public IgnoredCharacterSearchTests()
    {
        System.IO.Directory.CreateDirectory(_path);
        using (var dir = FSDirectory.Open(_path))
        using (var analyzer = new DevaXmlAnalyzer(LuceneVersion.LUCENE_48))
        using (var writer = new IndexWriter(dir, new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer)))
        {
            var type = new FieldType(TextField.TYPE_NOT_STORED)
                { IndexOptions = IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS };
            writer.AddDocument(new Document
                { new StringField("file", BookFile, Field.Store.YES), new Field("text", Text, type) });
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

    private static string Deva(string latin) => ScriptConverter.Convert(latin, Script.Latin, Script.Devanagari);

    private Task<SearchResult> Search(string query, SearchMode mode) =>
        _service.SearchAsync(new SearchQuery { QueryText = query, Mode = mode });

    [Theory]
    [InlineData("vicittavāneyyavaṭaṃsakānaṃ", SearchMode.Exact)]
    [InlineData("vicitta-vāneyya-vaṭaṃsakānaṃ", SearchMode.Exact)]
    [InlineData("vicitta-vāneyyavaṭaṃsakānaṃ", SearchMode.Exact)]
    [InlineData("vicittavān*", SearchMode.Wildcard)]
    [InlineData("vicitta-vān*", SearchMode.Wildcard)]
    [InlineData("*-vaṭaṃsakānaṃ", SearchMode.Wildcard)]
    [InlineData("^vicitta[j-v]āneyya", SearchMode.Regex)]   // the hyphen of a range still means a range
    public async Task A_compound_is_one_word_with_and_without_its_hyphens(string query, SearchMode mode)
    {
        var result = await Search(query, mode);

        Assert.Equal(2, Assert.Single(result.Terms).TotalCount);
    }

    [Fact]
    public async Task A_Devanagari_query_with_hyphens_finds_the_compound()
    {
        var result = await Search(Text.Split(' ')[0], SearchMode.Exact);

        Assert.Equal(2, Assert.Single(result.Terms).TotalCount);
    }

    [Fact]
    public async Task The_highlight_covers_the_hyphenated_compound_in_full()
    {
        var hits = await _service.GetTermPositionsAsync(BookFile, "vicitta-vāneyya-vaṭaṃsakānaṃ");

        Assert.Equal(new[] { Text.Split(' ')[0], Text.Split(' ')[2] },
            hits.Select(h => Text.Substring(h.StartOffset, h.EndOffset - h.StartOffset)));
    }

    [Theory]
    [InlineData("kāro", "kāro")]                // "-kāro": the highlight leaves the hyphen out
    [InlineData("jana", "jana")]                // "jana-" at a line's end stays a word of its own
    public async Task A_hyphen_at_the_edge_of_a_word_is_not_highlighted(string word, string highlighted)
    {
        var hit = Assert.Single(await _service.GetTermPositionsAsync(BookFile, word));

        Assert.Equal(Deva(highlighted), Text.Substring(hit.StartOffset, hit.EndOffset - hit.StartOffset));
    }

    [Theory]
    [InlineData("\"eko dve\"")]
    [InlineData("\"eko - dve\"")]
    [InlineData("eko - dve")]
    public async Task A_hyphen_between_words_is_not_a_word(string query)
    {
        Assert.Single(await _service.GetMultiWordPositionsAsync(BookFile, query, SearchMode.Exact, 1));
    }

    [Fact]
    public async Task A_hyphenated_word_is_found_inside_a_phrase()
    {
        var hits = await _service.GetMultiWordPositionsAsync(
            BookFile, "\"vicitta-vāneyya-vaṭaṃsakānaṃ vicittavāneyyavaṭaṃsakānaṃ\"", SearchMode.Exact, 1);

        Assert.Equal(2, Assert.Single(hits).Count);
    }

    [Fact]
    public async Task Letters_a_hyphen_keeps_apart_stay_two_letters()
    {
        // Without its hyphen before the conversion, Latin "vak-hito" would be read as va + kh + ito.
        Assert.Single((await Search("vak-hito", SearchMode.Exact)).Terms);
        Assert.Empty((await Search("vakhito", SearchMode.Exact)).Terms);
    }

    [Theory]
    [InlineData("bhavissatī[\u2019\u201D]*ti")]
    [InlineData("^bhavissatī[\u2019]{0,2}ti$")]
    [InlineData("bhavissatī\u2019?ti")]
    [InlineData("bhavissatī\u2019*ti")]
    [InlineData("bhavissatī\\\u2019*ti")]
    [InlineData("bhavissat[^]\u2019]ti")]
    public async Task A_regex_with_curly_quotes_still_works(string pattern)
    {
        Assert.Equal(Any2Ipe.Convert("bhavissatīti"), Assert.Single((await Search(pattern, SearchMode.Regex)).Terms).Term);
    }

    [Fact]
    public void A_quantifier_after_a_quote_in_a_regex_does_not_move_to_the_letter_before()
    {
        Assert.Equal("ab(?:)?c[\u2019]d", MultiWordSearch.StripIgnored("ab\u2019?c[\u2019]d", SearchMode.Regex));
    }

    [Theory]
    [InlineData("\u2019", "")]
    [InlineData("a\u2019b", "ab")]
    [InlineData("a\u2019\\\u201D+b", "a(?:)+b")]
    [InlineData("(\u2018|\u201D)+a", "(|)+a")]
    [InlineData("a\\[\u2019b", "a\\[b")]
    [InlineData("a'?b'c", "a(?:)?bc")]
    [InlineData("(?'x'a')b", "(?'x'a)b")]     // the apostrophes of a group name stay
    public void A_regex_loses_its_quotes(string pattern, string expected)
    {
        Assert.Equal(expected, MultiWordSearch.StripIgnored(pattern, SearchMode.Regex));
    }

    [Theory]
    [InlineData("eko \u2019 dve")]
    [InlineData("\u2018\u2018 eko dve")]
    public async Task A_curly_quote_standing_alone_in_a_regex_is_not_a_word(string query)
    {
        var hit = Assert.Single(await _service.GetMultiWordPositionsAsync(BookFile, query, SearchMode.Regex, 1));

        Assert.Equal(2, hit.Count);
        Assert.Empty((await Search("\u2019", SearchMode.Regex)).Terms);
    }

    [Theory]
    [InlineData("bhavissatīti")]
    [InlineData("bhavissatī'ti")]
    [InlineData("bhavissatī\u2019\u2019ti")]
    [InlineData("\u2018\u2018bhavissatī\u2019\u2019ti")]
    [InlineData("vakkhāmī\u201Dti")]
    [InlineData("\u201Cvakkhāmī\u201Dti")]
    [InlineData("yad\u2019\u2019ti")]
    public async Task A_word_with_its_quotes_is_found(string word)
    {
        // As typed in Latin, and as copied from a Devanagari or Thai book.
        foreach (var script in new[] { Script.Latin, Script.Devanagari, Script.Thai })
        {
            var copied = ScriptConverter.Convert(word, Script.Latin, script);
            Assert.Equal(1, Assert.Single((await Search(copied, SearchMode.Exact)).Terms).TotalCount);
            Assert.Single((await Search("*" + copied + "*", SearchMode.Wildcard)).Terms);
            Assert.Single((await Search("^" + copied + "$", SearchMode.Regex)).Terms);
            Assert.Single(await _service.GetTermPositionsAsync(BookFile, copied));
        }
    }

    [Fact]
    public async Task Only_straight_quotes_mark_a_phrase()
    {
        // eko and bhavissatīti are near each other but not adjacent.
        Assert.Empty(await _service.GetMultiWordPositionsAsync(BookFile, "\"eko bhavissatīti\"", SearchMode.Exact, 10));
        Assert.Single(await _service.GetMultiWordPositionsAsync(BookFile, "\u201Ceko bhavissatīti\u201D", SearchMode.Exact, 10));
    }

    [Fact]
    public async Task A_query_of_only_a_hyphen_finds_nothing()
    {
        Assert.Empty((await Search("-", SearchMode.Exact)).Terms);
    }

    [Fact]
    public async Task Suggestions_ignore_a_hyphen_in_the_prefix()
    {
        Assert.Single(await _service.GetAllTermsAsync("vicitta-vā", 10));
    }

    [Theory]
    [InlineData(SearchMode.Exact, "ab c")]
    [InlineData(SearchMode.Wildcard, "ab c")]
    [InlineData(SearchMode.Regex, "a-b c")]
    public void StripIgnored_leaves_the_hyphens_of_a_regex(SearchMode mode, string expected)
    {
        Assert.Equal(expected, MultiWordSearch.StripIgnored("a-b c", mode));
    }
}
