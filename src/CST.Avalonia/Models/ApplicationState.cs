using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using CST.Conversion;

namespace CST.Avalonia.Models;

/// <summary>
/// Modern replacement for CST4 AppState - uses JSON serialization for better debugging
/// </summary>
public class ApplicationState
{
    /// <summary>
    /// File format version for backward compatibility and migrations. A new state is the current version:
    /// with a stale default, a fresh install's IPE-version-2 search terms would be saved labelled 1.0 and
    /// rewritten again by the 1.0 -> 2 step on the next launch. (#1049)
    /// </summary>
    public string Version { get; set; } = ApplicationStateValidator.CurrentVersion;
    
    /// <summary>
    /// Top-level properties this build does not know about, carried through a round-trip. (#883)
    ///
    /// <para><b>What it prevents:</b> a newer build adds a setting, the reader launches an older build once,
    /// and the older build's next save rewrites the file without it. Silently — an unknown property is not an
    /// error to System.Text.Json, it is simply dropped. Frank runs several builds across machines, so a
    /// downgrade is a routine event rather than an accident.</para>
    ///
    /// <para><b>What it does not:</b> extension data is per-object, and this is the root only. A property a
    /// newer build adds INSIDE a nested section still sheds. Covering every persisted type would mean this
    /// member on each of them, and the root is where new sections actually land — so this is the whole of the
    /// cheap half, deliberately, not an oversight.</para>
    ///
    /// <para>Never written by this build (nothing sets it), so an ordinary file gains nothing: a null
    /// extension-data member is skipped by System.Text.Json itself, independently of any ignore
    /// condition the options do or do not set.</para>
    /// </summary>
    [System.Text.Json.Serialization.JsonExtensionData]
    public System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>? UnknownProperties { get; set; }

    /// <summary>
    /// Timestamp when state was last saved
    /// </summary>
    public DateTime LastSaved { get; set; } = DateTime.UtcNow;

    // Main Window State
    public MainWindowState MainWindow { get; set; } = new();
    public SettingsWindowState SettingsWindow { get; set; } = new();

    /// <summary>Which left-tool tab was active at last close — "OpenBookTool" / "SearchTool" / "DictionaryTool"
    /// (a dockable Id). Restored on startup so the tool dock reopens on the tab the user left it on. Empty until
    /// first set; empty restores the default (Select a Book). (#91)</summary>
    public string ActiveLeftToolId { get; set; } = string.Empty;

    /// <summary>
    /// The numbering system the reader last used in Go To — a <c>NavigationType</c> name, or empty if they
    /// have never chosen. (#844)
    ///
    /// <para>Written when the reader presses OK with a well-formed number - never when the dialog merely
    /// opens, and never on cancel. That includes a system the dialog fell back to because this book lacks
    /// the reader's: pressing OK means a page number was typed in that system, which is a use.
    /// <b>[fsnow]:</b> <i>"'the dialog opened on something and you pressed OK'. That's not a thing. You
    /// wouldn't use a numbering system just because it opened to it."</i>
    /// <see cref="ViewModels.PageNumbering.Resolve"/> holds the other half - it picks what to show, and
    /// cannot write anything.</para>
    ///
    /// <para><b>Not "when navigation succeeds"</b>, though an earlier comment here said so: navigation is
    /// an event that runs JS which swallows a missing anchor, so success is not observable from C# at all.
    /// The gate is the reader's intent, which is the honest thing to record anyway.</para>
    ///
    /// <para>The name rather than the enum's number, because the number is positional and this file
    /// outlives builds; an inserted enum member would silently re-point every saved preference.</para>
    /// </summary>
    public string PreferredGoToNumbering { get; set; } = string.Empty;

    // Open Book Dialog State  
    public OpenBookDialogState OpenBookDialog { get; set; } = new();

    // Search Dialog State
    public SearchDialogState SearchDialog { get; set; } = new();

    // Dictionary Dialog State
    public DictionaryDialogState DictionaryDialog { get; set; } = new();

    // Open Book Windows (tabs)
    public List<BookWindowState> BookWindows { get; set; } = new();

    /// <summary>
    /// Ids of on-disk data migrations already applied (see <see cref="Services.DataMigrations"/>).
    /// Tracked by id rather than a version number so migrations can be added out of order and each runs
    /// exactly once. Distinct from <see cref="Version"/>, which versions the shape of THIS file; these
    /// migrate the user data directory around it (dictionaries, indexes, downloaded assets). (#564)
    /// </summary>
    public List<string> AppliedDataMigrations { get; set; } = new();

    /// <summary>
    /// The Assistant conversation to reopen on launch, or null if there is none. (#849)
    ///
    /// <para><b>[fsnow]</b> chose <i>"Restore the last session silently"</i>, so this is read at startup the
    /// way open books and reading positions are — no model call, no prompt.</para>
    ///
    /// <para><b>An id, not the conversation.</b> The transcripts live one file each under
    /// <c>&lt;DataDirectory&gt;/assistant-sessions/</c> (<see cref="Services.Ai.IAiSessionStore"/>): this file
    /// is read synchronously at launch and backed up on a timer, and a session with forty answers in it is a
    /// different weight class from a window rectangle. Everything sharing this file shares its failure mode,
    /// and a transcript is the last thing that should be able to cost a reader their window layout.</para>
    ///
    /// <para>An id naming a session that has since been deleted is not an error — the store answers null and
    /// the panel starts empty.</para>
    /// </summary>
    public string? ActiveAssistantSessionId { get; set; }

    // Application Preferences
    public ApplicationPreferences Preferences { get; set; } = new();
}

/// <summary>
/// Main window state (position, size, etc.)
/// </summary>
/// <summary>
/// Size of the Settings dialog. (#42)
///
/// SIZE ONLY, deliberately — no position. The main window persists X/Y and needs bounds validation against
/// the current screens to avoid reopening off-screen when a monitor goes away; a dialog that always opens
/// centered on its owner cannot have that problem, so the simpler thing is also the safer one.
/// </summary>
public class SettingsWindowState
{
    public double Width { get; set; } = 900;
    public double Height { get; set; } = 700;
}

public class MainWindowState
{
    public WindowState WindowState { get; set; } = WindowState.Normal;
    public double Width { get; set; } = 1400;
    public double Height { get; set; } = 900;
    public double? X { get; set; }
    public double? Y { get; set; }
    public bool IsMaximized { get; set; }
}

/// <summary>
/// Open Book dialog state including tree expansion
/// </summary>
public class OpenBookDialogState
{
    public bool IsVisible { get; set; }
    public double Width { get; set; } = 900;
    public double Height { get; set; } = 700;
    public double? X { get; set; }
    public double? Y { get; set; }

    /// <summary>
    /// Path-keys of the expanded tree nodes (node identity = path of Devanagari text from the root).
    /// Identity-keyed rather than positional, so the saved expansion survives future tree additions or
    /// reordering. (#64)
    /// </summary>
    public List<string> ExpandedNodeKeys { get; set; } = new();

    /// <summary>
    /// Selected book path for restoring selection
    /// </summary>
    public string? SelectedBookPath { get; set; }
}

/// <summary>
/// Search dialog state
/// </summary>
public class SearchDialogState
{
    // Every field is force-serialized (JsonIgnoreCondition.Never) so it round-trips exactly. The global
    // serializer uses WhenWritingDefault, which would otherwise drop a `false` filter from the JSON and
    // let it revert to the `= true` default on load - an unchecked book-type filter would come back
    // checked. (#87)

    // The user's query text, restored verbatim.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string SearchText { get; set; } = string.Empty;

    // Search mode (Exact is implicit when no special chars are present; the UI offers Wildcard/Regex).
    [JsonConverter(typeof(JsonStringEnumConverter))]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public SearchMode SearchMode { get; set; } = SearchMode.Wildcard;

    // Proximity window (words) for multi-unit queries.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int ProximityDistance { get; set; } = 10;

    // Book-type filters (match SearchViewModel.Include*; all on by default).
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeVinaya { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeSutta { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeAbhidhamma { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeMula { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeAttha { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeTika { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public bool IncludeOther { get; set; } = true;

    // Whether the "Include Text Types" box is expanded.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool IsTextTypesExpanded { get; set; }

    // IPE keys of the matching terms the user had selected (drives the occurrences list). Re-selected
    // after the restored query's search repopulates the term list.
    public List<string> SelectedTerms { get; set; } = new();
}

/// <summary>
/// Dictionary dialog state
/// </summary>
public class DictionaryDialogState
{
    public bool IsVisible { get; set; }
    public double Width { get; set; } = 500;
    public double Height { get; set; } = 400;
    public double? X { get; set; }
    public double? Y { get; set; }

    public string UserText { get; set; } = string.Empty;

    /// <summary>Which of the matching headwords was selected, remembered across sessions (#935). Stored as
    /// the headword rather than its position: the list is recomputed by a lookup at restore, against a
    /// dictionary that can be updated between sessions and a matcher that #933 has already changed, so a
    /// position is only correct while the list happens to be identical. Empty until first set.</summary>
    public string SelectedHeadword { get; set; } = string.Empty;
    /// <summary>Preferred dictionary SOURCE id ("vri-childers"/"vri-hindi"/"dpd"/"dppn"), remembered across
    /// sessions (#466). A source identity, never a language code. Empty until first set.</summary>
    public string SourceId { get; set; } = string.Empty;

    /// <summary>User-managed enable/order preference for the dictionary sources (#479). The picker shows
    /// only enabled sources, in this order; disabled ones are hidden but retained here so they can be
    /// re-enabled. A source not listed here (a fresh install) is treated as enabled and appended. Empty
    /// until the user first customizes it — until then every installed source shows, in registry order.</summary>
    public List<DictionarySourcePreference> SourceOrder { get; set; } = new();
}

/// <summary>One row of the dictionary source enable/order preference (#479): a source id and whether it
/// appears in the picker. List position carries the order.</summary>
public class DictionarySourcePreference
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Whether this source shows in the picker. Always serialized — the state writer's global
    /// <c>WhenWritingDefault</c> would otherwise omit <c>Enabled == false</c> (a bool's default), so a
    /// disabled source would silently re-enable on the next launch. <see cref="JsonIgnoreCondition.Never"/>
    /// overrides that per-property. (#479)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Individual book window/tab state
/// </summary>
public class BookWindowState
{
    /// <summary>
    /// Unique identifier for this book window instance (allows multiple instances of same book)
    /// </summary>
    public string WindowId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Index of the book in Books.Inst collection
    /// </summary>
    public int BookIndex { get; set; }

    /// <summary>
    /// Book file name for additional validation
    /// </summary>
    public string BookFileName { get; set; } = string.Empty;

    /// <summary>
    /// Script used for this book display. Forced to always serialize (#323 A9-1): Script.Bengali is enum value 0
    /// = default(Script), which the global WhenWritingDefault would DROP — so a per-book Bengali choice would be
    /// omitted and reload as the Devanagari initializer. Same trap the #224 bools fixed.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Script BookScript { get; set; } = Script.Devanagari;

    /// <summary>
    /// Window position and size (for future windowed mode)
    /// </summary>
    public double Width { get; set; } = 800;
    public double Height { get; set; } = 600;
    public double? X { get; set; }
    public double? Y { get; set; }
    public WindowState WindowState { get; set; } = WindowState.Normal;

    /// <summary>
    /// Display options (#224). Forced to always serialize: the global DefaultIgnoreCondition is
    /// WhenWritingDefault, which would DROP the type-default false — and since ShowFootnotes' initializer is
    /// true, an omitted false round-trips back to true, so "footnotes off" would never persist.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
    public bool ShowFootnotes { get; set; } = true;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
    public bool ShowSearchTerms { get; set; } = true;

    /// <summary>
    /// Search terms for highlighting (if any) - IPE encoded
    /// </summary>
    public List<string> SearchTerms { get; set; } = new();

    /// <summary>
    /// Document ID in Lucene index for this book (needed for search highlighting)
    /// </summary>
    public int? DocId { get; set; }

    /// <summary>
    /// Precomputed search term positions with IsFirstTerm flags (for two-color highlighting)
    /// </summary>
    public List<TermPosition> SearchPositions { get; set; } = new();

    /// <summary>
    /// Current scroll position anchor for restoring position on startup
    /// (e.g., "para123", "V1.0023", "dn1_1", etc.)
    /// </summary>
    public string? CurrentAnchor { get; set; }

    /// <summary>
    /// Canonical reading-position token (#434) — the exact reading position (bracketing anchors + fraction),
    /// preferred over the coarse <see cref="CurrentAnchor"/> on restore. No migration is needed: beta-5 testers
    /// clean-start the app-data dir, so an old file simply has this null and falls back to CurrentAnchor.
    /// </summary>
    public ReadingPositionToken? ReadingPosition { get; set; }

    /// <summary>
    /// Which search hit the user was viewing (1-based), restored so navigation
    /// resumes at "N of Total" instead of resetting to "1 of Total".
    /// </summary>
    public int CurrentHitIndex { get; set; } = 1;

    /// <summary>
    /// Total search hits at save time (count of first-term positions).
    /// </summary>
    public int TotalHits { get; set; }

    /// <summary>
    /// Tab order index
    /// </summary>
    public int TabIndex { get; set; }

    /// <summary>
    /// Whether this tab is currently selected
    /// </summary>
    public bool IsSelected { get; set; }
}

/// <summary>
/// Application-wide preferences
/// </summary>
public class ApplicationPreferences
{
    /// <summary>
    /// Current script for Pali text display. Forced to always serialize (#323 A9-1): Script.Bengali is enum value
    /// 0 = default(Script), which the global WhenWritingDefault would DROP — so a Bengali choice would be omitted
    /// and reload as the Latin initializer, silently resetting every launch. Same trap the #224 bools fixed.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Script CurrentScript { get; set; } = Script.Latin;

    /// <summary>
    /// UI language (for future localization)
    /// </summary>
    public string InterfaceLanguage { get; set; } = "en";

    /// <summary>
    /// Recently opened books (MRU list)
    /// </summary>
    public List<RecentBookItem> RecentBooks { get; set; } = new();

    /// <summary>
    /// Maximum number of recent books to remember. Forced to always serialize (#323 A9-1 class): the initializer
    /// is 10 but the CLR default is 0, which the global WhenWritingDefault would DROP — so a deliberate 0 ("disable
    /// the recent-books list") would be omitted and silently revert to 10 next launch. Same trap the two Script
    /// enums and the #224 bools fixed.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.Never)]
    public int MaxRecentBooks { get; set; } = 10;
}

/// <summary>
/// Recent book item for MRU list
/// </summary>
public class RecentBookItem
{
    public int BookIndex { get; set; }
    public string BookFileName { get; set; } = string.Empty;
    /// <summary>The work opened, for a file that holds several (its div id, #1065); null for the whole book.</summary>
    public string? WorkDivId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public DateTime LastOpened { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Window state enumeration
/// </summary>
public enum WindowState
{
    Normal,
    Minimized,
    Maximized
}