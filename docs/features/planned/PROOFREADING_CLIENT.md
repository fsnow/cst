# Proofreading in CST Reader: error candidates and print checks

**Status:** planned, not started. Written 2026-12-04 from a design conversation with fsnow in the tipitaka-xml correction session.

The design work spans two places:
- **CST Reader** (this repo): review mode, marking the word on the page image, and filing reports.
- **The error-finding tools:** the private repo fsnow/tipitaka-xml-tools, which would produce the candidates file.

Provenance follows [CLAUDE.md](../../../CLAUDE.md#mark-provenance-whose-idea-is-it):
- **[fsnow]** marks fsnow's own words, quoted from the conversation. These are binding.
- **[suggestion]** marks the agent's reasoning. It is advisory.
- **[observed]** marks a checked fact, with its source.

This builds on three open issues and doesn't repeat them:
- #1109, the epic: a word highlighted in the text and in the scanned page, stored as a record that someone else can review.
- #1106: a source-page viewer showing hosted page images instead of the PDF.
- #1105: the page images, their manifest, and the ticket a report turns into.

Almost everything in "Proposed design" is a suggestion. What fsnow has said so far is quoted below: the two ideas and the user base.

## Background

### How corrections work now

[observed] Possible errors come from a set of strategies documented in `ERROR-FINDING.md` in the tools repo. Among them are:
- words DPD doesn't know (the "DPD-unknown hapax" method)
- stacked-letter and phonological oddities
- stray spaces before particles
- page-number digits leaked into the text
- and others.

Each candidate is checked by hand:
1. Find the word with CST Reader search.
2. Open the source PDF at the right page.
3. Read the print.
4. File a tipitaka-xml issue with a screenshot.
5. Fix it in a PR.

Words that match the print are recorded in `hapax/as-printed.md` so they aren't proposed again.

[fsnow] "one of the things that makes it's slow and cumbersome right now to check these errors is that we have to search for them in CST reader, then find the right location in the PDF. The latter is getting better as we have improved the PDFs and the start pages."

[observed] CST4 had Ctrl+B, a finder for phonologically unusual words. Many old osTicket issues titled "Crtl+B" came from it. CST Reader has no equivalent: searching `src/` on main for "Ctrl+B" and "unusual" finds no such command.

### Who might use it

[fsnow] "CST4 has an installed user base that is somewhere from the hundreds to the low single digit thousands. I have never had a way to track that but it's bigger than you would think. CST4 only added the View Source feature in the late 2010s and it was undocumented and limited mostly to [a VRI volunteer]. The fact that CST Reader is making the source PDFs available and visible through the interface is itself revolutionary and it is hard to predict how much uptake we would get for an error correction feature like this."

## The two ideas [fsnow]

> "That CST Reader becomes a full-blown error checking client. One idea is that we have something like control B, but it implements the exact strategies that we have been refining and error, checking including checking, DPD, head words, etc., and that this would integrate with search in the same way that control B did. That is, you could navigate from one potential error to the next using the hit highlighting navigation."

> "The second idea is that we have a database of potential errors and that CST reader would connect to that database navigate to the word candidate and that a screenshot could be taken there and uploaded. The CST Reader user could make a judgment about the word and a GitHub issue would be created automatically with the word, the potential fix which would be typed in CST Reader and the screenshot. I'm thinking then that CST Reader would be sort of like the client interface for Project Gutenberg Distributed Proofreaders, a project that I once participated in. There are all kinds of questions: about authentication from CST Reader to GitHub, even from CST Reader to the database of potential errors."

(fsnow dictated this on a phone; the quotes are as received.)

## Proposed design [suggestion]

### 1. The strategies stay outside the reader; CST Reader reads their output

- The strategies change week to week: a new rule, a refined DPD check, a longer as-printed list. Rewriting them in C# would mean a new CST Reader release for every change.
- Instead, the tools produce a **candidates file**, and CST Reader loads it.
- This gives the first idea (Ctrl+B-style navigation over our real strategies) without moving the strategies into the app.

A sketch of one entry:

```json
{
  "id": "dpdunk-s0202m-0412",
  "strategy": "dpd-unknown-hapax",
  "book": "s0202m.mul.xml",
  "word": "<Latin transliteration of the word as in the text>",
  "occurrence": 3,
  "before": "<a few words before it>",
  "after": "<a few words after it>",
  "anchor": "para412",
  "proposed": "<suggested reading, if any>",
  "evidence": { "dpd": "unknown", "corpus_count": 1, "note": "…" },
  "base_commit": "<tipitaka-xml commit the scan ran on>"
}
```

`occurrence` counts from the start of the book; §2 explains why.

The file can be published where anyone can read it, for example as a release file. Reading it needs no sign-in.

### 2. Locate candidates by the word and its context, not by line or paragraph number

- Line numbers in the corpus shift with every merge.
- **Paragraph numbers don't identify a paragraph either.** [observed, 2026-12-04, scan of the installed corpus] Of the 203 books with numbered paragraphs, 103 repeat a number: the print restarts its numbering per section or per sub-book. `abh01m` repeats 142 numbers; `abh03m10` has 21 paragraphs numbered 1. The other 15 books number no paragraphs at all (e0501n, e0608n, e0701n, e0803n, e0804n, e0901n–e0904n, e0906n, e0907n, e1102n, e1205n, e1211n, e1212n).
- [observed] CST Reader's own paragraph anchors are qualified by the enclosing section, e.g. `para123_an5` (`NavigationResolver`, #447). Even these collide where a printed number repeats within one section (#1087).

So a candidate would carry:
- `book`: the file name.
- `word`: the word as it stands in the text.
- `occurrence`: which occurrence of that word it is, counted from the start of the book.
- `before` / `after`: a few words of context on each side.
- `anchor` (optional): the deepest paragraph anchor, as CST Reader names it, for display only.
- `base_commit`: the tipitaka-xml commit the scan ran on.

CST Reader finds the place again in the text it has:
- It takes the occurrence the count names, if the context still matches.
- Otherwise it takes the occurrence whose context matches, if exactly one does.
- If the word is gone, or no context matches, the candidate is shown as already fixed or moved, and skipped. So the list stays correct after merges without being regenerated.

### 3. Review mode uses the existing search-hit navigation

[observed] `BookDisplayViewModel` already has search-hit navigation within one book (`NextHitCommand`, `PreviousHitCommand`), and `RestoreHitIndexTests` tests it. Moving to another book is done from the search pane's book list (`SearchViewModel.OpenBookCommand`); nothing steps from the last hit in one book to the first in the next.

- Review mode would present a book's candidates as its hits, so next/previous moves from one candidate to the next.
- Moving on to the next book's candidates when a book is done is new work.
- The scanned page opens beside the book. Today that is the PDF pane; [suggestion] for review it should be a page image in the #1106 viewer, so the word can be marked on it (§6).
- [observed] The page comes from the book's page markers and the start pages, missing pages and extra pages in `Sources.cs` (`Source.PdfPageFor`).
- [observed] The page is not right everywhere yet, and review mode inherits that:
  - In the three books whose Myanmar page numbering restarts inside one volume (abh02t, abh06t, abh09t), each text is a book div with its own mapping (#1205). Books that restart per volume open each volume's own PDF (#546); e1007n's part 2 has no scan.
  - Four books are scanned two printed pages to a PDF page (vin08t, vin12t, abh06t, abh07t). Each starts at the PDF page holding print 1, so print 1 opens right, but every later page opens twice as far past the start page as it should, until the scans are split (#1167). An image survey (2026-11) found seven 1957 ṭīkā PDFs scanned two pages across, about 8000–8600 px wide, among them both parts of the Vinayavinicchaya-ṭīkā.
  - A book with no page markers opens its PDF at the start page (#1179).
  - [observed] Further failures, from a check of every book's last page against its PDF (2026-11-30), which found the mapped page right for 213 of 253 book and edition pairs:
    - **Markers from another printing.** e0808n and e0811n are 52 below the print (#1162). In e0809n the markers don't follow this scan at all. e0813n was linked to its book's second volume; the link was removed (#841); e0813n now holds both volumes, each mapped to its own PDF. The Sīhaḷa books are mapped by their O pages, which aren't this scan's pages (#1100).
    - **Pages the scan lacks.** A repaired PDF has a placeholder page, "missing from this scan", for each printed page the scan lacks.
  - **Within a page.** A marker gives the page, not the line, so a word just after a page break can sit at the top of the next page.
- [suggestion] Under #1106 the page comes from the hosted manifest, so a mapping fix reaches reviewers without a release.

### 3a. When the page is wrong [suggestion]

- The reviewer can step to the previous and next page without leaving the candidate.
- A fourth answer, **not on this page**, with the page where the word is, if found. It goes to the page mapping, not to tipitaka-xml. Every reviewed candidate then also checks the mapping at that place.
- A candidate whose page is a placeholder is **page missing from the scan**, not "can't tell". Another reviewer can't do better, so it goes on the list of pages to rescan instead.
- Stage 1 leaves out candidates in books whose mapping is known to be wrong, and in books with no page markers.

### 3b. Which print to compare with

[observed] A book's sources are the rows of the editions table in `Sources.cs` that it is mapped to: the dated Burmese editions (1957, 1960, 2010, 2014-2016, 2024-2025), the Añña scan, and the VRI print (`SourceType.VriPrint`).
- The VRI print was set from the same 1990s-era text as the XML, so it isn't an independent witness. [fsnow, 2026-11-13, on the VRI print] "right, it's of no use to us as a source."
- [suggestion] Review mode opens a Burmese scan, never the VRI print. Each decision records which edition was compared, since the 1957 and 2010 editions can differ.
- [suggestion] Review mode shows the text in the print's script, Myanmar for the Burmese scans, so the reviewer compares like with like rather than transliterating in their head. The app already renders the text in that script.

### 4. The reviewer compares with the print and doesn't correct the Pāli

This is the main lesson from Distributed Proofreaders: proofreaders compare the text with the page image and don't edit the work.

- The question to ask is "Does the text match the printed page?" The answers are **matches**, **differs** and **can't tell**.
- It follows from fsnow's rule on corrections, quoted from a tipitaka-xml issue discussion on 2026-11-11: [fsnow] "Understand that in a case where the printed text is clear, I will not make a 'correction' to deviate from it. To do so will never be my call."
- Many well-meaning users will want to fix a word toward a commoner form. Offering only these three answers keeps those "corrections" from being filed at all.

What each answer does:
- **Differs:** the reviewer types the reading from the print, and a report is made.
- **Matches:** the decision goes back to the tools as an as-printed entry, so no strategy proposes that word again. This is what Ctrl+B lacked: the same unusual words came back every time.
- **Can't tell:** the candidate is left for another reviewer.

### 5. Report any place, not only candidates

With the PDF beside the text, readers will notice errors while simply reading. A "report a difference here" action on a selected word would feed the same pipeline. For most users this may matter more than the candidate list.

### 6. The mark is coordinates in the scan, not a new image

[observed] The source PDFs are page scans with no text layer (CLAUDE.md), so CST Reader can't find the word on the page by itself. Nearly every PDF page is a single embedded scan image (#1109 found two exceptions in 4,616 pages), so a page image is the scan itself.

[observed] The PDF pane today is Chromium's built-in PDF viewer inside a WebView (`PdfDisplayView`). It renders the page; CST Reader has no hold on its drawing or its selection. So marking needs the page shown as an image CST Reader controls: the #1106 viewer.

[suggestion] Every highlight is a rectangle in that image's pixel coordinates, stored with the image's identity, as in #1109's record. Nothing is cut out or saved as a picture:
- **The candidate's mark** is placed before anyone looks. The page markers give the page; the word's place in the text between two markers gives a rough line. Measuring each page once for its tilt and its line boxes, as #1109 proposes, turns that into a line box rather than a band. This is untested for finding a word's line.
- **The reviewer's mark** moves or redraws that rectangle onto the word itself. The corrected rectangle is part of the decision.
- **Drawing it** is an overlay on the page image, so the same record shows the same mark to the next reviewer, and on a new scan after the registration #1109 describes.
- **An image is made only where one must be:** a GitHub issue needs a picture, so filing (§7) crops one from the stored rectangle at that moment.

**The image's identity is the PDF's hash and page, not its path.** [observed] A repaired or replaced PDF goes up on SharePoint at the same path, and the app replaces its cached copy when the hash changes (#1136). A repair adds placeholder pages and drops duplicate ones, so the same page number can be a different page afterwards. `Sources.cs` keys each mapping by the PDF's hash for this reason.
- [suggestion] So the #1105 page-image layout, named by PDF path and page on the grounds that "a PDF never changes", needs the hash in the name or a manifest entry per version. Otherwise a stored rectangle can point at a different page.

### 7. Filing reports on GitHub

[observed] gh 2.106.0 has `gh issue create --attach '<file>#<alt text>'`, which uploads an image as part of creating the issue. `gh issue comment` and `gh pr comment` have it too. So a report, with the page crop made from its rectangle, can be filed in one step.

Signing in, two options:
- **Run `gh`** under the reviewer's own `gh auth login`. This works today, but every reviewer has to install gh.
- **GitHub's OAuth device flow, built into CST Reader.**
  - The reviewer enters a short code at github.com/login/device, and no client secret ships in the app.
  - Reports are filed under the reviewer's own account.
  - **Untested:** whether the image upload `--attach` uses accepts a device-flow token. Test this with a throwaway issue before building on it.

### 8. A staging repo between the public and tipitaka-xml

With hundreds to thousands of possible reviewers, reports shouldn't go straight into tipitaka-xml.

- Reports go to a staging repo, for example `tipitaka-xml-proofreading`.
- When two independent reviewers agree on the same place, a scheduled script marks the report as confirmed.
- A maintainer moves a confirmed report into tipitaka-xml with GitHub's issue transfer, which carries the screenshots and discussion with it. This step replaces the current "file the issue, wait for the print screenshot" stage.
- This is Distributed Proofreaders' rounds, built from GitHub features, with no server or database of our own.

### 9. Trust grows with each reviewer's record

- A new reviewer's reports need a second reviewer to agree.
- After a record of confirmed reports (the threshold is to be decided) with few rejected, a reviewer's reports can skip that step.
- The staging repo's history has what's needed to calculate this.

### 10. GitHub accounts

- Requiring a GitHub account will turn some readers away.
- The alternative is a small server that accepts reports without an account and files them through a bot. That means running a service and handling spam.
- Start with GitHub accounts, and add the server only if sign-up clearly costs participants.

## Open questions

Settled: **rights to the print images.** [fsnow, 2026-12-04] "There are also watermarked scans from dhammadownload.com, some of the Myanmar PDFs. We are assuming that the Myanmar books are fair game -- we are the digital representation of their work -- and who scanned it doesn't matter."

- **Usage numbers.** An optional, anonymous "count me" signal would answer fsnow's "I have never had a way to track that". It would also show how many people take part in reviewing.
- **The device-flow token with `--attach`.** See §7.
- **The staging repo:** its name, its owner, and who is allowed to transfer issues into tipitaka-xml.
- **Which strategies go first.** The ones whose candidates are most often confirmed in the print. The tools repo could count this from past issues before stage 1.
- **Unchanged books.** A candidate in a book that hasn't changed since the scan can be shown with its stored context. One in a changed book needs the re-anchoring check in §2 first.

## Stages [suggestion]

Each stage is useful on its own.

1. **Candidates file and review mode** (§1–§4).
   - The tools publish the file; CST Reader shows candidates as hits beside the PDF, with matches / differs / can't tell.
   - Decisions are saved locally, each with the edition, the page image's identity and the rectangle, and reviewers file issues by hand, as now.
   - "Not on this page" decisions go to the page mapping (§3a).
   - Release to the current team first.
2. **Decisions go back to the tools.**
   - "Matches" decisions are exported into the as-printed list.
   - The "report a difference here" action is added (§5).
3. **Filing from the app** (§6–§8).
   - Marks on the page image (§6), sign-in, and reports to the staging repo with `--attach`.
   - The agreement script runs on a schedule.
4. **Public release** (§9–§10).
   - Trust levels and maintainer transfers into tipitaka-xml.
   - An announcement to CST Reader users.
