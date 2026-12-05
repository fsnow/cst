using System;
using System.IO;
using CST.Avalonia.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>
/// The PDF cache's backstop (#1188): a SharePoint path can now come from the local API, so whatever it holds, the
/// cached file must land inside the cache folder. The API refuses such paths first; this holds without it.
/// </summary>
public class PdfCacheContainmentTests : IDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"cst-cache-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_cache)) Directory.Delete(_cache, recursive: true);
    }

    private SharePointService Service() => new(NullLogger<SharePointService>.Instance, _cache);

    [Theory]
    [InlineData("01 - Burmese-CST/1957 edition/x.pdf")]
    [InlineData("a/x..y.pdf")]
    public void A_path_inside_the_library_maps_inside_the_cache(string path) =>
        Assert.StartsWith(Path.GetFullPath(_cache) + Path.DirectorySeparatorChar, Service().GetLocalPdfPath(path));

    [Theory]
    [InlineData("../x.pdf")]
    [InlineData("a/../../x.pdf")]
    [InlineData("/etc/x.pdf")]
    public void A_path_that_would_leave_the_cache_throws(string path) =>
        Assert.Throws<ArgumentException>(() => Service().GetLocalPdfPath(path));
}
