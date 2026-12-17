# Structural markup conventions (as found in the corpus)

This document describes the `<div>` markup that fsnow added by hand in 2007–08. Everything here is
**[observed]**: read from the downloaded corpus, with a file to check it against. The exceptions are the
[fsnow] decisions, which are quoted, and the [suggestion]s, which are marked. It records what the
existing markup *does*. It is the starting specification for resuming the work, but it is not a set of
rules until fsnow adopts it. Measurements come from `scripts/markup_profile.py`, run 2026-10-10. The
decisions taken when the work resumed in October 2026 are in [Adding markup](#adding-markup).

> [fsnow, 2026-10-09] "The structural markup that is there was done by me in 2007 - 2008, manually, and
> stopped arbitrarily when I ran out of time to develop CST4. The app's downloaded copy *is* the master
> and I have no work on markup in progress." / "This would be the time that we prioritize that work"

## The pattern

`s0101m.mul.xml` (DN, Sīlakkhandhavagga mūla):

```
<p rend="centre">  namo tassa…                 outside every div
<p rend="nikaya">  दीघनिकायो                   outside every div
<div id="dn1" n="dn1" type="book">
  <head rend="book">सीलक्खन्धवग्गपाळि</head>
  <div id="dn1_1" n="dn1_1" type="sutta">
    <head rend="chapter">१. ब्रह्मजालसुत्तं</head>
    … subheads, numbered bodytext, colophons inside the sutta …
    <trailer rend="centre">ब्रह्मजालसुत्तं निट्ठितं पठमं।</trailer>
  </div>
  … dn1_2 … dn1_13 …
  <p rend="centre">सीलक्खन्धवग्गो निट्ठितो।</p>     the vagga's closing line and uddāna:
  तस्सुद्दानं – + gāthā lines                     inside the book, outside every sutta
  <trailer rend="centre">सीलक्खन्धवग्गपाळि निट्ठिता।</trailer>
</div>
```

The same file without markup would have the same headings and colophons as plain paragraphs:
`<p rend="book">`, `<p rend="chapter">`, `<p rend="centre">`. Compare `s0104t.nrf.xml`/`s0105t.nrf.xml`
(the DN Abhinavaṭīkā, unmarked) with `s0101t.tik.xml` (the Līnatthappakāsanā on the same suttas,
marked).

Marking a section up made three changes:
1. **The section is wrapped in a `<div>`** with `id`, `n` and `type` attributes.
2. **Its heading `<p rend="X">` became `<head rend="X">`.** The `rend` value is kept, and the XSL styles
   `p[@rend=X]` and `head[@rend=X]` identically, so the page looks the same.
3. **Its closing colophon `<p rend="centre">` became `<trailer rend="centre">`**, the last element
   before `</div>`.

Why each change was made [fsnow, 2026-10-12]: "when I added the markup, the <head> elements were
important because they drive the chapter list dropdown. The <trailer> elements matter for "structural
correctness" but have no particular function. Whether trailer or p they render as whatever style is in
the "rend" attribute."

**`rend` values are source data, not markup choices.** [fsnow, 2026-10-12] "Note that rend comes
directly from the source text files, which were marked up with numerical codes corresponding to para
styles. I didn't change any of these". So every `rend` on a `<head>` or `<trailer>` is the paragraph style
that the source gave that line. An unusual `rend` (below) is a fact about the source text, not an
inconsistency in the div markup.

Colophons of units that did *not* get a div stay as `<p rend="centre">`. Examples are bhāṇavāra ends
and the sīla sections inside a sutta: `s0101t` has nine of them inside `dn1_1`. `subhead` paragraphs are
never divs.

No unmarked file contains a `<head>` or a `<trailer>`.

## Attributes

- **`id`**: the parent's id + `_` + the section's ordinal (`dn1` ⊃ `dn1_1` … `dn1_13`). The prefix is
  the division and book number (`dn1`, `mn3`, `an8`, `kn10`). Every id in the corpus extends its
  parent's id.
  - The underscore count is the nesting depth in the XML. The chapter list does not indent by it: an entry's
    indent is the number of enclosing divs that are themselves listed (#1065). A div that is not listed adds
    no level, and an id that carries an underscore in its name (`abh06t_1`) is level 0.
  - The same id names the same section at every commentary level: `dn1_2` is the Sāmaññaphala in
    `s0101m`, `s0101a` and `s0101t`.
- **`n`**: repeats `id`.
- **`type`**: the collection's own name for the unit.
  - Depth 0 is always `book` (93).
  - Depth 1: `vagga` 226, `samyutta` 170, `sutta` 104, `chapter` 93, `nipata` 63, `pannasaka` 48,
    `khandaka` 22, `peyyala` 17, `kanda` 9, `vimana` 2, `intro` 1, `subbook` 1.
  - Depth 2: `vagga` 239, `kanda` 7, `peyyala` 1.

  A book's chapter list shows exactly the types named in its `ChapterListTypes` in `Books.cs` (DN:
  `book,sutta`).

## Opening sections

> [fsnow, 2026-10-10] "this was a choice, since the top entry in the chapter list also takes you to the
> top". He said this about `dn1_0` in `s0101t`, a div with no `<head>`, which is missing from the chapter
> list.

There are seven opening sections in the corpus (ganthārambha / nidāna, with ids ending `_0` or with
`type="intro"`). **They are not all handled the same way** (`scripts/consistency.py`):

| File | Div | `<head>`? | In the chapter list? |
|---|---|---|---|
| `s0101t.tik.xml` | `dn1_0` | no (title is `<p rend="subsubhead">`) | no |
| `s0201a.att.xml` | `mn1_0` | no | no |
| `s0101a.att.xml` | `dn1_0` | `<head rend="subsubhead">` | yes |
| `s0301a.att.xml` | `sn1_0` | `<head rend="subsubhead">` | yes |
| `s0401a.att.xml` | `an1_0`, `type="intro"` | `<head rend="subsubhead">` | yes (`intro` is in its `ChapterListTypes`) |
| `s0201t.tik.xml` | `mn1_0` | `<head rend="subsubhead">` | yes |
| `s0301t.tik.xml` | `sn1_0` | `<head rend="subsubhead">` | yes |

The "in the chapter list" column follows from `ChapterListsService`'s rule: a div is listed when its type
is in `ChapterListTypes` and it has a heading (see "What the app does with the markup"). It has not been
checked in the app.

[fsnow, 2026-10-12] "I see inconsistencies in my markup -- I think you already noticed these -- like
for example the "0" section has a <head> in the DN1 Atthakatha, but not in mul or tika." [observed] The
DN1 mūla (`s0101m`) has no `_0` div at all, because it has no ganthārambha: it opens on the Brahmajāla
(`dn1_1`). So the head/no-head split here is between the aṭṭhakathā (`s0101a`) and the ṭīkā (`s0101t`).

**Decided: an opening section has a `<head>`.** [observed] All seven sit directly after their book's
heading, so under the rule above none needed one for navigation. But the chapter list is also the reader's
position readout. The current chapter is the last div anchor above the scroll position, and when that
div is not in the list, `UpdateCurrentChapter` leaves the selection unchanged. So scrolling back up from
the first section into a head-less opening section leaves the list showing the first section. This was
read from the code, not tried in the app.

[fsnow, 2026-10-19] "ok, let's go with "yes" on head for _0. Given the bug you found it sounds like we
should fix the older ones too." `dn1_0` in `s0101t` and `mn1_0` in `s0201a` get their `<head>` in
VipassanaTech/tipitaka-xml#2730.

Every opening div keeps the title's `subsubhead` rend, whether it is a `<p>` or a `<head>`.

Either way, the div bounds the section for the app. `BookMarkers` stops AI passage context at it, and
the status bar takes a section's page from it (#542).

## Other divs that do not open with `<head>` (31 in all)

- **27 AN book divs open on the salutation** `<p rend="centre" n="0">`, which comes before the book's
  `<head>`.
  - Examples: `an2`–`an4` in `s0402m1`–`m3`, `s0402a` and `s0402t`, and the same pattern through
    `an11`.
  - In `s0402a`, a div opening exactly at the salutation is what separates the previous book's closing
    attribution (old page) from the new book (new page). `BookDisplayView` relies on this.
- **`kn11` in `s0510m2`** opens on `<p rend="centre">`.
- **`kn18` in `s0518m`** (Milindapañha) has no `<head>` of its own. Its first child is the div
  `kn18_1`, which carries `<head rend="chapter">मिलिन्दपञ्हपाळि</head>`.
- **`dn1_0` in `s0101t` and `mn1_0` in `s0201a`**, the two opening sections without a `<head>`. They get
  one in VipassanaTech/tipitaka-xml#2730 (see [Opening sections](#opening-sections)).

## Page turns

In `s0101m`, **every sutta starts a new page in all four editions** (M, V, P, T). At each of the 12
boundaries, the previous sutta's last page number + 1 equals the new sutta's first. Every first page
marker of a sutta comes after the sutta's first word (`१५०. एवं <pb …/> मे सुतं`), so the div is where
the page turn actually is.

[suggestion] Check this on other files before relying on it generally.

## States of a file

| State | Files | What it looks like |
|---|---:|---|
| marked | 73 | Inner divs. Every `<trailer>` closes a div. |
| book-only | 4 | `s0401t`–`s0404t` (the AN ṭīkās). Only `<div type="book">` and `<head rend="book">`; the sections inside are still `<p rend="chapter|title">` (18–59 per file). |
| partial | 1 | `s0404a`. AN8 is fully marked. AN9–11 have their book divs, and their headings and colophons were converted to `<head>`/`<trailer>`, but the vagga and paṇṇāsaka divs were never added. This leaves runs of `</trailer><head rend="chapter">` with no `</div><div>` between them: 22 of the file's 36 trailers close nothing. |
| unmarked | 139 | Plain `<p>` throughout. |

This table is the corpus as measured on 2026-10-10. VipassanaTech/tipitaka-xml#2729 marks the four
book-only files and completes `s0404a`. Once it is merged, those five files move to "marked".
VipassanaTech/tipitaka-xml#2731 marks 26 unmarked files: the Khuddaka Nikāya aṭṭhakathās, the Netti
aṭṭhakathā and the two Netti ṭīkās. [STRUCTURAL_MARKUP_INVENTORY.md](../STRUCTURAL_MARKUP_INVENTORY.md)
is the current count.

[fsnow, 2026-10-12] "s0404a is where I stopped the work I guess and need to pick up there." So `s0404a` (AN9–11) is where the 2007–08 markup work resumes.

[suggestion] The partial state suggests an order of work: first convert the headings and colophons,
then add the divs. `s0404a` is where that work stopped.

Nine files with divs have no `<trailer>` at all. `s0401t` is book-only. The other eight are among the eleven files whose colophons stayed `<p>` (see [below](#section-colophons-trailer-in-most-files-p-rendcentre-in-eleven)): the colophons are there, and were not converted.

## Where the conventions differ between files

From `scripts/consistency.py` (2026-10-10). The divs themselves are uniform:
- every id extends its parent's;
- `n` repeats `id` (with the one exception below);
- the attributes always come in the same order;
- each type occurs only at its usual depth.

The differences are in the elements inside the divs.

### Section colophons: `<trailer>` in most files, `<p rend="centre">` in eleven
In most marked files, every section div ends in a `<trailer>`. Eleven commentary files instead close
almost every section with a colophon left as `<p rend="centre">`, even though the colophon is the last
element before `</div>`:

| | Files that close sections with `<p>` colophons |
|---|---|
| MN aṭṭhakathā | `s0201a`, `s0202a`, `s0203a` |
| MN ṭīkā | `s0201t`, `s0202t`, `s0203t` |
| SN aṭṭhakathā | `s0302a`, `s0303a` |
| SN ṭīkā | `s0301t`, `s0302t`, `s0303t` |

The neighbouring files use `<trailer>`: `s0301a`, `s0304a`, `s0305a`, `s0304t`, `s0305t`, the DN
aṭṭhakathās and ṭīkās, the AN aṭṭhakathās, and every mūla file. Within the mūla files, the few
sections that end in something other than a trailer are ones whose last element is a verse or a
numbered paragraph. These look like texts with no colophon at that point.

Nothing in the app reads `<trailer>` differently from `<p rend="centre">` today [observed], which matches
its purpose: fsnow added it for "structural correctness", not for any function (quoted above). So the
eleven files with `<p>` colophons are inconsistent in form only. Nothing is broken in them.

Two trailers have `rend="bodytext"` instead of `centre`: `an1_6` in `s0401m` (अच्छरासङ्घातवग्गो छट्ठो।)
and `kn20_5` in `s0520m` (पञ्चमा भूमि।). Both styles come from the source text (see above).

### Book-level `<head>` rend
Book divs use `<head rend="book">`, with two exceptions:
- `vin5` in `vin02m4`: `rend="title"` (१. भिक्खुविभङ्गो);
- `vin2_5` in `vin02m1`: a `type="subbook"` div whose head is `rend="book"` (भिक्खुनीविभङ्गो).

As with the trailers, the `rend` values are the source's. What was chosen in the markup is the div
structure: `vin5` is a book div whose heading the source styles as a title.

### Closing matter of a nikāya or book
Material after the last section sits in different places:
- Inside the book div, after the last section: the DN Sīlakkhandhavagga mūla's closing line and
  uddāna (`s0101m`), and the SN and AN commentaries' final colophons (e.g. `s0305a`, `s0404a`).
- After the book div closes: in `s0103a` and `s0103t`, the whole nigamanakathā (23 and 12 elements),
  plus "दीघनिकायो समत्तो" in `s0103m`, "अङ्गुत्तरनिकायो समत्तो" in `s0404m4`, the Apadāna's closing
  (`s0510m2`), and "दुतियो भागो निट्ठितो" in `s0402t`.

[suggestion] One reading is consistent: colophons for the nikāya or for the whole commentary sit
outside the book, and the book's own closing matter sits inside it. But `s0404a` ends with
"अङ्गुत्तरनिकाय-अट्ठकथा सब्बाकारेन निट्ठिता" as the trailer *inside* `an11`, while the DN nigamana in
`s0103a` is outside. This needs fsnow's reading.

### Text inside a book div but before its first section
- **Heading only**, a `<p rend="title">` naming a group: `s0510m1`, `s0510m2`, `s0513m`, `s0514m`,
  `s0515m`.
- **An introductory gāthā block:** `s0508m`.
- **`s0516m` (Cūḷaniddesa):** 174 numbered verse paragraphs (the Pārāyanavagga text, under
  `<p rend="subsubhead">पारायनवग्गो</p>`) sit in the book div before `kn16_1`
  (पारायनवग्गनिद्देसो). They belong to no section and have no chapter-list entry.

## Slips in the existing markup

These were found by the id check in `scripts/markup_profile.py`:

| File | Div | Problem | Probably meant |
|---|---|---|---|
| `s0510m1.mul.xml` | `kn10_2` (२३. आलम्बणदायकवग्गो) | Duplicates the id of `kn10_2` (२. सीहासनियवग्गो) | `kn10_23` |
| `s0203a.att.xml` | `mn3_4` (५. सळायतनवग्गो) | Duplicates the id of `mn3_4` (४. विभङ्गवग्गो) | `mn3_5` |
| `s0502m.mul.xml` | `kn2_9` (९. पापवग्गो) | `n="kn2_2"` | `n="kn2_9"` |

[suggestion] A duplicate id gives two HTML anchors with the same name, so choosing the second entry in
the chapter list probably lands on the first. This has not been checked in the app. Correcting these
is a corpus change: a PR to VipassanaTech/tipitaka-xml (see [Adding markup](#adding-markup)).

## Adding markup

The decisions taken when the markup work resumed, in October 2026. The first files done this way are the
four AN ṭīkās and AN9–11 of `s0404a` (VipassanaTech/tipitaka-xml#2729). The Khuddaka Nikāya aṭṭhakathās
and the Netti ṭīkās followed (VipassanaTech/tipitaka-xml#2731), then the 21 Abhidhamma files (branch
`markup-abhidhamma`). The decisions they added are in [Khuddaka Nikāya](#khuddaka-nikāya) and
[Abhidhamma](#abhidhamma).

### Decisions

- **Route.** [fsnow, 2026-10-19] "We will go straight to PR on Tipitaka-xml". The work is done in a local
  clone so that fsnow can review the diffs before anything is PR'd: [fsnow] "I want to do that work here
  on Kestrel so that it is easy for me to review the diffs before anything is PR'ed."
- **Where to start.** [fsnow, 2026-10-19] "we will begin with the four AN ṭīkās. I would want you to study
  the s01, s02, s03 books to understand the conventions." Then `s0404a` before `s0404t`, because `s0404t`
  takes its ids from it: [fsnow] "ah, so we should do s0404a first".
- **Order of work: the books that link back to the mūla, then the islands.** [fsnow, 2026-11-22] "My
  first concern is to handle all of the books whose parallels link back to mula. Outside of that, there
  are islands that disconnected from mula, but have their own linkages. Eventually I do want to model all
  of those as well. Visuddhimagga is one such island, I think, with its own commentaries." And on the
  term: [fsnow, 2026-11-22] "let's not use the "añña" term here, as it doesn't clarify the situation". A
  book belongs to the first group by its correspondences, not by the folder it is filed in.
  - [observed] The Vinaya ṭīkās `vin02t`, `vin06t` and `vin07t` follow the Samantapāsādikā's paragraph
    numbers, which follow the mūla's, so they link back to the mūla. Checked by matching each ṭīkā
    paragraph's bold lemmas against the same-numbered aṭṭhakathā paragraph.
  - [observed] Islands named so far: the Visuddhimagga (`e0101n`–`e0104n`; see the [README](README.md));
    on the Vinaya shelf the Vinayasaṅgaha (`vin05t` → `vin08t`), the Vinayavinicchaya (`vin10t` →
    `vin11t`) and `vin13t`; on the Abhidhamma shelf `abh06t` → `abh08t`, and `abh07t`.
  - **Two works on the same book in one file need different book ids.** On "The case that needs a
    different id is two works on the same book in one file": [fsnow, 2026-11-22] "Yes, that's the case
    I was thinking of". Otherwise ids repeat across files on purpose: `vin3` is the Mahāvagga in the
    mūla, the aṭṭhakathā and every ṭīkā, and the file says which text it is. [observed] The precedent is
    `abh02t`, whose mūlaṭīkā is `abh2` and anuṭīkā `abh2a`. Files that will need it: `abh08t` and `vin09t`
    (two ṭīkās on one text each) and `vin13t`. [observed] In the Vinaya files each work's book div is
    `<file>_N` (`vin09t_1`, `vin09t_2`; tipitaka-xml#3418, 2026-12-16). `abh08t`'s is not decided.
  - The Pātimokkha line (#1065): `vin04t` holds the two Pātimokkhas and the Kaṅkhāvitaraṇī, which
    `vin09t`'s two ṭīkās follow in the book tree. It follows the Vibhaṅga's rule order but numbers by
    rule, not by the Vibhaṅga's paragraphs.
- **`rend` is never changed.** [fsnow, 2026-10-19] "always preserve the "rend" values that are there". A
  `<p rend="X">` becomes `<head rend="X">` or `<trailer rend="X">`.
- **Opening sections have a `<head>`.** See [Opening sections](#opening-sections).
- **Closing lines go inside the div they close.** [fsnow, 2026-10-19] "I would think that I put the
  nitthitos inside the divs." [observed] `scripts/closings.py` confirms it across all marked files. A
  section's own closing line is inside it, as its last element. A parent's closing line is inside the
  parent, after its last child. Only lines above the book's level (a nikāya's or a whole commentary's)
  sit after the book div.
  - The section's own closing line becomes its `<trailer>`. If several closing lines follow each other,
    the last one is the trailer, as in `s0401a`.
  - A closing line counts as the section's own only if it names the section. Colophons of smaller units (a
    sutta, a group of suttas) stay `<p>`, as in the 2007 markup.
  - A volume line ("पठमो भागो निट्ठितो।") that ends a book becomes the book's trailer, as in `s0513m`.
    [fsnow, 2026-10-19] "agree".
- **Ids come from the text the commentary follows.** A ṭīkā takes the aṭṭhakathā's ids, and the
  aṭṭhakathā takes the mūla's, so the same id names the same section at every level. Where a commentary
  skips a vagga, the ids follow the printed numbers (`s0401t` goes from `an1_8` to `an1_10`).
- **A note on a skipped section.** Some commentaries cover a whole vagga in one numbered paragraph, e.g.
  `८१-८२. नवमे वग्गे नत्थि वत्तब्बं।` in `s0401t`, under that vagga's paragraph numbers.
  - If it covers one section, or several at the same level, it gets the first one's id, with no `<head>`
    and no trailer. [fsnow, 2026-10-19] "an1_9 and an1_11" (`an1_11` covers vaggas 11 and 12).
  - If it covers sections at more than one level, it gets no div. [fsnow, 2026-10-19] "divless", for
    `s0403t`'s ¶231–302, which covers the end of the 5th paṇṇāsaka and the vagga after it.
    `s0404t`'s ¶81–626 has the same shape and is treated the same way.
  - A vagga whose only content is such a note keeps its heading, and the note is its content.
- **A section with no closing line** ends at its last element and has no trailer.

#### Khuddaka Nikāya

[fsnow, 2026-10-21] "Let's do KN first." These files had no divs at all, so each gets its book div too,
laid out as in its mūla: the Namo and nikāya lines stay outside it.

- **Ids and types come from the mūla, by printed number.** The commentary names its sections its own way
  ("२. सिक्खापदवण्णना" for the mūla's "२. दससिक्खापदं"). Sections numbered in neither text are matched by
  name (`s0516a`, chapters 5 and 6 of the Netti).
- **Only a closing line that names the section is its trailer.** [fsnow, 2026-10-21] ""A closing line
  becomes a section's trailer only if it names that section". yes. More specifically a closing line that is
  the closing of a smaller division that we are not marking up should not be the trailer of the larger
  division". This holds even when that line is the section's last: `s0501a`'s "कतं निदानसोधनं।", and the
  Netti's Paṭiniddesavāra, which ends on the closing of its hāra-sampāta. A closing line names its section
  in any form: "सङ्गहवारस्स अत्थविभावना निट्ठिता।" for "सङ्गहवारअत्थविभावना" (`s0501t`).
- **A trailer is the last element of its div.** [observed] TEI (P4, which the corpus's `<TEI.2>` is, and
  P5) puts `<trailer>` in a div's closing matter, after the body, so a `<p>` cannot follow it. Nothing
  here validates against TEI, so this is a choice, not a constraint. Where the author adds a note after a
  section's closing (`s0501t`'s "पण्डितेहि पन…" after kn19_4 and kn19_5), the section has no trailer.
  [fsnow, 2026-10-22] "ok, then no trailer".
- **A division the mūla does not mark stays unmarked, and so do its title and closing.** The Mahāniddesa's
  Aṭṭhakavagga (`s0515a`): "१. अट्ठकवग्गो" before chapter 1 and "अट्ठकवग्गवण्णना निट्ठिता।" after chapter
  16 sit in the book div, between sections.
- **A part break inside a section stays where it is.** [fsnow, 2026-10-22] "one book div as I did before",
  for `s0517a`, whose second part begins in the middle of the Mahāvagga. The part's closing line and the
  next part's front matter (Namo, nikāya, book title, "(दुतियो भागो)") stay `<p>` inside the section, as
  in `s0201a`.
- **A file that continues a book without a book heading** has a book div with no `<head>`, opening at its
  first section. [fsnow, 2026-10-22] "0514 div with no head" (`s0514a1`). Its `ChapterListTypes` leave
  out `book` (fsnow/cst#1083).

Applied in the diffs fsnow reviewed, not separately decided [suggestion]:
- **An opening section runs to section 1**, and its trailer is its last line only if that line names it.
  `s0512a`'s gantha-ārambha closes before its nidānakathā, and `s0519t`'s opening covers both; neither
  gets a trailer.
- **A closing colophon split over two lines** (a centre line without a danda, then the line that completes
  it): the completing line is the trailer, whatever its rend. `s0505a` and `s0501t` have completing lines
  with `rend="bodytext"`, kept as they are.
- **Where a section's closing names it differently from its heading**, the closing is set by hand in the
  script (`own_close`), e.g. `s0503a`'s Soṇavagga, which closes as "महावग्गवण्णना".

#### Abhidhamma

None of the 21 files (`abh01`–`abh05`) had divs. `abh06t` and `abh09t` have book divs only (tipitaka-xml#3412);
`abh07t` and `abh08t` are not marked.

- **Ids.** [fsnow, 2026-10-22] "ok, I am think "abh"": `abh1`–`abh7` for the seven books in canonical
  order. A book split over files repeats its id in each (the Yamaka is `abh6` in `abh03m4`–`m6`). The
  shared commentaries (`abh03a`, `abh03t`, `abh05t`) hold `abh3`–`abh7` as sibling book divs, as `s0402a`
  holds `an2`–`an4`; the file's own title and closing lines sit outside them. `abh02t` holds two works:
  the mūlaṭīkā is `abh2`, the anuṭīkā `abh2a`.
- **What to mark, and what to list.** [fsnow, 2026-10-22] "One goal of the structural markup is that the
  chapter list is a reasonable size, somewhere between 5 and 50 items in most cases. Use this as a
  guideline as you evaluate the Abhidhamma structure for div candidates", and "don't consider that a hard
  limit". And: "but since we serve another purpose, to have correct behavior in book linking, we may
  exclude divisions in the chapter list types while still including them in the markup". So the
  Vibhaṅga's bhājanīyas, the Kathāvatthu's kathās and the Paṭṭhāna's methods are marked but not listed.
- **Linking.** [fsnow, 2026-10-22] "the linking can have rules in code. It just needs to be unambiguous."
  The Abhidhamma's paragraph numbers restart per section, so a locator is (section id, ¶). [observed] On
  the branch, every restart falls right after a div opens except two inside Yamaka vāras (`abh03m5`), and
  a commentary paragraph resolves to one base paragraph by the rule "the same id, then the base's
  preceding sibling (a range section), then the parent" in 96–100% of cases per pair
  (`scripts/abh/locate.py`). What stays ambiguous needs an order rule in code: ¶1 at the start of the
  Paṭṭhāna's methods 2–4, and ¶79/¶82 in the aṭṭhakathā's "५-२२" range.
- **Changing ids is allowed where nothing uses them yet.** [fsnow, 2026-10-22] "For Dhammasaṅgaṇī if we
  need to change the mul div IDs that would be ok too", and "nothing uses those now so there's no harm in
  changing them". The commentaries comment on the mātikā inside kaṇḍa 1, so the mūla's mātikā is
  `abh1_1_0`, inside kaṇḍa 1: the kaṇḍa's div opens at the mātikā and its `<head>` comes after it.
  Nothing in the mātikā is a `<head>`, or the chapter list would label kaṇḍa 1 with it.
- **A ṭīkā can take the mūla's ids where the aṭṭhakathā covers a range in one section.** The Paṭṭhāna
  aṭṭhakathā covers tikas 5–22 in one section ("५-२२.", `abh7_1_1_5`); the ṭīkās' sections on tikas 6 and
  8 are `abh7_1_1_6` and `abh7_1_1_8`, whose paragraph numbers are the mūla's. [fsnow, 2026-10-22] "yes".
- **Opening sections are all type `intro`** [fsnow, 2026-10-22, picked "One type: intro"], and every
  aṭṭhakathā opening without a heading gets a `<head>`-less `_0` [picked "Head-less _0 for all five"], so
  the ṭīkās' `_0` has a counterpart. In `abh03a`, `abh5_0` opens at the gāthās; its head "निदानकथा" comes
  later.
- **A container with no heading gets a type that is not listed**, or `ChapterListsService` labels it with
  the first heading inside it (or leaves it out, when that heading's own div is listed): the Dhātukathā mūla's `niddesa` (`abh3_2`), the Dhammasaṅgaṇī commentaries'
  `matika` (`abh1_1_0`), the Paṭṭhāna's `paccaya` container (`abh7_1_1_0`) [picked "Rename it 'paccaya'"]
  and `method` divs. `patthana` is left out of the shared files' lists [picked "Don't list patthana in
  abh03a", and "Yes, leave it out" for the ṭīkās]. The Kathāvatthu mūla's vagga 1 has no heading and is
  listed as "१. पुग्गलकथा", which was accepted ("I accept your Kathāvatthu suggestions").

Per book, the choices he accepted ([fsnow] "I accept your suggestions" for the Vibhaṅga, "I accept your
Kathāvatthu suggestions", and the options he picked in an interview, 2026-10-22):

| Book | Levels (type) | Listed | Notes |
|---|---|---|---|
| Dhammasaṅgaṇī `abh1` | kaṇḍa (`kanda`); sections within (`section`) | both | "अब्याकतपदं" is matched to section 7 |
| Vibhaṅga `abh2` | vibhaṅga; bhājanīya / niddesa / vāra | vibhaṅga | vibhaṅga 16 has no second level; 17's mātikā is `abh2_17_0` |
| Dhātukathā `abh3` | `matika`, `niddesa` (no head in the mūla), `naya` | matika, naya | a naya's chapter line is its head |
| Puggalapaññatti `abh4` | `matika` (`uddesa` groups), `niddesa` (`pannatti` groups) | all | head-less `abh4_2_8` for ¶207 |
| Kathāvatthu `abh5` | `vagga`, `katha` | vagga | running vagga titles and uddānas sit between divs; paṇṇāsakas unmarked |
| Yamaka `abh6` | `yamaka`, `vara` | both | the Namo before each yamaka sits between them |
| Paṭṭhāna `abh7` | `method`, `patthana`, tika / gocchaka / group, `paccaya` intro | patthana (mūla only), tika, gocchaka, chapter | section ids repeat across files; Piṭṭhiduka head-less |

A review pass (Opus 5.5, read-only, against the decisions above) found six boundary defects: commentary
sections headed by a rend the builder did not search, and one trailer naming the next section. Fixed in
the branch's second commit. The lesson [suggestion]: match a commentary's headings by text in every rend,
and check every commentary paragraph against the base section with the same id.

### Tools

`scripts/markup.py` adds divs and changes nothing else. Every result passes a **strip check** before it is
written: with all `<div>`/`</div>` lines removed and `<head>`/`<trailer>` turned back into `<p>`, the
original and the result must be identical, line for line. It also keeps the BOM, UTF-16 LE and CRLF, and
checks that ids are unique, that `n` equals `id`, and that every id extends its parent's.

- `scripts/mark_an.py TARGET TEMPLATE[,TEMPLATE…] [--write]` marks up an Aṅguttara book from an already
  marked one, matching headings by name. It prints a review table: each section's heading and closing
  line, and anything left between sections. It writes only with `--write`. Decisions about notes, and the
  rare closing line that names its section differently, are listed in the script with the quotes above.
- `scripts/mark_kn.py FILE [--write]` marks up a Khuddaka Nikāya aṭṭhakathā from its mūla, or a ṭīkā from
  its aṭṭhakathā, matching headings by number. Settings for each of the 26 files are in its `CONFIG`,
  with the quotes behind them. Same review table and `--write` rule as `mark_an.py`.
- `scripts/abh/` holds the Abhidhamma builders, one folder per book (`abh1/mark_abh1.py`,
  `abh2/mark_abh2.py`, `abh3-4/`, `abh5/`, `abh6/`, `abh7/`). Each reads every file through `strip()`, so
  it reproduces the marked files from main's text. The shared commentaries are written once, by
  `merge_shared.py`, from every book's `parts()`. `locate.py` measures the linking above; `clt.py` checks
  each file's chapter list (no borrowed labels, no repeats under one parent).
- `scripts/mark_s0401t.py` is the first file's own script.
- `scripts/outline.py`, `scripts/closings.py` and `scripts/opening_sections.py` are the studies behind the
  decisions.

They read and write the tipitaka-xml clone's `deva master` (default
`~/github/VipassanaTech/tipitaka-xml/deva master`; override with `TIPITAKA_XML_MASTER`), never the app's
`xml` folder.

### Reviewing a diff

Git treats the UTF-16 files as binary. In the clone, two local settings make `git diff` readable:

```bash
echo '*.xml diff=utf16' >> .git/info/attributes
git config diff.utf16.textconv "iconv -f UTF-16LE -t UTF-8"
```

VS Code's diff view reads the UTF-16 files directly.

## What the app does with the markup

| Consumer | Uses |
|---|---|
| `ChapterListsService` | One chapter-list entry per div whose `type` is in `ChapterListTypes` and that has a heading. The heading is the div's own `<head>`, the first not inside a nested div. A div with none takes the first `<head>` inside it, unless that head's div is itself listed: then the div is left out, since the title would appear twice (kn18 in `s0518m`, the Bhikkhu halves of `vin09t`). The indent is the number of enclosing divs that are listed, not the id's underscore count (#1065). |
| `tipitaka.xsl` | `<a name="{id}">` for each div. Every numbered paragraph also gets `para{n}_{bookId}` from its enclosing `type="book"` div, which keeps anchors unique when numbers restart per book. |
| `BookDisplayView` (#542) | Div starts are section starts, so the status bar shows a section heading's own page. |
| `BookMarkers` / `TeiPassageReader` / `PassageTool` | The innermost div bounds AI passage context. A file without markup is one section. |
| `BookMarkers.CurrentBook` | The `type="book"` div a paragraph belongs to. |
