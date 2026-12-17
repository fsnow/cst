using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Services.Ai;
using CST.Avalonia.Tests.TestSupport;
using Xunit;

namespace CST.Avalonia.Tests.Integration;

/// <summary>
/// <c>POST /v1/ai/context-preview</c> against the assembled server. The refusals carry the weight here: the
/// endpoint's whole safety argument is that it never answers when the app cannot say what the user is looking
/// at, and a preview that succeeded where the real invocation would fail would be showing a fiction. (#593)
/// </summary>
[Collection("LocalApiIntegration")]
public class ContextPreviewEndpointTests
{
    /// <summary>A reader that reports whatever the test wants — the real one reads the live dock.</summary>
    private sealed class FakeReaderState : IReaderStateService
    {
        private readonly ReaderStateResult _result;

        internal FakeReaderState(ReaderStateResult result) => _result = result;

        internal ReaderFocusSignal? AskedWith { get; private set; }

        public Task<ReaderStateResult> GetCurrentAsync(
            ReaderFocusSignal focus = ReaderFocusSignal.None, CancellationToken ct = default)
        {
            AskedWith = focus;
            return Task.FromResult(_result);
        }
    }

    /// <summary>
    /// Records what it was asked for and returns a canned bundle. It RETURNS rather than throws deliberately:
    /// an earlier version threw, which meant every test drove the endpoint's unhandled-exception path without
    /// asserting a status — so the worst behaviour on the route was the one the suite exercised most.
    /// </summary>
    private sealed class RecordingBundler : IAiContextBundler
    {
        private readonly Exception? _throw;

        internal RecordingBundler(Exception? toThrow = null) => _throw = toThrow;

        internal AiContextRequest? LastRequest { get; private set; }

        public Task<AiContextBundle> BuildAsync(AiContextRequest request, CancellationToken ct = default)
        {
            LastRequest = request;
            if (_throw is not null) throw _throw;

            var passage = new CST.Tools.PassageResult(
                request.BookId, "paragraph 5 (dn1)", "appam\u0101do amatapada\u1E41",
                Array.Empty<CST.Search.SnippetPageRef>(), 5, "dn1", null, null, 0,
                Array.Empty<CST.Search.ApparatusNote>());

            return Task.FromResult(new AiContextBundle(
                request.Task, request.OutputLanguage, request.UserQuestion, passage,
                Selection: null,
                Lemmas: Array.Empty<LemmaEntry>(),
                Book: new BookContext(request.BookId, "D\u012Bghanik\u0101ya", Pitaka.Sutta, CommentaryLevel.Mula),
                Citation: new CitationRef(request.BookId, "D\u012Bghanik\u0101ya", "paragraph 5 (dn1)",
                    Array.Empty<CST.Search.SnippetPageRef>()),
                Provenance: new Provenance("test", null),
                Budget: new BudgetReport(Array.Empty<BundlePart>(), 42, ParagraphsCovered: 3)));
        }
    }

    private static ReaderStateResult Reading(string bookId, int paragraph, string? selection = null) =>
        ReaderStateResult.Ok(new ReaderState(bookId, paragraph, selection));

    private static async Task<HttpResponseMessage> PreviewAsync(
        LocalApiTestServer server, object body)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", server.Token);
        return await http.PostAsJsonAsync($"{server.BaseUrl}/v1/ai/context-preview", body);
    }

    [Fact]
    public async Task No_book_open_is_refused_rather_than_answered()
    {
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: new RecordingBundler(),
            readerState: new FakeReaderState(ReaderStateResult.Fail(ReaderStateProblem.NoBookOpen)));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("no-book-open", body.RootElement.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task An_unknown_reading_position_is_refused_rather_than_read_from_the_book_start()
    {
        // The dangerous one. AiContextRequest.Reference is nullable and a null reference reads from the START
        // of the book, so falling through here would produce a confident, app-cited answer about a passage the
        // user is not looking at — with nothing to indicate it.
        var bundler = new RecordingBundler();
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: bundler,
            readerState: new FakeReaderState(ReaderStateResult.Fail(ReaderStateProblem.PositionUnknown)));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("position-unknown", body.RootElement.GetProperty("reason").GetString());

        // Nothing was even attempted — the refusal is upstream of the bundler.
        Assert.Null(bundler.LastRequest);
    }

    [Fact]
    public async Task A_book_without_paragraph_numbers_is_previewed_at_its_page()
    {
        // #1193: the reader places such a book by its page, and the preview builds from that page rather than
        // refusing it as an unknown position for good.
        var bundler = new RecordingBundler();
        var page = new CST.Navigation.NavigationReference.Page(CST.Navigation.PageEdition.Myanmar, 23, 0);
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: bundler,
            readerState: new FakeReaderState(ReaderStateResult.Ok(
                new ReaderState("e0901n.nrf.xml", Paragraph: null, SelectionText: null, Page: page))));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(page, bundler.LastRequest!.Reference);
    }

    [Fact]
    public async Task A_book_with_neither_paragraph_numbers_nor_page_breaks_is_previewed_at_its_verse()
    {
        // #1193: such a book used to be refused as having no position markers; the reader now places it by
        // the verse the app numbers it by, and the preview builds from that verse.
        var bundler = new RecordingBundler();
        var verse = new CST.Navigation.NavigationReference.Verse(14, 2);
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: bundler,
            readerState: new FakeReaderState(ReaderStateResult.Ok(
                new ReaderState("e0701n.nrf.xml", Paragraph: null, SelectionText: null, Verse: verse))));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(verse, bundler.LastRequest!.Reference);
    }

    [Fact]
    public async Task A_book_with_nothing_to_place_it_by_is_refused_as_not_worth_retrying()
    {
        // No installed book reaches this (#1193); a future one must not be told to retry for good.
        var bundler = new RecordingBundler();
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: bundler,
            readerState: new FakeReaderState(ReaderStateResult.Fail(ReaderStateProblem.NoPositionMarkers)));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("no-position-markers", body.RootElement.GetProperty("reason").GetString());
        Assert.Null(bundler.LastRequest);
    }

    [Fact]
    public async Task An_unknown_task_is_a_bad_request()
    {
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: new RecordingBundler(),
            readerState: new FakeReaderState(Reading("s0101m.mul.xml", 5)));

        var response = await PreviewAsync(server, new { task = "interpretive-dance" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("unknown-task", body.RootElement.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task The_bundle_is_built_from_live_reader_state_not_from_the_request_body()
    {
        // The design decision the endpoint exists to embody: the caller supplies only what the USER chooses.
        // Book, position and selection are read from the app, so the preview exercises the real input path.
        var bundler = new RecordingBundler();
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: bundler,
            readerState: new FakeReaderState(Reading("s0101m.mul.xml", 271, "appamādo")));

        var response = await PreviewAsync(server, new { task = "grammar", userQuestion = "how is this formed?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var request = bundler.LastRequest!;
        Assert.Equal(AiTask.Grammar, request.Task);
        Assert.Equal("how is this formed?", request.UserQuestion);
        Assert.Equal("s0101m.mul.xml", request.BookId);
        Assert.Equal("appamādo", request.SelectionText);
        Assert.Equal(
            271,
            Assert.IsType<CST.Navigation.NavigationReference.Paragraph>(request.Reference).Number);
    }

    [Fact]
    public async Task The_endpoint_requires_the_bearer_token_like_every_other_data_route()
    {
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: new RecordingBundler(),
            readerState: new FakeReaderState(Reading("s0101m.mul.xml", 5)));

        using var http = new HttpClient();
        var response = await http.PostAsJsonAsync(
            $"{server.BaseUrl}/v1/ai/context-preview", new { task = "explain" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_route_is_absent_when_surface_B_is_not_wired()
    {
        // Consistent with /v1/passage and the lemma routes: an unwired capability has no endpoint rather than
        // an endpoint that errors.
        await using var server = await LocalApiTestServer.StartAsync();

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_readable_position_returns_the_bundle()
    {
        // The happy path. Without this, an implementation that 500s on success passes every other test here.
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: new RecordingBundler(),
            readerState: new FakeReaderState(Reading("s0101m.mul.xml", 5)));

        var response = await PreviewAsync(server, new { task = "explain", userQuestion = "what is this about?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;

        Assert.Equal("s0101m.mul.xml", root.GetProperty("citation").GetProperty("bookId").GetString());
        Assert.Equal("paragraph 5 (dn1)", root.GetProperty("citation").GetProperty("normalizedReference").GetString());
        Assert.Equal("what is this about?", root.GetProperty("userQuestion").GetString());
        Assert.Equal(3, root.GetProperty("budget").GetProperty("paragraphsCovered").GetInt32());
    }

    [Fact]
    public async Task A_multi_book_volume_is_refused_rather_than_guessed_at()
    {
        // Paragraph numbering restarts per sub-book. When the reader cannot report the section a paragraph is in,
        // a bare number would resolve to the FIRST sub-book carrying it — a confident answer about a different
        // passage. (No installed Multi volume has such a paragraph today; the refusal stays for one that does.)
        var bundler = new RecordingBundler();
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: bundler,
            readerState: new FakeReaderState(ReaderStateResult.Fail(ReaderStateProblem.AmbiguousInMultiBook)));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ambiguous-multi-book", body.RootElement.GetProperty("reason").GetString());
        Assert.Null(bundler.LastRequest);
    }

    [Fact]
    public async Task Two_active_book_windows_are_refused_rather_than_picked_between()
    {
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: new RecordingBundler(),
            readerState: new FakeReaderState(ReaderStateResult.Fail(ReaderStateProblem.AmbiguousBookWindow)));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ambiguous-book-window", body.RootElement.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task An_unreadable_passage_answers_409_rather_than_a_bare_500()
    {
        // Reachable on ordinary data, not just bugs: a ranged paragraph anchor (n="16-26") is not in the marker
        // index at all — 86 of the 217 books contain some — and a catalogued book whose XML never downloaded
        // behaves the same way. Every other route on this surface answers such states with shaped JSON.
        await using var server = await LocalApiTestServer.StartAsync(
            contextBundler: new RecordingBundler(new AiContextException("no passage text")),
            readerState: new FakeReaderState(Reading("s0101m.mul.xml", 16)));

        var response = await PreviewAsync(server, new { task = "explain" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("passage-unavailable", body.RootElement.GetProperty("reason").GetString());
    }
}
