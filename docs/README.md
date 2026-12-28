# CST Documentation

Welcome to the CST (Chaṭṭha Saṅgāyana Tipiṭaka) project documentation.

## Quick Links

- [Project Overview](architecture/OVERVIEW.md)
- [Current Features & Roadmap](../src/CST.Avalonia/CLAUDE.md)
- Windows port: tracked in [GitHub issue #28](https://github.com/fsnow/cst/issues/28) (Windows epic)
- [Beta 3 Testing](testing/BETA_3_TESTING.md)

## Documentation Structure

### 📐 **architecture/** - System Design & Technical Architecture
Core technical documentation about how the system works:
- [Project Overview](architecture/OVERVIEW.md) - High-level project structure
- [Ideal Pali Encoding (IPE)](architecture/IDEAL_PALI_ENCODING.md) - Script-independent encoding system
- [Lemma Expansion (algorithm for review)](architecture/LEMMA_EXPANSION.md) - Word→lemma→forms→corpus pipeline over DPD data, the `derived_from` word-family definition, homograph handling, and open questions for expert review
- [Character Set Analysis](architecture/CHARACTER_SET_ANALYSIS.md) - Unicode character analysis (2025), findings revised 2026-10 after the Aalekh files were recovered (#1031, #1046)
- [Window & Dock Architecture](architecture/WINDOW_DOCK_ARCHITECTURE.md) - Docking system and window management
- [Dock Subsystem (current behavior)](architecture/DOCK_SUBSYSTEM.md) - Live map of dock handling: object model, ID scheme, CEF WebView lifecycle, failure modes, open design questions
- [Dock/WebView Workarounds Inventory](architecture/DOCK_WEBVIEW_WORKAROUNDS.md) - Every CEF/Dock/NativeControlHost workaround and the reason it exists
- [Reactive Dock ViewModels](architecture/REACTIVE_DOCK_VIEWMODELS.md) - ReactiveUI + Dock base classes
- [Dock Notepad Patterns](architecture/DOCK_NOTEPAD_PATTERNS.md) - ControlRecycling, StaticViewLocator & DockFluentTheme analysis
- [Reactive Dock Refactoring Plan](architecture/REACTIVE_DOCK_REFACTORING_PLAN.md) - Migration strategy for ViewModel refactoring

### 🔧 **implementation/** - Implementation Notes & Postmortems
Lessons learned, known issues, and technical challenges:
- [Cyrillic Encoding Limitation](implementation/CYRILLIC_ENCODING_LIMITATION.md) - Permanent encoding ambiguity
- [CEF Packaging](implementation/CEF_PACKAGING_ISSUE.md) - Chromium helper app bundling
- [Control Recycling CEF Crash](implementation/CONTROL_RECYCLING_CEF_CRASH.md) - WebView crash with dock control recycling
- [Code Signing](implementation/CODE_SIGNING.md) - macOS Developer ID signing
- [Notarization](implementation/NOTARIZATION_TICKET_ISSUE.md) - Kestrel's stapler error 65: cause (a trust override on Apple Root CA - G3), fix, and how to check
- [Documentation Reorganization](implementation/DOCUMENTATION_REORGANIZATION.md) - Docs structure migration

### 🛠️ **development/** - Development Processes
Guides for development workflows:
- [Release Process](development/RELEASE_PROCESS.md) - Steps for releasing new versions
- [subset-book-font.py](development/subset-book-font.py) - Makes the Tibetan book font that ships with the app (#1266)
- [Code Review 2026-07-01](development/CODE_REVIEW_2026-07-01.md) - Multi-agent whole-codebase review (80 findings, ranked; hand-off for the fixing session)
- [Code Review 2026-08 Findings](development/CODE_REVIEW_2026-08_FINDINGS.md) - Fable review of the work since 2026-07-12, by area (81 findings: 4 HIGH now fixed, 26 MED and 51 LOW recorded here only)
- [Cloud / Web Session Setup](development/CLOUD_SESSION_SETUP.md) - Provisioning a fresh remote container: XML corpus download, .NET SDK egress-policy block, CST_XML_DIR
- [Accessibility Naming](development/ACCESSIBILITY_NAMING.md) - AutomationProperties.Name / AutomationId convention, what Avalonia's peers do with them, and what AppleScript can and cannot reach
- [Proposed Claude Skills](development/PROPOSED_CLAUDE_SKILLS.md) - AI assistant skill definitions

### ✨ **features/** - Feature Planning & Specifications
Feature documentation organized by status:

#### **features/implemented/** - Completed Features (Archival)
Historical planning documents for implemented features. Actual implementation may have diverged from original plans - see [IMPLEMENTATION_NOTES.md](features/implemented/IMPLEMENTATION_NOTES.md) for details.

- **search/** - Full-text search system
  - [Search Implementation](features/implemented/search/SEARCH_IMPLEMENTATION.md)
  - [Lucene Indexing](features/implemented/search/INDEXING_IMPLEMENTATION.md)
  - [Phrase & Proximity Search](features/implemented/search/PHRASE_PROXIMITY_SEARCH.md)

- **content/** - Content display and updates
  - [Dark Mode for Books](features/implemented/content/DARK_MODE_BOOKS.md)
  - [Dynamic Welcome Page](features/implemented/content/DYNAMIC_WELCOME_PAGE.md)
  - [Git-based XML Updates](features/implemented/content/GIT_XML_UPDATES.md)

- **navigation/** - Book navigation features
  - [Mul/Attha/Tika Buttons](features/implemented/navigation/MUL_ATTHA_TIKA_BUTTONS.md)
  - [Chapter Lists](features/implemented/navigation/CHAPTER_LISTS.md)

- **ui/** - User interface features
  - [View Menu Panel Management](features/implemented/ui/VIEW_MENU_PANEL_MANAGEMENT.md)

- **ai/** - The Assistant
  - [Selection without the title cap](features/implemented/ai/SELECTION_WITHOUT_TITLE_CAP.md) - #827: the assistant reads the selection by `EvaluateScript` instead of the 4096-character `document.title` channel; decisions, library facts, probe measurements, the 20,000 cut

#### **features/in-progress/** - Current Development
Active work happening now:

- [Go To Implementation](features/in-progress/GO_TO_IMPLEMENTATION.md) - Navigate to page/paragraph dialog
- [PDF Cleanup and Verification](features/in-progress/PDF_CLEANUP_AND_VERIFICATION.md) - PDF surgery and page marker validation
- [View Source PDF Implementation](features/in-progress/VIEW_SOURCE_PDF_IMPLEMENTATION.md) - Burmese PDF viewing
- [Show Source PDF](features/in-progress/SHOW_SOURCE_PDF.md) - View Burmese CST PDFs (core ships; mapping model #76 deferred)
- [Dictionaries](features/in-progress/DICTIONARIES.md) - Pali-English and Pali-Hindi dictionaries (core ships; #25/#109 open)
- [AI Surface B](features/in-progress/AI_SURFACE_B.md) - The in-app Assistant (explain/translate/grammar over the open passage) — v1 by context injection; the beta 6 headline feature
- [Assistant Sessions](features/in-progress/ASSISTANT_SESSIONS.md) - The Assistant's conversations: replayed history, persistence, the session list, compaction (#849, #997, #998); take-me-back (P5) and the shutdown drain still open

- **windows/** - Windows 11 port — planning now tracked in [GitHub issue #28](https://github.com/fsnow/cst/issues/28) (Windows epic + child issues), not docs. The `WindowsFontService` design is folded into [#29](https://github.com/fsnow/cst/issues/29).

#### **features/planned/** - Future Features
Features planned for future implementation (from CST4 analysis):

- [Go To](features/planned/GO_TO.md) - Navigate to page/paragraph
- [Localization Strategy](features/planned/LOCALIZATION_STRATEGY.md) - Multi-language UI
- [Vector Search](features/planned/VECTOR_SEARCH.md) - Semantic search (future exploration)
- [App Intents / Siri & Apple Intelligence](features/planned/APP_INTENTS_SUPPORT.md) - macOS assistant integration (research/feasibility)
- [AI Integration](features/planned/AI_INTEGRATION.md) - Claude & agent access to the corpus (local HTTP + llms.txt, MCP adapter, agent-driven navigation) — design of record
- [Proofreading Client](features/planned/PROOFREADING_CLIENT.md) - CST Reader as a print-check client: error candidates from the tipitaka-xml tools as search hits beside the source PDF, matches/differs/can't-tell judgments, screenshots, GitHub reports through a staging repo (proposal)

### 🔬 **research/** - Research & Exploration
Exploratory research and investigations:
- [Aalekh: non-Pāli letters (#1031)](research/aalekh/non-pali-letters-1031.csv) - CSV: every ṛ/ai/au in the corpus, checked against the original 1990s Aalekh typing, with a proposed classification (letter name, Burmese word, vowel junction, slip, unclear). Background in #1046
- [Alternative Rendering Engines](research/ALTERNATIVE_RENDERING_ENGINES.md) - Comparison of rendering approaches
- [Book Relationships](research/book-relationships/README.md) - epic #422 working doc: the book-relationship model under test, fsnow's decisions, and corpus measurements (paragraph numbering, canonical/añña, how each commentary correlates with its base, Visuddhimagga and the other isolated sets); with [markup-conventions.md](research/book-relationships/markup-conventions.md) describing the 2007–08 `<div>` markup. Scripts in `scripts/`
- [Browser Embedding Options](research/BROWSER_EMBEDDING_OPTIONS.md) - WebView alternatives
- [DPD Dictionary Integration Spike](research/DPD_DICTIONARY_INTEGRATION_SPIKE.md) - #109 third-party dictionary support: DPD + external-dictionary import format
- [Git Integration](research/GIT_INTEGRATION.md) - Git-based features
- [MAUI Blazor POC Plan](research/MAUI_BLAZOR_POC_PLAN.md) - Cross-platform proof of concept planning
- [MAUI Blazor POC Results](research/MAUI_BLAZOR_POC_RESULTS.md) - POC findings and conclusions
- [Provider Environment Variables and Endpoints](research/PROVIDER_ENV_VARS_AND_ENDPOINTS.md) - #682/#678 third-party provider facts (env vars, base URLs, auth shapes, OpenAI-compatible quirks) mined from opencode; input to the `Connections[]` preset list
- [Rendering Requirements](research/RENDERING_REQUIREMENTS.md) - Content rendering needs analysis
- [Search Index Shrink Spike](research/SEARCH_INDEX_SHRINK_SPIKE.md) - #55 dropping redundant term vectors / norms / payloads (~135 MB → ~75 MB)
- [Source PDF Pagination](research/SOURCE_PDF_PAGINATION.md) - #540 pages missing from the scans (derived from XML page-marker gaps; fixed for navigation) and why two-page spreads reverse (Chrome's fixed pairing vs Preview's; why not to patch the PDFs)
- [Source PDF Content Map](research/SOURCE_PDF_CONTENT_MAP.md) - Every page of every mapped source PDF as book or non-book content, checked against the scans, with the PDF problems found per hash
- [Structural Markup Inventory](research/STRUCTURAL_MARKUP_INVENTORY.md) - corpus `<div>` coverage (78/217 structured); ground truth for the book-mapping / navigation cluster (#24/#76/#174/#314/#266). Regenerable via `structural_markup_inventory.py`
- [Strategic Technology Options](research/STRATEGIC_TECHNOLOGY_OPTIONS.md) - Technology direction evaluation

### 📚 **reference/** - Reference Materials
Corpus reference tables, external resources and CST4 feature references:

- [Page numbering by book](reference/PAGE_NUMBERING_BY_BOOK.md) — which of the five print editions (VRI, Myanmar, PTS, Thai, Other) each of the 217 books is paginated to, and what that means for Go To, the status bar and citable page references. Generated by `reference/page_numbering_by_book.py`; re-run after a corpus update rather than editing

> **The CST4 sources are no longer in the working tree** (removed August 2026 — see
> [Legacy CST4 Development](../README.md#legacy-cst4-development)). These documents still cite `src/Cst4/...`
> paths deliberately; read any of them with `git show cst4-final:<path>`. `cst4-final` is the authoritative
> CST4, not the copy that used to sit on `main`.

- **cst4/** - CST4 feature reference documentation
  - [Lucene Indexing](reference/cst4/LUCENE_INDEXING.md)
  - [Search System](reference/cst4/SEARCH.md)
  - [State Management](reference/cst4/STATE_MANAGEMENT.md)
  - [Splash Screen](reference/cst4/SPLASH_SCREEN.md)
  - [Keyboard Shortcuts](reference/cst4/KEYBOARD_SHORTCUTS.md)
  - [OpenCode provider/model UI study](reference/OpenCode/opencode-provider-ux-notes.md) — 9 screenshots + notes; design reference for the #689 provider/model rework

- **sinhala/** - Sinhala script reference PDFs
  - Error Corrections (2011)
  - Halanth Analysis (2007)
  - Font Samples (2014)

### 🧪 **testing/** - Test Plans & Results
- [AI testing prompts](testing/ai-prompts/README.md) - prompts handed to a cold AI agent to exercise the local API / MCP surface; doubles as a fixed eval set across model releases
- [Local API cold tests](testing/LOCAL_API_COLD_TESTS.md) - the five cold-agent prompts the AI features were actually developed against, plus the model matrix (Opus / Fable / Sonnet / Haiku / Codex) and the four signals each run is scored on
- [Pāli fidelity cases](testing/PALI_FIDELITY_CASES.md) - the fixed eval set for surface B output: Pāli questions with authoritative answers, tracked as durable cases with dated per-model observations (grounded vs not)
- [UI Smoke Test](testing/UI_SMOKE_TEST.md) - printable click-through checklist for validating a build on a target machine (esp. bare-metal Windows), with a Windows-specific risk map
- [Beta 3 Testing](testing/BETA_3_TESTING.md) - Beta 3 test results and notes
- [Dictionary CST4 Capture Plan](testing/DICTIONARY_CST4_CAPTURE_PLAN.md) - CST4 Dictionary lookups to screenshot as regression oracles (#25)
- [CST4 Parity Checklist](testing/CST4_PARITY_CHECKLIST.md) - CST4↔Avalonia feature-by-feature comparison to drive a side-by-side review

### 📝 **blog/** - Blog Posts & Articles
- [Git Hash Comparison for File Sync](blog/GIT_HASH_COMPARE.md) - Blog post on efficient GitHub file syncing

## Workflow: Feature Document Lifecycle

Documentation follows a clear workflow through the `features/` directory:

1. **Planning** → `features/planned/` - Feature researched, not yet started
2. **Active Development** → `features/in-progress/` - Currently being implemented
3. **Completed** → `features/implemented/` - Feature shipped, planning doc archived

This workflow makes it easy to see what's done, what's being worked on, and what's coming next.

## For Developers

### Implementing a New Feature
1. Check `features/planned/` for existing research
2. Create planning doc in `features/in-progress/[category]/`
3. Implement feature
4. Move doc to `features/implemented/[category]/`
5. Document any divergences in [IMPLEMENTATION_NOTES.md](features/implemented/IMPLEMENTATION_NOTES.md)

### Reporting Implementation Issues
Document in `implementation/` with:
- Clear description of the issue
- Root cause analysis
- Workarounds or solutions
- Whether it's permanent or fixable

### Researching New Ideas
Create exploration docs in `research/` - these may eventually move to `features/planned/`

## For Users

- **Current Features**: See [CLAUDE.md](../src/CST.Avalonia/CLAUDE.md#current-functionality)
- **Planned Features**: See [Outstanding Work](../src/CST.Avalonia/CLAUDE.md#outstanding-work)
- **Known Issues**: See [implementation/](implementation/)
- **Testing**: See [testing/](testing/)

## Contributing

When adding new documentation:
- Choose the appropriate category
- Use clear, descriptive filenames
- Include creation date and status in document headers
- Link related documents
