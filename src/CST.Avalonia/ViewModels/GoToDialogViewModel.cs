using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Text.RegularExpressions;
using ReactiveUI;
using CST;
using CST.Conversion;
using CST.Navigation;
using Serilog;

namespace CST.Avalonia.ViewModels
{
    public class GoToDialogViewModel : ReactiveObject
    {
        private readonly ILogger _logger;
        private readonly Book _book;
        private readonly string _vriPage;
        private readonly string _myanmarPage;
        private readonly string _ptsPage;
        private readonly string _thaiPage;
        private readonly string _otherPage;
        private readonly BookDisplayViewModel _bookViewModel;

        private string _inputNumber = "";
        private NavigationType _selectedType = NavigationType.Paragraph;
        private bool _isParagraphAvailable = true; // Always available
        private bool _isVriPageAvailable;
        private bool _isMyanmarPageAvailable;
        private bool _isPtsPageAvailable;
        private bool _isThaiPageAvailable;
        private bool _isOtherPageAvailable;

        /// <param name="preferred">
        /// The numbering system the reader last navigated with, or null if they never have. Honoured when
        /// this book carries it and ignored when it does not — see <see cref="PageNumbering.Resolve"/>. The
        /// dialog does not persist it; the caller does, and only when the reader presses OK. (#844)
        /// </param>
        public GoToDialogViewModel(BookDisplayViewModel bookViewModel, NavigationType? preferred = null)
        {
            _logger = Log.ForContext<GoToDialogViewModel>();
            _book = bookViewModel.Book;
            _bookViewModel = bookViewModel;
            _vriPage = bookViewModel.VriPage;
            _myanmarPage = bookViewModel.MyanmarPage;
            _ptsPage = bookViewModel.PtsPage;
            _thaiPage = bookViewModel.ThaiPage;
            _otherPage = bookViewModel.OtherPage;

            // Availability comes from what the BOOK CONTAINS, not from where the reader is sitting (#457).
            // The previous test was `bookViewModel.VriPage != "*"`, reading the page in effect at the current
            // scroll position: "*" means "no page of that edition is in effect HERE", never "this book has no
            // such edition". So the dialog greyed out every system on every book when opened before the anchor
            // cache resolved, and greyed out Myanmar on a Myanmar-paginated book whenever the reader was
            // scrolled above its first page break.
            var editions = bookViewModel.Editions;
            IsVriPageAvailable = PageNumbering.Has(editions, PageEdition.Vri);
            IsMyanmarPageAvailable = PageNumbering.Has(editions, PageEdition.Myanmar);
            IsPtsPageAvailable = PageNumbering.Has(editions, PageEdition.Pts);
            IsThaiPageAvailable = PageNumbering.Has(editions, PageEdition.Thai);
            IsOtherPageAvailable = PageNumbering.Has(editions, PageEdition.Other);

            // Open on what the reader last used, when this book has it; otherwise on a system the book
            // actually has. Paragraph was hardcoded, and it is the weakest address available - ambiguous in
            // 102 of 217 books because numbering restarts per sub-book (#447, #596). (#844)
            SelectedType = PageNumbering.Resolve(preferred, editions);

            _logger.Information("GoToDialog initialized for book: {Book}, Available pages: V={V}, M={M}, P={P}, T={T}, O={O}, default={Default}",
                _book.FileName, IsVriPageAvailable, IsMyanmarPageAvailable, IsPtsPageAvailable, IsThaiPageAvailable, IsOtherPageAvailable, SelectedType);

            // A paragraph number is resolved as it is typed, so the dialog can offer the sections that hold it
            // before OK is pressed (#447).
            this.WhenAnyValue(x => x.InputNumber, x => x.SelectedType)
                .Subscribe(_ => ResolveParagraph());

            // Commands
            var canNavigate = this.WhenAnyValue(
                x => x.InputNumber,
                x => x.SelectedType,
                x => x.ParagraphMissing,
                x => x.HasCandidates,
                x => x.SelectedCandidate,
                (input, type, missing, hasCandidates, selected) =>
                    IsValidInput(input, type)
                    && (type != NavigationType.Paragraph || (!missing && (!hasCandidates || selected != null))));

            NavigateCommand = ReactiveCommand.Create(Navigate, canNavigate);
            CancelCommand = ReactiveCommand.Create(Cancel);
        }

        public string InputNumber
        {
            get => _inputNumber;
            set => this.RaiseAndSetIfChanged(ref _inputNumber, value);
        }

        public NavigationType SelectedType
        {
            get => _selectedType;
            set => this.RaiseAndSetIfChanged(ref _selectedType, value);
        }

        public bool IsParagraphAvailable
        {
            get => _isParagraphAvailable;
            set => this.RaiseAndSetIfChanged(ref _isParagraphAvailable, value);
        }

        public bool IsVriPageAvailable
        {
            get => _isVriPageAvailable;
            set => this.RaiseAndSetIfChanged(ref _isVriPageAvailable, value);
        }

        public bool IsMyanmarPageAvailable
        {
            get => _isMyanmarPageAvailable;
            set => this.RaiseAndSetIfChanged(ref _isMyanmarPageAvailable, value);
        }

        public bool IsPtsPageAvailable
        {
            get => _isPtsPageAvailable;
            set => this.RaiseAndSetIfChanged(ref _isPtsPageAvailable, value);
        }

        public bool IsThaiPageAvailable
        {
            get => _isThaiPageAvailable;
            set => this.RaiseAndSetIfChanged(ref _isThaiPageAvailable, value);
        }

        public bool IsOtherPageAvailable
        {
            get => _isOtherPageAvailable;
            set => this.RaiseAndSetIfChanged(ref _isOtherPageAvailable, value);
        }

        /// <summary>The paragraphs a repeated number could mean, when it is not in the section being read. (#447)</summary>
        public ObservableCollection<GoToCandidate> Candidates { get; } = new();

        public GoToCandidate? SelectedCandidate
        {
            get => _selectedCandidate;
            set => this.RaiseAndSetIfChanged(ref _selectedCandidate, value);
        }
        private GoToCandidate? _selectedCandidate;

        public bool HasCandidates
        {
            get => _hasCandidates;
            private set => this.RaiseAndSetIfChanged(ref _hasCandidates, value);
        }
        private bool _hasCandidates;

        /// <summary>True when the book has no paragraph with the number typed.</summary>
        public bool ParagraphMissing
        {
            get => _paragraphMissing;
            private set => this.RaiseAndSetIfChanged(ref _paragraphMissing, value);
        }
        private bool _paragraphMissing;

        /// <summary>The line above the candidates, or the reason OK is off; null when there is nothing to say.</summary>
        public string? ParagraphMessage
        {
            get => _paragraphMessage;
            private set => this.RaiseAndSetIfChanged(ref _paragraphMessage, value);
        }
        private string? _paragraphMessage;

        // The anchor a paragraph number resolved to, when it resolved to one place.
        private string? _paragraphAnchor;

        private void ResolveParagraph()
        {
            _paragraphAnchor = null;
            Candidates.Clear();
            SelectedCandidate = null;
            HasCandidates = false;
            ParagraphMissing = false;
            ParagraphMessage = null;

            var markers = _bookViewModel.Markers;
            if (SelectedType != NavigationType.Paragraph || markers is null
                || !IsValidInput(InputNumber, NavigationType.Paragraph))
                return;
            if (!int.TryParse(InputNumber.Trim(), out int number))
            {
                // Too many digits for any paragraph.
                ParagraphMissing = true;
                ParagraphMessage = "No such paragraph in this book.";
                return;
            }

            var result = ParagraphGoTo.Resolve(markers, number, _bookViewModel.CurrentSection);
            if (!result.Found)
            {
                ParagraphMissing = true;
                ParagraphMessage = $"No paragraph {number} in this book.";
                return;
            }
            if (result.Anchor != null)
            {
                _paragraphAnchor = result.Anchor;
                return;
            }

            var script = _bookViewModel.BookScript;
            var labels = result.Candidates.Select(c => Label(c, script)).ToList();
            for (int i = 0; i < labels.Count; i++)
            {
                // Two sections can share the nearest heading (their own titles are not in a <head>); the section id
                // then tells the rows apart.
                var label = labels.Count(l => l == labels[i]) > 1 ? $"{labels[i]} ({SectionOf(result.Candidates[i].Anchor)})" : labels[i];
                Candidates.Add(new GoToCandidate(result.Candidates[i].Anchor, label));
            }
            HasCandidates = true;
            SelectedCandidate = Candidates[0];
            ParagraphMessage = $"Paragraph {number} is in:";
        }

        // The candidate's section headings in the book's script, outermost first; the section id where none has one.
        private static string Label(ParagraphCandidate c, Script script)
        {
            if (c.Headings.Count == 0) return SectionOf(c.Anchor);
            return string.Join(" \u203A ", c.Headings.Select(h =>
            {
                try { return ScriptConverter.Convert(h, Script.Devanagari, script, true); }
                catch { return h; }
            }));
        }

        // The section id in a paragraph anchor ("kn1_2" in "para5_kn1_2"); the paragraph's number where it has none.
        private static string SectionOf(string anchor)
        {
            int cut = anchor.IndexOf('_');
            return cut < 0 ? anchor.Substring("para".Length) : anchor.Substring(cut + 1);
        }

        public string? ConstructedAnchor { get; private set; }
        public bool DialogResult { get; private set; }

        public ReactiveCommand<Unit, Unit> NavigateCommand { get; }
        public ReactiveCommand<Unit, Unit> CancelCommand { get; }

        private void Navigate()
        {
            ConstructedAnchor = BuildAnchorName();
            DialogResult = true;

            _logger.Information("Navigate requested: Type={Type}, Input={Input}, Anchor={Anchor}",
                SelectedType, InputNumber, ConstructedAnchor);
        }

        private void Cancel()
        {
            DialogResult = false;
            _logger.Debug("Dialog cancelled");
        }

        private string BuildAnchorName()
        {
            var input = (InputNumber ?? "").Trim();

            switch (SelectedType)
            {
                case NavigationType.Paragraph:
                    // Paragraph number = the leading run of ASCII digits (e.g. "123"). ASCII-only so it
                    // stays consistent with int.TryParse-based page parsing, which rejects non-ASCII Unicode
                    // digits (e.g. Devanagari) that would otherwise build a dead anchor. (SCRIPT-3)
                    var paraDigits = new string(input.TakeWhile(c => c >= '0' && c <= '9').ToArray());
                    if (paraDigits.Length == 0)
                    {
                        _logger.Warning("No paragraph number found in input: {Input}", InputNumber);
                        return "";
                    }

                    // Resolved against the book's markers as the number was typed: the paragraph in the section being
                    // read, else the one the reader picked from the candidates (#447).
                    if (SelectedCandidate != null) return SelectedCandidate.Anchor;
                    if (_paragraphAnchor != null) return _paragraphAnchor;

                    // The book's markers are not loaded yet: the anchor is built from the number alone.
                    // Paragraph anchors: "para123" or "para123_an5" (for Multi books)
                    var anchor = $"para{paraDigits}";

                    // Handle Multi-type books (CST4 pattern: use book code from current position)
                    // E.g., if currently in an5, Go To para 200 navigates to "para200_an5". The code is the book div
                    // of the section the reader reports; the paragraph it reports is a bare number, so reading the
                    // code from that never found one and Go To always landed in the first sub-book. (#596)
                    if (_book.BookType == BookType.Multi)
                    {
                        var bookCode = _bookViewModel.CurrentBookDiv;
                        if (!string.IsNullOrEmpty(bookCode))
                        {
                            anchor += $"_{bookCode}";
                            _logger.Debug("Multi-type book: Added suffix. Anchor={Anchor}, BookCode={BookCode}", anchor, bookCode);
                        }
                    }

                    return anchor;

                // In a book holding several texts, the page in the text being read (#1215), as a paragraph in a
                // Multi book is the one in the current sub-book above.
                case NavigationType.VriPage:     return BuildPageAnchor("V", input, _vriPage, _bookViewModel.DivisionFor(PageEdition.Vri));
                case NavigationType.MyanmarPage: return BuildPageAnchor("M", input, _myanmarPage, _bookViewModel.DivisionFor(PageEdition.Myanmar));
                case NavigationType.PtsPage:     return BuildPageAnchor("P", input, _ptsPage, _bookViewModel.DivisionFor(PageEdition.Pts));
                case NavigationType.ThaiPage:    return BuildPageAnchor("T", input, _thaiPage, _bookViewModel.DivisionFor(PageEdition.Thai));
                case NavigationType.OtherPage:   return BuildPageAnchor("O", input, _otherPage, _bookViewModel.DivisionFor(PageEdition.Other));

                default:
                    _logger.Warning("Unknown navigation type: {Type}", SelectedType);
                    return "";
            }
        }

        // [0-9] (not \d) so validation is ASCII-only, matching int.TryParse-based parsing which rejects
        // non-ASCII Unicode digits. \d would accept e.g. Devanagari digits and then parse to a dead anchor. (SCRIPT-3)
        private static readonly Regex ParagraphInputPattern = new(@"^\s*[0-9]+\s*$", RegexOptions.Compiled);
        private static readonly Regex PageInputPattern = new(@"^\s*[0-9]+(\.[0-9]+)?\s*$", RegexOptions.Compiled);

        /// <summary>
        /// Whether the input is a valid target for the given navigation type: a paragraph number ("123")
        /// for paragraphs, or a page ("23") / volume-qualified page ("2.23") for page editions. Replaces
        /// the old "contains any digit" check that accepted junk like "abc123def". (#66)
        /// </summary>
        internal static bool IsValidInput(string? input, NavigationType type)
        {
            if (string.IsNullOrWhiteSpace(input))
                return false;
            return type == NavigationType.Paragraph
                ? ParagraphInputPattern.IsMatch(input)
                : PageInputPattern.IsMatch(input);
        }

        /// <summary>
        /// Build a page-break anchor matching the book XML's @ed+@n format (e.g. "V1.0023"), where @n is
        /// "&lt;volume&gt;.&lt;page padded to 4&gt;". The input may be a bare page ("23") - the volume is then
        /// derived from the page currently shown for this edition - or an explicit "volume.page" ("2.23").
        /// Corpus volumes run 0-7, so the volume must never be hardcoded. (#66)
        /// <para><paramref name="division"/> is the book div of the text being read, or null outside one. With it
        /// the anchor names that text ("M0.0100_abh2a"), the id a page marker inside a text carries, so a book
        /// whose texts each number their pages from 1 lands in the current text, not the first; where the text
        /// lacks the page, the reader falls back to the page wherever it is. (#1215)</para>
        /// </summary>
        internal static string BuildPageAnchor(string prefix, string input, string? currentPageDisplay,
            string? division = null)
        {
            input = (input ?? "").Trim();
            int volume, page;
            int dot = input.IndexOf('.');
            if (dot >= 0)
            {
                if (!int.TryParse(input.Substring(0, dot), out volume) ||
                    !int.TryParse(input.Substring(dot + 1), out page))
                    return "";
            }
            else
            {
                if (!int.TryParse(input, out page))
                    return "";
                volume = DeriveVolume(currentPageDisplay);
            }

            var anchor = $"{prefix}{volume}.{page:D4}";
            return string.IsNullOrEmpty(division) ? anchor : $"{anchor}_{division}";
        }

        /// <summary>
        /// The volume of the page currently shown for an edition. ParsePage renders volume-0 pages with no
        /// "0." prefix, so a display with no dot (or "*"/empty) means volume 0; otherwise the volume is the
        /// part before the dot (e.g. "2.45" -> 2). (#66)
        /// </summary>
        internal static int DeriveVolume(string? currentPageDisplay)
        {
            if (!string.IsNullOrEmpty(currentPageDisplay) && currentPageDisplay != "*")
            {
                int dot = currentPageDisplay.IndexOf('.');
                if (dot > 0 && int.TryParse(currentPageDisplay.Substring(0, dot), out int v))
                    return v;
            }
            return 0;
        }
    }

    /// <summary>A paragraph the Go To dialog offers, with its section headings as the reader sees them.</summary>
    public sealed record GoToCandidate(string Anchor, string Label)
    {
        public override string ToString() => Label;
    }

    public enum NavigationType
    {
        Paragraph,
        VriPage,
        MyanmarPage,
        PtsPage,
        ThaiPage,
        OtherPage
    }
}
