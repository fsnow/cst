# Source PDF Pagination — missing pages and two-page spreads

Findings from the #540 investigation (2026-07-31). Covers two separable problems:

1. **Navigation** — pages missing from the scans throw off which PDF page we open. *Fixed* (#540).
2. **Spreads** — recto/verso reverse in two-page view. *Not fixed, and deliberately so* — the defect is
   in our viewer, and correcting the files would break them in standards-respecting viewers.

Both trace to the same fact: **the scans are not page-complete.** The PDFs were produced by a different
group within VRI from the Tipitaka.org team that produced the texts, and blank pages were passed over.

---

## 1. Missing pages (navigation) — FIXED

### The defect

CST4's formula assumed the scan holds every printed page:

```csharp
pdfPage = source.PageStart + (printPage - 1);
```

One skipped page throws off everything after it, and the error **accumulates**. In AN 2-3-4 Aṭṭha
(`s0402a`, `PageStart` 19) blanks at print pages 68 and 248 made Tikanipāta land one page late and
Catukkanipāta two.

### The fix

`Sources.Source.PdfPageFor()` subtracts the skips recorded in a per-PDF `MissingPages` array:

```
pdfPage = PageStart + (printPage - 1) - |{ missing pages < printPage }| + |{ extra pages after p < printPage }|
```

`printPage` is the book's current page in the numbering named by `Source.PageEdition`. That is the
Myanmar page for every book except the three mapped Sīhaḷa books (e1203, e1205, e1209). Those have no
Myanmar page markers, only `ed="O"`, so they are mapped by their O pages (#1100). The Sources menu's
items stay greyed out until that page resolves. A book with no page markers at all, such as `e0814n` before its
markers are added, opens its PDF at `PageStart` instead (#1179).

### How the seed values were derived

**A blank page leaves two traces, and we hold one of them.** It has no text, so it produces no `<pb>`
marker in the XML *and* nothing for the scanner to capture. Holes in a book's Myanmar page sequence
therefore predict pages absent from the PDF. `s0402a` runs 1–397 with exactly two holes: 68 and 248.

Seeded **45 pages across 22 canonical books**; 16 have a PDF mapped today (21 `addSource` entries once
the paired 2010 editions are counted).

Two categories were excluded deliberately:

| excluded | why |
|---|---|
| `e*` books — 3,344 gap pages | They come in **runs** of consecutive missing markers: unmarked regions, not blank pages. Subtracting them would be badly wrong. No canonical book has a run — every canonical gap is isolated, which is what a single blank leaf looks like. |
| `vin01a` (1.223, 1.329), `vin07t` (2.66, 2.82, 2.270), `vin11t` (2.128, 2.400) | Their Myanmar numbering restarts per volume, so a bare page number was ambiguous. Each later volume now has its own mapping (`addVolume`, #546), with its missing pages measured against the scan (2026-12-13). |

### Caveats

- **Not every dropped page is blank, and the derivation cannot find the ones with text.** The 1957
  Netti-Peṭakopadesa scan has no pages for print pages 156–157, which carry text, so the XML has
  markers for them and no gap. [observed, 2026-11-04: s0519m's markers run 1–166 with no gap, and print
  page 160 sat on PDF page 164, two pages before `PdfPageFor` put it.] [fsnow, 2026-11-04: "pages 156
  and 157 of the Netti book are missing from the PDF. Not blank pages."] Listed in `MissingPages`
  (#1101), so navigation after them is right; the two pages themselves cannot be shown, and a request
  for either lands on print page 158. Pages like these only turn up when someone checks the scan
  against the print. The 1957 Jātaka-aṭṭhakathā-7 scan (`s0514a3`) is a second case: it lacks print pages
  2 and 3, which have XML markers. [fsnow, 2026-11-19: "The s0514a3.att.xml PDF is missing its print
  pages 2 and 3"] Listed in `MissingPages` with the seeded 150. Two 2014-2016 scans also lack pages with
  text: the Milindapañha (4–9 and 40–99) and the Sagāthāvagga-Nidānavagga (85). Their repaired copies have placeholders.
- **The derivation is a correlation, not proof.** An XML gap could be a *dropped marker* rather than a
  blank leaf, in which case we subtract where we shouldn't. That failure looks like a page that was
  right before and is now one *early*.
- **The 2014-2016 rows have no arrays** (#1255, 2026-12-23). The ten PDFs that lacked pages were repaired with
  placeholders, so every volume is a straight run once those copies are on SharePoint. The 1957 arrays do not apply: the 2014-2016 Mūlapaṇṇāsa has a
  page for print 379, which the seed lists as missing.
- **The 2010 arrays are unverified.** They carry the same seed as 1957 on the assumption that both
  scans skipped the same pages — which is exactly what may not hold, given they came from different
  groups. Five books have both editions: `abh03m10`, `abh03m11`, `abh03m4`, `s0201m`, `s0510m2`.
- Arrays are **per PDF, not per book**. Correcting one edition must not be taken to imply the other.
- `PdfPageFor` stops counting at the first entry ≥ the target, so an array must stay ascending. A test
  guards this against hand-edits during QA.
- **Not every missing page is a blank.** The 1957 Netti scan lacks print pages 156–157, which are text
  pages, so the XML has markers for them and no gap predicted them. Found in QA, not by the seed (#1101).
- **A scan can also hold pages twice.** The 1957 `abh03m8` scan runs 93, 94, 95, 94, 95, 96.
  `Source.ExtraPagesAfter` is the counterpart of `MissingPages`: one entry per extra PDF page, naming the
  print page it follows, so `{ 95, 95 }` there. Nothing in the XML predicts these; they are found in QA.
  The 1957 KN combined scan has a long one: after print 219 it starts over at print 120, for 99 extra
  pages, so `s0504m` and `s0505m` carry 99 entries of 219. (The repaired scan, on SharePoint since 2026-12-08, drops the second copy, and its mapping has none (#1155).) The 1957 Jātaka-aṭṭhakathā-4 scan (`s0513a4`)
  runs 130, 131, 130, 131, 132 [fsnow, 2026-11-22: "in that PDF, pages 130 and 131 occur twice", in that
  order], so `{ 131, 131 }`.
- **A printed page number can be wrong.** In the same scan, print 275 is labelled "279". Map by content,
  not by the number on the page.
- **A scan can put two printed pages on one PDF page.** [fsnow, 2026-11-17: "vin08t.nrf.xml PDF has 2
  pages wide scan. we haven't handled that case yet and won't for this release"] `PdfPageFor` assumes one
  printed page per PDF page, so `vin08t` (`Vinayalankara Tika Part - 1.pdf`) and `vin12t` (`Pacityadiyojanapali-1-2.pdf`, the
  same kind of scan, fsnow 2026-11-17) map print 1 right and every later page twice as far past the start page as
  it should be. Their start page is the PDF page holding print 1, [fsnow, 2026-12-04: "I'd rather that we set the real page 1 of the two page spreads and make a note or comment that those need splitting"]. These four need splitting (#1167), and so does `vin08t` vol. 2 (`Vinayalankara Tika - 2.pdf`, print 1 the right half of PDF page 6; kestrel-cst with fsnow, 2026-12-13). [observed] A split copy of vol. 2 was built 2026-12-13 (229 → 458 pages, print 1 = PDF 12) and uploaded 2026-12-14. Split copies of the other four were built 2026-12-14: print 1 at PDF 7 (`vin08t` vol. 1), 23 (`vin12t`), 13 (`abh06t`) and 21 (`abh07t`), mapped by hash. The `vin11t` PDFs (`Vinayavinicchaya Tika Part 1.pdf` and `Part 2.pdf`)
  were scanned the same way and were split into single pages on SharePoint on 2026-11-14. `vin08t`'s print page 1 is the
  right half of PDF page 4 [fsnow, 2026-12-01: "vin08t, right side of PDF page 4"], and `vin12t`'s the right half of
  PDF page 12 [fsnow, 2026-12-01: "vin12t.nrf.xml, right side of page 12"]. So does `abh06t`
  (`Tik_Abh_Abhidhammavatara_1957`): [fsnow, 2026-12-01: "Start page is 7, but these PDF pages are
  2-print-page scans."] Print page 1 is the right half of PDF page 7 [fsnow, 2026-12-01: "right side"]. And `abh07t` (`Tik_Abh_AbhidhammatthaSangaha_1957`):
  [fsnow, 2026-12-01: "Similarly abh07t.nrf.xml. It's print page 1 starts on the right side of PDF page 11."]
  Because print 1 is the right half in all four, a pages-per-PDF-page factor also needs to know which half a run starts on.
  Supporting it needs a pages-per-PDF-page factor on `Source`, which nothing has yet (#1167).
- **A missing page can be replaced by a placeholder.** [observed, tester's start-page sheet, 2026-11-18]
  The 1957 Vinayavinicchaya Tika Part 2 (`vin11t` vol. 2) lacks print pages 500–501, and two placeholder
  pages fill the gap. The page count stays aligned, so unlike the Netti case these need no `MissingPages`
  entry. Volume 2 starts at PDF page 9, mapped by volume (#546).
- **The volume PDFs (#546), measured 2026-12-13.** Missing from the original scans: Jātaka-aṭṭhakathā-5
  print 5.76–5.77 (text), Paṭisambhidāmagga-aṭṭhakathā-2 print 90–91 (text) and 324 (blank, before the index),
  Vimativinodanī-ṭīkā-2 print 66, 82, 270 (blank), Majjhimanikāya Pu-Vi vol. 2 print 144 (probably blank),
  Aṅguttaranikāya Pu-Vi vol. 2 print 36–37 and 136–137 (37 and 137 text). Vinayalankara Tika - 2 is two
  pages to a PDF page (#1167). Repaired and split copies were uploaded to SharePoint 2026-12-14; each has a version
  entry, and the originals keep their `MissingPages`. Where each placeholder sits:
  [PDF_CLEANUP_AND_VERIFICATION.md](../features/in-progress/PDF_CLEANUP_AND_VERIFICATION.md).

---

## 2. Two-page spreads — NOT fixed, by choice

### The symptom

In two-page view the recto and verso reverse, putting the page numbers in the **gutter** instead of the
fore-edge. Each missing leaf also *flips* parity for the remainder of the volume.

### Pairing conventions are viewer-specific, and opposite

For a book, print page 1 is a recto (right-hand); spreads run (2,3), (4,5) with **even left, odd right**.

| viewer | pairing | correct `PageStart` | our mapped entries |
|---|---|---|---|
| Preview / Acrobat "Two-Up (Cover Page)" | page 1 alone, then (2,3), (4,5) | **odd** | 125 |
| Chrome / CEF (our viewer) | (1,2), (3,4) | **even** | 69 |

Confirmed empirically: `Duka-tika-catukkanipāta-aṭṭhakathā.pdf` (`PageStart` 19, odd) reads **correctly
in Preview** — fore-edge numbers through the TOC and body — until the genuine missing leaf at page 68.

### Chrome's viewer cannot be configured

`pdf/document_layout.cc` hard-codes the pairing on the 0-based page index:

```cpp
if (i % 2 == 0)  page_rect = draw_utils::GetLeftRectForTwoUpView(...);
else             page_rect = draw_utils::GetRightRectForTwoUpView(...);
```

- The only spread settings are `PageSpread::kOneUp` and `kTwoUpOdd`. There is no `kTwoUpEven`.
- **Nothing in the layout path reads the document catalog**, so `/PageLayout /TwoColumnRight` is
  ignored. (Neither VRI PDF sets it in any case — verified by inflating the object streams.)
- The URL fragment supports only `page=` and `nameddest=` (plus partial `zoom=`); there is no spread
  parameter. [crbug 64309](https://issues.chromium.org/issues/40483153) is the standing request.

**The page count is the only thing that changes pairing.**

### Why we are not "fixing" the PDFs

Inserting a leading blank leaf to satisfy our viewer would **break the same file in Preview** — the 125
books that read correctly today would start reading wrong. Chrome is the outlier; deforming the corpus
to compensate for one viewer's non-standard pairing makes the data worse everywhere else.

If in-app spreads ever become a goal, the only safe shape is a **derived copy that the app renders, with
the downloaded original untouched** (the originals are a preservation mechanism). The cheapest technique
is an *incremental update* appending one blank page object plus a new xref — a few KB, no re-encoding of
the 57 MB of scanned images — rather than a full rewrite through `PdfPig`'s builder.

### Front matter

Front matter carries its own numbered sequence (the TOC numbers from `[1]` in square brackets), so
parity must come out right more than once per volume, independently. The general invariant is:

> **Every sequence start — title page, TOC `[1]`, body `1` — must land on a recto.**

Blank-verso insertions adjust the *distances* between sequence starts so that one global parity can
satisfy all of them at once. Nothing we hold predicts where those belong; the XML says nothing about
front matter, so it would be per-file inspection. In practice this is near-moot: under Preview's
convention the sample book needs only a blank before the title page, a cosmetic nit.

Note that any insertion **before** print page 1 shifts `PageStart`, so a patched PDF and the
`Sources.cs` value must move together — an argument for deriving `PageStart` from an insertion list
rather than storing both, should this ever be built.

---

## QA notes

- **Parity transitions localize missing leaves.** Absolute parity says nothing (it depends on the viewer
  and on the front matter), but each missing leaf *flips* it — so the point where numbers jump to the
  gutter marks a missing page. Sequence, not state.
- Books worth exercising: `s0402a` (blanks at 68, 248 — accumulation), `s0404a` (256, 286, 342 — three
  steps), `abh03m11` (11 blanks, the densest), `s0403a` / `s0514a2` / `vin02t` (2 each).
- A wrong page in a book *not* on the seeded list is a different defect. If the status bar shows a
  `2.NNNN` page, check that volume's entry (`addVolume`, #546) first.

## Related

- [SOURCE_PDF_CONTENT_MAP.md](SOURCE_PDF_CONTENT_MAP.md) — every PDF page of every mapped source PDF, book or non-book, checked against the scans (December 2026). Records, per PDF hash, the blank pages still lacking placeholders, text pages awaiting a rescan, duplicate scans, two PDFs that were wrongly linked (`e0813n`, which now holds both volumes, each with its own PDF; `e1201n`, which now holds the text of its PDF), and books whose page markers follow another edition (`e0501n`, `e0809n`, `e1203n`, `e1205n`, `e1209n`)
- #1099 — the 1957 Sagāthāvagga-Nidānavagga scan holds only 6 pages of the Nidānavagga
- #1100 — the Sīhaḷa books are mapped by O page; e1209 drifts, pending Myanmar markers. e1201 has Myanmar pages, from the PDF it was transcribed from (#1269)

- #540 — missing pages (this fix)
- #546 — books whose Myanmar numbering restarts per volume: each later volume has its own PDF and mapping (`addVolume`), and in a volume with no scan View Source opens a placeholder page (`addVolumeWithoutScan`).
- #1205 — books holding several texts that each number their pages from 1 inside one volume (abh02t, abh06t, abh09t). Each text is a `<div type="book">`; the rendered page marker carries its div id (`data-div`), the page readout reports it, and View Source looks the div up in `Sources.cs` (`addDivision`, `addDivisionWithoutScan`, with hash-keyed versions like a volume's). A text with no entry uses its volume's mapping. All three books are mapped: abh02t's second text (`abh2a`), abh09t's first (`abh09t_1`, no scan), and abh06t's later three on its split copy (#1167).
- #76 — one-to-many / many-to-many source model. **Its upstream blocker is resolved**: it was deferred
  waiting on VRI to guarantee page-complete scans, and recording the skips on our side removes that
  dependency.
