using System.Collections.Generic;
using CST.Navigation;

namespace CST.Avalonia.Services.Ai;

/// <summary>
/// One earlier turn, as the model is shown it again. (#991)
///
/// <para>Both halves are strings the app has ALREADY rendered — there is nothing here to re-render, and
/// nothing to re-gather. <paramref name="Question"/> is the app's own citation line plus what was asked, never
/// a re-send of that turn's passage: replaying each turn's full context would send the same paragraph once per
/// turn. <paramref name="Answer"/> is the raw answer as it stands on screen.</para>
///
/// <para><b>What this deliberately does not carry.</b> No reasoning — it was segregated from the answer
/// because it is the model thinking aloud rather than what it told the reader, and that holds just as well on
/// the way back in. No notices, no usage, no timings: none of them was ever said to the model.</para>
/// </summary>
/// <param name="Question">The question side, already rendered: citation line, preset label, and the reader's
/// own words where there were any.</param>
/// <param name="Answer">The answer <b>as the model wrote it</b>, Pāli markers and all — not the stripped text
/// the panel displays. The system prompt tells the model to wrap every Pāli span in <c>[[…]]</c>; replaying the
/// stripped version would show it a transcript of its own answers disobeying that instruction, which a model is
/// expected to imitate. <b>[fsnow]</b>, deciding this before #991 merged: <i>"I want to fix this before we
/// merge."</i> A partial answer is replayed as it is — it stands on screen, so it stands in the history.</param>
public sealed record AiExchange(string Question, string Answer);

/// <summary>
/// What the user asked for. The orchestrator's whole input — everything else it looks up.
/// </summary>
/// <param name="BookId">The book the reader is in, or null when no book is open. Null is accepted for
/// <see cref="AiTask.Ask"/> only; the turn then runs without a passage (#1137).</param>
/// <param name="Reference">Where in the book. Null reads from the START of the book, so a caller that does not
/// know the reading position must refuse rather than pass null (see <see cref="ReaderStateService"/>).</param>
/// <param name="SelectionText">Already through <c>SelectionPipeline.Normalize</c>. Null means nothing was
/// selected.</param>
/// <param name="SelectionUnavailable">The reader could not read the selection — see
/// <see cref="SelectionState.Unavailable"/>. Distinct from a null <paramref name="SelectionText"/>.</param>
/// <param name="History">
/// Earlier turns of the same conversation, oldest first, replayed to the model ahead of this one. (#991)
///
/// <para>Null or empty is a one-shot turn, which is what every turn was before this existed: the model saw
/// one user message and nothing else, so "what did you mean by the third word?" could not work at all.</para>
///
/// <para><b>The caller owns which turns are in here</b>, because only the caller knows what is on screen. The
/// panel sends what the reader can see, in the order they can see it, minus turns that produced no answer
/// text; the orchestrator adds the current turn's context and sends the lot.</para>
///
/// <para><b>The passage is sent for the current turn only.</b> A follow-up asked after the reader has moved on
/// gets each earlier turn's citation but not its text — enough for the model to know which passage an earlier
/// answer was about, and not a re-send of the paragraph on every turn. Where that is not enough, the reader's
/// recourse is to ask about the passage they are in.</para>
///
/// <para><b>After a compaction</b> (#998) this holds only the answered turns the summary does NOT stand in for;
/// the summary itself is <paramref name="Summary"/>.</para>
/// </param>
/// <param name="Summary">
/// The standing summary of older turns, replayed as the FIRST exchange — <see cref="AiCompaction.SummaryAskedLine"/>
/// as the user side, the summary as the assistant side — or null where nothing has been compacted. (#998)
///
/// <para>Separate from <paramref name="History"/> rather than its first entry, because the orchestrator has to
/// tell the two apart: an automatic compaction folds this into the new summary along with the older turns, where
/// a turn would be summarised as a turn.</para>
/// </param>
public sealed record AiTurnRequest(
    AiTask Task,
    string? BookId,
    NavigationReference? Reference = null,
    string? SelectionText = null,
    string? UserQuestion = null,
    bool SelectionUnavailable = false,
    IReadOnlyList<AiExchange>? History = null,
    AiExchange? Summary = null);

/// <summary>What kind of thing a <see cref="AiTurnEvent"/> carries.</summary>
public enum AiTurnEventKind
{
    /// <summary>
    /// The context is assembled and the request is away. Carries the citation the app renders beside the
    /// answer and any degradation notices. It arrives before any text — the panel can draw its chrome while the
    /// model is still thinking — and before it only a <see cref="Compacted"/> event can come.
    ///
    /// <para><b>It can arrive twice</b> (#998): when the provider rejects the request as too long before
    /// anything streamed, the turn compacts the conversation and sends it again, and the second
    /// <see cref="Started"/> describes the request that was actually answered. A caller replaces what the first
    /// one set; it must not add to it.</para>
    /// </summary>
    Started,

    /// <summary>
    /// An automatic summary of older turns is being written, before this turn is sent (or sent again). Not
    /// terminal: a <see cref="Compacted"/> follows if it worked, and in either case a <see cref="Started"/> or an
    /// <see cref="Error"/> ends the wait. Here so a caller can say what the wait is for — without it the panel's clock
    /// reported a summary call as a slow model and, after thirty seconds, blamed a queue. (#998, review M-2)
    /// </summary>
    Compacting,

    /// <summary>
    /// Older turns were summarised automatically before this turn was sent — the estimated request reached the
    /// configured fraction of the model's context window, or the provider rejected it as too long. Carries the
    /// summary and how many history entries it stands in for (<see cref="AiTurnEvent.Compaction"/>), which the
    /// caller records: the summary cost a call and cannot be recomputed. Not terminal. (#998)
    /// </summary>
    Compacted,

    /// <summary>
    /// Answer text. Two views of the same delta: <see cref="AiTurnEvent.Text"/> is marker-stripped and ready to
    /// render, <see cref="AiTurnEvent.MarkedText"/> is what the model actually wrote.
    ///
    /// <para><b>Either can be empty.</b> A delta that ends between the two brackets of a marker renders nothing
    /// yet — the filter holds the bracket back — and the flush at the end of a stream releases visible text
    /// whose marked form was already carried by the delta it arrived in. A caller appends whichever halves are
    /// present; it must not assume they arrive together.</para>
    /// </summary>
    Text,

    /// <summary>Model reasoning, segregated. A caller may show it deliberately or drop it; never concatenate it
    /// into the answer.</summary>
    Reasoning,

    /// <summary>Token accounting, merged across the stream. Emitted once, before the terminal event.</summary>
    Usage,

    /// <summary>
    /// The turn failed. Terminal. Any <see cref="Text"/> already emitted stands — a mid-stream failure keeps
    /// the partial answer rather than discarding it.
    /// </summary>
    Error,

    /// <summary>The turn finished normally. Terminal.</summary>
    Completed,
}

/// <summary>What the app renders beside the answer, and what it must tell the user about how it was built.</summary>
/// <param name="Citation">Rendered by the app from bundle data, never parsed out of model output — which is
/// what makes it impossible for a garbled answer to produce a false citation on screen. Null, with
/// <paramref name="Book"/>, for a question asked with no book open (#1137).</param>
/// <param name="Notices">Degradations worth showing: a missing asset, a trimmed part, a selection the window
/// does not contain, a prompt edit that was rejected. Empty on a clean turn.</param>
/// <param name="PassageTrimmed">
/// Whether the passage itself was cut to fit the budget — the one degradation that changes how far the answer
/// can be trusted, because the model did not see all of what it is answering about.
///
/// <para><b>A field rather than a phrase in <paramref name="Notices"/>.</b> The panel's partial-passage badge
/// read this off the notice text, matching "trim" or "shorten" — words the notice has never contained; it
/// says "was cut to fit the request budget", so the badge could not fire at all. Deriving a structural fact
/// by keyword-matching prose also fails the rule the rest of this contract keeps: what the user sees beside an
/// answer is built from bundle data, never parsed out of text. Notices are for reading; this is for deciding.</para>
/// </param>
/// <param name="ProviderId">
/// Which connection answered. (#849)
///
/// <para><b>Structured, beside the line <see cref="Sent"/> already prints.</b> A stored turn has to name the
/// model that produced it — an answer is not attributable without one, and a conversation spanning a model
/// change is the ordinary case rather than a corner of it. The id is in <c>Sent.Fields</c> too, but as a
/// display row: recovering it from there would mean matching a field by its English label, which is the same
/// mistake as reading the partial-passage flag out of a notice's wording.</para>
///
/// <para>Null only where a caller assembles a context without a resolved provider, which the orchestrator
/// never does.</para>
/// </param>
/// <param name="ModelId">Which model, as the reader configured it — see <paramref name="ProviderId"/>.</param>
public sealed record AiTurnContext(
    AiTask Task,
    string OutputLanguage,
    CitationRef? Citation,
    BookContext? Book,
    IReadOnlyList<string> Notices,
    bool PassageTrimmed,
    SentContext? Sent = null,
    string? ProviderId = null,
    string? ModelId = null);

/// <summary>
/// Everything the turn actually sent, for the reader to look at. (#665)
///
/// <para><b>Why this is on the contract rather than in a log.</b> The prompt was visible only at Debug level
/// in a file, so the one question a reader is most likely to have about a surprising answer — what did it
/// actually see? — could not be answered from inside the app. The notices say what was DEGRADED; this says
/// what was sent, which is a different and larger thing, and the two disagreeing is itself worth being able
/// to notice.</para>
///
/// <para>It carries no secret: the API key is a header the provider adds, never part of a prompt. What is
/// here is corpus text, the reader's own question, and the app's instructions — all three of which the reader
/// is entitled to read, and the last of which they can edit.</para>
/// </summary>
/// <param name="Fields">Named values, in display order — provider, model, task, language, book, reference,
/// pages, the estimated token count, and what each gathered part contributed.</param>
/// <param name="History">
/// The earlier turns replayed ahead of this one, in the order they were sent, or empty for a one-shot turn.
/// (#991)
///
/// <para>Here because the conversation is part of what the model saw, and this type's whole claim is that it
/// says what was sent. A panel that showed only <paramref name="UserContent"/> once history existed would be
/// showing the last message of a longer request and calling it the request.</para>
///
/// <para>The request is <paramref name="SystemPrompt"/>, then these, then <paramref name="UserContent"/> as
/// the final user message — so this list stops short of the current turn rather than repeating it.</para>
///
/// <para>After a compaction (#998) the first pair is the summary as it was sent —
/// <see cref="AiCompaction.SummaryAskedLine"/>, then the summary — so the Sent block shows the reader exactly what
/// stood in for the older turns.</para>
/// </param>
public sealed record SentContext(
    IReadOnlyList<SentField> Fields,
    string SystemPrompt,
    string UserContent,
    IReadOnlyList<ChatMessage>? History = null)
{
    /// <summary>Whether anything was replayed. What the panel hides its history block on.</summary>
    public bool HasHistory => History is { Count: > 0 };
}

/// <summary>One named value in <see cref="SentContext.Fields"/>.</summary>
public sealed record SentField(string Name, string Value);

/// <summary>
/// How the model quoted Pāli, counted rather than merely repaired. (#587)
/// </summary>
/// <param name="Quotes">Properly opened and closed quotes.</param>
/// <param name="UnbalancedMarkers">Markers with no partner. Stripped from the answer regardless — see
/// <see cref="PaliQuoteFilter"/> — but recorded, because marker discipline is what decides whether script
/// conversion can be enabled for a given model (AI_SURFACE_B.md §9).</param>
public sealed record PaliMarkerReport(int Quotes, int UnbalancedMarkers);

/// <summary>Tokens as the provider reported them. Null where a provider does not report that half.</summary>
/// <remarks>
/// There is no cost field. Neither wire format reports a price, so a figure here would have to come from a
/// rate table — which is #584's registry, not this layer's to invent. §10's "show what the call cost" is
/// satisfied by tokens until that lands.
/// </remarks>
public sealed record AiUsageReport(int? InputTokens, int? OutputTokens);

/// <summary>One event in a turn. See <see cref="AiTurnEventKind"/> for which field each kind populates.</summary>
/// <param name="MarkedText">
/// On a <see cref="AiTurnEventKind.Text"/> event: the same delta as the model wrote it, <b>marker for marker</b>
/// — including markers that never found a partner, which <see cref="PaliQuoteFilter"/> strips from
/// <paramref name="Text"/> and counts. (#991)
///
/// <para>Kept because a later turn replays earlier answers to the model, and the text on screen is the wrong
/// thing to replay: the system prompt tells the model to wrap every Pāli span in <c>[[…]]</c>, so a transcript
/// of stripped answers is a transcript of itself disobeying that instruction. Unbalanced markers go back too —
/// what the model is shown of its own output should be what it produced, not a repaired version of it.</para>
/// </param>
/// <param name="Compaction">On a <see cref="AiTurnEventKind.Compacted"/> event: the summary made, and which
/// history entries it replaces. (#998)</param>
public sealed record AiTurnEvent(
    AiTurnEventKind Kind,
    string? Text = null,
    AiTurnContext? Context = null,
    AiUsageReport? Usage = null,
    AiError? Error = null,
    PaliMarkerReport? Markers = null,
    string? MarkedText = null,
    AiCompacted? Compaction = null)
{
    public static AiTurnEvent ForStarted(AiTurnContext context) => new(AiTurnEventKind.Started, Context: context);

    public static AiTurnEvent ForCompacting() => new(AiTurnEventKind.Compacting);

    public static AiTurnEvent ForCompacted(AiCompacted compaction) =>
        new(AiTurnEventKind.Compacted, Compaction: compaction);

    /// <param name="markedText">What the model wrote, markers intact. Null where there is nothing new to carry
    /// — the end-of-stream flush releases text whose marked form went out with an earlier delta.</param>
    public static AiTurnEvent ForText(string text, string? markedText = null) =>
        new(AiTurnEventKind.Text, Text: text, MarkedText: markedText);
    public static AiTurnEvent ForReasoning(string text) => new(AiTurnEventKind.Reasoning, Text: text);
    public static AiTurnEvent ForUsage(AiUsageReport usage) => new(AiTurnEventKind.Usage, Usage: usage);
    public static AiTurnEvent ForError(AiError error) => new(AiTurnEventKind.Error, Error: error);

    public static AiTurnEvent ForCompleted(PaliMarkerReport markers) =>
        new(AiTurnEventKind.Completed, Markers: markers);
}
