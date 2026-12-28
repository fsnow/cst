using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Services.LocalApi;
using CST.Avalonia.Tests.TestSupport;
using ModelContextProtocol.Client;
using Xunit;

namespace CST.Avalonia.Tests.Integration
{
    /// <summary>
    /// <c>POST /v1/source</c> and the MCP <c>open_source</c> tool over the assembled stack (#1188), with a
    /// recording stand-in for the PDF pane; and <c>navigate</c> taking the short book id. Shares the serial
    /// "LocalApiIntegration" collection like the navigate tests.
    /// </summary>
    [Collection("LocalApiIntegration")]
    public class SourceEndpointTests : IAsyncLifetime
    {
        private sealed class RecordingPresenter : ISourcePresenter
        {
            public readonly List<(string Book, Sources.SourceType Type, int PrintPage, int? PdfPage)> Opened = new();
            public readonly List<string?> Paths = new();
            public readonly List<int?> Volumes = new();
            public readonly List<string?> WindowIds = new();
            public readonly List<double?> Zooms = new();
            public readonly List<double?> Lefts = new();
            public IReadOnlyList<WindowInfo>? Windows = new List<WindowInfo>();

            public Task<IReadOnlyList<WindowInfo>?> ListWindowsAsync(CancellationToken ct) => Task.FromResult(Windows);

            public Task<SourcePresentResult> OpenAsync(string bookFileName, Sources.SourceType sourceType, int? volume,
                string? division, int printPage, int? pdfPage, string? sharePointPath, string? windowId,
                double? zoom, double? left, CancellationToken ct)
            {
                Opened.Add((bookFileName, sourceType, printPage, pdfPage));
                Volumes.Add(volume);
            Paths.Add(sharePointPath);
            WindowIds.Add(windowId);
            Zooms.Add(zoom);
            Lefts.Add(left);
                return Task.FromResult(new SourcePresentResult(true, LoadFinished: true, PdfPage: pdfPage ?? 30));
            }
        }

        private LocalApiTestServer _api = null!;
        private RecordingPresenter _pane = null!;
        private RecordingPresentationService _reader = null!;
        private bool _consent;

        public async Task InitializeAsync()
        {
            _pane = new RecordingPresenter();
            _reader = new RecordingPresentationService();
            _consent = true;
            _api = await LocalApiTestServer.StartAsync(
                presentation: _reader, isRemoteControlAllowed: () => _consent, sourcePresenter: _pane);
        }

        public async Task DisposeAsync() => await _api.DisposeAsync();

        private sealed record SourceBody(bool Presented, string? Error, string? BookId, string? Source, string? Pdf,
            List<string>? BooksInPdf, int? PdfPage, string? BookPage, string? Note);

        private async Task<(HttpStatusCode Status, SourceBody? Body)> PostAsync(object request)
        {
            using var http = _api.Http();
            var resp = await http.PostAsJsonAsync("/v1/source", request);
            return (resp.StatusCode, await resp.Content.ReadFromJsonAsync<SourceBody>());
        }

        private static string Stem(string fileName) => fileName[..fileName.IndexOf('.')];

        [Fact]
        public async Task Opens_a_pdf_page_by_short_id()
        {
            var (status, body) = await PostAsync(new { bookId = Stem(_api.MulaBook), pdfPage = 9 });

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.True(body!.Presented);
            Assert.Equal(_api.MulaBook, body.BookId);
            Assert.Equal(9, body.PdfPage);
            Assert.NotNull(body.Pdf);
            Assert.Contains(_api.MulaBook, body.BooksInPdf!);
            Assert.Equal(9, Assert.Single(_pane.Opened).PdfPage);
        }

        [Fact]
        public async Task Status_codes_match_navigate()
        {
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(new { bookId = "nosuchbook" })).Status);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await PostAsync(new { bookId = _api.MulaBook, page = "1", pdfPage = 1 })).Status);
            _consent = false;
            var (status, body) = await PostAsync(new { bookId = _api.MulaBook });
            Assert.Equal(HttpStatusCode.Forbidden, status);
            Assert.False(body!.Presented);
            Assert.Empty(_pane.Opened);
        }

        [Fact]
        public async Task An_unknown_key_is_refused_by_name()
        {
            using var http = _api.Http();
            var resp = await http.PostAsJsonAsync("/v1/source", new { bookId = _api.MulaBook, pdf_page = 3 });
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            Assert.Contains("pdf_page", await resp.Content.ReadAsStringAsync());
            Assert.Empty(_pane.Opened);
        }

        [Fact]
        public async Task Mcp_open_source_drives_the_same_pane()
        {
            var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = new System.Uri(_api.BaseUrl + "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + _api.Token },
            });
            await using var client = await McpClient.CreateAsync(transport);

            Assert.Contains(await client.ListToolsAsync(), t => t.Name == "open_source");
            var result = await client.CallToolAsync("open_source",
                new Dictionary<string, object?> { ["bookId"] = Stem(_api.MulaBook), ["source"] = "1957", ["page"] = "12" });

            Assert.NotEqual(true, result.IsError);
            var opened = Assert.Single(_pane.Opened);
            Assert.Equal((_api.MulaBook, Sources.SourceType.Burmese1957, 12), (opened.Book, opened.Type, opened.PrintPage));
        }

        [Fact]
        public async Task Opens_a_PDF_by_its_path()
        {
            var path = Sources.Inst.GetSource(_api.MulaBook, Sources.SourceType.Burmese1957)!.Path;
            var (status, body) = await PostAsync(new { pdf = path, pdfPage = 4 });

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(path, body!.Pdf);
            Assert.Contains(_api.MulaBook, body.BooksInPdf!);
            Assert.Equal(path, Assert.Single(_pane.Paths));

            Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(new { pdf = "../outside.pdf" })).Status);
        }

        [Fact]
        public async Task Windows_lists_the_tabs_and_navigate_passes_a_window_id_on()
        {
            _pane.Windows = new List<WindowInfo> { new("Book_1", "book", "t", true, false, BookId: _api.MulaBook) };
            using var http = _api.Http();
            var list = await http.GetFromJsonAsync<WindowsResponse>("/v1/windows");
            Assert.Equal("Book_1", Assert.Single(list!.Windows!).WindowId);

            var resp = await http.PostAsJsonAsync("/v1/navigate", new { bookId = _api.MulaBook, windowId = "Book_1" });
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("Book_1", Assert.Single(_reader.Requests).WindowId);

            _consent = false;
            Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/v1/windows")).StatusCode);
        }

        [Fact]
        public async Task Zoom_goes_in_with_a_source_and_comes_back_in_the_windows()
        {
            var (status, _) = await PostAsync(new { bookId = _api.MulaBook, pdfPage = 4, zoom = 122.4, left = -9.5 });
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(122.4, Assert.Single(_pane.Zooms));
            Assert.Equal(-9.5, Assert.Single(_pane.Lefts));

            _pane.Windows = new List<WindowInfo> { new("Pdf_1", "pdf", "t", true, false, Zoom: 122.4, Left: 28, VisiblePage: 5) };
            using var http = _api.Http();
            var list = await http.GetFromJsonAsync<WindowsResponse>("/v1/windows");
            Assert.Equal(122.4, Assert.Single(list!.Windows!).Zoom);
            Assert.Equal((28, 5), (list.Windows![0].Left, list.Windows![0].VisiblePage));
        }

        [Fact]
        public async Task Navigate_takes_the_short_book_id()
        {
            using var http = _api.Http();
            var resp = await http.PostAsJsonAsync("/v1/navigate", new { bookId = Stem(_api.MulaBook).ToUpperInvariant() });

            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal(_api.MulaBook, Assert.Single(_reader.Requests).Book.FileName);
        }
    }
}
