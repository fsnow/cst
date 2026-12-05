using System.Linq;
using CST.Avalonia.Services.LocalApi;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>
/// The local API takes a book's file name or the part left of its first dot (#1188). [fsnow, 2026-12-05] "let's
/// also modify navigate to take the left-of-dot ID".
/// </summary>
public class BookIdsTests
{
    [Fact]
    public void Every_stem_names_one_book() =>
        // A short id is only an id while no two file names share the part before the dot.
        Assert.Empty(Books.Inst.GroupBy(b => BookIds.Stem(b.FileName)).Where(g => g.Count() > 1).Select(g => g.Key));

    [Theory]
    [InlineData("s0101m.mul.xml")]
    [InlineData("s0101m")]
    [InlineData("S0101M")]
    [InlineData(" s0101m ")]
    public void The_file_name_and_its_stem_both_find_the_book(string id) =>
        Assert.Equal("s0101m.mul.xml", BookIds.Find(id)?.FileName);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("s0101")]      // a prefix of a stem is not a stem
    [InlineData("s0101m.mul")]
    public void Anything_else_finds_nothing(string? id) => Assert.Null(BookIds.Find(id));
}
