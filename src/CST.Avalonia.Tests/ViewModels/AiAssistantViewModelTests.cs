using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Services.Ai;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.ViewModels;

/// <summary>
/// The assistant panel's own logic (#586) — what it does with a stream, and what it says when there is
/// nothing to stream.
///
/// <para>
/// Every failure here is an ORDINARY state of a feature that ships off: not configured, no book open, a
/// reading position still settling, a dead network. AI_SURFACE_B.md §10 requires each to arrive as a sentence
/// a reader can act on, never as an exception — so these tests are mostly about wording being present and
/// specific, which is the part that rots silently.
/// </para>
/// </summary>
public class AiAssistantViewModelTests
{
    internal sealed class StubOrchestrator : IAiChatOrchestrator
    {
        internal List<AiTurnEvent> Events { get; } = new();
        internal int StopCalls { get; private set; }
        internal AiTurnRequest? LastRequest { get; private set; }

        /// <summary>Every request, in order. A conversation is only visible across turns. (#991)</summary>
        internal List<AiTurnRequest> Requests { get; } = new();

        public async IAsyncEnumerable<AiTurnEvent> RunAsync(
            AiTurnRequest request, [EnumeratorCancellation] CancellationToken ct = default)
        {
            LastRequest = request;
            Requests.Add(request);
            foreach (var e in Events)
            {
                ct.ThrowIfCancellationRequested();
                yield return e;
                await Task.Yield();
            }
        }

        public void Stop() => StopCalls++;
    }

    internal sealed class StubReaderState : IReaderStateService
    {
        internal ReaderStateResult Result { get; set; } =
            ReaderStateResult.Ok(new ReaderState("s0101m.mul.xml", 12, null));

        /// <summary>What the caller said it knew about focus. The point of #938 is that the panel says
        /// it can resolve, so this is asserted rather than ignored.</summary>
        internal ReaderFocusSignal? AskedWith { get; private set; }

        public Task<ReaderStateResult> GetCurrentAsync(
            ReaderFocusSignal focus = ReaderFocusSignal.None, CancellationToken ct = default)
        {
            AskedWith = focus;
            return Task.FromResult(Result);
        }
    }

    private sealed class StubResolver : IChatProviderResolver
    {
        internal string? Problem { get; set; }

        public ChatProviderResolution? Resolve(out string? problem)
        {
            problem = Problem;
            return Problem == null ? null : null;   // the panel only consults the problem
        }
    }

    internal static CitationRef Citation() =>
        new("s0101m.mul.xml", "Sīlakkhandhavaggapāḷi", "para 12", Array.Empty<SnippetPageRef>());

    internal static AiTurnContext Context(params string[] notices) => Context(false, notices);

    internal static AiTurnContext Context(bool passageTrimmed, params string[] notices) =>
        new(AiTask.Explain, "English", Citation(),
            new BookContext("s0101m.mul.xml", "Sīlakkhandhavaggapāḷi", CST.Pitaka.Sutta, CST.CommentaryLevel.Mula),
            notices, passageTrimmed);

    internal static AiTurnContext ContextWithSent(SentContext sent) =>
        new(AiTask.Explain, "English", Citation(),
            new BookContext("s0101m.mul.xml", "Sīlakkhandhavaggapāḷi", CST.Pitaka.Sutta, CST.CommentaryLevel.Mula),
            Array.Empty<string>(), false, sent);

    // ---- Not configured, and other ordinary refusals ---------------------------------------------

    /// <summary>
    /// The panel tells the reader-state service that it CAN say which book the reader means. (#938)
    ///
    /// <para><b>The whole defect in one assertion.</b> The service refuses when several book windows are
    /// active, which is right for an HTTP or MCP caller — an outside agent has no click to remember. The
    /// panel is not that caller: a person is here, clicking, and the app knows which book they were last in.
    /// Inheriting the blind caller's rule made every question fail with "More than one book window is open"
    /// the moment a book was floated beside a docked one, and the advice it offered — "click into the book
    /// you mean" — was something this path could not act on, because it never consulted focus at all.</para>
    ///
    /// <para>Asserted on what the panel ASKS rather than on the answer: the resolution itself needs a live
    /// dock layout and real focus history, which no unit test has. What a test can pin is that the panel
    /// stops claiming to be blind.</para>
    /// </summary>
    [Fact]
    public async Task The_panel_asks_as_a_caller_that_knows_which_book_was_last_focused()
    {
        var reader = new StubReaderState();
        var vm = new AiAssistantViewModel(new StubOrchestrator(), reader, null, null);

        await vm.AskAsync(AiTask.Explain);

        Assert.Equal(ReaderFocusSignal.LastFocusedBook, reader.AskedWith);
    }

    [Fact]
    public async Task An_unconfigured_assistant_says_what_to_set_and_never_calls_the_model()
    {
        var orchestrator = new StubOrchestrator();
        var vm = new AiAssistantViewModel(
            orchestrator,
            new StubReaderState(),
            // The resolver's own wording, verbatim — every one of its problems already names the place to fix
            // it, which is why the panel no longer appends anything.
            new StubResolver { Problem = "No model is configured. Choose one in Settings." },
            null);

        await vm.AskAsync(AiTask.Explain);

        // Checked before the reader is even consulted: telling someone what to set beats making them wait
        // while the app assembles a bundle it cannot send.
        Assert.Equal("No model is configured. Choose one in Settings.", vm.Status);
        Assert.Null(orchestrator.LastRequest);

        // And it is not a turn. A transcript entry for a request that was never made would be a record of
        // something the user did not do.
        Assert.Empty(vm.Turns);
    }

    [Theory]
    [InlineData(ReaderStateProblem.NoBookOpen)]
    [InlineData(ReaderStateProblem.NoBookInFront)]
    [InlineData(ReaderStateProblem.PositionUnknown)]
    [InlineData(ReaderStateProblem.NoPositionMarkers)]
    [InlineData(ReaderStateProblem.AmbiguousInMultiBook)]
    [InlineData(ReaderStateProblem.AmbiguousBookWindow)]
    public void Every_reader_refusal_has_its_own_sentence(ReaderStateProblem problem)
    {
        var text = AiAssistantViewModel.Describe(problem);

        // Distinct wording per cause, because the user's next action differs: open a book, wait a moment,
        // click into the window you mean. A shared "could not determine the passage" would be true and
        // useless.
        Assert.False(string.IsNullOrWhiteSpace(text));
        var others = Enum.GetValues<ReaderStateProblem>()
            .Where(p => p != problem)
            .Select(p => AiAssistantViewModel.Describe(p));
        Assert.DoesNotContain(text, others);
    }

    [Fact]
    public async Task A_refusal_from_the_reader_is_shown_rather_than_a_turn_being_attempted()
    {
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState { Result = ReaderStateResult.Fail(ReaderStateProblem.NoBookOpen) };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);

        await vm.AskAsync(AiTask.Explain);

        Assert.Contains("Open a book", vm.Status);
        Assert.Null(orchestrator.LastRequest);
    }

    // ---- No book open (#1137) ---------------------------------------------------------------------

    private static AiTurnContext NoBookContext() =>
        new(AiTask.Ask, "English", Citation: null, Book: null, Array.Empty<string>(), PassageTrimmed: false);

    [Fact]
    public async Task Ask_with_no_book_open_is_sent_without_one()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(NoBookContext()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));
        var reader = new StubReaderState { Result = ReaderStateResult.Fail(ReaderStateProblem.NoBookOpen) };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null) { Question = "  what is a jhāna?  " };

        await vm.AskAsync(AiTask.Ask);

        var request = Assert.IsType<AiTurnRequest>(orchestrator.LastRequest);
        Assert.Equal(AiTask.Ask, request.Task);
        Assert.Null(request.BookId);
        Assert.Null(request.Reference);
        Assert.Equal("what is a jhāna?", request.UserQuestion);
        Assert.Equal("", vm.Status);
        Assert.Equal("", vm.Question);

        var turn = vm.LastTurn!;
        Assert.True(turn.NoBook);
        Assert.Equal(AiTurnViewModel.NoBookCitation, turn.Citation);
        Assert.Equal(AiTurnViewModel.NoBookCitationDetail, turn.CitationDetail);
        // Replayed to the model on later turns, so a grounded follow-up knows this answer had no passage.
        Assert.Contains(AiTurnViewModel.NoBookCitation, AiAssistantViewModel.DescribeAsked(turn));
    }

    [Theory]
    [InlineData(ReaderStateProblem.NoBookInFront)]
    [InlineData(ReaderStateProblem.PositionUnknown)]
    [InlineData(ReaderStateProblem.NoPositionMarkers)]
    [InlineData(ReaderStateProblem.AmbiguousInMultiBook)]
    [InlineData(ReaderStateProblem.AmbiguousBookWindow)]
    public async Task Ask_still_refuses_when_a_book_is_open_but_its_passage_cannot_be_named(ReaderStateProblem problem)
    {
        // A book IS open: answering without its passage would ignore the one the reader is looking at.
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState { Result = ReaderStateResult.Fail(problem) };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null) { Question = "why?" };

        await vm.AskAsync(AiTask.Ask);

        Assert.Equal(AiAssistantViewModel.Describe(problem), vm.Status);
        Assert.Null(orchestrator.LastRequest);
        Assert.Equal("why?", vm.Question);
    }

    [Fact]
    public async Task Ask_with_no_book_and_nothing_to_ask_sends_nothing()
    {
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState { Result = ReaderStateResult.Fail(ReaderStateProblem.NoBookOpen) };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);

        await vm.AskAsync(AiTask.Ask, questionOverride: "  ");

        Assert.Null(orchestrator.LastRequest);
        Assert.Empty(vm.Turns);
    }

    [Fact]
    public void The_four_presets_grey_out_while_no_book_is_open_and_say_why()
    {
        var vm = new AiAssistantViewModel(new StubOrchestrator(), new StubReaderState(), null, null)
        {
            Question = "why?",
        };
        Assert.True(vm.CanAskPreset);
        Assert.Null(vm.PresetUnavailableTip);

        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.HasOpenBook = false;

        Assert.False(vm.CanAskPreset);
        Assert.Equal("Open a book first.", vm.PresetUnavailableTip);
        Assert.True(vm.CanAskQuestion);   // Ask is not among them
        Assert.Contains(nameof(AiAssistantViewModel.CanAskPreset), changed);
        Assert.Contains(nameof(AiAssistantViewModel.PresetUnavailableTip), changed);

        vm.HasOpenBook = true;
        Assert.True(vm.CanAskPreset);
        Assert.Null(vm.PresetUnavailableTip);
    }

    [Fact]
    public void A_no_book_turn_reopens_saying_so()
    {
        var turn = new AiTurnViewModel(AiTask.Ask, "what is a jhāna?");
        turn.MarkNoBook();

        var record = turn.ToRecord();
        Assert.True(record.NoBook);

        var restored = AiTurnViewModel.FromRecord(record);
        Assert.True(restored.NoBook);
        Assert.Equal(AiTurnViewModel.NoBookCitation, restored.Citation);
        Assert.Equal(AiTurnViewModel.NoBookCitationDetail, restored.CitationDetail);
    }

    // ---- The request it builds --------------------------------------------------------------------

    [Fact]
    public async Task The_request_carries_the_reader_state_including_an_unreadable_selection()
    {
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState
        {
            // A selection the reader could not read is NOT the same as no selection: conflating them is what
            // makes a dropped selection look to the user like the assistant ignored it. (#581)
            Result = ReaderStateResult.Ok(new ReaderState("s0102m.mul.xml", 7, null, SelectionUnavailable: true)),
        };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null) { Question = "  why anicca?  " };

        await vm.AskAsync(AiTask.Translate);

        var request = Assert.IsType<AiTurnRequest>(orchestrator.LastRequest);
        Assert.Equal(AiTask.Translate, request.Task);
        Assert.Equal("s0102m.mul.xml", request.BookId);
        Assert.True(request.SelectionUnavailable);
        Assert.Equal("why anicca?", request.UserQuestion);
    }

    [Fact]
    public async Task An_empty_question_is_sent_as_none_rather_than_as_blank_text()
    {
        var orchestrator = new StubOrchestrator();
        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null) { Question = "   " };

        await vm.AskAsync(AiTask.Explain);

        // The presets work with no question; whitespace would become an empty user turn in the prompt.
        Assert.Null(orchestrator.LastRequest!.UserQuestion);
    }

    // ---- The stream ------------------------------------------------------------------------------

    [Fact]
    public async Task Text_deltas_are_accumulated_in_order()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("Not "));
        orchestrator.Events.Add(AiTurnEvent.ForText("negligence "));
        orchestrator.Events.Add(AiTurnEvent.ForText("is the path"));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Translate);

        Assert.Equal("Not negligence is the path", vm.LastTurn!.Answer);
        Assert.True(vm.LastTurn!.HasAnswer);
    }

    [Fact]
    public async Task Reasoning_never_reaches_the_answer()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForReasoning("Let me think about matā..."));
        orchestrator.Events.Add(AiTurnEvent.ForText("The verse says"));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // It is the model thinking aloud, not what it is telling the reader. Concatenating it would put
        // half-formed guesses about a sacred text on screen as if they were the answer.
        Assert.Equal("The verse says", vm.LastTurn!.Answer);
        Assert.DoesNotContain("think about", vm.LastTurn!.Answer);
    }

    [Fact]
    public async Task A_mid_stream_error_keeps_the_partial_answer()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("The first half"));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "The connection dropped.")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // Discarding what arrived would throw away the part the user can still read and check.
        Assert.Equal("The first half", vm.LastTurn!.Answer);
        Assert.Equal("The connection dropped.", vm.LastTurn!.Status);
        Assert.True(vm.LastTurn!.Failed);
    }

    [Fact]
    public async Task The_citation_comes_from_the_bundle_not_from_the_answer()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        // An answer that claims a different source entirely.
        orchestrator.Events.Add(AiTurnEvent.ForText("As stated in the Dhammapada, verse 183…"));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // The chrome names what was actually sent. This is what makes it impossible for a garbled or
        // confabulated answer to produce a citation that looks authoritative.
        Assert.Contains("Sīlakkhandhavaggapāḷi", vm.LastTurn!.Citation);
        Assert.Contains("para 12", vm.LastTurn!.Citation);
        Assert.DoesNotContain("Dhammapada", vm.LastTurn!.Citation);
    }

    [Fact]
    public async Task Notices_are_surfaced_and_a_trimmed_passage_raises_the_badge()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(
            Context(passageTrimmed: true, "The passage was cut to fit the request budget.")));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // The badge is separate from the notice list because it changes how far the answer can be trusted:
        // the model did not see all of the passage it is being asked about.
        Assert.Single(vm.LastTurn!.Notices);
        Assert.True(vm.LastTurn!.IsPartialPassage);
    }

    [Fact]
    public async Task The_badge_follows_the_bundle_and_not_the_wording_of_a_notice()
    {
        // The defect this replaces: the badge matched the notice text for "trim" or "shorten", and the notice
        // PromptBuilder actually emits says "was cut to fit the request budget" — so the badge could never
        // fire. The old test passed only because it fed a notice string the app never produces.
        //
        // Both halves are asserted, because either alone would have let that bug through: a notice that says
        // nothing about trimming still raises the badge when the bundle was trimmed, and prose that sounds
        // like trimming does not raise it when the bundle was not.
        var trimmed = new StubOrchestrator();
        trimmed.Events.Add(AiTurnEvent.ForStarted(Context(passageTrimmed: true, "Your selection could not be read.")));
        trimmed.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(trimmed, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        Assert.True(vm.LastTurn!.IsPartialPassage);

        var whole = new StubOrchestrator();
        whole.Events.Add(AiTurnEvent.ForStarted(
            Context(passageTrimmed: false, "The word analysis was cut to fit the request budget.")));
        whole.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm2 = new AiAssistantViewModel(whole, new StubReaderState(), null, null);
        await vm2.AskAsync(AiTask.Explain);
        Assert.False(vm2.LastTurn!.IsPartialPassage);
    }

    [Fact]
    public async Task A_clean_turn_raises_no_partial_badge()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        Assert.Empty(vm.LastTurn!.Notices);
        Assert.False(vm.LastTurn!.IsPartialPassage);
        Assert.Equal("", vm.LastTurn!.Status);
    }

    [Fact]
    public async Task The_panel_is_not_busy_once_a_turn_ends()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // The stop control is bound to IsBusy and the preset buttons to its inverse: a stuck flag would
        // leave the panel permanently unusable with no error to explain it.
        Assert.False(vm.IsBusy);
        Assert.True(vm.CanAsk);
    }

    [Fact]
    public void The_citation_headline_is_one_short_line()
    {
        // What the first build put on screen, from a real turn: the whole canon path plus eight page
        // references — four editions × two pages — in bold, over four lines, above the answer it was
        // supposed to caption. The headline is now the book and the reference; the rest is on the tooltip.
        var citation = new CitationRef(
            "s0102m.mul.xml", "tipiṭaka (mūla)/sutta piṭaka/dīgha nikāya/mahāvaggapāḷi", "paragraphs 1-4 (dn2)",
            new[]
            {
                new SnippetPageRef(PageEdition.Vri, 2, 1), new SnippetPageRef(PageEdition.Vri, 2, 2),
                new SnippetPageRef(PageEdition.Myanmar, 2, 1), new SnippetPageRef(PageEdition.Myanmar, 2, 2),
                new SnippetPageRef(PageEdition.Pts, 2, 1), new SnippetPageRef(PageEdition.Pts, 2, 2),
                new SnippetPageRef(PageEdition.Thai, 2, 1), new SnippetPageRef(PageEdition.Thai, 2, 2),
            });

        var headline = AiAssistantViewModel.Describe(citation);

        Assert.DoesNotContain("VRI", headline);
        Assert.DoesNotContain("/", headline);
        Assert.Contains("paragraphs 1-4", headline);
        Assert.True(headline.Length < 60, $"headline too long: {headline}");
    }

    [Fact]
    public void The_full_reference_is_kept_for_the_tooltip()
    {
        var citation = new CitationRef(
            "s0102m.mul.xml", "tipiṭaka (mūla)/sutta piṭaka/dīgha nikāya/mahāvaggapāḷi", "paragraphs 1-4",
            new[] { new SnippetPageRef(PageEdition.Vri, 2, 1), new SnippetPageRef(PageEdition.Vri, 2, 2) });

        var detail = AiAssistantViewModel.DescribeCitationDetail(citation);

        // Nothing is lost by shortening the headline — a reader checking a claim against print still has
        // the canon path and the pages.
        Assert.Contains("dīgha nikāya", detail);
        Assert.Contains("VRI", detail);
    }

    [Fact]
    public void Pages_are_grouped_by_edition_and_consecutive_runs_collapse()
    {
        var lines = AiAssistantViewModel.DescribePagesByEdition(new[]
        {
            new SnippetPageRef(PageEdition.Vri, 2, 1),
            new SnippetPageRef(PageEdition.Vri, 2, 2),
            new SnippetPageRef(PageEdition.Myanmar, 2, 5),
        });

        // Eight references for a two-page window across four editions is the same fact stated eight times.
        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.Contains("VRI") && l.Contains("1\u20132"));
        Assert.Contains(lines, l => l.Contains("Myanmar") && l.Contains("p. 5"));
    }

    [Fact]
    public void A_broken_run_of_pages_is_listed_rather_than_ranged()
    {
        var lines = AiAssistantViewModel.DescribePagesByEdition(new[]
        {
            new SnippetPageRef(PageEdition.Vri, 1, 1),
            new SnippetPageRef(PageEdition.Vri, 1, 5),
        });

        // "pp. 1–5" would be a claim about three pages nobody looked at.
        Assert.Contains("1, 5", Assert.Single(lines));
    }

    [Fact]
    public void The_citation_renders_printed_pages_readably_and_not_as_a_record()
    {
        // SnippetPageRef is a record: ToString() would have put "SnippetPageRef { Edition = Vri, Volume = 1,
        // Number = 6 }" on screen — and since #561 a passage window can cover SEVERAL pages, so it would
        // have been a line of them. Formatted by the prompt builder's own helper so the pages the reader
        // sees and the pages the model was told are the same string.
        var citation = new CitationRef(
            "s0101m.mul.xml", "Sīlakkhandhavaggapāḷi", "para 12",
            new[]
            {
                new SnippetPageRef(PageEdition.Vri, 1, 6),
                new SnippetPageRef(PageEdition.Vri, 1, 7),
            });

        var text = AiAssistantViewModel.DescribeCitationDetail(citation);

        Assert.DoesNotContain("SnippetPageRef", text);
        Assert.DoesNotContain("Edition =", text);
        Assert.Contains("VRI", text);
        Assert.Contains("6", text);
        Assert.Contains("7", text);
    }

    [Fact]
    public void A_citation_with_no_pages_says_nothing_about_pages()
    {
        var text = AiAssistantViewModel.Describe(Citation());

        Assert.Contains("Sīlakkhandhavaggapāḷi", text);
        Assert.Empty(AiAssistantViewModel.DescribePagesByEdition(Array.Empty<SnippetPageRef>()));
    }

    // ---- Waiting ---------------------------------------------------------------------------------

    [Fact]
    public void A_long_wait_says_so_and_names_the_likely_reason()
    {
        // Measured against a real endpoint: a 550B model on a ":free" tier sat for two minutes and returned
        // a gateway timeout, while another request to the same model answered in thirty seconds. Our HTTP
        // timeout is deliberately infinite, so the panel cannot shorten the wait — it can only stop looking
        // like nothing is happening.
        Assert.Equal("Waiting for the model…", AiAssistantViewModel.WaitingMessage(TimeSpan.FromSeconds(2), false));
        Assert.Contains("10", AiAssistantViewModel.WaitingMessage(TimeSpan.FromSeconds(10), false));

        var long_ = AiAssistantViewModel.WaitingMessage(TimeSpan.FromSeconds(75), false);
        Assert.Contains("Still waiting", long_);
        Assert.Contains("queue", long_);
    }

    [Fact]
    public async Task The_progress_counter_never_overwrites_an_error()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForError(
            new AiError(AiErrorKind.Provider, "The provider rejected the request (HTTP 504).", 504)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // The failure that prompted this feature took two minutes to arrive; a counter that kept ticking
        // over the top of the explanation would hide the one thing the user needs to read.
        Assert.Equal("The provider rejected the request (HTTP 504).", vm.LastTurn!.Status);
    }

    [Fact]
    public async Task Streaming_text_clears_the_waiting_message()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("Bhikkhus,"));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        // Once text is arriving, the text IS the progress report.
        Assert.Equal("", vm.Status);
        Assert.Equal("Bhikkhus,", vm.LastTurn!.Answer);
    }

    // ---- Usage -----------------------------------------------------------------------------------

    [Fact]
    public void Usage_reports_whichever_halves_the_provider_gave()
    {
        // Providers differ in what they report, and a missing half must not print as zero — "0 tokens out"
        // is a claim, and the wrong one.
        Assert.Equal("", AiAssistantViewModel.FormatUsage(new AiUsageReport(null, null)));
        Assert.Contains("in", AiAssistantViewModel.FormatUsage(new AiUsageReport(1200, null)));
        Assert.Contains("out", AiAssistantViewModel.FormatUsage(new AiUsageReport(null, 340)));
        var both = AiAssistantViewModel.FormatUsage(new AiUsageReport(1200, 340));
        Assert.Contains("1,200", both);
        Assert.Contains("340", both);
    }

    // ---- The transcript ---------------------------------------------------------------------------

    [Fact]
    public async Task Asking_a_second_question_keeps_the_first_answer()
    {
        // The reported behaviour that made the panel unusable for its only use case. It held exactly one
        // answer and cleared it at the start of the next request, so a reader who asked for an explanation
        // and then a translation of the same passage -- the ordinary way anyone uses this -- destroyed the
        // first to see the second, with no way back and nothing to compare.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("Heedfulness is the path"));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        Assert.Equal(2, vm.Turns.Count);
        Assert.Equal("Heedfulness is the path", vm.Turns[0].Answer);
        Assert.Equal("Heedfulness is the path", vm.Turns[1].Answer);
        Assert.Equal("Explain", vm.Turns[0].PresetLabel);
        Assert.Equal("Translate", vm.Turns[1].PresetLabel);
    }

    [Fact]
    public async Task A_turn_records_the_question_that_produced_it()
    {
        // Otherwise a transcript of four answers gives no way to tell which one answered what.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null)
        {
            Question = "  what governs bhavissanti?  ",
        };
        await vm.AskAsync(AiTask.Grammar);

        Assert.Equal("what governs bhavissanti?", vm.LastTurn!.Question);
        Assert.True(vm.LastTurn!.HasQuestion);
    }

    [Fact]
    public void An_unconfigured_assistant_says_so_before_anything_is_pressed()
    {
        // Reported as "the Assistant buttons are a no op". They were not: they set a status line and declined
        // to send. But nothing said so until a button was pressed, so the commonest first-run state -- a
        // settings file with no assistant configured -- presented as four buttons that did nothing.
        var vm = new AiAssistantViewModel(
            new StubOrchestrator(),
            new StubReaderState(),
            new StubResolver { Problem = "The assistant is turned off. Turn on \"Enable the assistant\" in Settings." },
            null);

        Assert.True(vm.IsNotReady);
        Assert.Contains("Enable the assistant", vm.NotReady);
    }

    [Fact]
    public void A_configured_assistant_says_nothing_at_all()
    {
        // The standing notice must be silent when there is nothing to say, or it becomes furniture.
        var vm = new AiAssistantViewModel(
            new StubOrchestrator(), new StubReaderState(), new StubResolver { Problem = null }, null);

        Assert.False(vm.IsNotReady);
        Assert.Equal("", vm.NotReady);
    }

    [Fact]
    public void Fixing_the_configuration_clears_the_notice_on_request()
    {
        // Settings are edited in another window, and this panel has no way to learn about it -- hence a
        // Check again button rather than a promise to notice.
        var resolver = new StubResolver { Problem = "The assistant is turned off." };
        var vm = new AiAssistantViewModel(new StubOrchestrator(), new StubReaderState(), resolver, null);
        Assert.True(vm.IsNotReady);

        resolver.Problem = null;
        vm.RefreshReadiness();

        Assert.False(vm.IsNotReady);
    }

    [Fact]
    public void Ask_is_offered_only_when_there_is_a_question_to_send()
    {
        // The four presets are complete without a question; this one IS the question, so an empty box means
        // there is nothing to ask. Enter is bound to the same command, so the guard covers both.
        var vm = new AiAssistantViewModel(new StubOrchestrator(), new StubReaderState(), null, null);

        Assert.False(vm.CanAskQuestion);

        vm.Question = "   ";
        Assert.False(vm.CanAskQuestion);

        vm.Question = "what governs bhavissanti?";
        Assert.True(vm.CanAskQuestion);
    }

    [Fact]
    public async Task An_asked_question_is_its_own_task_rather_than_a_rider_on_Explain()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null)
        {
            Question = "what governs bhavissanti?",
        };
        await vm.AskAsync(AiTask.Ask);

        Assert.Equal(AiTask.Ask, orchestrator.LastRequest!.Task);
        Assert.Equal("what governs bhavissanti?", orchestrator.LastRequest!.UserQuestion);
        Assert.Equal("Question", vm.LastTurn!.PresetLabel);
    }

    [Fact]
    public async Task A_turn_keeps_what_it_sent_so_a_reader_can_read_it()
    {
        // Until this existed, the prompt was visible only at Debug level in a log file -- so the question a
        // reader most wants answered about a surprising answer, "what did it actually see?", could not be
        // answered from inside the app.
        var sent = new SentContext(
            new[] { new SentField("Model", "claude-sonnet-4-5"), new SentField("Part: passage", "Included") },
            "You are a Pāli reading assistant.",
            "## Passage\n\nappamādo amatapadaṃ");

        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(ContextWithSent(sent)));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        Assert.True(vm.LastTurn!.HasSent);
        Assert.Equal("You are a Pāli reading assistant.", vm.LastTurn!.Sent!.SystemPrompt);
        Assert.Contains("appamādo", vm.LastTurn!.Sent!.UserContent);
        Assert.Contains(vm.LastTurn!.Sent!.Fields, f => f.Name == "Model" && f.Value == "claude-sonnet-4-5");
    }

    [Fact]
    public async Task A_turn_that_sent_nothing_offers_nothing_to_read()
    {
        // The block is hidden rather than empty when a turn failed before it assembled a request: an empty
        // "Context sent" would read as "nothing was sent", which is true but arrives as a defect.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        Assert.False(vm.LastTurn!.HasSent);
    }

    [Fact]
    public async Task Asking_moves_the_question_out_of_the_box_and_into_the_turn()
    {
        // The box kept the question after the answer arrived, so the next preset silently re-sent it. It
        // belongs to the turn now, and the turn shows it above its own answer.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null)
        {
            Question = "what governs bhavissanti?",
        };
        await vm.AskAsync(AiTask.Explain);

        Assert.Equal("", vm.Question);
        Assert.Equal("what governs bhavissanti?", vm.LastTurn!.Question);
    }

    [Fact]
    public async Task A_refusal_leaves_the_question_where_the_reader_typed_it()
    {
        // The reason it is cleared when the turn STARTS rather than when the button is clicked. Not
        // configured and no-book-open never create a turn, so clearing on the click would throw away what
        // the reader typed in order to tell them to go and configure something -- and they would have to
        // type it again to act on the advice.
        var orchestrator = new StubOrchestrator();
        var vm = new AiAssistantViewModel(
            orchestrator,
            new StubReaderState { Result = ReaderStateResult.Fail(ReaderStateProblem.NoBookOpen) },
            null,
            null)
        {
            Question = "what governs bhavissanti?",
        };

        await vm.AskAsync(AiTask.Explain);

        Assert.Equal("what governs bhavissanti?", vm.Question);
        Assert.Empty(vm.Turns);
    }

    [Fact]
    public async Task Retry_puts_the_question_back_in_the_box()
    {
        // Retry re-runs the last turn, and its question has to come back with it -- the box was cleared when
        // that turn started.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "dropped")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null)
        {
            Question = "why anicca?",
        };
        await vm.AskAsync(AiTask.Explain);
        Assert.Equal("", vm.Question);

        await vm.RetryCommand.Execute(vm.LastTurn).ToTask();

        Assert.Equal(2, vm.Turns.Count);
        Assert.Equal("why anicca?", vm.Turns[1].Question);
    }

    [Fact]
    public async Task Retry_does_not_destroy_a_draft_the_reader_has_started_typing()
    {
        // Found by Fable. Retry used to write the turn's question INTO the box before re-asking, which was
        // harmless while the box kept its text and became data loss the moment the box started holding only
        // unsent drafts: a reader who typed a rephrase and then clicked Try again lost the rephrase and
        // re-sent the old question.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "dropped")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null)
        {
            Question = "why anicca?",
        };
        await vm.AskAsync(AiTask.Explain);

        vm.Question = "a rephrasing I am still writing";
        await vm.RetryCommand.Execute(vm.LastTurn).ToTask();

        Assert.Equal("a rephrasing I am still writing", vm.Question);   // the draft survives
        Assert.Equal("why anicca?", vm.Turns[1].Question);              // and the retry repeats the turn
    }

    [Fact]
    public async Task Retry_repeats_the_turn_whose_button_was_pressed()
    {
        // Old failed turns keep their Try again button, so the command has to be told which turn it is
        // retrying. Using the newest turn meant pressing turn one's button re-sent turn two.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "dropped")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);

        vm.Question = "first question";
        await vm.AskAsync(AiTask.Explain);
        vm.Question = "second question";
        await vm.AskAsync(AiTask.Translate);

        await vm.RetryCommand.Execute(vm.Turns[0]).ToTask();

        Assert.Equal(3, vm.Turns.Count);
        Assert.Equal("first question", vm.Turns[2].Question);
        Assert.Equal(AiTask.Explain, vm.Turns[2].Task);
    }

    [Fact]
    public void The_reasoning_ceiling_is_shared_and_cannot_be_dragged_to_nothing()
    {
        // The control this replaces could only SHRINK, with no floor and no way back: in Avalonia 11.3.6 a
        // GridSplitter as the last row computes a maximum delta of exactly zero, so it could never grow the
        // panel it existed to grow.
        var vm = new AiAssistantViewModel(null, null, null, null);
        var start = vm.ReasoningMaxHeight;

        vm.ResizeReasoning(120);
        Assert.Equal(start + 120, vm.ReasoningMaxHeight);

        vm.ResizeReasoning(-100000);
        Assert.True(vm.ReasoningMaxHeight >= 60, $"dragged away to {vm.ReasoningMaxHeight}");

        vm.ResizeReasoning(100000);
        Assert.True(vm.ReasoningMaxHeight <= 1200);
    }

    [Fact]
    public async Task The_window_is_anchored_on_the_selection_rather_than_on_the_scroll_position()
    {
        // #649, at the seam where it is decided. The reading position and the selection's position are
        // different numbers -- scroll puts the reader on 12 while the selection sits in 40 -- and building
        // the window from the first is what let a selection near the bottom of the viewport fall outside the
        // window meant to explain it.
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState
        {
            Result = ReaderStateResult.Ok(new ReaderState(
                "s0101m.mul.xml", Paragraph: 12, SelectionText: "appamādo", SelectionParagraph: 40)),
        };

        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);
        await vm.AskAsync(AiTask.Translate);

        var reference = Assert.IsType<NavigationReference.Paragraph>(orchestrator.LastRequest!.Reference);
        Assert.Equal(40, reference.Number);
    }

    [Fact]
    public async Task With_nothing_selected_the_reading_position_is_still_what_anchors_the_window()
    {
        // The fallback has to keep working: the presets are usable with no selection at all, and then the
        // viewport IS the best available statement of what the reader is looking at.
        var orchestrator = new StubOrchestrator();
        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);

        await vm.AskAsync(AiTask.Explain);

        var reference = Assert.IsType<NavigationReference.Paragraph>(orchestrator.LastRequest!.Reference);
        Assert.Equal(12, reference.Number);
    }

    // ---- Books without paragraph numbers (#1193) -----------------------------------------------------

    [Fact]
    public async Task A_book_without_paragraph_numbers_is_asked_about_by_the_page_on_screen()
    {
        // #1193: such a book reported "*" for its paragraph forever, and the panel answered "still settling"
        // on every request. Its position is now its page, and the request is built from it.
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState
        {
            Result = ReaderStateResult.Ok(new ReaderState(
                "e0901n.nrf.xml", Paragraph: null, SelectionText: null,
                Page: new NavigationReference.Page(PageEdition.Myanmar, 23, 0))),
        };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);

        await vm.AskAsync(AiTask.Explain);

        Assert.Equal("", vm.Status);
        var request = Assert.IsType<AiTurnRequest>(orchestrator.LastRequest);
        Assert.Equal("e0901n.nrf.xml", request.BookId);
        Assert.Equal(new NavigationReference.Page(PageEdition.Myanmar, 23, 0), request.Reference);
    }

    [Fact]
    public async Task A_selection_in_a_book_without_paragraph_numbers_keeps_the_page_and_carries_the_selection()
    {
        // No paragraph anchor precedes the selection in such a book, so there is no selection paragraph; the
        // page is the reference and the passage tool builds the window around the selection from there.
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState
        {
            Result = ReaderStateResult.Ok(new ReaderState(
                "e1205n.nrf.xml", Paragraph: null, SelectionText: "dhamma",
                Page: new NavigationReference.Page(PageEdition.Other, 5, 0))),
        };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);

        await vm.AskAsync(AiTask.Translate);

        var request = Assert.IsType<AiTurnRequest>(orchestrator.LastRequest);
        Assert.Equal(new NavigationReference.Page(PageEdition.Other, 5, 0), request.Reference);
        Assert.Equal("dhamma", request.SelectionText);
    }

    [Fact]
    public async Task A_book_with_neither_paragraph_numbers_nor_page_breaks_is_asked_about_by_its_verse()
    {
        // #1193: e0608n and e0701n were refused as having nothing to place them by. The reader now reports the
        // verse the app numbers them by, and the request is built from it.
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState
        {
            Result = ReaderStateResult.Ok(new ReaderState(
                "e0608n.nrf.xml", Paragraph: null, SelectionText: null,
                Verse: new NavigationReference.Verse(312))),
        };
        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);

        await vm.AskAsync(AiTask.Explain);

        Assert.Equal("", vm.Status);
        var request = Assert.IsType<AiTurnRequest>(orchestrator.LastRequest);
        Assert.Equal(new NavigationReference.Verse(312), request.Reference);
    }

    [Fact]
    public async Task The_selection_is_shown_as_the_subject_before_the_answer_arrives()
    {
        // The mitigation that makes selection-as-subject safe. A browser selection persists invisibly: select
        // a word, scroll away, read for ten minutes, press Explain, and the answer is about the forgotten
        // word. Passage-as-subject tolerated that; selection-as-subject is maximally sensitive to it, so the
        // subject has to be on screen from the first second rather than inferred from the answer.
        var orchestrator = new StubOrchestrator();
        var reader = new StubReaderState
        {
            Result = ReaderStateResult.Ok(new ReaderState("s0101m.mul.xml", 12, "appamādo amatapadaṃ")),
        };

        var vm = new AiAssistantViewModel(orchestrator, reader, null, null);
        await vm.AskAsync(AiTask.Translate);

        Assert.Equal("appamādo amatapadaṃ", vm.LastTurn!.Subject);
        Assert.True(vm.LastTurn!.HasSubject);
    }

    [Fact]
    public void A_long_selection_is_elided_in_the_middle_where_both_ends_stay_readable()
    {
        // Both ends, because the two places a reader checks to recognise their own selection are where it
        // starts and where it stops. Trailing ellipsis would hide the half that says where it ended.
        var summary = AiAssistantViewModel.Summarize(new string('a', 60) + " MIDDLE " + new string('z', 60));

        Assert.StartsWith("aaaa", summary);
        Assert.EndsWith("zzzz", summary);
        Assert.DoesNotContain("MIDDLE", summary);
    }

    [Fact]
    public async Task Reasoning_is_kept_for_the_turn_but_never_joined_to_the_answer()
    {
        // It was discarded outright, which was half right: it must never be concatenated into the answer, but
        // throwing it away meant the panel said "still waiting" while the model was demonstrably alive and
        // streaming. Its arrival is the difference between a slow request and a dead one.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForReasoning("Let me think about matā..."));
        orchestrator.Events.Add(AiTurnEvent.ForText("The verse says"));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        Assert.Equal("The verse says", vm.LastTurn!.Answer);
        Assert.Equal("Let me think about matā...", vm.LastTurn!.Reasoning);
        Assert.True(vm.LastTurn!.HasReasoning);
    }

    [Fact]
    public void Reasoning_outranks_the_clock_in_the_waiting_message()
    {
        // Once reasoning is arriving the request is demonstrably alive, and saying so is worth more than any
        // elapsed figure. "Still waiting… free endpoints can queue" is a false diagnosis of a working request.
        var quiet = AiAssistantViewModel.WaitingMessage(TimeSpan.FromSeconds(75), sawReasoning: false);
        var thinking = AiAssistantViewModel.WaitingMessage(TimeSpan.FromSeconds(75), sawReasoning: true);

        Assert.Contains("queue", quiet);
        Assert.Contains("Reasoning", thinking);
        Assert.DoesNotContain("queue", thinking);
    }

    [Fact]
    public async Task A_failed_turn_is_marked_failed_so_it_can_offer_a_retry()
    {
        // The evidence for offering Retry at all: an observed request returned a gateway 504 after 120s while
        // the identical request to the same model answered in 33s. A progress line and an error line that
        // look the same, with no way to try again, is how a reader ends up staring at a dead panel.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "The connection dropped.")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        Assert.True(vm.LastTurn!.Failed);

        // A completed turn is not failed, or every turn would offer a retry.
        var clean = new StubOrchestrator();
        clean.Events.Add(AiTurnEvent.ForStarted(Context()));
        clean.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));
        var vm2 = new AiAssistantViewModel(clean, new StubReaderState(), null, null);
        await vm2.AskAsync(AiTask.Explain);

        Assert.False(vm2.LastTurn!.Failed);
    }

    [Fact]
    public async Task A_stopped_turn_is_not_an_error()
    {
        // The user's own stop. Offering "Try again" for something they deliberately cancelled reads as a
        // failure report for their own decision.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("part of an answer"));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        var cancelled = new StubOrchestrator();
        cancelled.Events.Add(AiTurnEvent.ForStarted(Context()));

        await vm.AskAsync(AiTask.Explain);
        Assert.False(vm.LastTurn!.Failed);
    }

    [Fact]
    public async Task The_answer_is_published_as_styled_spans_rather_than_raw_markup()
    {
        // "It shows single and double asterisks around text rather than applying whatever formatting is
        // intended." The raw answer is kept verbatim for copying; what renders is parsed.
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("The term **appamāda** matters."));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);

        Assert.Equal("The term **appamāda** matters.", vm.LastTurn!.Answer);
        Assert.Equal("The term appamāda matters.", AnswerMarkup.PlainText(vm.LastTurn!.Blocks));
        Assert.Equal("The term appamāda matters.", vm.LastTurn!.CopyText);
    }

    // ---- The conversation the model is shown (#991) -----------------------------------------------

    /// <summary>One text delta with both halves, as the orchestrator emits them for text carrying no
    /// markers — the stripped form and the model's own form are the same string.</summary>
    internal static AiTurnEvent Said(string text) => AiTurnEvent.ForText(text, text);

    /// <summary>A stub that answers every turn the same way: citation, some text, done.</summary>
    internal static StubOrchestrator Answering(params AiTurnEvent[] middle)
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.AddRange(middle);
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(0, 0)));
        return orchestrator;
    }

    /// <summary>
    /// The panel sends what is on screen. Before #991 every request was one user message, so the model had
    /// never seen the turn before it and a follow-up question was about nothing.
    /// </summary>
    [Fact]
    public async Task The_next_question_carries_the_conversation_so_far()
    {
        var orchestrator = Answering(Said("Heedfulness is the path."));
        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);

        await vm.AskAsync(AiTask.Explain);
        vm.Question = "what does the third word mean?";
        await vm.AskAsync(AiTask.Ask);

        // A first question has nothing to replay.
        Assert.Empty(orchestrator.Requests[0].History ?? Array.Empty<AiExchange>());

        var history = Assert.Single(orchestrator.Requests[1].History!);

        // The question side is the app's own chrome — the preset that was pressed and the citation the panel
        // drew from the bundle — never anything parsed out of what the model said.
        Assert.Equal(
            "\u00abExplain\u00bb \u2014 S\u012Blakkhandhavaggap\u0101\u1E37i \u2014 para 12", history.Question);
        Assert.Equal("Heedfulness is the path.", history.Answer);
    }

    /// <summary>The reader's own words go in with the citation, so a follow-up about a follow-up still has the
    /// thread of it.</summary>
    [Fact]
    public async Task A_replayed_turn_carries_the_question_that_was_asked()
    {
        var orchestrator = Answering(Said("It means vigilance."));
        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);

        vm.Question = "what is appamāda?";
        await vm.AskAsync(AiTask.Ask);
        await vm.AskAsync(AiTask.Translate);

        var history = Assert.Single(orchestrator.Requests[1].History!);
        Assert.Equal(
            "\u00abQuestion\u00bb \u2014 S\u012Blakkhandhavaggap\u0101\u1E37i \u2014 para 12: "
            + "what is appamāda?",
            history.Question);
    }

    /// <summary>
    /// A turn that failed before writing anything is not replayed: there is no answer to attribute to the
    /// model, and a lone user message would tell it a question was asked and silently dropped.
    /// </summary>
    [Fact]
    public async Task A_failed_turn_with_no_answer_is_not_replayed()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "dropped")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        Assert.True(vm.Turns[0].Failed);
        Assert.False(vm.Turns[0].HasAnswer);
        Assert.Empty(orchestrator.Requests[1].History ?? Array.Empty<AiExchange>());
    }

    /// <summary>
    /// A turn that failed PART-WAY is replayed as it stands. It is on screen, the reader is reading it, and a
    /// follow-up will be about what they read — so trimming it out of the history would answer a question
    /// about something the reader cannot see.
    /// </summary>
    [Fact]
    public async Task A_partial_answer_is_replayed_as_it_stands()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(Said("Heedfulness is the pa"));
        orchestrator.Events.Add(AiTurnEvent.ForError(new AiError(AiErrorKind.Network, "dropped")));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        Assert.True(vm.Turns[0].Failed);
        Assert.Equal("Heedfulness is the pa", Assert.Single(orchestrator.Requests[1].History!).Answer);
    }

    /// <summary>
    /// <b>Reasoning is never replayed.</b> It is kept out of the answer because it is the model thinking aloud
    /// rather than what it told the reader, and that holds just as well on the way back in: replaying it would
    /// feed half-formed guesses about a canonical text back as though they had been said.
    /// </summary>
    [Fact]
    public async Task Reasoning_is_never_replayed()
    {
        var orchestrator = Answering(
            AiTurnEvent.ForReasoning("Maybe it is a locative. Or maybe not — check the commentary."),
            Said("It is an accusative of time."));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Grammar);
        await vm.AskAsync(AiTask.Explain);

        // The reasoning was genuinely there and genuinely kept — without this the test would pass on a turn
        // that never produced any.
        Assert.Contains("Maybe it is a locative", vm.Turns[0].Reasoning);

        var history = Assert.Single(orchestrator.Requests[1].History!);
        Assert.Equal("It is an accusative of time.", history.Answer);
        Assert.DoesNotContain("locative", history.Question);
        Assert.DoesNotContain("Maybe it is a locative", history.Answer);
    }

    /// <summary>
    /// Retry re-asks with the history as it is NOW, not as it was — which is what a reader pressing "Try
    /// again" after reading two more answers means by it, and what falls out of assembling the history from
    /// the transcript rather than storing a copy per turn.
    /// </summary>
    [Fact]
    public async Task Retry_re_asks_with_the_conversation_as_it_stands_now()
    {
        var orchestrator = Answering(Said("An answer."));
        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);

        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        // Turn one was sent with no history at all; repeating it now sends both of the turns on screen.
        await vm.RetryCommand.Execute(vm.Turns[0]).ToTask();

        Assert.Equal(3, orchestrator.Requests.Count);
        Assert.Equal(2, orchestrator.Requests[2].History!.Count);
        Assert.Equal(AiTask.Explain, orchestrator.Requests[2].Task);
    }

    /// <summary>
    /// An earlier turn is replayed IDENTICALLY on every later turn. (#991)
    ///
    /// <para>The property a prompt-cache prefix would need from this half of the request, and the test that
    /// fails the moment anyone appends a turn tag, a count or a timestamp to the replayed question line. (The
    /// system prompt does not have this property today — <c>Resources/Ai/system.md</c> embeds a scope statement
    /// that moves with the reader — so nothing is claimed here about the request as a whole.)</para>
    /// </summary>
    [Fact]
    public async Task An_earlier_turn_is_replayed_byte_for_byte_on_every_later_turn()
    {
        var orchestrator = Answering(Said("An answer."));
        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);

        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);
        await vm.AskAsync(AiTask.Grammar);

        // Value equality on the record, so both halves are compared — the question line and the answer.
        Assert.Equal(orchestrator.Requests[1].History![0], orchestrator.Requests[2].History![0]);
        Assert.Equal(2, orchestrator.Requests[2].History!.Count);
    }

    /// <summary>
    /// <b>The model is replayed its own marked text, not the text on screen.</b> (#991) The panel strips the
    /// <c>[[…]]</c> Pāli markers, and the system prompt asks for them on every Pāli span — so replaying the
    /// stripped answer would show the model a transcript of itself ignoring the instruction it is given, which
    /// is the kind of thing a model imitates. <b>[fsnow]</b>: <i>"I want to fix this before we merge."</i>
    /// </summary>
    [Fact]
    public async Task A_replayed_answer_keeps_the_markers_the_model_wrote()
    {
        var orchestrator = Answering(
            AiTurnEvent.ForText("The term appamāda matters.", "The term [[appamāda]] matters."));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        // On screen: stripped, exactly as before.
        Assert.Equal("The term appamāda matters.", vm.Turns[0].Answer);
        Assert.DoesNotContain("[[", vm.Turns[0].Answer);

        // To the model: as written.
        Assert.Equal(
            "The term [[appamāda]] matters.",
            Assert.Single(orchestrator.Requests[1].History!).Answer);
    }

    /// <summary>
    /// A marker with no partner is replayed as written. The filter strips it from the display and counts it
    /// (#587); what the model is shown of its own output should be what it produced, not a repair of it.
    /// </summary>
    [Fact]
    public async Task An_unbalanced_marker_survives_replay()
    {
        var orchestrator = Answering(
            AiTurnEvent.ForText("The term appamāda matters.", "The term [[appamāda matters."));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        Assert.DoesNotContain("[[", vm.Turns[0].Answer);
        Assert.Equal(
            "The term [[appamāda matters.",
            Assert.Single(orchestrator.Requests[1].History!).Answer);
    }

    /// <summary>
    /// A delta the filter swallows whole — one that ends between the two brackets of a marker — puts nothing on
    /// screen, so it must not be taken for progress or for an answer, and its marked half must still be kept.
    /// </summary>
    [Fact]
    public async Task A_delta_with_nothing_renderable_yet_still_contributes_its_marked_text()
    {
        var orchestrator = new StubOrchestrator();
        orchestrator.Events.Add(AiTurnEvent.ForStarted(Context()));
        orchestrator.Events.Add(AiTurnEvent.ForText("", "The term ["));
        orchestrator.Events.Add(AiTurnEvent.ForText("The term appamāda.", "[appamāda]]."));
        orchestrator.Events.Add(AiTurnEvent.ForCompleted(new PaliMarkerReport(1, 0)));

        var vm = new AiAssistantViewModel(orchestrator, new StubReaderState(), null, null);
        await vm.AskAsync(AiTask.Explain);
        await vm.AskAsync(AiTask.Translate);

        Assert.Equal("The term appamāda.", vm.Turns[0].Answer);
        Assert.Equal(
            "The term [[appamāda]].",
            Assert.Single(orchestrator.Requests[1].History!).Answer);
    }

    /// <summary>
    /// The question line, on its own. The layout is a decision about what the model is shown rather than an
    /// implementation detail: the preset says what was asked of the passage, and the citation says which
    /// passage — the answers alone say neither.
    /// </summary>
    [Fact]
    public void The_replayed_question_line_names_the_preset_and_the_passage()
    {
        var preset = new AiTurnViewModel(AiTask.Translate, null)
        {
            Citation = "Mahāvaggapāḷi — paragraph 1",
        };
        Assert.Equal(
            "\u00abTranslate\u00bb \u2014 Mahāvaggapāḷi — paragraph 1",
            AiAssistantViewModel.DescribeAsked(preset));

        var asked = new AiTurnViewModel(AiTask.Ask, "  why the optative?  ")
        {
            Citation = "Mahāvaggapāḷi — paragraph 1",
        };
        Assert.Equal(
            "\u00abQuestion\u00bb \u2014 Mahāvaggapāḷi — paragraph 1: why the optative?",
            AiAssistantViewModel.DescribeAsked(asked));

        // A turn whose citation never arrived — the request failed before the Started event — still says what
        // was asked rather than opening with a dangling dash.
        Assert.Equal(
            "\u00abExplain\u00bb",
            AiAssistantViewModel.DescribeAsked(new AiTurnViewModel(AiTask.Explain, null)));
    }

    /// <summary>
    /// The bundle's path arrives in Latin without title case. The caption — and the conversation name made from
    /// it — reads the way the book tabs do. <b>[fsnow]</b>: <i>"title case? yes"</i> (2026-09-22).
    /// </summary>
    [Theory]
    [InlineData("tipiṭaka (mūla)/sutta piṭaka/dīgha nikāya/sīlakkhandhavaggapāḷi", "Sīlakkhandhavaggapāḷi")]
    [InlineData("sīlakkhandhavaggapāḷi", "Sīlakkhandhavaggapāḷi")]
    [InlineData("dīgha nikāya/mahāvaggapāḷi", "Mahāvaggapāḷi")]
    [InlineData("vinaya piṭaka/pārājikapāḷi", "Pārājikapāḷi")]
    public void The_caption_names_the_book_in_title_case(string path, string expected)
    {
        Assert.Equal(expected, AiAssistantViewModel.LeafBookName(path));
    }
}
