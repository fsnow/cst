using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Ai;
using CST.Avalonia.ViewModels.Dock;
using CST.Navigation;
using CST.Search;
using ReactiveUI;
using Serilog;

namespace CST.Avalonia.ViewModels;

/// <summary>
/// The in-app assistant panel. (#586, AI_SURFACE_B.md §8)
///
/// <para>
/// <b>Generated text lives here, in Avalonia controls, never in the book's CEF WebView.</b> Two payoffs from
/// one decision: AI_INTEGRATION.md §11.1 requires generated text to be visually distinguishable from canonical
/// text, and a different <i>widget</i> makes that structural rather than a styling convention that erodes; and
/// streaming tokens into the CEF DOM would put live mutation on the component that SIGSEGVs on re-parent and
/// would destroy the answer on every float/unfloat.
/// </para>
///
/// <para>
/// <b>The chrome around the answer is ours, built from <see cref="CitationRef"/>.</b> Nothing on screen is
/// parsed out of model output, which is what makes it impossible for a garbled answer to produce a citation
/// that looks authoritative and is wrong.
/// </para>
///
/// <para>
/// <b>It is a transcript.</b> Turns accumulate; the panel scrolls; the question box and its controls stay put
/// at the bottom. The first build held exactly one answer and cleared it at the start of the next request, so
/// asking a second question destroyed the first answer — for a reader working through a passage, which is the
/// only kind of reader this has, that is the ordinary case rather than an edge one.
/// </para>
///
/// <para>
/// <b>And it is the conversation.</b> What is on screen is what the model is shown of the turns before this
/// one — see <see cref="HistoryFor"/> — so a follow-up question means what the reader means by it. The panel
/// was a transcript to the reader and a series of unrelated requests to the model until #991, which is why
/// "what did you mean by the third word?" used to answer about nothing.
/// </para>
///
/// <para>
/// <b>And it persists.</b> The panel owns one <see cref="AiSession"/> at a time: it is created at the first
/// turn that ends, rewritten in full at the end of every turn after that, and reloaded at the next launch.
/// <b>[fsnow]</b>: <i>"Restore the last session silently"</i>. That is the way books and reading positions are
/// already restored, and it costs no model call. <c>ApplicationState.ActiveAssistantSessionId</c> is the one
/// thing application state keeps; the transcripts live one file each (#849).
/// </para>
///
/// <para>
/// <b>A failed save never fails a turn.</b> The store answers false rather than throwing, and the worst this
/// panel does about it is put one sentence in <see cref="Status"/>. The answer is on screen and the reader is
/// reading it; losing it to an error dialog about a file would be the larger harm.
/// </para>
///
/// <para>
/// <b>There is no Clear.</b> <b>[fsnow]</b>: <i>"'Clear' was introduced by Claude at some point and is not
/// relevant. I would like to create new conversations like in Claude Code, maybe also with a plus button,
/// while saving the current one."</i> So the command is <see cref="NewConversationCommand"/>, and nothing is
/// destroyed by it — the conversation it leaves behind was already written at its last turn.
/// </para>
/// </summary>
public class AiAssistantViewModel : ReactiveTool
{
    private readonly IAiChatOrchestrator? _orchestrator;
    private readonly IReaderStateService? _readerState;
    private readonly IChatProviderResolver? _resolver;
    private readonly ISettingsService? _settings;
    private readonly IAiSessionStore? _store;
    private readonly IApplicationStateService? _appState;
    private readonly ILogger _logger = Log.ForContext<AiAssistantViewModel>();

    /// <summary>
    /// The conversation being added to, or null when the panel is fresh. (#849)
    ///
    /// <para>Created lazily, at the first turn that ENDS rather than at the first that starts: a session whose
    /// only turn was refused before it reached the model would be a file recording something the reader did not
    /// do, and the refusals above <c>StartTurn</c> never create a turn at all.</para>
    /// </summary>
    private AiSession? _session;

    /// <summary>
    /// The compactions of the conversation on screen, oldest first; the last is the one in force. (#998)
    ///
    /// <para><b>The same list object as <c>_session.Compactions</c></b> whenever there is a session — handed over
    /// by <see cref="ShowSession"/> and <see cref="CreateSession"/> — so a compaction recorded here is in the next
    /// save with nothing to copy. Held by the panel rather than read off the session because the session is created
    /// lazily, and a panel with no store has none at all yet still compacts what it sends.</para>
    /// </summary>
    private List<AiCompactionRecord> _compactions = new();

    /// <summary>
    /// The turns replayed to the model for the turn in flight, in the order they were sent — so an automatic
    /// compaction's "the first N history entries" (<see cref="AiCompacted.SummarisedExchanges"/>) can be mapped
    /// back to turn ids. Set by <see cref="HistoryFor"/>. (#998)
    /// </summary>
    private List<AiTurnViewModel> _replayedForCurrent = new();

    /// <summary>
    /// How often streamed text reaches the screen. Fast enough to read as live, slow enough that a fast stream
    /// cannot saturate the UI thread: binding every delta re-parses and re-measures the whole answer.
    /// </summary>
    private const int FlushIntervalMs = 100;

    private readonly object _pendingGate = new();
    private bool _pendingAnswer;
    private bool _pendingReasoning;

    private DispatcherTimer? _flushTimer;
    private CancellationTokenSource? _turnCancellation;
    private readonly System.Diagnostics.Stopwatch _elapsed = new();
    private AiTurnViewModel? _current;
    private bool _sawText;
    private bool _sawReasoning;

    private string _question = "";
    private bool _isBusy;

    public AiAssistantViewModel()
        : this(null, null, null, null, null)
    {
    }

    public AiAssistantViewModel(
        IAiChatOrchestrator? orchestrator,
        IReaderStateService? readerState,
        IChatProviderResolver? resolver,
        ISettingsService? settings,
        IAiConnectionService? connections = null,
        Services.Ai.Credentials.IAiEnvironmentKeys? environmentKeys = null,
        // Optional like everything above, and for the same reason: a panel with no store is a panel that
        // forgets, not a panel that fails. (#849)
        IAiSessionStore? store = null,
        IApplicationStateService? appState = null)
    {
        _orchestrator = orchestrator;
        _readerState = readerState;
        _resolver = resolver;
        _settings = settings;
        _store = store;
        _appState = appState;

        // Before anything is loaded, as the store's contract asks. An unreadable transcript is the one failure
        // the reader has to be told about — it has been kept aside rather than deleted, and the log alone
        // leaves them with an empty panel and no explanation.
        if (_store is not null) _store.Unreadable += OnSessionUnreadable;

        // Changing model is the reason the provider rework exists, so it belongs here rather than in
        // Settings (#693). Readiness is re-asked on every switch: picking a model on a connection with no
        // key must change the standing notice, not wait to fail at send time.
        ModelPicker = new AiModelPickerViewModel(connections, RefreshReadiness);

        // Beside the model chip rather than in Settings, and for the same reason (#671): effort is the lever
        // that trades cost against depth on the turn about to be sent, and on a free tier it is the difference
        // between a usable answer and a 504. It hides itself where the model published no levels.
        EffortPicker = new AiEffortPickerViewModel(connections, settings);

        Id = "AiAssistantTool";
        Title = "AI Assistant";
        CanClose = false;
        CanFloat = true;
        CanPin = false;

        ExplainCommand = ReactiveCommand.CreateFromTask(() => AskAsync(AiTask.Explain));
        TranslateCommand = ReactiveCommand.CreateFromTask(() => AskAsync(AiTask.Translate));
        GrammarCommand = ReactiveCommand.CreateFromTask(() => AskAsync(AiTask.Grammar));
        WordByWordCommand = ReactiveCommand.CreateFromTask(() => AskAsync(AiTask.WordByWord));
        AskQuestionCommand = ReactiveCommand.CreateFromTask(() => AskAsync(AiTask.Ask));
        StopCommand = ReactiveCommand.Create(Stop);
        RefreshReadinessCommand = ReactiveCommand.Create(RefreshReadiness);
        // No canExecute observable: WhenAnyValue needs ReactiveUI's builder initialised, which a plain
        // unit-test host does not do. The button binds IsEnabled to CanAsk instead, and a click that slips
        // through while a turn runs is harmless — AskAsync's guard returns without touching anything, now
        // that Retry no longer writes to the question box.
        RetryCommand = ReactiveCommand.CreateFromTask<AiTurnViewModel?>(RetryAsync);
        CopyCommand = ReactiveCommand.CreateFromTask<AiTurnViewModel>(CopyAsync);
        NewConversationCommand = ReactiveCommand.Create(NewConversation);
        SwitchToSessionCommand = ReactiveCommand.CreateFromTask<string?>(id => SwitchToSessionAsync(id));
        RenameSessionCommand = ReactiveCommand.CreateFromTask<AiSessionRename?>(
            rename => rename is null ? Task.CompletedTask : (Task)RenameSessionAsync(rename.Id, rename.Name));
        DeleteSessionCommand = ReactiveCommand.CreateFromTask<string?>(id => DeleteSessionAsync(id));
        // No canExecute observable, for the reason recorded at RetryCommand above: enablement is CanCompact, and
        // CompactAsync checks it again. (#998)
        CompactCommand = ReactiveCommand.CreateFromTask<string?>(instructions => CompactAsync(instructions));

        // An unhandled exception in a ReactiveCommand goes to RxApp.DefaultExceptionHandler, which
        // TERMINATES THE APP. Everything these commands call catches internally today, so no failing case is
        // currently constructible - which is exactly what makes this worth wiring: the trap is armed for the
        // first future edit that lets something throw, and it springs as a crash in a reading app rather
        // than a message in a panel. SearchViewModel already does this for its own command. (R6-2)
        //
        // The pre-turn path is the live risk: _environmentKeys.Ready, _resolver.Resolve and GetCurrentAsync
        // all run OUTSIDE RunAsync's try, as does CopyAsync's clipboard call.
        foreach (var command in new IHandleObservableErrors[]
                 {
                     ExplainCommand, TranslateCommand, GrammarCommand, WordByWordCommand, AskQuestionCommand,
                     StopCommand, RefreshReadinessCommand, RetryCommand, CopyCommand, NewConversationCommand,
                     SwitchToSessionCommand, RenameSessionCommand, DeleteSessionCommand, CompactCommand,
                 })
        {
            command.ThrownExceptions.Subscribe(ex =>
            {
                _logger.Error(ex, "AI Assistant command failed");
                if (_current is { } turn)
                {
                    turn.Status = "Something went wrong. See the log for details.";
                    turn.Failed = true;
                }
                IsBusy = false;
            });
        }

        // Asked once at construction so the panel can say it is not configured before anything is pressed.
        RefreshReadiness();

        // A key exported from a shell profile arrives seconds after launch, not at it (#817). Without this
        // the panel opens saying the assistant is not configured and keeps saying it until something else
        // happens to re-ask — for a reader whose key IS set, in the variable the app is about to use.
        _environmentKeys = environmentKeys;
        if (_environmentKeys is not null)
            _environmentKeys.Changed += (_, _) => Dispatcher.UIThread.Post(RefreshReadiness);
    }

    private readonly Services.Ai.Credentials.IAiEnvironmentKeys? _environmentKeys;

    /// <summary>The per-turn model chip and its list. (#693)</summary>
    public AiModelPickerViewModel ModelPicker { get; }

    public AiEffortPickerViewModel EffortPicker { get; }

    public ReactiveCommand<Unit, Unit> ExplainCommand { get; }
    public ReactiveCommand<Unit, Unit> TranslateCommand { get; }
    public ReactiveCommand<Unit, Unit> GrammarCommand { get; }
    public ReactiveCommand<Unit, Unit> WordByWordCommand { get; }

    /// <summary>
    /// Sends the typed question as the request itself, rather than as a rider on a preset.
    ///
    /// <para>Until this existed a reader with a question had to pick a preset to carry it — in practice
    /// Explain — so the model was told to explain the passage AND answer a question, and the preset's
    /// instructions competed with the question for what the answer should be about.</para>
    /// </summary>
    public ReactiveCommand<Unit, Unit> AskQuestionCommand { get; }
    public ReactiveCommand<Unit, Unit> StopCommand { get; }
    public ReactiveCommand<AiTurnViewModel?, Unit> RetryCommand { get; }

    /// <summary>Copies one turn's answer. Explicit rather than left to drag-select, which stopped covering
    /// the whole answer once tables put each cell in its own control.</summary>
    public ReactiveCommand<AiTurnViewModel, Unit> CopyCommand { get; }

    /// <summary>
    /// Start a new conversation, keeping the one on screen. (#849, #850)
    ///
    /// <para><b>[fsnow]</b>: <i>"'Clear' was introduced by Claude at some point and is not relevant. I would
    /// like to create new conversations like in Claude Code, maybe also with a plus button, while saving the
    /// current one."</i></para>
    ///
    /// <para><b>It saves nothing, because there is nothing left to save.</b> Every turn was written when it
    /// ended, so this only lets go: the transcript clears, the session reference drops, and the active id in
    /// application state is cleared so the next launch restores an empty panel rather than the conversation the
    /// reader had just set aside. Nothing is destroyed, so it asks nothing.</para>
    ///
    /// <para>Guarded by <see cref="IsBusy"/> like every other command: letting go of a session whose turn is
    /// still streaming would leave that turn's save writing to a conversation the panel no longer shows.</para>
    /// </summary>
    public ReactiveCommand<Unit, Unit> NewConversationCommand { get; }

    // ---- Sessions (#997) --------------------------------------------------------------------------
    //
    // [fsnow]: "Claude Code itself is my model and we should aim for feature parity with CC in context management,
    // named sessions, session restoration, etc." — the reference here is CC's /resume picker and /rename. Scope is
    // "One global list", retention "Forever, no cap", and delete "Yes, with confirmation" (the confirmation is the
    // view's; what is here is the delete).
    //
    // On the panel rather than on a list view model of its own [suggestion]: every one of these operations is a
    // change to the panel's own state — which session it is adding to, what Turns holds, whether a turn is in
    // flight — and the list's only derived fact (which row is active) is read from that same state. A separate
    // object would need a reference back to all of it, and the view binds the rows' buttons to the panel either way.

    /// <summary>
    /// Every conversation on disk, newest-active first — the order <see cref="IAiSessionStore.ListAsync"/> answers
    /// in, kept as it is. One row is <see cref="AiSessionRowViewModel.IsActive"/> when the panel is showing a
    /// saved conversation; none is on a fresh panel.
    ///
    /// <para>Refreshed by <see cref="RefreshSessionsAsync"/> after every save, rename, delete, switch, new
    /// conversation and restore. <b>A conversation that exists on disk but is not the active one is simply a
    /// row here</b> — which is what makes the shutdown gap recorded in ASSISTANT_SESSIONS.md §3.2 (a first turn
    /// saved after <c>ActiveAssistantSessionId</c> last reached disk) recoverable: the reader relaunches to an
    /// empty panel and the conversation is at the top of this list.</para>
    /// </summary>
    public ObservableCollection<AiSessionRowViewModel> Sessions { get; } = new();

    public bool HasSessions => Sessions.Count > 0;

    /// <summary>
    /// The name of the conversation on screen, for the session switcher's label: the active row's name, or
    /// "New conversation" when no row is active (a fresh panel, or one whose first turn is not yet saved).
    /// Set in <see cref="UpdateRowAvailability"/>, which is where the active row is decided; that also runs the
    /// moment the panel lets go of or shows a session, so the label does not wait for the list to re-read.
    /// </summary>
    public string ActiveSessionName
    {
        get => _activeSessionName;
        private set => this.RaiseAndSetIfChanged(ref _activeSessionName, value);
    }

    private string _activeSessionName = NewConversationName;

    internal const string NewConversationName = "New conversation";

    /// <summary>
    /// Show a listed conversation in the panel. Parameter: the session id (<see cref="AiSessionRowViewModel.Id"/>).
    /// See <see cref="SwitchToSessionAsync"/>.
    /// </summary>
    public ReactiveCommand<string?, Unit> SwitchToSessionCommand { get; }

    /// <summary>
    /// Rename any listed conversation, the active one included. Parameter: an <see cref="AiSessionRename"/>. See
    /// <see cref="RenameSessionAsync"/>.
    /// </summary>
    public ReactiveCommand<AiSessionRename?, Unit> RenameSessionCommand { get; }

    /// <summary>
    /// Delete a listed conversation, <b>without asking</b> — the view asks. Parameter: the session id. See
    /// <see cref="DeleteSessionAsync"/>.
    /// </summary>
    public ReactiveCommand<string?, Unit> DeleteSessionCommand { get; }

    /// <summary>
    /// Whether a switch may be offered now: not while a turn is in flight, nor while another switch is loading
    /// (which holds <see cref="IsBusy"/> too). A bindable flag rather than a <c>canExecute</c> observable for the
    /// reason recorded at <c>RetryCommand</c>'s construction; <see cref="SwitchToSessionAsync"/> checks again.
    /// </summary>
    public bool CanSwitchSession => !IsBusy;

    /// <summary>
    /// Whether a rename may be offered now. Always, when there is a store: a rename touches only a name, and the
    /// running turn's own save writes the same session object, so the two cannot disagree about it.
    /// </summary>
    public bool CanRenameSession => _store is not null;

    // Delete has no panel-level flag: it is refused for one row, not for all of them — see
    // AiSessionRowViewModel.CanDelete.

    // ---- Compaction (#998) -------------------------------------------------------------------------
    //
    // [fsnow]: "Manual and auto at a fraction of context length"; "Last 4 turns" stay verbatim. [suggestion] Claude
    // Code's /compact [instructions] as the reference follows from his "feature parity with CC in context
    // management"; it is not his wording. The automatic half happens inside a turn, in the orchestrator, because
    // only it knows the size of the whole request; what is here is the manual action and the record of both.

    /// <summary>
    /// Summarise the older turns now. Parameter: the reader's instructions for the summary, or null to use
    /// <see cref="CompactInstructions"/>. See <see cref="CompactAsync"/>.
    /// </summary>
    public ReactiveCommand<string?, Unit> CompactCommand { get; }

    /// <summary>
    /// Whether Compact may be offered now: nothing in flight, and more than the last
    /// <see cref="AiCompaction.KeepVerbatim"/> answered turns outside the summary in force — fewer, and there is
    /// nothing older to summarise. A bindable flag rather than a <c>canExecute</c> observable, for the reason
    /// recorded at <c>RetryCommand</c>'s construction; <see cref="CompactAsync"/> checks it again.
    /// </summary>
    public bool CanCompact =>
        !IsBusy && _orchestrator is not null && Unsummarised(exclude: null).Count > AiCompaction.KeepVerbatim;

    private string _compactInstructions = "";

    /// <summary>
    /// What the reader wants the summary to attend to — the <c>[instructions]</c> of Claude Code's
    /// <c>/compact [instructions]</c>. Optional; used when <see cref="CompactCommand"/> is executed without a
    /// parameter, and cleared by a compaction that succeeds.
    /// </summary>
    public string CompactInstructions
    {
        get => _compactInstructions;
        set => this.RaiseAndSetIfChanged(ref _compactInstructions, value ?? "");
    }

    private bool _isCompacting;

    /// <summary>
    /// Earlier turns are being summarised — by the Compact action, or automatically inside a turn before it is sent
    /// (the orchestrator's <c>Compacting</c> event, cleared when the summary ends either way). <see cref="IsBusy"/> is
    /// true as well, so every other command waits; Stop cancels it. On the automatic path the running turn's
    /// <c>Status</c> also says "Summarising earlier turns…" while it lasts. (#998)
    /// </summary>
    public bool IsCompacting
    {
        get => _isCompacting;
        private set => this.RaiseAndSetIfChanged(ref _isCompacting, value);
    }

    /// <summary>Re-ask the resolver whether the assistant is configured. Bound to the panel's own refresh, so
    /// a reader who has just been sent to Settings can come back and see the answer change.</summary>
    public ReactiveCommand<Unit, Unit> RefreshReadinessCommand { get; }

    /// <summary>
    /// Why the assistant cannot run, shown BEFORE anything is pressed. (#667)
    ///
    /// <para>It used to appear only after a button was clicked, so the commonest first-run state — a fresh
    /// settings file with no assistant configured — presented as four buttons that did nothing. "The
    /// Assistant buttons are a no op" is the correct reading of that, and the app had no business making a
    /// reader guess.</para>
    /// </summary>
    private string _notReady = "";
    public string NotReady
    {
        get => _notReady;
        private set
        {
            this.RaiseAndSetIfChanged(ref _notReady, value);
            this.RaisePropertyChanged(nameof(IsNotReady));
        }
    }

    public bool IsNotReady => !string.IsNullOrEmpty(NotReady);

    /// <summary>Ask the same resolver the turn will ask, so the panel and the request cannot disagree.</summary>
    public void RefreshReadiness()
    {
        if (_resolver is null) { NotReady = ""; return; }

        _resolver.Resolve(out var problem);
        NotReady = problem ?? "";
    }

    private double _reasoningMaxHeight = 240;

    /// <summary>
    /// The MOST reasoning shown at once, shared by every turn and dragged by the handle under it.
    ///
    /// <para><b>A ceiling, not a height.</b> Bound as one, a short reasoning got a box twice its size and the
    /// empty remainder pushed the answer down for nothing. As a maximum the box takes the height its text
    /// needs and starts scrolling only once there is more than the reader asked to see.</para>
    ///
    /// <para>Shared rather than per-turn: a reader who has decided how much reasoning they want to see has
    /// decided it for the session, not for one answer. An earlier attempt used a GridSplitter per turn, on
    /// the reasoning that a RowDefinition cannot bind to an ancestor's property — true, and beside the point,
    /// because the ScrollViewer whose height actually matters is an ordinary control that binds like any
    /// other.</para>
    /// </summary>
    public double ReasoningMaxHeight
    {
        get => _reasoningMaxHeight;
        set => this.RaiseAndSetIfChanged(ref _reasoningMaxHeight, Math.Clamp(value, 60, 1200));
    }

    /// <summary>Drag the ceiling up or down. Clamped, so it cannot be dragged away to nothing.</summary>
    public void ResizeReasoning(double delta) => ReasoningMaxHeight += delta;

    /// <summary>Every turn this session, oldest first. The panel scrolls; this is what it scrolls.</summary>
    public ObservableCollection<AiTurnViewModel> Turns { get; } = new();

    public bool HasTurns => Turns.Count > 0;

    /// <summary>The most recent turn — what a test asserts on, and what Retry repeats.</summary>
    public AiTurnViewModel? LastTurn => Turns.Count > 0 ? Turns[^1] : null;

    /// <summary>The user's own question, optional. The presets work with it empty.</summary>
    public string Question
    {
        get => _question;
        set
        {
            this.RaiseAndSetIfChanged(ref _question, value);
            this.RaisePropertyChanged(nameof(CanAskQuestion));
        }
    }

    /// <summary>
    /// Whether there is a question to send. The four presets work with an empty box; this one is the
    /// question, so an empty box means there is nothing to ask.
    /// </summary>
    public bool CanAskQuestion => CanAsk && !string.IsNullOrWhiteSpace(Question);

    /// <summary>
    /// Refusals that belong to the panel rather than to any turn — not configured, no book open. Kept off the
    /// transcript because no request was made: a transcript entry for a request that never happened would be a
    /// record of something the user did not do.
    /// </summary>
    private string _status = "";
    public string Status
    {
        get => _status;
        private set
        {
            this.RaiseAndSetIfChanged(ref _status, value);
            this.RaisePropertyChanged(nameof(HasStatus));
        }
    }

    public bool HasStatus => !string.IsNullOrEmpty(Status);

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isBusy, value);
            this.RaisePropertyChanged(nameof(CanAsk));
            this.RaisePropertyChanged(nameof(CanAskQuestion));
            this.RaisePropertyChanged(nameof(CanAskPreset));
            this.RaisePropertyChanged(nameof(CanSwitchSession));
            this.RaisePropertyChanged(nameof(CanCompact));
            UpdateRowAvailability();
        }
    }

    public bool CanAsk => !IsBusy;

    private bool _hasOpenBook = true;

    /// <summary>
    /// Whether any book is open in any window — pushed by the dock factory as books open and close. (#1137)
    ///
    /// <para><b>True until told otherwise</b>, so a panel nothing feeds (a test, a build without the dock) keeps
    /// the four presets enabled, as they were before this existed; sending one with no book still ends in the
    /// "Open a book first" sentence. The reader state, read at send time, stays the authority on which book.</para>
    /// </summary>
    public bool HasOpenBook
    {
        get => _hasOpenBook;
        set
        {
            if (_hasOpenBook == value) return;
            this.RaiseAndSetIfChanged(ref _hasOpenBook, value);
            this.RaisePropertyChanged(nameof(CanAskPreset));
            this.RaisePropertyChanged(nameof(PresetUnavailableTip));
        }
    }

    /// <summary>
    /// Whether Explain, Translate, Grammar and Word by word can be pressed. [fsnow, 2026-11-19] "Other buttons
    /// should grey out if no books are open." Ask is not among them: it works with no book (#1137).
    /// </summary>
    public bool CanAskPreset => CanAsk && HasOpenBook;

    /// <summary>
    /// The tooltip on the four presets: why they are disabled, shown only while no book is open. [fsnow,
    /// 2026-11-21, accepting the text "Open a book first."] Null otherwise — while a turn runs they are disabled
    /// for a different reason, and this sentence would be wrong.
    /// </summary>
    public string? PresetUnavailableTip => HasOpenBook ? null : "Open a book first.";

    /// <summary>
    /// Runs one turn. Every expected failure — not configured, no book, an unreadable position, a dead
    /// network — arrives as a sentence rather than an exception.
    /// </summary>
    internal async Task AskAsync(AiTask task, string? questionOverride = null)
    {
        if (IsBusy) return;

        // Claimed HERE, not in StartTurn. StartTurn runs after an await on the reader, which in the app does
        // real WebView work — and Explain and Translate are different commands, so ReactiveCommand's own
        // serialization does not hold between them. Two presets clicked inside that window both passed the
        // guard and started turns: the first turn's flush timer was overwritten without being stopped and
        // ticked for the rest of the session, and its cancellation source was disposed while its stream was
        // still using it.
        IsBusy = true;
        BeginWork();
        try
        {
            await RunAsync(task, questionOverride);
        }
        finally
        {
            IsBusy = false;
            // A turn just told us what the resolver thinks; keep the standing line in step with it.
            try
            {
                RefreshReadiness();
            }
            finally
            {
                // In its own finally: a resolver that threw here would otherwise leave the count up, and every later
                // Quit would wait out the whole bound.
                EndWork();
            }
        }
    }

    private async Task RunAsync(AiTask task, string? questionOverride)
    {
        Status = "";

        if (_orchestrator == null || _readerState == null)
        {
            Status = "The assistant is not available in this build.";
            return;
        }

        // Settled before asking the resolver anything (#817). Already-complete unless a shell probe is in
        // flight, so this changes nothing for anyone whose key is in the process environment; for the reader
        // whose key is in a shell profile it is the difference between "not configured" on the first send of
        // the session and an answer.
        if (_environmentKeys is not null)
            await _environmentKeys.Ready.ConfigureAwait(true);

        // Checked BEFORE touching the reader, so an unconfigured user is told what to set rather than being
        // asked to wait while the app assembles a bundle it cannot send.
        if (_resolver != null)
        {
            _resolver.Resolve(out var problem);
            if (problem != null)
            {
                Status = problem;
                return;
            }
        }

        // The reader is here, clicking, so the app knows which book they were last in — resolve rather
        // than refuse (#938). Without this the panel inherited the external agent's blindness: a book
        // floated beside a docked one made every question ambiguous, and "click into the book you mean" was
        // advice this path could not act on, since it never consulted focus at all.
        var reader = await _readerState.GetCurrentAsync(ReaderFocusSignal.LastFocusedBook);

        // Ask works with no book open; the other four are about a passage (#1137). [fsnow, 2026-11-19] "I want an
        // "Ask" button to be available even if no book is open." A question that arrives here with no book is sent
        // without one. The other refusals still refuse: a book IS open there, and answering without its passage
        // would ignore the one the reader is looking at.
        var noBook = reader.Problem == ReaderStateProblem.NoBookOpen && task == AiTask.Ask;
        var state = reader.State;
        if (state is null && !noBook)
        {
            Status = Describe(reader.Problem);
            return;
        }

        // Quit has begun — before the click, or while the reader's position was being read. Nothing has been sent
        // and no turn exists yet, so the question stays in the box and nothing is recorded: a turn started now
        // would be lost exactly as #1018 described. Checked here, after the last await before StartTurn, so it
        // covers both cases.
        if (_draining) return;

        // An override comes from Retry, which must repeat the turn's OWN question rather than whatever is in
        // the box — the box now holds unsent drafts, and those are precious.
        var typed = questionOverride ?? Question;
        var question = string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();
        // Ask is never enabled on an empty box, but Retry and a stray call are not the button: with no book there
        // would be nothing at all to send.
        if (noBook && question is null) return;

        var turn = StartTurn(
            task, question, state?.SelectionText, clearBox: questionOverride is null,
            // Where the reader was standing when they asked, captured at the START of the turn rather than at
            // its end: by the time an answer arrives they may have scrolled on, and the position a stored turn
            // is asking to be taken back to is the one it was asked from. (#849)
            readingPosition: state?.ReadingPosition);
        // From the start, not at Started: a turn that fails before then is still one asked with no book, and it
        // reads the same way when it is restored.
        if (noBook) turn.MarkNoBook();

        try
        {
            // Read from the transcript AFTER StartTurn, so the turn just added is excluded by identity rather than
            // by an index the next change to this method could invalidate. (#991) The summary in force, if any,
            // comes with it. (#998)
            var history = HistoryFor(turn, out var summary);

            var request = state is null
                ? new AiTurnRequest(task, BookId: null, UserQuestion: question, History: history, Summary: summary)
                : new AiTurnRequest(
                    task,
                    state.BookId,
                    // The SELECTION's paragraph when there is one, not the scroll's. Building the window around
                    // the viewport is what let a selection near the bottom of the screen fall outside the window
                    // meant to explain it. Falls back to the reading position when nothing is selected, or when
                    // the anchor cache could not place what was. (#649) Where there is no positive paragraph
                    // number the reading position is the page on screen. (#1193)
                    state.PassageReference,
                    state.SelectionText,
                    question,
                    // Carried rather than collapsed into "no selection": a selection the reader could not read is
                    // a different state, and conflating them is what makes a dropped selection look to the user
                    // like the assistant ignored it. (#581)
                    state.SelectionUnavailable,
                    history,
                    summary);

            await foreach (var e in _orchestrator.RunAsync(request, _turnCancellation!.Token))
                Handle(turn, e);
        }
        catch (OperationCanceledException)
        {
            // The user's own stop. Whatever streamed already stands.
            turn.Status = "Stopped.";
            turn.Failed = false;
        }
        catch (Exception ex)
        {
            // The orchestrator promises not to throw for expected states, so anything here is a defect —
            // logged as one, and still shown as a sentence rather than a stack trace.
            _logger.Error(ex, "Assistant turn failed unexpectedly");
            turn.Status = "Something went wrong running that request.";
            turn.Failed = true;
        }
        finally
        {
            EndTurn(turn);

            // Written here, after the turn is closed, so the record holds the final status, the final elapsed
            // figure and whatever text stood when it stopped. Awaited rather than fired and forgotten: the
            // caller's IsBusy is still true, which is what keeps a new conversation from being started out from
            // under the write. (#849)
            await SaveTurnAsync(turn);
        }
    }

    /// <summary>Repeats the last turn. The evidence for offering this at all: an observed request returned a
    /// gateway 504 after 120s while the identical request to the same model answered in 33s.</summary>
    private async Task RetryAsync(AiTurnViewModel? turn)
    {
        // The turn to repeat is the one whose button was pressed, not the newest. Old failed turns keep their
        // Try again button, so retrying turn 1 after turn 2 has run used to re-send turn 2.
        turn ??= LastTurn;
        if (turn is null) return;

        // Its own question, passed directly. Writing it into the box first destroyed any draft the reader had
        // started typing there — and when a turn was already running, AskAsync's IsBusy guard then returned
        // without sending anything, so the draft was gone and nothing had happened.
        await AskAsync(turn.Task, turn.Question ?? string.Empty);
    }

    private static async Task CopyAsync(AiTurnViewModel turn)
    {
        // global:: throughout: the app's own CST.Avalonia namespace shadows the framework's Avalonia one.
        var clipboard = (global::Avalonia.Application.Current?.ApplicationLifetime
                as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)
            ?.MainWindow?.Clipboard;

        if (clipboard is null || turn is null) return;
        await clipboard.SetTextAsync(turn.CopyText);
    }

    /// <inheritdoc cref="NewConversationCommand"/>
    private void NewConversation()
    {
        if (IsBusy) return;

        LetGoOfSession();
        RefreshSessionsSoon();
    }

    /// <summary>
    /// Empty the panel and forget which conversation it was in — what a new conversation does, and what deleting
    /// the active one leaves behind. Writes nothing: every turn was saved when it ended.
    /// </summary>
    private void LetGoOfSession()
    {
        Turns.Clear();
        this.RaisePropertyChanged(nameof(HasTurns));
        this.RaisePropertyChanged(nameof(LastTurn));

        _session = null;
        _compactions = new List<AiCompactionRecord>();
        RaiseCompactionChanged();

        if (_appState is not null)
        {
            _appState.Current.ActiveAssistantSessionId = null;
            _appState.MarkDirty();
        }

        Status = "";
        UpdateRowAvailability();   // the switcher's label, now rather than after the next listing (#997 UI)
    }

    /// <summary>
    /// Summarise the older turns now — Claude Code's <c>/compact [instructions]</c>. (#998)
    ///
    /// <para><b>[fsnow]</b>: <i>"Manual and auto at a fraction of context length"</i>, <i>"Last 4 turns"</i>. So
    /// every answered turn outside the summary in force is summarised except the last
    /// <see cref="AiCompaction.KeepVerbatim"/>, together with that summary where there is one; the new summary
    /// replaces both in what the next turn sends. <b>Only those turns go to the model</b> — never the whole session
    /// and never a passage.</para>
    ///
    /// <para><b>Nothing on screen changes but the marker.</b> The summarised turns stay in <see cref="Turns"/>,
    /// readable, copyable and retryable; <see cref="AiTurnViewModel.IsSummarised"/> and the marker row say where
    /// the boundary falls.</para>
    ///
    /// <para><b>A failure changes nothing.</b> The error is one sentence in <see cref="Status"/>, and the next turn
    /// sends exactly what it would have sent before. Holds <see cref="IsBusy"/> while the model writes, so no turn
    /// can start against a conversation that is being rewritten; Stop cancels it.</para>
    ///
    /// <para><b>Written at once</b> (ASSISTANT_SESSIONS.md §3.2: the session is rewritten "on rename, and on
    /// compaction"): the summary cost a call and cannot be made again identically.</para>
    /// </summary>
    internal async Task CompactAsync(string? instructions = null)
    {
        if (!CanCompact || _orchestrator is null || _draining) return;

        IsBusy = true;
        IsCompacting = true;
        Status = "";
        BeginWork();

        _turnCancellation?.Dispose();
        _turnCancellation = new CancellationTokenSource();
        var token = _turnCancellation.Token;

        try
        {
            var latest = LatestCompaction();
            var pending = Unsummarised(exclude: null);
            var older = pending.Take(pending.Count - AiCompaction.KeepVerbatim).ToList();

            var asked = string.IsNullOrWhiteSpace(instructions) ? CompactInstructions : instructions;
            var wanted = string.IsNullOrWhiteSpace(asked) ? null : asked.Trim();

            var result = await _orchestrator.CompactAsync(
                new AiCompactionRequest(
                    SummaryExchange(latest),
                    older.Select(t => new AiExchange(DescribeAsked(t), t.MarkedAnswer)).ToList(),
                    wanted),
                token);

            if (!result.Succeeded)
            {
                Status = $"The earlier turns could not be summarised. {result.Error?.Message}".TrimEnd();
                return;
            }

            _compactions.Add(new AiCompactionRecord
            {
                When = DateTimeOffset.Now,
                Summary = result.Summary!,
                AskedLine = result.AskedLine,
                SummarisedTurnIds = Summarised(latest, older),
                Instructions = wanted,
                Automatic = false,
                ProviderId = result.ProviderId,
                ModelId = result.ModelId,
                // A manual summary belongs to no turn, so the record is the only place its cost is kept.
                InputTokens = result.Usage?.InputTokens,
                OutputTokens = result.Usage?.OutputTokens,
            });
            RaiseCompactionChanged();
            CompactInstructions = "";

            if (result.Notices is { Count: > 0 } notices) Status = string.Join(" ", notices);

            // Not LastActive: [suggestion] the list orders by when the conversation was last asked something, and
            // tidying what it sends is not that — the same reasoning as a rename.
            if (_store is not null && _session is not null && !await SaveHeldAsync(_session))
                Status = "The summary could not be saved, so it will not be there next time.";
        }
        catch (OperationCanceledException)
        {
            Status = "Summarising was stopped. Nothing was changed.";
        }
        catch (Exception ex)
        {
            // The orchestrator promises not to throw for expected failures, so this is a defect — logged as one and
            // still shown as a sentence.
            _logger.Error(ex, "Compacting the assistant conversation failed unexpectedly");
            Status = "Something went wrong summarising the conversation. Nothing was changed.";
        }
        finally
        {
            IsCompacting = false;
            IsBusy = false;
            RaiseCompactionChanged();
            EndWork();
        }
    }

    /// <summary>
    /// Every turn a new summary stands in for: the previous summary's turns (it was folded in) and the ones just
    /// summarised, oldest first. So the latest record alone says what the model is no longer shown word for word.
    /// </summary>
    private static List<string> Summarised(AiCompactionRecord? previous, IEnumerable<AiTurnViewModel> turns) =>
        (previous?.SummarisedTurnIds ?? Enumerable.Empty<string>())
        .Concat(turns.Select(t => t.Id))
        .ToList();

    /// <summary>
    /// A compaction the orchestrator made inside a turn — the threshold, or a too-long rejection. (#998)
    ///
    /// <para>Mapped through <see cref="_replayedForCurrent"/>: the event counts history entries from the front, and
    /// that list is those entries' turns in the order they were handed over. The turn's own record then names the
    /// new summary and only the turns sent after it, which is what the model was actually sent.</para>
    /// </summary>
    private void RecordAutomaticCompaction(AiTurnViewModel turn, AiCompacted compaction)
    {
        var count = Math.Clamp(compaction.SummarisedExchanges, 0, _replayedForCurrent.Count);
        var older = _replayedForCurrent.Take(count).ToList();

        var record = new AiCompactionRecord
        {
            When = DateTimeOffset.Now,
            Summary = compaction.Summary,
            AskedLine = compaction.AskedLine,
            SummarisedTurnIds = Summarised(LatestCompaction(), older),
            Automatic = true,
            ProviderId = compaction.ProviderId,
            ModelId = compaction.ModelId,
            InputTokens = compaction.Usage?.InputTokens,
            OutputTokens = compaction.Usage?.OutputTokens,
        };
        _compactions.Add(record);

        _replayedForCurrent = _replayedForCurrent.Skip(count).ToList();
        turn.ReplayedTurnIds = _replayedForCurrent.Select(t => t.Id).ToList();
        turn.SummaryId = record.Id;

        RaiseCompactionChanged();
    }

    /// <summary>
    /// Bring the transcript's compaction marks into line with the summary in force, and re-announce
    /// <see cref="CanCompact"/>. Called wherever <c>_compactions</c> or <see cref="Turns"/> is replaced.
    ///
    /// <para>The marker goes on the first turn after the LAST summarised one, with the count of summarised turns on
    /// screen and the summary. A summarised id that names no turn on screen (a hand-edited file) is simply not
    /// counted.</para>
    /// </summary>
    private void RaiseCompactionChanged()
    {
        var latest = LatestCompaction();
        var summarised = latest is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(latest.SummarisedTurnIds, StringComparer.Ordinal);

        var last = -1;
        var count = 0;
        for (var i = 0; i < Turns.Count; i++)
        {
            var isSummarised = summarised.Contains(Turns[i].Id);
            Turns[i].IsSummarised = isSummarised;
            if (!isSummarised) continue;
            last = i;
            count++;
        }

        for (var i = 0; i < Turns.Count; i++)
        {
            var marks = count > 0 && i == last + 1;
            Turns[i].CompactionMarker = marks ? DescribeSummarised(count) : "";
            Turns[i].CompactionSummary = marks ? latest!.Summary : "";
        }

        this.RaisePropertyChanged(nameof(CanCompact));
    }

    /// <summary>The marker row's text.</summary>
    internal static string DescribeSummarised(int count) =>
        count == 1 ? "1 earlier turn summarised" : $"{count} earlier turns summarised";

    private void Handle(AiTurnViewModel turn, AiTurnEvent e)
    {
        // Every event but Compacting means the summary, if one was being written, has ended — succeeded (Compacted),
        // failed and the turn went on (Started), or failed with the turn (Error). (#998)
        if (e.Kind != AiTurnEventKind.Compacting && IsCompacting) IsCompacting = false;

        switch (e.Kind)
        {
            case AiTurnEventKind.Started when e.Context is { } context:
                // Chrome first: the citation arrives before any text, so the panel can say what it is about
                // while the model is still thinking.
                // A question asked with no book open has no citation; its line already says so (#1137).
                if (!turn.NoBook)
                {
                    turn.Citation = Describe(context.Citation);
                    turn.CitationDetail = DescribeCitationDetail(context.Citation);
                }
                // And the citation ITSELF, not only the two lines drawn from it. This event was the only place
                // it ever appeared and the panel used to drop it here, which left a stored turn readable and
                // unnavigable — nothing in "Mahāvaggapāḷi — para 12" names a file to reopen. (#849)
                turn.StructuredCitation = context.Citation;
                // Which model answered. Structured for the same reason (#849): recovering it from the Sent
                // block would mean matching a field by its English label.
                turn.ProviderId = context.ProviderId;
                turn.ModelId = context.ModelId;
                turn.Notices.Clear();
                foreach (var notice in context.Notices) turn.Notices.Add(notice);
                turn.RaiseNoticesChanged();
                turn.IsPartialPassage = context.PassageTrimmed;
                turn.Sent = context.Sent;
                turn.Status = WaitingMessage(_elapsed.Elapsed, sawReasoning: false);
                break;

            case AiTurnEventKind.Compacting:
                // The wait that follows is a summary being written, not a slow model — say so, and keep the tick from
                // saying otherwise. (#998, review M-2)
                IsCompacting = true;
                turn.Status = SummarisingMessage(_elapsed.Elapsed);
                break;

            case AiTurnEventKind.Compacted when e.Compaction is { } compaction:
                // Before Started, and possibly before a second Started (a too-long rejection sent again): recorded
                // at once, so the turn's record says it was sent with the summary rather than the turns. (#998)
                IsCompacting = false;
                RecordAutomaticCompaction(turn, compaction);
                break;

            case AiTurnEventKind.Text:
            {
                // Two views of one delta, and either half can be empty (see AiTurnEventKind.Text). The marked
                // half is what the model wrote, markers and all — kept for replay to the model and bound to
                // nothing; the visible half is what the reader sees.
                var visible = e.Text is { Length: > 0 };
                lock (_pendingGate)
                {
                    if (e.MarkedText is { Length: > 0 } marked) turn.AppendMarkedAnswer(marked);
                    if (visible)
                    {
                        turn.AppendAnswer(e.Text!);
                        _pendingAnswer = true;
                    }
                }

                // Only renderable text is progress: a delta the filter swallowed whole has put nothing on
                // screen, so the waiting message still has something to say.
                if (!visible) break;

                // Text on screen IS the progress report; the counter has nothing left to say.
                _sawText = true;
                turn.Status = "";
                break;
            }

            case AiTurnEventKind.Reasoning when e.Text is { Length: > 0 }:
                // Never concatenated into the answer — it is the model thinking aloud, not what it is telling
                // the reader — but no longer discarded either. Its ARRIVAL is the difference between a slow
                // request and a dead one, and the panel used to report both as "still waiting".
                lock (_pendingGate)
                {
                    turn.AppendReasoning(e.Text);
                    _pendingReasoning = true;
                }
                _sawReasoning = true;
                break;

            case AiTurnEventKind.Usage when e.Usage is { } usage:
                turn.Usage = FormatUsage(usage);
                // The report as well as the line printed from it: the line has been through :N0, so the same
                // turn reads 1,024 or 1.024 depending on the machine that stored it, and no arithmetic can be
                // done on it afterwards. (#849)
                turn.UsageReport = usage;
                break;

            case AiTurnEventKind.Error when e.Error is { } error:
                Flush(turn);
                // Partial text stands — a mid-stream failure keeps what arrived.
                turn.Status = error.Message;
                turn.Failed = true;
                break;

            case AiTurnEventKind.Completed:
                Flush(turn);
                turn.Status = "";
                turn.Failed = false;
                break;
        }
    }

    /// <summary>
    /// Stops the turn in flight. What the visible stop control calls.
    ///
    /// <para><b>The caller's token first, and the order is the whole point.</b> The orchestrator ends a turn
    /// quietly when the cancellation was not the caller's — <c>catch (OperationCanceledException) when
    /// (!callerToken.IsCancellationRequested)</c> — because being superseded is not a failure. Cancelling
    /// its internal source first opens a gap: if the stream's exception reaches that filter before the
    /// caller token is cancelled, the filter matches, the turn ends by the superseded path, and the reader
    /// gets a partial answer with no "Stopped." line, indistinguishable from a finished one.</para>
    ///
    /// <para>Cancelling the caller's token first makes the filter fail deterministically, so a stop the
    /// reader asked for always reports itself as one. (R6-4)</para>
    /// </summary>
    private void Stop()
    {
        _turnCancellation?.Cancel();
        _orchestrator?.Stop();
    }

    // ---- Shutdown drain (#1018) -------------------------------------------------------------------

    /// <summary>
    /// How long Quit waits for <see cref="DrainAsync"/>. [suggestion] Two seconds: the usual path it waits for is a
    /// cancelled stream unwinding and one session file written (serialize, temp, replace — plus the store's own
    /// 100 ms replace retry on Windows), which is milliseconds, so the bound is only ever reached by something
    /// stuck — a provider that does not honour cancellation, or a disk that does not answer. For that case two
    /// seconds is short enough that Quit still reads as Quit, and well inside the 5-second bounds the rest of
    /// shutdown already uses (<c>ApplicationStateService.Dispose</c>, the MCP bridge). A manual compaction, which is
    /// waited for rather than stopped, is a model call and can easily take longer; <b>[fsnow]</b> chose to wait for it
    /// <i>"within the 2 s limit"</i>, so this one bound covers it too.
    /// </summary>
    internal static readonly TimeSpan ShutdownDrainBound = TimeSpan.FromSeconds(2);

    private readonly object _workGate = new();
    private int _work;
    private TaskCompletionSource? _idle;

    /// <summary>Set by <see cref="DrainAsync"/>, and never cleared: once Quit has begun, no new turn or compaction
    /// starts. Read and written on the UI thread.</summary>
    private bool _draining;

    /// <summary>
    /// Counts the operations a drain waits for — a turn (from the click to its save), a compaction, a rename, a
    /// delete, a switch. Each one's last write is something Quit should not cut off: the turn's save, the summary,
    /// the new name, or the delete's word on <c>ActiveAssistantSessionId</c>. Their trailing list refreshes are
    /// outside the count; they only re-read files.
    /// </summary>
    private void BeginWork()
    {
        lock (_workGate) _work++;
    }

    private void EndWork()
    {
        TaskCompletionSource? idle = null;
        lock (_workGate)
        {
            if (--_work == 0)
            {
                idle = _idle;
                _idle = null;
            }
        }
        idle?.TrySetResult();
    }

    /// <summary>
    /// Settle the conversation before the app quits: stop the turn in flight the way <see cref="StopCommand"/>
    /// does, and wait — at most <paramref name="bound"/> — for its save and for any manual compaction, rename, delete
    /// or switch already running. Answers whether everything finished inside the bound. Never throws. (#1018)
    ///
    /// <para><b>A manual compaction is waited for, not stopped.</b> <b>[fsnow]</b>, asked "When you quit while a
    /// summary (Compact) is still being written, should Quit wait for it, or stop it?", chose <i>"Wait for it (within
    /// the 2 s limit)"</i>: the summary is a paid call, so it is kept if it finishes inside the bound and lost, as
    /// before, if it does not. The automatic summary inside a turn is not covered by that decision and is stopped
    /// with its turn, unchanged.</para>
    ///
    /// <para><b>The same path as Stop, deliberately.</b> A stopped turn is already saved with the text that had
    /// arrived and the "Stopped." line, by the <c>finally</c> in <c>RunAsync</c>; Quit used to exit before that
    /// <c>finally</c> ran. Calling <see cref="Stop"/> rather than a quit-specific cancel means a turn cut off by
    /// Quit is recorded exactly as one the reader stopped, and reopens the same way.</para>
    ///
    /// <para><b>Why this must finish before the state save.</b> A conversation's first turn creates the session
    /// and writes its id into <c>ActiveAssistantSessionId</c> when it ends. Ended after the final state save, the
    /// file exists but the next launch does not know to reopen it. Awaited first, the id is in application state
    /// before <c>ForceSaveAsync</c> serializes it. <c>App.DrainAssistantThenSaveStateAsync</c> holds that order.</para>
    ///
    /// <para><b>On timeout</b> the drain logs and gives up; Quit goes on. Whatever was still pending is lost as it
    /// would have been before #1018 — never corrupted: the store writes a temp file and replaces, so a write the
    /// process exits in the middle of leaves the previous file whole.</para>
    ///
    /// <para><b>No store, no drain.</b> A panel that cannot save has nothing to keep, so nothing is cancelled.
    /// Once called, no new turn or compaction starts (<see cref="_draining"/>).</para>
    /// </summary>
    public async Task<bool> DrainAsync(TimeSpan bound)
    {
        if (_store is null) return true;

        try
        {
            _draining = true;

            Task idle;
            lock (_workGate)
            {
                if (_work == 0) return true;
                idle = (_idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            }

            // Only a TURN is stopped — _current is set from StartTurn to EndTurn, and only for a turn. A manual
            // compaction (_current null) is waited for, not cancelled: [fsnow], asked whether Quit should wait for a
            // summary still being written or stop it, chose "Wait for it (within the 2 s limit)". Stop() cancels the
            // orchestrator's own source too, so calling it during a compaction would stop the summary.
            //
            // The automatic summary inside a turn (the Compacting phase) is part of that turn and is stopped with it,
            // as before #1018; a Compacted event that has already arrived is saved with the turn. His decision did not
            // cover that case.
            if (_current is not null)
            {
                _logger.Information("SHUTDOWN: stopping the assistant turn in flight so it is saved");
                Stop();
            }

            if (await Task.WhenAny(idle, Task.Delay(bound)) == idle) return true;

            _logger.Warning(
                "SHUTDOWN: the assistant did not settle within {Bound}; quitting without waiting further", bound);
            return false;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "SHUTDOWN: could not drain the assistant");
            return false;
        }
    }

    private AiTurnViewModel StartTurn(
        AiTask task, string? question, string? selection, bool clearBox,
        Models.ReadingPositionToken? readingPosition = null)
    {
        var turn = new AiTurnViewModel(task, question)
        {
            // On screen from the first second, so a stale selection — one made before scrolling away and
            // forgotten — is visible immediately rather than discovered in the answer.
            Subject = Summarize(selection),
            Status = "Contacting the provider…",
            ReadingPosition = readingPosition,
        };

        Turns.Add(turn);
        this.RaisePropertyChanged(nameof(HasTurns));
        this.RaisePropertyChanged(nameof(LastTurn));

        // The question has moved into the transcript, so the box empties — the same way every chat box the
        // reader has ever used behaves. Nothing is lost: the turn keeps the question and shows it above its
        // own answer, and Retry puts it back in the box.
        //
        // Cleared HERE rather than on the click, because the refusals above this point never create a turn.
        // Clearing on the click would throw away what the reader typed to tell them the assistant is not
        // configured, or that no book is open — and then they would have to type it again to act on the
        // advice.
        //
        // Not cleared for a Retry, which never took the question from the box in the first place: doing so
        // would wipe a draft the reader is part-way through writing.
        if (clearBox) Question = "";

        _current = turn;
        _sawText = false;
        _sawReasoning = false;
        lock (_pendingGate)
        {
            _pendingAnswer = false;
            _pendingReasoning = false;
        }

        _turnCancellation?.Dispose();
        _turnCancellation = new CancellationTokenSource();

        _elapsed.Restart();
        _flushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(FlushIntervalMs) };
        _flushTimer.Tick += (_, _) => Tick(turn);
        _flushTimer.Start();

        return turn;
    }

    private void Tick(AiTurnViewModel turn)
    {
        Flush(turn);
        turn.ElapsedTime = _elapsed.Elapsed;
        turn.Elapsed = FormatElapsed(_elapsed.Elapsed);

        // The tick owns the status line only while nothing real has arrived, and surrenders it the instant
        // anything does — a progress counter must never overwrite an error message.
        if (!_sawText && !turn.Failed)
            turn.Status = IsCompacting
                ? SummarisingMessage(_elapsed.Elapsed)
                : WaitingMessage(_elapsed.Elapsed, _sawReasoning);
    }

    /// <summary>What the status line says while an automatic summary is being written. (#998)</summary>
    internal static string SummarisingMessage(TimeSpan elapsed) =>
        elapsed.TotalSeconds < 5 ? "Summarising earlier turns…" : $"Summarising earlier turns… {FormatElapsed(elapsed)}";

    /// <summary>
    /// What to say while nothing has come back yet — a ladder, because "slow" and "broken" look identical from
    /// the outside and only the app can tell them apart.
    ///
    /// <para>
    /// A silent wait is the norm on a free or shared endpoint, not a fault: an observed turn against a 550B
    /// model on a <c>:free</c> tier sat for two minutes and then returned a gateway timeout, while a different
    /// request to the same model answered in thirty seconds. The app cannot shorten that — the HTTP timeout is
    /// deliberately infinite, because a finite one truncates long streams and reports it as a cancellation —
    /// so the least it can do is look like waiting rather than like nothing happening, and name the likely
    /// reason before the user concludes the button is broken.
    /// </para>
    ///
    /// <para>
    /// Reasoning outranks the clock: once reasoning is arriving the request is demonstrably alive, and saying
    /// so is worth more than any elapsed figure.
    /// </para>
    /// </summary>
    internal static string WaitingMessage(TimeSpan elapsed, bool sawReasoning)
    {
        if (sawReasoning) return $"Reasoning… {FormatElapsed(elapsed)}";

        return elapsed.TotalSeconds switch
        {
            < 5 => "Waiting for the model…",
            < 30 => $"Waiting for the model… {FormatElapsed(elapsed)}",
            _ => $"Still waiting… {FormatElapsed(elapsed)}. Free and shared endpoints can queue behind other "
                 + "requests, and a large model can take minutes.",
        };
    }

    /// <summary>Elapsed time the way a transcript reports it: seconds until it is minutes.</summary>
    internal static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalMinutes >= 1
            ? $"{(int)elapsed.TotalMinutes}m {elapsed.Seconds}s"
            : $"{elapsed.TotalSeconds:0.0}s";

    private void EndTurn(AiTurnViewModel turn)
    {
        _flushTimer?.Stop();
        _flushTimer = null;
        _elapsed.Stop();
        Flush(turn);
        // The duration as well as the line printed from it — the stopwatch is restarted by the next turn, so
        // after this the turn itself is the only thing that still knows. (#849)
        turn.ElapsedTime = _elapsed.Elapsed;
        turn.Elapsed = FormatElapsed(_elapsed.Elapsed);
        turn.IsRunning = false;
        IsCompacting = false;
        _current = null;
    }

    // ---- Persistence (#849) ----------------------------------------------------------------------

    /// <summary>
    /// Write the conversation, including the turn that has just ended.
    ///
    /// <para><b>The whole session, every turn</b> — not an append. The turn that ended is not the only thing
    /// that changed about the file: <c>LastActive</c> moved, and on the first turn the name was set. A
    /// whole-file replace is also the only version of this that cannot leave unreadable JSON behind.</para>
    ///
    /// <para><b>A failure is a sentence, never an exception.</b> The store answers false; the answer is on
    /// screen either way, and the reader is reading it. What they are told is that the conversation will not be
    /// there next time — which is the part they can act on, by copying the answer.</para>
    /// </summary>
    private async Task SaveTurnAsync(AiTurnViewModel turn)
    {
        if (_store is null) return;

        try
        {
            var session = _session ??= CreateSession(turn);

            session.Turns.Add(turn.ToRecord());
            session.LastActive = DateTimeOffset.Now;

            // Deliberately NOT the turn's cancellation token. A stopped turn is exactly the one whose partial
            // answer most needs keeping, and handing the save the token the reader has just cancelled would
            // abandon the write that was supposed to keep it.
            if (!await SaveHeldAsync(session))
            {
                // The store has already logged why. What is left to say is what it means for the reader.
                Status = "That answer could not be saved, so this conversation will not reopen next time.";
            }
        }
        catch (Exception ex)
        {
            // The store promises not to throw; this catch is for the mapping above it, and the rule is the same
            // either way — a turn the reader can read must not be lost to a problem with a file.
            _logger.Error(ex, "Could not record the assistant turn");
            Status = "That answer could not be saved, so this conversation will not reopen next time.";
        }

        // Whatever the save did: the row's turn count and recency moved if it worked, and the first turn of a
        // conversation is what puts it in the list at all. (#997)
        //
        // NOT awaited. This runs in RunAsync's finally, before AskAsync clears IsBusy, and the store lists by
        // reading every session file in full: awaited, every answer held Stop visible and every command disabled
        // while the whole list was parsed — measured by review at 361–488 ms and ~820 MB allocated per turn with
        // 200 sessions of 30 turns. The list is cosmetic here; nothing in the turn waits on it.
        RefreshSessionsSoon();
    }

    /// <summary>
    /// Start a list refresh without waiting for it. <see cref="RefreshSessionsAsync"/> catches its own failures,
    /// so the continuation is a second net — an exception must reach the log, not the unobserved-task handler.
    /// </summary>
    private void RefreshSessionsSoon()
    {
        _ = RefreshSessionsAsync().ContinueWith(
            t => _logger.Error(t.Exception, "Could not refresh the assistant session list"),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    /// <summary>
    /// The session this panel is now adding to, named from the turn that created it.
    ///
    /// <para><b>[fsnow]</b> chose <i>"Auto from the first turn, renamable"</i>.</para>
    ///
    /// <para>So the name is composed here, once, and never by a model. A preset turn is named for what was asked
    /// and where (<c>Explain · Mahāvaggapāḷi para 12</c>); a question is named by its own first words, because
    /// that is what the reader will recognise in a list and the preset label would be the same on every one of
    /// them.</para>
    /// </summary>
    private AiSession CreateSession(AiTurnViewModel turn)
    {
        var now = DateTimeOffset.Now;
        var session = new AiSession
        {
            Id = AiSession.NewId(),
            Name = NameFor(turn),
            Created = now,
            LastActive = now,
            // The panel's own list, by reference: compactions made before the first save (a panel whose earlier
            // saves all failed) belong to this conversation too. (#998)
            Compactions = _compactions,
        };

        if (_appState is not null)
        {
            // The one thing application state keeps, so the next launch knows which file to reopen. Dirtied
            // rather than saved: the state service owns when it writes.
            _appState.Current.ActiveAssistantSessionId = session.Id;
            _appState.MarkDirty();
        }

        return session;
    }

    /// <summary>The auto-name. <b>[fsnow]</b>: <i>"Auto from the first turn, renamable"</i>.</summary>
    internal static string NameFor(AiTurnViewModel turn)
    {
        // A question names itself. Its first words are what distinguishes it from the next question about the
        // same passage, which the preset label and citation would not.
        if (turn.Task == AiTask.Ask && !string.IsNullOrWhiteSpace(turn.Question))
            return Shorten(turn.Question!, 60);

        var citation = turn.Citation;
        return string.IsNullOrWhiteSpace(citation)
            // No citation to name it by — a turn that failed before the context was assembled. The preset alone
            // is a poor name and still better than an empty row; a rename is one gesture away.
            ? turn.PresetLabel
            : $"{turn.PresetLabel} · {citation}";
    }

    /// <summary>
    /// The first <paramref name="max"/> characters, whitespace collapsed, with an ellipsis where there was more.
    /// Cut at the end rather than elided in the middle, unlike <see cref="Summarize"/>: a name is read from its
    /// start, and a list of names sharing a prefix is the case the reader is scanning for.
    ///
    /// <para><b>Cut on a text element, not a UTF-16 index.</b> <c>collapsed[..max]</c> lands between the halves
    /// of a surrogate pair whenever the 60th character is one — the JSON writer then substitutes U+FFFD, so the
    /// session is named with a replacement character rather than the word the reader typed. Nothing is lost and
    /// it looks like corruption, which for an auto-name is most of the damage. (fable review)</para>
    /// </summary>
    private static string Shorten(string text, int max)
    {
        var collapsed = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\s+", " ");
        if (collapsed.Length <= max) return collapsed;

        // Walk text elements — a pair, a combining sequence or an emoji cluster counts once, the way a reader
        // counts characters — and stop at the last boundary that fits.
        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(collapsed);
        var cut = 0;
        var taken = 0;
        while (enumerator.MoveNext())
        {
            if (taken == max) break;
            cut = enumerator.ElementIndex + ((string)enumerator.Current).Length;
            taken++;
        }

        return $"{collapsed[..cut].TrimEnd()}…";
    }

    /// <summary>
    /// Reload the last conversation, silently. <b>[fsnow]</b>: <i>"Restore the last session silently"</i>.
    ///
    /// <para><b>Called by the app after application state has loaded, not from the constructor.</b> The panel is
    /// built during the dock layout build, which runs BEFORE <c>LoadStateAsync</c> completes — so a constructor
    /// reading <c>ActiveAssistantSessionId</c> would read the default empty state and restore nothing, every
    /// time. The same sequencing <c>SearchViewModel.ApplyState</c> (#87) and <c>DictionaryViewModel.ApplyState</c>
    /// (#479) exist for.</para>
    ///
    /// <para>Idempotent, and it never overwrites a conversation in progress: a panel that already has turns has
    /// been used, and this is a launch-time restore rather than a switch (<see cref="SwitchToSessionAsync"/>).
    /// Both go through <see cref="ReadTranscriptAsync"/> and <see cref="ShowSession"/>, so a conversation reopened
    /// at launch and one switched to from the list render identically — two paths would be two chances to
    /// differ.</para>
    ///
    /// <para><b>The list is filled here too, whether or not anything is restored</b> (#997): a first launch, or
    /// one whose active id never reached disk, still has conversations to offer.</para>
    /// </summary>
    public async Task RestoreAsync(CancellationToken ct = default)
    {
        _restoreStarted = true;

        try
        {
            await RestoreActiveAsync(ct);
        }
        finally
        {
            await RefreshSessionsAsync(ct);
        }
    }

    /// <summary>
    /// <see cref="RestoreAsync"/>, unless a restore has already been started on this panel. What both the launch
    /// and the panel appearing later call, so that whichever comes second does nothing.
    ///
    /// <para><b>Why two callers.</b> <see cref="AssistantRestoreTrigger"/> calls this when application state has
    /// loaded with the assistant on, and when the panel is shown after that — a reader switching the assistant on in
    /// Settings mid-session, whose panel was otherwise never restored. (review, finding 5) Both can fire at launch.</para>
    /// </summary>
    public Task RestoreOnceAsync(CancellationToken ct = default) =>
        _restoreStarted ? Task.CompletedTask : RestoreAsync(ct);

    /// <summary>Set by the first <see cref="RestoreAsync"/>. UI thread only, like every caller of it.</summary>
    private bool _restoreStarted;

    private async Task RestoreActiveAsync(CancellationToken ct)
    {
        if (_store is null || _appState is null) return;
        if (_session is not null || Turns.Count > 0) return;

        var id = _appState.Current.ActiveAssistantSessionId;
        if (string.IsNullOrEmpty(id)) return;

        // Behind any rename, delete or switch in flight, like them (_sessionOps).
        await _sessionOps.WaitAsync(ct);
        try
        {
            var read = await ReadTranscriptAsync(id, ct);

            switch (read.Outcome)
            {
                case TranscriptOutcome.Missing:
                case TranscriptOutcome.Unreadable:
                    // The panel starts empty either way, and only the unreadable case has anything to say — which
                    // OnSessionUnreadable has said, because this load was announced.
                    return;

                // Both leave ActiveAssistantSessionId naming the file, deliberately: it is still on disk, and the
                // next launch should try it again. A delete clears the id. The reader can reach that delete only
                // for Failed: an unmappable file is still listed, so it has a row (IsDeleteBlocked asks about the
                // session the panel HOLDS, so that row stays deletable); a file that cannot be opened is skipped
                // by the listing too, so it has no row until it opens. (review, finding 4)
                case TranscriptOutcome.Unavailable:
                    Status = "The last conversation could not be opened just now. It is still on disk.";
                    return;

                case TranscriptOutcome.Failed:
                    Status = "The last conversation could not be reopened. It is still on disk.";
                    return;
            }

            // Re-checked after the await: the reader can ask a question while the file is being read, and the two
            // must not interleave. A live turn wins — it is on screen, and this is only a restore.
            if (_session is not null || Turns.Count > 0)
            {
                _logger.Information(
                    "Not restoring assistant session {Id}: the panel was used while it was loading", id);
                return;
            }

            // And the id: a delete of this conversation while it was being read clears it before it waits its
            // turn, and showing the session now would put the id back and have the next turn write the deleted
            // file back. (review probe D1)
            if (!string.Equals(_appState.Current.ActiveAssistantSessionId, id, StringComparison.Ordinal))
            {
                _logger.Information(
                    "Not restoring assistant session {Id}: it was deleted or replaced while it was loading", id);
                return;
            }

            ShowSession(read.Session!, read.Turns!);

            _logger.Information(
                "Restored assistant session {Id} with {Count} turn(s)", id, read.Turns!.Count);
        }
        finally
        {
            _sessionOps.Release();
        }
    }

    private enum TranscriptOutcome
    {
        Loaded,

        /// <summary>No such file.</summary>
        Missing,

        /// <summary>A file the store could not read; it has been kept aside, and the reader told where.</summary>
        Unreadable,

        /// <summary>A file that could not be OPENED just now (permission, sharing, another process). Left where it
        /// is and not announced by the store's report; the caller says so. (review, finding 1)</summary>
        Unavailable,

        /// <summary>The file read, and mapping it to turns threw.</summary>
        Failed,
    }

    private readonly record struct Transcript(
        TranscriptOutcome Outcome, AiSession? Session, IReadOnlyList<AiTurnViewModel>? Turns);

    /// <summary>
    /// Read a conversation and map it to turns, touching nothing on the panel. Shared by the launch restore and
    /// by a switch, so the two cannot drift.
    ///
    /// <para><b>Reading and MAPPING are both inside the guard.</b> The store hardens what it reads, but nothing
    /// hardens what the mapping then does with it — a stored duration outside TimeSpan's range is an
    /// OverflowException in FromRecord, from a file the store considered well-formed. Left outside, that exception
    /// unwound through the app's awaited restore call and skipped every restore after it: window state, the
    /// active tool, and the reader's open books. A malformed transcript must cost the transcript, nothing else.
    /// (fable review)</para>
    ///
    /// <para><b>Whole or nothing.</b> Every turn is mapped before any reaches the caller, so a transcript is shown
    /// whole or not at all — half a conversation on screen would read as a conversation.</para>
    /// </summary>
    private async Task<Transcript> ReadTranscriptAsync(string id, CancellationToken ct)
    {
        try
        {
            var (session, report) = await LoadWatchedAsync(id, announce: true, ct);
            if (session is null)
                return new Transcript(
                    report is null ? TranscriptOutcome.Missing
                    : report.Transient ? TranscriptOutcome.Unavailable
                    : TranscriptOutcome.Unreadable, null, null);

            // By id, so a turn's replayed-history can be rebuilt from the ids it stored rather than from copies
            // of earlier answers. Built over the whole session first: the references point backwards today, and
            // a restore that depended on that would break the day compaction reorders anything.
            var byId = new Dictionary<string, AiTurnRecord>(StringComparer.Ordinal);
            foreach (var record in session.Turns)
                byId[record.Id] = record;

            // And the summaries, by id, so a turn sent after a compaction shows the summary it was sent with. (#998)
            var compactionsById = new Dictionary<string, AiCompactionRecord>(StringComparer.Ordinal);
            foreach (var compaction in session.Compactions)
                if (!string.IsNullOrEmpty(compaction.Id)) compactionsById[compaction.Id] = compaction;

            var turns = new List<AiTurnViewModel>(session.Turns.Count);
            foreach (var record in session.Turns)
                turns.Add(AiTurnViewModel.FromRecord(record, byId, compactionsById));

            return new Transcript(TranscriptOutcome.Loaded, session, turns);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not open the assistant session {Id}", id);
            return new Transcript(TranscriptOutcome.Failed, null, null);
        }
    }

    /// <summary>
    /// Put a read conversation on screen and make it the one the panel adds to — and the one the next launch
    /// reopens. Application state is dirtied only when the id actually changes, so a launch-time restore (which
    /// read the id from state) does not schedule a save for nothing.
    /// </summary>
    private void ShowSession(AiSession session, IReadOnlyList<AiTurnViewModel> turns)
    {
        Turns.Clear();
        foreach (var turn in turns) Turns.Add(turn);

        this.RaisePropertyChanged(nameof(HasTurns));
        this.RaisePropertyChanged(nameof(LastTurn));

        _session = session;

        // Its compactions come with it — by reference, see _compactions — so the next turn replays the summary in
        // force rather than every turn it stands in for, and the marker row is where it was. (#998)
        _compactions = session.Compactions;
        RaiseCompactionChanged();

        if (_appState is not null && _appState.Current.ActiveAssistantSessionId != session.Id)
        {
            _appState.Current.ActiveAssistantSessionId = session.Id;
            _appState.MarkDirty();
        }
        UpdateRowAvailability();   // the switcher's label, now rather than after the next listing (#997 UI)
    }

    /// <summary>
    /// The id a switch is loading, while it loads. Delete refuses it, as it refuses the active session while a
    /// turn runs: the switch is about to make it active, and showing a conversation whose file has just gone would
    /// have the next turn's save write it straight back.
    /// </summary>
    private string? _switchingTo;

    /// <summary>
    /// Show a listed conversation in the panel, in place of the one there. (#997)
    ///
    /// <para><b>Nothing is saved on the way out</b> — the conversation being left was written when its last turn
    /// ended, exactly as for <see cref="NewConversationCommand"/>. <b>[fsnow]</b>: <i>"…while saving the current
    /// one."</i></para>
    ///
    /// <para><b>Refused while a turn is in flight</b>, like every other command: a turn's save writes to the
    /// session the panel holds when it ENDS, and swapping that session mid-stream would file the answer in the
    /// conversation switched to. The switch holds <see cref="IsBusy"/> itself while it reads, for the same reason
    /// in the other direction — a question asked mid-load would be saved into the conversation being left, and
    /// then wiped from the screen by the load finishing.</para>
    ///
    /// <para>Switching to the conversation already on screen does nothing. <b>A target that cannot be read leaves
    /// the current conversation on screen</b> and says why in <see cref="Status"/>: an unreadable file has been
    /// kept aside and <c>Unreadable</c> has said where; one that could not be opened just now is left in place and
    /// says so; a missing one (deleted from another window, or by hand) gets its own sentence. The read waits
    /// behind any rename or delete in flight (<see cref="_sessionOps"/>). The list is refreshed either way, which removes the row that could not be
    /// opened.</para>
    ///
    /// <para>[observed] <b>For the view:</b> because a switch holds <see cref="IsBusy"/> while it reads, everything
    /// bound to it behaves as during a turn — the Stop control shows (and has nothing to stop), and the presets and
    /// + disable — for as long as the file takes to read.</para>
    /// </summary>
    public async Task SwitchToSessionAsync(string? id)
    {
        if (_store is null || string.IsNullOrEmpty(id)) return;
        if (IsBusy) return;
        if (_session is not null && string.Equals(_session.Id, id, StringComparison.Ordinal)) return;

        IsBusy = true;
        _switchingTo = id;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _switchDone = done.Task;
        UpdateRowAvailability();

        var locked = false;
        BeginWork();
        try
        {
            // Behind any rename or delete already running, so the file read here is the one they left — a switch
            // that read X while a rename of X was between its read and its write showed the old name, and the next
            // turn wrote it back. See _sessionOps.
            await _sessionOps.WaitAsync();
            locked = true;

            var read = await ReadTranscriptAsync(id, CancellationToken.None);

            switch (read.Outcome)
            {
                case TranscriptOutcome.Loaded:
                    ShowSession(read.Session!, read.Turns!);
                    Status = "";
                    _logger.Information(
                        "Switched to assistant session {Id} with {Count} turn(s)", id, read.Turns!.Count);
                    break;

                case TranscriptOutcome.Unreadable:
                    // OnSessionUnreadable has told the reader where THIS file was kept; saying "not there" on top
                    // of it would be wrong.
                    break;

                case TranscriptOutcome.Unavailable:
                    Status = "That conversation could not be opened just now. It is still on disk.";
                    break;

                case TranscriptOutcome.Missing:
                    Status = "That conversation is no longer on disk.";
                    break;

                case TranscriptOutcome.Failed:
                    Status = "That conversation could not be opened. It is still on disk.";
                    break;
            }
        }
        finally
        {
            if (locked) _sessionOps.Release();
            _switchingTo = null;
            IsBusy = false;
            done.TrySetResult();
            EndWork();
        }

        await RefreshSessionsAsync();
    }

    /// <summary>Completes when the switch in progress (if any) has landed or failed. A rename of the session being
    /// switched to waits on it — see <see cref="RenameSessionAsync"/>.</summary>
    private Task _switchDone = Task.CompletedTask;

    /// <summary>
    /// Give a conversation the reader's own name. <b>[fsnow]</b>: <i>"Auto from the first turn, renamable"</i> —
    /// Claude Code's <c>/rename</c>. Answers whether a name was written. (#997)
    ///
    /// <para><b>Trimmed, and an empty or whitespace name is refused</b>, keeping the old one: a row with no name is
    /// a row the reader cannot find again, and the auto-name was at least something. Nothing else is imposed on
    /// the name — no length cap was asked for, so none is invented.</para>
    ///
    /// <para><b>A rename does not move the conversation in the list.</b> The list is ordered by
    /// <see cref="AiSession.LastActive"/>, which only a turn ending sets; a rename writes the same field back
    /// unchanged. [suggestion] Two reasons: "last active" is shown on the row as when the conversation was last
    /// used, and tidying a name is not using it; and a row that jumped to the top the moment it was renamed would
    /// move out from under the reader working down the list. The store sorts by that field, not by file time,
    /// so the rewrite itself cannot reorder anything.</para>
    ///
    /// <para><b>The active conversation is renamed on the object the panel holds</b>, not on a fresh copy read off
    /// disk: the next turn's save writes that object in full, and a copy renamed beside it would be overwritten
    /// by the old name. For the same reason a listed conversation that becomes active while its file is being read
    /// here is renamed on the panel's object instead.</para>
    ///
    /// <para><b>A rename of the conversation a switch is loading waits for the switch to land</b>, then renames the
    /// object it put on screen. Without the wait, the rename wrote the new name to disk and the switch — which had
    /// already read the file — showed the old one, and the next turn's save wrote the old name back. (review probe
    /// P3) Deferring rather than refusing keeps what the reader typed.</para>
    ///
    /// <para><b>The new name reaches the held object only after it has reached the disk.</b> The rename writes a copy
    /// carrying the new name; the panel's object is renamed once that write has succeeded. So a rename that failed
    /// leaves nothing behind for the switcher or for the next turn's save, and no other save — a turn ending, a
    /// compaction — can serialize a name that has not been written. Setting it first and putting it back on failure
    /// was not enough: a turn ending while the rename's write was pending saved the tentative name, and the next
    /// turn after the failure reverted it. (review probes A, R1)</para>
    ///
    /// <para><b>Allowed while a turn runs.</b> Both saves go through the store's write lock in the order they were
    /// called [observed: <c>AiSessionStore.SaveAsync</c> serializes synchronously, before it awaits that lock]. A
    /// turn's save called while the rename's write is pending holds the OLD name and lands after it; the rename sees
    /// that (<see cref="_heldSaves"/>) and writes the held object once more after taking the name, so the file is in
    /// step with the panel without waiting for the next turn.</para>
    ///
    /// <para><b>Its read and its write are one step against delete and switch</b> (<see cref="_sessionOps"/>): a
    /// delete that landed between them was undone by the write. (review probe C)</para>
    /// </summary>
    public async Task<bool> RenameSessionAsync(string? id, string? name)
    {
        if (_store is null || string.IsNullOrEmpty(id)) return false;

        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return false;

        var written = false;
        var locked = false;
        BeginWork();
        try
        {
            if (string.Equals(_switchingTo, id, StringComparison.Ordinal)) await _switchDone;

            // Read-then-write as one step against delete and switch: a delete that landed between this read and
            // this write was undone by the write (review probe C), and a switch that read the file in the same gap
            // showed the old name. See _sessionOps.
            await _sessionOps.WaitAsync();
            locked = true;

            AiSession? target = ActiveSession(id);
            AiSessionUnreadable? report = null;
            if (target is null)
            {
                (var loaded, report) = await LoadWatchedAsync(id, announce: true, CancellationToken.None);

                // Switched to while it was being read: the panel's object is the one that will be saved from now on.
                target = ActiveSession(id) ?? loaded;
            }

            if (target is null)
            {
                // An unreadable file has been announced with where it was kept; that sentence stays.
                if (report is null) Status = "That conversation is no longer on disk.";
                else if (report.Transient) Status = "That conversation could not be renamed just now.";
            }
            else if (target.Name == trimmed)
            {
                written = true;
            }
            else
            {
                // A COPY carries the new name to disk; the object the panel holds takes it only once that write has
                // succeeded. Named on the held object first, the name was there for any other save to serialize while
                // this one was pending — a turn ending in that window wrote a rename the reader was then told had
                // failed. (review probes A and R1)
                var savesBefore = _heldSaves;
                written = await _store.SaveAsync(CopyWithName(target, trimmed));

                if (!written)
                {
                    Status = "That conversation could not be renamed.";
                }
                else
                {
                    target.Name = trimmed;

                    // A save of the held session called while this one was pending serialized the OLD name and may
                    // have landed after it. Writing once more puts the file in step with the panel now, rather than
                    // at the next turn.
                    //
                    // If THAT write fails, the rename stands — it is on the held session and was written once — but
                    // the file may still carry the old name until the next turn's save, and a quit in between would
                    // bring the old name back. Say so rather than let it happen silently. (review L2)
                    if (ReferenceEquals(target, _session) && _heldSaves != savesBefore
                        && !await SaveHeldAsync(target))
                    {
                        _logger.Warning(
                            "Assistant session {Id} was renamed, but the write after an overlapping save failed; "
                            + "the file may keep the old name until the next turn", id);
                        Status = "The new name could not be saved yet; it will be saved with the next turn.";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not rename the assistant session {Id}", id);
            Status = "That conversation could not be renamed.";
        }
        finally
        {
            if (locked) _sessionOps.Release();
            EndWork();
        }

        await RefreshSessionsAsync();
        return written;
    }

    /// <summary>The session as it stands, with another name — what a rename writes. A round trip through the store's
    /// own options, so the copy holds exactly what a save of the original would, and shares nothing with it.</summary>
    private static AiSession CopyWithName(AiSession session, string name)
    {
        var copy = System.Text.Json.JsonSerializer.Deserialize<AiSession>(
            System.Text.Json.JsonSerializer.Serialize(session, AiSessionStore.JsonOptions),
            AiSessionStore.JsonOptions)!;
        copy.Name = name;
        return copy;
    }

    /// <summary>Saves of the session the panel holds, counted, so a rename can tell whether one was called while its
    /// own write was pending. See <see cref="RenameSessionAsync"/>.</summary>
    private int _heldSaves;

    private Task<bool> SaveHeldAsync(AiSession session)
    {
        _heldSaves++;
        return _store!.SaveAsync(session);
    }

    private AiSession? ActiveSession(string id) =>
        _session is not null && string.Equals(_session.Id, id, StringComparison.Ordinal) ? _session : null;

    /// <summary>
    /// Delete a conversation. <b>No confirmation here</b> — <b>[fsnow]</b> chose <i>"Yes, with confirmation"</i>,
    /// and the question belongs to the view that shows the row; this is what runs once the reader has said yes.
    /// (#997)
    ///
    /// <para><b>Deleting the conversation on screen empties the panel</b>, exactly as <see
    /// cref="NewConversationCommand"/> would: the transcript clears and <c>ActiveAssistantSessionId</c> is cleared,
    /// so neither the next turn nor the next launch brings it back. A conversation that application state names but
    /// the panel does not hold — the launch restore could not open it — loses that line too, so the next launch
    /// does not try it; nothing on screen is touched, since whatever is there belongs to a conversation not yet
    /// saved.</para>
    ///
    /// <para><b>Refused only for the conversation a turn is running in, or the one a switch is loading</b>
    /// (<see cref="IsDeleteBlocked"/>, which the rows' <c>CanDelete</c> reads too): that turn's save, or the next
    /// one after the switch lands, would write the file straight back. Any other row can be deleted mid-turn.</para>
    ///
    /// <para>A load after a failed delete that cannot open the file just now counts as a delete that failed — the
    /// file is still there.</para>
    ///
    /// <para><b>The active conversation is let go of BEFORE anything is awaited.</b> Nothing is running (the guard
    /// above), so nothing can start between the check and the let-go, and no later turn can save into the session
    /// being deleted. The first cut let go only after re-reading the list, and a newer refresh overtaking that one
    /// left the check reading a stale list: the reader was told the delete failed, the transcript stayed on screen,
    /// and the next turn wrote the file back. (review probes P1, P1b)</para>
    ///
    /// <para><b>Whether it worked is decided by the delete, not by the list.</b> The store answers false both for
    /// "no such file" (the work is done) and for a file it could not remove, so a false is followed by a load: a
    /// session still there is a delete that failed. Then the conversation is put back on screen, if the panel has
    /// not been used since. The list refresh afterwards is cosmetic.</para>
    /// </summary>
    public async Task DeleteSessionAsync(string? id)
    {
        if (_store is null || string.IsNullOrEmpty(id)) return;

        if (IsDeleteBlocked(id)) return;

        // Two different things, which the first cut folded into one "active" test. HELD: the conversation is on
        // screen, so the panel lets go of it (and nothing is running — IsDeleteBlocked). POINTED AT: the panel holds
        // nothing, but application state still names this id — the launch restore could not open it — so only that
        // line goes; the turns on screen, if any, belong to a conversation that has not been saved yet. Treating the
        // second as the first refused the delete during that turn while the row offered it. (review probe F)
        var heldSession = ActiveSession(id);
        var heldTurns = heldSession is not null ? Turns.ToList() : null;
        var pointedAt = heldSession is null
                        && string.Equals(_appState?.Current.ActiveAssistantSessionId, id, StringComparison.Ordinal);

        // Counted from before the let-go to after any put-back below, so a drain at Quit waits for the delete's
        // last word on ActiveAssistantSessionId, not just for the file. (#1018)
        BeginWork();
        try
        {
            if (heldSession is not null)
            {
                LetGoOfSession();
            }
            else if (pointedAt)
            {
                _appState!.Current.ActiveAssistantSessionId = null;
                _appState.MarkDirty();
            }

            bool gone;
            var locked = false;
            try
            {
                // After the let-go above, never before it: see the remarks. Behind any rename or switch in flight, so a
                // rename's read-then-write cannot straddle this delete and write the file back. See _sessionOps.
                await _sessionOps.WaitAsync();
                locked = true;

                // Not an announced load: a file that turns out unreadable here is gone from the list either way, and
                // telling the reader about it in the middle of deleting it would be noise. It is logged. A file that
                // could not be OPENED just now is still there, so that is a delete that failed.
                gone = await _store.DeleteAsync(id);
                if (!gone)
                {
                    var (still, report) = await LoadWatchedAsync(id, announce: false, CancellationToken.None);
                    gone = still is null && report?.Transient != true;
                }
            }
            catch (Exception ex)
            {
                // The store promises not to throw; this is the second net, as everywhere else in the panel.
                _logger.Error(ex, "Could not delete the assistant session {Id}", id);
                gone = false;
            }
            finally
            {
                if (locked) _sessionOps.Release();
            }

            if (!gone)
            {
                if ((heldSession is not null || pointedAt)
                    && _session is null && !IsBusy
                    && string.IsNullOrEmpty(_appState?.Current.ActiveAssistantSessionId))
                {
                    if (heldSession is not null)
                    {
                        if (Turns.Count == 0) ShowSession(heldSession, heldTurns!);
                    }
                    else if (_appState is not null)
                    {
                        _appState.Current.ActiveAssistantSessionId = id;
                        _appState.MarkDirty();
                    }
                }

                Status = "That conversation could not be deleted.";
            }
        }
        finally
        {
            EndWork();
        }

        await RefreshSessionsAsync();
    }

    /// <summary>
    /// Whether a conversation's Delete is refused right now: a turn (or compaction) is running in it, or a switch is
    /// loading it — the save that follows would write the file straight back. <b>The one predicate</b> behind both
    /// the refusal in <see cref="DeleteSessionAsync"/> and each row's <see cref="AiSessionRowViewModel.CanDelete"/>,
    /// so a row can never offer a Delete that then does nothing. (review probe F: the two disagreed about an id that
    /// application state named but the panel did not hold.)
    ///
    /// <para>About the session the panel HOLDS, not the id in application state: while the panel holds nothing, a
    /// running turn will save into a NEW conversation, so no save can bring the named file back.</para>
    /// </summary>
    private bool IsDeleteBlocked(string id) =>
        IsBusy
        && (ActiveSession(id) is not null || string.Equals(_switchingTo, id, StringComparison.Ordinal));

    /// <summary>
    /// One rename, delete, switch or restore at a time. Each is a read of a session file followed by a write or a delete of
    /// it (or, for a switch, by the panel adopting what it read), and two of them overlapping on the same file undid
    /// one another: a delete landing between a rename's read and its write was written back by the rename (review
    /// probe C), and a switch reading a file between a rename's read and write showed — and on the next turn saved —
    /// the old name.
    ///
    /// <para>One lock for the panel rather than one per id [suggestion]: these are reader gestures a file read long,
    /// and serialising a rename of X behind a delete of Y costs nothing a reader could notice, where a per-id table
    /// is a second thing to get right. A turn's own save is NOT behind it — the delete and switch guards
    /// (<see cref="IsDeleteBlocked"/>, <see cref="IsBusy"/>) already keep a turn away from the files these touch, and
    /// a turn must never wait on a reader's rename.</para>
    /// </summary>
    private readonly SemaphoreSlim _sessionOps = new(1, 1);

    private int _sessionsGeneration;

    /// <summary>
    /// Re-read the session list and bring <see cref="Sessions"/> into line with it: rows for sessions that are
    /// gone are removed, rows that remain are updated in place and moved into the store's order, new sessions get
    /// new rows. Never throws — a list that cannot be read keeps the rows it had.
    ///
    /// <para><b>Only the newest refresh lands.</b> Refreshes overlap (a turn's save and a rename can both trigger
    /// one), and the store reads files, so an older listing can finish after a newer one; applying it would put
    /// back a row that has just been deleted.</para>
    ///
    /// <para>[observed] The store reads every session file in full to list them — there is no index, a trade it
    /// records as right "while a session list is tens of files". With retention <i>"Forever, no cap"</i> and a
    /// refresh after every turn, that is the cost to watch; the reads happen off the UI thread.</para>
    /// </summary>
    internal async Task RefreshSessionsAsync(CancellationToken ct = default)
    {
        if (_store is null) return;

        var generation = ++_sessionsGeneration;

        IReadOnlyList<AiSessionSummary> summaries;
        try
        {
            summaries = await _store.ListAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not list the assistant sessions");
            return;
        }

        if (generation != _sessionsGeneration) return;

        var wanted = new HashSet<string>(summaries.Select(s => s.Id), StringComparer.Ordinal);
        for (var i = Sessions.Count - 1; i >= 0; i--)
            if (!wanted.Contains(Sessions[i].Id)) Sessions.RemoveAt(i);

        for (var i = 0; i < summaries.Count; i++)
        {
            var summary = summaries[i];
            var at = IndexOfRow(summary.Id);

            if (at < 0)
            {
                Sessions.Insert(i, new AiSessionRowViewModel(summary));
                continue;
            }

            Sessions[at].Update(summary);
            if (at != i) Sessions.Move(at, i);
        }

        UpdateRowAvailability();
        this.RaisePropertyChanged(nameof(HasSessions));
    }

    private int IndexOfRow(string id)
    {
        for (var i = 0; i < Sessions.Count; i++)
            if (string.Equals(Sessions[i].Id, id, StringComparison.Ordinal)) return i;
        return -1;
    }

    /// <summary>
    /// Which row is the active one, and which rows may be deleted now. Called whenever either input changes: the
    /// list, <see cref="IsBusy"/>, or the session the panel holds (every change of which is followed by a
    /// refresh).
    ///
    /// <para>Active is the session the panel HOLDS, not the id in application state: the two differ only when the
    /// active conversation could not be read, and then nothing is on screen for a row to claim.</para>
    /// </summary>
    private void UpdateRowAvailability()
    {
        foreach (var row in Sessions)
        {
            var active = _session is not null && string.Equals(row.Id, _session.Id, StringComparison.Ordinal);
            row.IsActive = active;
            row.CanDelete = !IsDeleteBlocked(row.Id);
        }

        ActiveSessionName = Sessions.FirstOrDefault(r => r.IsActive)?.Name ?? NewConversationName;
    }

    /// <summary>
    /// A transcript that could not be read. One that did not parse has been kept aside, not deleted, and this is
    /// the only place the reader learns either fact. One that could not be opened just now
    /// (<see cref="AiSessionUnreadable.Transient"/>) is still in place and is not announced here — the load's caller
    /// says what it means.
    ///
    /// <para><b>Posted, because this arrives off the UI thread.</b> The store raises it from inside the catch in
    /// its own read, after an <c>await … ConfigureAwait(false)</c> — so a thread-pool continuation. Assigning
    /// <see cref="Status"/> there writes a bound property, Avalonia verifies thread access on that write, and
    /// the resulting exception unwinds through the store's catch and out of its load: the file would be kept
    /// aside correctly and the reader would be told nothing, which is the one outcome this handler exists to
    /// prevent. (fable review)</para>
    ///
    /// <para><b>Guarded rather than always posted</b>, so the sentence still arrives when the report does come
    /// from the UI thread — and so a test host, which has no dispatcher loop to pump a posted callback, can see
    /// it at all. <c>CheckAccess</c> is true on every thread until an <c>Application</c> binds the dispatcher
    /// (measured), which is exactly the difference between the two cases.</para>
    /// </summary>
    private void OnSessionUnreadable(AiSessionUnreadable report)
    {
        // Only a load the reader asked for is announced: the launch restore of the active conversation, a switch,
        // a rename. The list is read at launch and after every turn, and a broken file found THERE is about a
        // conversation the reader never opened — announcing it would put a sentence about some other conversation
        // on the panel after every answer until the file was moved. It is kept aside by the store either way, and
        // logged. (#997 review)
        //
        // Recorded on the watch before anything is posted, so the caller can tell "unreadable, and already said so"
        // from "simply gone" when its load returns, without waiting on the dispatcher. Keyed by the report's own id,
        // so a listing that trips over file Y while a switch is loading X cannot be mistaken for X's report.
        if (!_watchedLoads.TryGetValue(report.Id, out var watch))
        {
            // Warning, not Information: a file that can NEVER be opened (a lasting permission error) is otherwise
            // missing from the list with nothing but this line to say why.
            if (report.Transient)
                _logger.Warning(
                    "An assistant session found while listing ({Id}) could not be opened just now; left in place",
                    report.Id);
            else
                _logger.Warning(
                    "An assistant session found while listing ({Id}) could not be read and has been kept at {Path}",
                    report.Id, report.KeptPath);
            return;
        }

        watch.Report = report;

        // A file that could not be opened just now has not been moved, so "kept at" would be false; the caller,
        // which gets the report back, says what it means for what the reader was doing. (review, finding 1)
        if (!watch.Announce || report.Transient) return;

        var sentence = $"That conversation could not be read. It has been kept at {report.KeptPath}.";

        if (Dispatcher.UIThread.CheckAccess()) Status = sentence;
        else Dispatcher.UIThread.Post(() => Status = sentence);
    }

    /// <summary>A load the panel is waiting on, and the store's report about it if one arrives.</summary>
    private sealed class LoadWatch
    {
        internal LoadWatch(bool announce) => Announce = announce;

        /// <summary>Whether a file kept aside is announced in <see cref="Status"/> — true for a load the reader
        /// asked for, false for the check after a failed delete.</summary>
        internal bool Announce { get; }

        private volatile AiSessionUnreadable? _report;

        /// <summary>Written from the store's thread, read on the UI thread after the load returns.</summary>
        internal AiSessionUnreadable? Report { get => _report; set => _report = value; }
    }

    /// <summary>
    /// The ids whose load the panel is waiting on, while it runs. See <see cref="OnSessionUnreadable"/>. Concurrent
    /// because the store raises its report from a thread-pool continuation.
    /// </summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, LoadWatch> _watchedLoads =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Load a session and catch the store's report about it: a file kept aside (announced on the panel when
    /// <paramref name="announce"/>, rather than only logged) or one that could not be opened just now. Answers the
    /// session (null when missing or unreadable) and the report, null when there was none.
    /// </summary>
    private async Task<(AiSession? Session, AiSessionUnreadable? Report)> LoadWatchedAsync(
        string id, bool announce, CancellationToken ct)
    {
        var watch = new LoadWatch(announce);
        _watchedLoads[id] = watch;
        try
        {
            var session = await _store!.LoadAsync(id, ct);
            return (session, watch.Report);
        }
        finally
        {
            _watchedLoads.TryRemove(new KeyValuePair<string, LoadWatch>(id, watch));
        }
    }

    /// <summary>Moves whatever has accumulated onto the screen, in one property change per kind.</summary>
    private void Flush(AiTurnViewModel turn)
    {
        bool answer, reasoning;
        lock (_pendingGate)
        {
            answer = _pendingAnswer;
            reasoning = _pendingReasoning;
            _pendingAnswer = false;
            _pendingReasoning = false;
        }

        if (answer) turn.PublishAnswer();
        if (reasoning) turn.PublishReasoning();
    }

    internal static string FormatUsage(AiUsageReport usage) =>
        (usage.InputTokens, usage.OutputTokens) switch
        {
            (null, null) => "",
            (var i, null) => $"{i:N0} tokens in",
            (null, var o) => $"{o:N0} tokens out",
            var (i, o) => $"{i:N0} in · {o:N0} out",
        };

    /// <summary>
    /// The selected text, shortened for the subject line. Elided in the middle rather than at the end: the two
    /// places a reader checks to recognise their own selection are where it starts and where it stops.
    /// </summary>
    internal static string Summarize(string? selection, int max = 90)
    {
        if (string.IsNullOrWhiteSpace(selection)) return "";

        var text = System.Text.RegularExpressions.Regex.Replace(selection.Trim(), @"\s+", " ");
        if (text.Length <= max) return text;

        var half = (max - 1) / 2;
        return $"{text[..half].TrimEnd()}…{text[^half..].TrimStart()}";
    }

    /// <summary>
    /// The refusal, phrased for a reader. Each of these is an ordinary state of the app rather than an error:
    /// nothing open yet, a page still settling, a volume whose paragraph numbering needs a sub-book code.
    ///
    /// <para>"Still settling" promises that trying again will work, so it is only for the transient case. A
    /// book without paragraph numbers no longer reaches it: it is placed by its page, or, with no page breaks
    /// either, by the verse the app numbers it by. A book with nothing at all to place it by, which no installed
    /// book is, gets a message that does not promise that waiting helps. (#1193)</para>
    /// </summary>
    internal static string Describe(ReaderStateProblem? problem) => problem switch
    {
        ReaderStateProblem.NoBookOpen => "Open a book first, then ask about the passage you are reading.",
        ReaderStateProblem.NoBookInFront => "Bring the book you mean to the front, then ask again.",
        ReaderStateProblem.PositionUnknown =>
            "The reading position is still settling. Try again in a moment.",
        ReaderStateProblem.NoPositionMarkers =>
            "This book has nothing the reader can number, so it cannot say which passage you are on.",
        ReaderStateProblem.AmbiguousInMultiBook =>
            "This volume contains several books, and the reader cannot yet say which one this paragraph "
            + "belongs to — so the passage would be ambiguous.",
        ReaderStateProblem.AmbiguousBookWindow =>
            "More than one book window is open and none is clearly the one in use. Click into the book you "
            + "mean, then ask again.",
        _ => "The reader could not say which passage you are on.",
    };

    /// <summary>
    /// The conversation as the model is shown it: every earlier turn on screen, oldest first. (#991)
    ///
    /// <para><b>Assembled from the transcript rather than kept as a second list.</b> What the reader can see is
    /// what the model is told, with no third place for the two to drift apart — and it is why Retry re-asks with
    /// the history as it stands now rather than as it stood when the turn it repeats was first sent.</para>
    ///
    /// <para><b>A turn with no answer text is left out.</b> A failed turn is a request the model never answered,
    /// so there is no assistant reply to replay and a lone user message would tell it a question was asked and
    /// silently dropped. A turn with PARTIAL text goes in as it stands: it is on screen, the reader is reading
    /// it, and a follow-up will be about what they read.</para>
    ///
    /// <para><b>What goes back is <see cref="AiTurnViewModel.MarkedAnswer"/>, never <c>Answer</c>.</b> The
    /// screen shows the answer with its <c>[[…]]</c> Pāli markers stripped; the system prompt tells the model to
    /// put those markers on every Pāli span. Replaying the stripped text would hand it a transcript of its own
    /// answers ignoring that instruction, and a model shown its own apparent practice follows it. <b>[fsnow]</b>,
    /// on fixing this before #991 merged: <i>"I want to fix this before we merge."</i></para>
    ///
    /// <para>The turn being started is excluded — it is already in <see cref="Turns"/> by the time this runs,
    /// and its own context is what the current message carries.</para>
    ///
    /// <para><b>A restored turn replays like any other</b> (#849): it carries the marked answer it was written
    /// with, and its question line is the one it was stored with rather than one re-rendered from today's
    /// wording — see <see cref="AiTurnViewModel.RestoredAskedLine"/>. So a follow-up asked after a restart
    /// continues the conversation instead of starting one.</para>
    ///
    /// <para><b>Which turns went in is recorded on the turn</b>, because the stored record says what the model
    /// was sent and that cannot be recomputed later: by the time this turn is written, a newer turn may have
    /// changed what "the turns with answers" means.</para>
    ///
    /// <para><b>After a compaction</b> (#998) the turns the summary in force stands in for are left out, and the
    /// summary comes back in <paramref name="summary"/> to be replayed first; the turns after it go as they always
    /// did. They stay on screen regardless — compaction changes what is sent, not what is shown. Which summary was
    /// sent is recorded on the turn (<see cref="AiTurnViewModel.SummaryId"/>) beside the turn ids.</para>
    /// </summary>
    private IReadOnlyList<AiExchange> HistoryFor(AiTurnViewModel current, out AiExchange? summary)
    {
        var latest = LatestCompaction();
        summary = SummaryExchange(latest);

        var replayed = Unsummarised(exclude: current);

        current.ReplayedTurnIds = replayed.Select(t => t.Id).ToList();
        current.SummaryId = summary is null ? null : latest!.Id;
        _replayedForCurrent = replayed;

        return replayed
            .Select(t => new AiExchange(DescribeAsked(t), t.MarkedAnswer))
            .ToList();
    }

    /// <summary>
    /// The compaction in force: the latest one with a summary in it. A record with a blank summary — which nothing
    /// here writes, and a hand-edited file can hold — counts as no compaction: the orchestrator would not send an
    /// empty summary, so honouring its turn list would send the model neither the turns nor anything in their
    /// place. (review L-3)
    /// </summary>
    private AiCompactionRecord? LatestCompaction()
    {
        for (var i = _compactions.Count - 1; i >= 0; i--)
            if (!string.IsNullOrWhiteSpace(_compactions[i].Summary)) return _compactions[i];
        return null;
    }

    /// <summary>
    /// The answered turns on screen that the summary in force does not stand in for, oldest first — what is
    /// replayed word for word, and what a compaction would draw its older turns from.
    ///
    /// <para>Whitespace-only counts as no answer, matching <c>AiChatOrchestrator.Replay</c>, which drops a pair with
    /// an empty half so no request carries an empty content block. Selecting on HasAnswer alone recorded such a
    /// turn in ReplayedTurnIds and then never sent it, so the stored record claimed the model saw a turn it did
    /// not. One rule, applied in both places. (fable review)</para>
    /// </summary>
    private List<AiTurnViewModel> Unsummarised(AiTurnViewModel? exclude)
    {
        var latest = LatestCompaction();
        var summarised = latest is null
            ? null
            : new HashSet<string>(latest.SummarisedTurnIds, StringComparer.Ordinal);

        return Turns
            .Where(t => !ReferenceEquals(t, exclude)
                        && !string.IsNullOrWhiteSpace(t.MarkedAnswer)
                        && summarised?.Contains(t.Id) != true)
            .ToList();
    }

    /// <summary>The summary in force as the exchange it is replayed as, or null when there is none — or when it is
    /// empty, which the orchestrator would not send and the record must therefore not claim.</summary>
    private static AiExchange? SummaryExchange(AiCompactionRecord? compaction) =>
        compaction is null || string.IsNullOrWhiteSpace(compaction.Summary)
            ? null
            : new AiExchange(compaction.AskedLine ?? AiCompaction.SummaryAskedLine, compaction.Summary);

    /// <summary>
    /// The question side of an earlier turn, as the model is shown it again: which preset, which passage, and
    /// the reader's own words where there were any. (#991)
    ///
    /// <para><b>Built from the app's own chrome, never re-gathered and never parsed out of anything the model
    /// said.</b> The citation is the line the panel already drew from <see cref="CitationRef"/>, which is what
    /// keeps a replayed conversation as trustworthy as the screen it came from; the preset label is there
    /// because "Translate" and "Grammar" asked different things of the same passage and the answers alone do not
    /// say which was asked.</para>
    ///
    /// <para><b>The passage itself is not here.</b> Replaying each turn's full context would send the same
    /// paragraph once per turn; the citation tells the model which passage an earlier answer was about, which is
    /// what a follow-up needs once the reader has moved on. A follow-up that needs the text of a passage the
    /// reader has left will not get it — ask about the passage you are in.</para>
    ///
    /// <para>Nothing in here moves between turns: no clock, no turn number, no count — so an earlier turn is
    /// replayed identically for as long as it is on screen. That is the property a future prompt-cache prefix
    /// would need from this half of the request; the system prompt does not have it today, for reasons recorded
    /// on <see cref="AiChatOrchestrator"/>.</para>
    /// </summary>
    internal static string DescribeAsked(AiTurnViewModel turn)
    {
        // A turn read off disk replays the line it was stored with. The record keeps that line precisely so a
        // later change to the wording below cannot alter what a restored conversation tells the model it was
        // asked — a record of what a model saw that re-renders itself is not a record. (#849)
        if (turn.RestoredAskedLine is { Length: > 0 } stored) return stored;

        var opening = $"\u00ab{turn.PresetLabel}\u00bb";
        var head = string.IsNullOrWhiteSpace(turn.Citation) ? opening : $"{opening} \u2014 {turn.Citation}";
        return turn.HasQuestion ? $"{head}: {turn.Question!.Trim()}" : head;
    }

    /// <summary>
    /// The citation as ONE quiet line, built from the bundle rather than parsed out of the answer: the book's
    /// own name and where in it.
    ///
    /// <para>
    /// Deliberately not the full nav path, and deliberately not every page. The bundle's book name is a path —
    /// <c>tipiṭaka (mūla)/sutta piṭaka/dīgha nikāya/mahāvaggapāḷi</c> — and since #561 the pages cover every
    /// edition the window touches, which for a four-paragraph window is eight references. Both in full, in
    /// bold, ran to four lines and buried the answer they were supposed to caption. The full version lives in
    /// <see cref="DescribeCitationDetail"/>, on the tooltip.
    /// </para>
    /// </summary>
    internal static string Describe(CitationRef? citation)
    {
        if (citation is null) return "";

        var book = LeafBookName(citation.BookName);
        return string.IsNullOrWhiteSpace(citation.NormalizedReference)
            ? book
            : $"{book} — {citation.NormalizedReference}";
    }

    /// <summary>
    /// Everything the headline leaves out: where the book sits in the canon, and every printed page the window
    /// covers, one line per edition. On the tooltip because a reader checking a claim against print wants it,
    /// and a reader reading the answer does not.
    /// </summary>
    internal static string DescribeCitationDetail(CitationRef? citation)
    {
        if (citation is null) return "";

        var lines = new List<string> { citation.BookName };
        if (!string.IsNullOrWhiteSpace(citation.NormalizedReference))
            lines.Add(citation.NormalizedReference);
        lines.AddRange(DescribePagesByEdition(citation.Pages));
        return string.Join("\n", lines);
    }

    /// <summary>
    /// Printed pages, one line per edition with consecutive numbers collapsed: "VRI vol. 2 pp. 1–2".
    ///
    /// <para>
    /// Eight separate references for a window spanning two pages of four editions is the same fact stated
    /// eight times. Grouping is what makes it readable; the ranges are what make it short.
    /// </para>
    /// </summary>
    internal static IReadOnlyList<string> DescribePagesByEdition(IReadOnlyList<SnippetPageRef>? pages)
    {
        if (pages is not { Count: > 0 }) return Array.Empty<string>();

        return pages
            .GroupBy(p => (p.Edition, p.Volume))
            .Select(g =>
            {
                var numbers = g.Select(p => p.Number).Distinct().OrderBy(n => n).ToList();
                var volume = g.Key.Volume > 0 ? $"vol. {g.Key.Volume} " : "";
                var label = EditionLabel(g.Key.Edition);
                return numbers.Count == 1
                    ? $"{label} {volume}p. {numbers[0]}"
                    // En dash, and only when the run is unbroken — "pp. 1-5" for pages 1 and 5 would be a
                    // claim about three pages nobody looked at.
                    : IsUnbroken(numbers)
                        ? $"{label} {volume}pp. {numbers[0]}\u2013{numbers[^1]}"
                        : $"{label} {volume}pp. {string.Join(", ", numbers)}";
            })
            .ToList();
    }

    private static bool IsUnbroken(IReadOnlyList<int> numbers)
    {
        for (var i = 1; i < numbers.Count; i++)
            if (numbers[i] != numbers[i - 1] + 1) return false;
        return true;
    }

    private static string EditionLabel(PageEdition edition) => edition switch
    {
        PageEdition.Vri => "VRI",
        PageEdition.Myanmar => "Myanmar",
        PageEdition.Pts => "PTS",
        PageEdition.Thai => "Thai",
        _ => "Other",
    };

    /// <summary>
    /// The book's own name from the bundle's path. The path is useful context and a poor caption: what a
    /// reader needs beside an answer is which book, not the four levels of canon above it.
    ///
    /// <para><b>Title-cased, the way the book tabs spell it.</b> The bundle's path is converted to Latin without
    /// title case, so this read "sīlakkhandhavaggapāḷi" under every answer, and the same lowercase leaf became
    /// the conversation's auto-name — beside a session list and a tab strip that both read "Sīlakkhandhavaggapāḷi".
    /// <b>[fsnow]</b>, asked whether the citation and the auto-name should be title-cased like the tabs:
    /// <i>"title case? yes"</i> (2026-09-22). <c>ScriptConverter.ToTitleCase</c> is the helper the tabs use, so
    /// the two cannot drift.</para>
    /// </summary>
    internal static string LeafBookName(string? bookName)
    {
        if (string.IsNullOrWhiteSpace(bookName)) return "";
        var segments = bookName.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return CST.Conversion.ScriptConverter.ToTitleCase(segments.Length == 0 ? bookName.Trim() : segments[^1]);
    }
}
