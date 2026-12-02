using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using CST.Avalonia.Constants;
using Microsoft.Extensions.Logging;

namespace CST.Avalonia.Services.Ai;

/// <summary>
/// The names of the prompt templates. Strings rather than an enum because they are also FILE NAMES for the user
/// override, and an enum would put a rename one refactor away from orphaning everyone's edits.
/// </summary>
public static class PromptTemplateNames
{
    /// <summary>The shared system prompt — the grounding contract. Sent with every preset.</summary>
    public const string System = "system";

    public const string Explain = "explain";
    public const string Translate = "translate";
    public const string Grammar = "grammar";
    public const string WordByWord = "word-by-word";

    /// <summary>
    /// The reader's own question. Unlike the four presets it is meaningless without one, which is why the
    /// button that sends it is disabled until something is typed.
    /// </summary>
    public const string Ask = "ask";

    /// <summary>
    /// The same four presets, for when the reader has selected something. <b>Separate documents rather than a
    /// conditional inside one.</b>
    ///
    /// <para>The single-template version put the passage first and large, opened its instructions with
    /// "Translate this passage", and appended "If a selection is given, translate the selection" as the last
    /// line. Models resolve that by mass, and the mass was the passage — so a reader who selected a sentence
    /// and pressed Translate got the surrounding paragraphs translated instead. The reported defect.</para>
    ///
    /// <para>Because <see cref="PromptPlaceholders"/> has no conditionals — deliberately, since these are
    /// user-editable and control flow is a language a user can break — a selection could only ever be an
    /// appended paragraph, never a restructuring. Two documents restore the restructuring while keeping the
    /// ceiling: every sentence in what the model receives is unconditional and true.</para>
    /// </summary>
    public const string ExplainSelection = "explain-selection";
    public const string TranslateSelection = "translate-selection";
    public const string GrammarSelection = "grammar-selection";
    public const string WordByWordSelection = "word-by-word-selection";
    public const string AskSelection = "ask-selection";

    /// <summary>
    /// The summariser's instructions — what compaction sends to have older turns summarised. (#998)
    ///
    /// <para>User-editable like the presets, and for the same reason: it decides what the model is shown of its
    /// own earlier conversation, which is exactly what a reader who cares about the answers may want to adjust.
    /// It is <b>not a preset</b>: it has no passage, no citation and no system prompt of its own, and its
    /// placeholders are its own (<see cref="PromptPlaceholders.AllowedFor"/>).</para>
    /// </summary>
    public const string Compact = "compact";

    /// <summary>
    /// The system prompt and the Ask instruction for a question asked with no book open. (#1137)
    ///
    /// <para>[fsnow, 2026-11-19] <i>"I want an "Ask" button to be available even if no book is open. For that we
    /// need a new prompt template, etc."</i></para>
    ///
    /// <para><b>A system prompt of its own, not a no-book sentence in {{scope}}.</b> [suggestion] The shared one
    /// tells the model, unconditionally, that it is reading an excerpt and must answer from the passage it was
    /// given. With no passage those sentences are false, and the placeholder language has no conditional to remove
    /// them — the same reason the selection variants are separate documents.</para>
    /// </summary>
    public const string SystemNoBook = "system-no-book";
    public const string AskNoBook = "ask-no-book";

    public static IReadOnlyList<string> All { get; } =
        new[]
        {
            System,
            Explain, Translate, Grammar, WordByWord, Ask,
            ExplainSelection, TranslateSelection, GrammarSelection, WordByWordSelection, AskSelection,
            Compact,
            SystemNoBook, AskNoBook,
        };

    /// <summary>
    /// The instruction template for a preset, given whether the reader supplied usable selection text.
    /// </summary>
    /// <param name="hasSelectionText">
    /// True only when there is selection text to put in front of the model. <b>Not the same as "a selection
    /// exists"</b>: a selection the reader made but the app could not read (<c>SelectionState.Unavailable</c>)
    /// routes HERE, to the base variant, because there is nothing to make the subject — while the base
    /// template still tells the model a selection was dropped. Collapsing the two would quietly undo #581's
    /// three-outcomes work.
    /// </param>
    public static string ForTask(AiTask task, bool hasSelectionText) => (task, hasSelectionText) switch
    {
        (AiTask.Explain, false) => Explain,
        (AiTask.Translate, false) => Translate,
        (AiTask.Grammar, false) => Grammar,
        (AiTask.WordByWord, false) => WordByWord,
        (AiTask.Ask, false) => Ask,
        (AiTask.Explain, true) => ExplainSelection,
        (AiTask.Translate, true) => TranslateSelection,
        (AiTask.Grammar, true) => GrammarSelection,
        (AiTask.WordByWord, true) => WordByWordSelection,
        (AiTask.Ask, true) => AskSelection,
        _ => throw new ArgumentOutOfRangeException(nameof(task), task, "No prompt template for this task."),
    };
}

/// <summary>
/// The values a template may substitute. <b>Substitution only — no conditionals, no loops, no expressions.</b>
///
/// <para>That is a deliberate ceiling, because these templates are user-editable (#585) and a template language
/// with control flow is a small programming language the user can break in ways we then have to diagnose. The
/// cost is that a placeholder cannot be omitted when it has nothing to say — so instead every value renders as
/// something self-describing, and "the user selected nothing" is a sentence rather than an empty slot. That
/// turns out to be the better prompt anyway: a model told the selection is absent behaves differently from one
/// handed a blank.</para>
/// </summary>
public static class PromptPlaceholders
{
    public const string OutputLanguage = "outputLanguage";
    public const string Scope = "scope";
    public const string PaliOpen = "paliOpen";
    public const string PaliClose = "paliClose";

    public const string Passage = "passage";
    public const string Citation = "citation";
    public const string Book = "book";
    public const string Selection = "selection";
    public const string Lemmas = "lemmas";
    public const string Apparatus = "apparatus";
    public const string UserQuestion = "userQuestion";
    public const string Provisions = "provisions";

    /// <summary>The turns being compacted, rendered by <see cref="AiCompaction.RenderConversation"/>. Compaction
    /// template only. (#998)</summary>
    public const string Conversation = "conversation";

    /// <summary>What the reader asked the summary to attend to — Claude Code's <c>/compact [instructions]</c>, or a
    /// sentence saying there were none. Compaction template only. (#998)</summary>
    public const string Instructions = "instructions";

    /// <summary>Every placeholder the system prompt and the presets may use. An unknown one is a template error,
    /// not an empty string.</summary>
    public static IReadOnlySet<string> Known { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        OutputLanguage, Scope, PaliOpen, PaliClose,
        Passage, Citation, Book, Selection, Lemmas, Apparatus, UserQuestion, Provisions,
    };

    /// <summary>
    /// The placeholders the compaction template may use. (#998)
    ///
    /// <para><b>A set of its own rather than two more names in <see cref="Known"/>.</b> The summariser has no
    /// bundle — no passage, no citation, no scope — and the presets have no conversation to summarise. One shared
    /// set would let a preset edit say <c>{{conversation}}</c> and validate cleanly, then render it as nothing: the
    /// literal-brace failure the unknown-name check exists to prevent, arriving as a silent blank instead.</para>
    /// </summary>
    public static IReadOnlySet<string> KnownForCompaction { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Conversation, Instructions, OutputLanguage, PaliOpen, PaliClose,
    };

    /// <summary>
    /// The placeholders the no-book templates may use. (#1137)
    ///
    /// <para>A set of its own for the reason <see cref="KnownForCompaction"/> is one: a no-book turn has no passage,
    /// citation, selection or word analysis, so an edit that used one of them would validate and then render as
    /// nothing.</para>
    /// </summary>
    public static IReadOnlySet<string> KnownForNoBook { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        OutputLanguage, PaliOpen, PaliClose, UserQuestion,
    };

    /// <summary>The placeholders a given template may use.</summary>
    public static IReadOnlySet<string> AllowedFor(string templateName) => templateName switch
    {
        PromptTemplateNames.Compact => KnownForCompaction,
        PromptTemplateNames.SystemNoBook or PromptTemplateNames.AskNoBook => KnownForNoBook,
        _ => Known,
    };

    /// <summary>
    /// What a template cannot do without. Two kinds, both load-bearing.
    ///
    /// <para><b>The grounding contract's inputs.</b> A preset template that has lost <c>{{passage}}</c> asks the
    /// model to explain nothing; one that has lost <c>{{citation}}</c> invites an answer with no scope attached —
    /// the exact failure AI_SURFACE_B.md §6 is written against. The system template's requirements carry the
    /// marking instruction and the answer language.</para>
    ///
    /// <para><b>The user's own inputs.</b> <c>{{selection}}</c> and <c>{{userQuestion}}</c> are required for the
    /// same reason, and arguably a stronger one: an override that drops them validates cleanly, and the user then
    /// selects a phrase, types a question, and gets an answer that saw neither — with nothing to indicate it.
    /// That is the one silence this design promises not to permit, and it is worse than the equivalent for the
    /// passage because the user WATCHED themselves supply the input.</para>
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Required { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [PromptTemplateNames.System] = new[] { OutputLanguage, Scope, PaliOpen, PaliClose },

            // The base variants keep {{selection}} required even though nothing is selected on their ordinary
            // path: they also serve the "a selection was made and could not be read" case, and that sentence
            // is the one #581 exists to deliver.
            [PromptTemplateNames.Explain] = new[] { Passage, Citation, Selection, UserQuestion },
            [PromptTemplateNames.Translate] = new[] { Passage, Citation, Selection, UserQuestion },
            [PromptTemplateNames.Grammar] = new[] { Passage, Citation, Lemmas, Selection, UserQuestion },
            [PromptTemplateNames.WordByWord] = new[] { Passage, Citation, Lemmas, Selection, UserQuestion },
            [PromptTemplateNames.Ask] = new[] { Passage, Citation, Selection, UserQuestion },

            // The selection variants need BOTH: {{selection}} is the subject, and {{passage}} is the context
            // that makes the subject readable. An override that deletes the context validates cleanly and then
            // silently degrades every answer, which is why it is required rather than merely recommended.
            [PromptTemplateNames.ExplainSelection] = new[] { Passage, Citation, Selection, UserQuestion },
            [PromptTemplateNames.TranslateSelection] = new[] { Passage, Citation, Selection, UserQuestion },
            [PromptTemplateNames.GrammarSelection] = new[] { Passage, Citation, Lemmas, Selection, UserQuestion },
            [PromptTemplateNames.WordByWordSelection] =
                new[] { Passage, Citation, Lemmas, Selection, UserQuestion },
            [PromptTemplateNames.AskSelection] = new[] { Passage, Citation, Selection, UserQuestion },

            // The turns, the reader's instructions, and the marking instruction's inputs. The markers are required
            // for the reason they are required in the system prompt, and more so: the summary is REPLAYED, so a
            // summary written without them teaches the model its own earlier answers had none. The instructions are
            // required for the reason {{userQuestion}} is — an edit that drops them validates cleanly and then
            // ignores what the reader typed into the Compact box, with nothing to say so. (#998)
            [PromptTemplateNames.Compact] = new[] { Conversation, Instructions, PaliOpen, PaliClose },

            // The system prompt's requirements, less the scope there is none of; and the reader's question, which
            // is the whole of a no-book turn. (#1137)
            [PromptTemplateNames.SystemNoBook] = new[] { OutputLanguage, PaliOpen, PaliClose },
            [PromptTemplateNames.AskNoBook] = new[] { UserQuestion },
        };
}

/// <summary>A template and where it came from.</summary>
/// <param name="IsUserEdited">True when a valid user override was loaded. Drives "reset to default" in Settings.</param>
public sealed record PromptTemplate(string Name, string Text, bool IsUserEdited);

/// <summary>Thrown when a template cannot be used. Carries the reasons so an editor can show them.</summary>
public sealed class PromptTemplateException : Exception
{
    public PromptTemplateException(string name, IReadOnlyList<string> problems)
        : base($"Prompt template '{name}' is not usable: {string.Join("; ", problems)}")
    {
        TemplateName = name;
        Problems = problems;
    }

    public string TemplateName { get; }
    public IReadOnlyList<string> Problems { get; }
}

/// <summary>Reads the prompt templates, preferring a valid user override to the built-in default.</summary>
public interface IPromptTemplateStore
{
    /// <summary>The template in force. Never throws for a bad override — see <see cref="PromptTemplateStore"/>.</summary>
    PromptTemplate Get(string name);

    /// <summary>The built-in text, whatever the user has done to their copy.</summary>
    string GetDefault(string name);

    /// <summary>Validate and persist a user override. Throws <see cref="PromptTemplateException"/> if invalid.</summary>
    void Save(string name, string text);

    /// <summary>Discard the user override and go back to the built-in.</summary>
    void Reset(string name);

    /// <summary>
    /// Overrides that were found but rejected, by template name — so Settings can say WHICH edit was ignored
    /// and why, rather than leaving the user with a template they believe is in force and is not.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlyList<string>> RejectedOverrides { get; }
}

/// <summary>
/// Prompt templates as data: built-in defaults are embedded resources, and the user may override any of them
/// with a file in <c>&lt;app data&gt;/ai-templates/</c>. (#582, AI_SURFACE_B.md §4)
///
/// <para><b>A bad override falls back rather than throwing.</b> An unusable template is a configuration mistake,
/// and taking the AI panel out of service for one would be a bad trade — but falling back SILENTLY would be
/// worse than either, because the user would go on believing their edit was in force while reading answers
/// produced by a different prompt. So: fall back, log, and record the reasons in
/// <see cref="RejectedOverrides"/> for Settings to surface. <see cref="Save"/> validates up front, so the
/// ordinary path is that a bad edit is refused at the point of editing and never reaches disk.</para>
///
/// <para><b>Validation is placeholder-shaped, not prose-shaped.</b> An unknown <c>{{placeholder}}</c> is
/// rejected because it would otherwise reach the model as a literal brace pair, and a missing REQUIRED one is
/// rejected because it silently removes the passage, the citation, or the marking instruction from the prompt.
/// What the user writes AROUND the placeholders is theirs — including instructions we would not have written.
/// The grounding contract is defended by making its inputs non-removable, not by policing wording.</para>
/// </summary>
public sealed class PromptTemplateStore : IPromptTemplateStore
{
    /// <summary>Matches <c>{{name}}</c>, tolerating inner spaces so <c>{{ passage }}</c> is not a mystery failure.</summary>
    internal static readonly Regex PlaceholderPattern = new(@"\{\{\s*([A-Za-z][A-Za-z0-9]*)\s*\}\}", RegexOptions.Compiled);

    private readonly string _overrideDirectory;
    private readonly ILogger<PromptTemplateStore> _logger;
    // Concurrent because this is a DI SINGLETON and Get mutates on every call, including the no-override path.
    // #583's orchestrator and the surface-C endpoints can both be building a prompt at once — a user driving the
    // panel while an MCP agent hits the API is the ordinary cold-agent test setup, not an exotic one — and a
    // plain Dictionary under concurrent write corrupts or throws from deep inside prompt assembly.
    private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _rejected = new(StringComparer.Ordinal);

    public PromptTemplateStore(ILogger<PromptTemplateStore> logger)
        : this(Path.Combine(AppConstants.DataDirectory, "ai-templates"), logger)
    {
    }

    /// <summary>Test seam: point the store at a temp directory instead of the user's real one.</summary>
    internal PromptTemplateStore(string overrideDirectory, ILogger<PromptTemplateStore> logger)
    {
        _overrideDirectory = overrideDirectory;
        _logger = logger;
    }

    /// <summary>A snapshot. Handing out the live map would let a caller enumerate it mid-write.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> RejectedOverrides =>
        new Dictionary<string, IReadOnlyList<string>>(_rejected, StringComparer.Ordinal);

    public PromptTemplate Get(string name)
    {
        var builtIn = GetDefault(name);

        var path = OverridePath(name);
        string text;
        try
        {
            if (!File.Exists(path))
            {
                _rejected.TryRemove(name, out _);
                return new PromptTemplate(name, builtIn, IsUserEdited: false);
            }

            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not read the prompt template override at {Path}; using the built-in", path);
            _rejected[name] = new[] { "the override file could not be read" };
            return new PromptTemplate(name, builtIn, IsUserEdited: false);
        }

        var problems = Validate(name, text);
        if (problems.Count > 0)
        {
            _logger.LogWarning(
                "Prompt template override '{Name}' is not usable ({Problems}); using the built-in",
                name, string.Join("; ", problems));
            _rejected[name] = problems;
            return new PromptTemplate(name, builtIn, IsUserEdited: false);
        }

        _rejected.TryRemove(name, out _);
        return new PromptTemplate(name, text, IsUserEdited: true);
    }

    public string GetDefault(string name)
    {
        EnsureKnown(name);

        // Missing means a build problem — the resource is embedded from this same project — so it fails loudly
        // rather than degrading to an empty prompt, which would produce confident answers about nothing.
        return ReadResource($"Ai.{name}.md")
               ?? throw new PromptTemplateException(name, new[] { "the built-in template resource is missing" });
    }

    public void Save(string name, string text)
    {
        var problems = Validate(name, text);
        if (problems.Count > 0) throw new PromptTemplateException(name, problems);

        Directory.CreateDirectory(_overrideDirectory);
        File.WriteAllText(OverridePath(name), text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        _rejected.TryRemove(name, out _);
        _logger.LogInformation("Saved a user override for prompt template '{Name}'", name);
    }

    public void Reset(string name)
    {
        // Validated like Get and Save. Without this Reset("../../notes") deletes an arbitrary .md — harmless
        // while every caller is trusted, and not once #585 puts a Settings control in front of it.
        EnsureKnown(name);

        var path = OverridePath(name);
        if (File.Exists(path)) File.Delete(path);
        _rejected.TryRemove(name, out _);
        _logger.LogInformation("Reset prompt template '{Name}' to the built-in default", name);
    }

    /// <summary>Everything wrong with a template, all at once — an editor showing one error at a time is a chore.</summary>
    internal static IReadOnlyList<string> Validate(string name, string text)
    {
        EnsureKnown(name);

        var problems = new List<string>();

        if (string.IsNullOrWhiteSpace(text))
        {
            problems.Add("the template is empty");
            return problems;
        }

        var used = PlaceholderPattern.Matches(text)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var allowed = PromptPlaceholders.AllowedFor(name);
        foreach (var unknown in used.Where(u => !allowed.Contains(u)).OrderBy(u => u, StringComparer.Ordinal))
            problems.Add($"{{{{{unknown}}}}} is not a placeholder this template can use");

        foreach (var required in PromptPlaceholders.Required[name].Where(r => !used.Contains(r)))
            problems.Add($"{{{{{required}}}}} is required and is missing");

        // Anything brace-shaped the identifier grammar could not see. {{user_question}}, {{word-by-word}},
        // {{2lemmas}}, {{ pass age }} and an unclosed {{passage all fail to match, so without this pass they are
        // INVISIBLE to the unknown-name check above and reach the model as literal braces — the precise outcome
        // that check exists to prevent, arriving through the one door it does not cover.
        var residue = PlaceholderPattern.Replace(text, string.Empty);
        if (residue.Contains("{{", StringComparison.Ordinal) || residue.Contains("}}", StringComparison.Ordinal))
        {
            problems.Add(
                "there is a '{{' or '}}' that is not a valid placeholder — check for a typo, a space, or a "
                + "missing brace");
        }

        return problems;
    }

    private static void EnsureKnown(string name)
    {
        if (!PromptTemplateNames.All.Contains(name))
            throw new ArgumentOutOfRangeException(nameof(name), name, "Not a prompt template name.");
    }

    private string OverridePath(string name) => Path.Combine(_overrideDirectory, name + ".md");

    private static string? ReadResource(string endsWith)
    {
        var assembly = typeof(PromptTemplateStore).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(endsWith, StringComparison.OrdinalIgnoreCase));
        if (resource is null) return null;

        using var stream = assembly.GetManifestResourceStream(resource);
        if (stream is null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
