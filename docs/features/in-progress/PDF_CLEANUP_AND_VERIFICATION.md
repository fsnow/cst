# PDF Cleanup and Page Marker Verification

**Status**: Planning
**Date**: March 5, 2026

## Goal

Ensure that each Burmese 1957 source PDF has exactly one PDF page per original printed book page, then verify that the Myanmar page markers (`<pb ed="M">`) in the 217 TEI XML book files correspond to the correct pages in the source PDFs.

## Background

### What Are the Source PDFs?

The Chaṭṭha Saṅgāyana Tipiṭaka (CST) texts are published as TEI XML files with embedded page markers referencing multiple printed editions. The Burmese 1957 edition PDFs are scanned/digitized versions of the original printed books, stored on SharePoint and downloaded on demand.

There are currently **156+ XML books mapped** to their corresponding PDFs in `src/CST.Core/Sources.cs`. The PDFs are organized by category:

```
01 - Burmese-CST/
├── 1957 edition/
│   ├── 1 - Mula - Vinaya/        (5 PDFs)
│   ├── 2 - Mula - Sutta/         (21 PDFs — some are combined volumes)
│   ├── 3 - Mula - Abhidhamma/    (7 PDFs)
│   ├── 4 - Atthakatha/           (22 PDFs)
│   └── 5 - Tika_/                (13 PDFs)
├── 2010 edition/
│   └── Mula/                     (40 PDFs)
├── 2014-2016 edition/            (40 PDFs, mula; 1957 folder and file names; all mapped, #1255)
├── 2024-2025 edition/
│   └── Atthakatha/               (51 PDFs, mostly 1957 file names; all mapped, #1255)
└── Anya/
    └── 1. Visuddhimagga/          (5 PDFs)
```

### How Page Navigation Works

The XML files contain page break markers like:

```xml
<pb ed="M" n="1.0005"/>
```

Where `ed="M"` indicates the Myanmar/Burmese edition and `n="1.0005"` means volume 1, page 5. The application navigates to the corresponding PDF page using:

```
pdfPage = startPage + (myanmarPage - 1)
```

Each XML-to-PDF mapping in `Sources.cs` stores a `startPage` value — the PDF page number where Myanmar page 1 begins. This offset accounts for front matter (title pages, prefaces, table of contents) that precedes the actual text.

### The Problem

The source PDFs have inconsistencies that break the simple page formula:

1. **Blank pages removed**: Some PDFs have had blank pages stripped out, so the PDF page count no longer matches the original printed page count. This means `startPage` must decrease for each book within a combined PDF to compensate — a fragile workaround.

2. **Duplicate pages**: At least one PDF (the KN combined volume containing Khuddakapāṭha through Suttanipāta) repeats a run of pages: after print 219 it starts over at print 120, adding 99 PDF pages and shifting all subsequent page numbers.

3. **Combined PDFs spanning multiple books**: Several PDFs contain multiple logical books end-to-end with continuous Myanmar page numbering. For example, one PDF contains Khuddakapāṭha, Dhammapada, Udāna, Itivuttaka, and Suttanipāta. Each book has its own `startPage` in `Sources.cs`.

## Project Scope

### Phase 1: PDF Surgery

For each source PDF, ensure a 1:1 correspondence between PDF pages and original printed book pages:

- **Remove duplicate pages** (e.g., the 99 duplicates in the KN combined PDF)
- **Restore blank pages** where they existed in the original print. This makes the formula `pdfPage = startPage + (myanmarPage - 1)` work with a consistent `startPage` across all books in a combined PDF, because the page offset never drifts.
- **Document the changes** made to each PDF

After surgery, the `startPage` values in `Sources.cs` will need to be recalculated and updated.

### When a corrected PDF replaces one on SharePoint (#1136)

[observed, `SharePointService.GetPdfAsync`] Each time a PDF is opened while online, the app compares SharePoint's content hash (`quickXorHash`) with the cached copy's. If they differ, it downloads the current file and replaces the cached copy [fsnow, 2026-11-26: "Replace it"]. Offline, the cached copy is used as it is.

A book's page mapping can differ between versions of its PDF. [fsnow, 2026-11-26] "Let's change the data structure so that we can support mappings for multiple versions", and on a file with no mapping of its own: "If there is a newer file we don't have a mapping for, we will use the latest." So, in `Sources.cs`:

- **A book with one mapping for every version** needs nothing more than its `addSource` entry. A scan whose placeholders are replaced by the real pages keeps its print order, so its mapping doesn't change.
- **A book whose PDF gets a version with different pages** gets an `addVersion` entry for that version, under its hash, with that version's mapping. Entries go oldest first, and the last one is the latest mapping.
- **Then the versions the `addSource` mapping fits must be listed** with `addSourceVersions`. Every hash that isn't listed gets the latest mapping, so an old copy left unlisted would get the new one. A test (`SourcePdfVersionTests`) fails for a book that has `addVersion` entries but no `addSourceVersions`.
- **The hash** is SharePoint's `quickXorHash`: Graph's `driveItem.file.hashes.quickXorHash`. The app logs it each time it opens a PDF ("PDF version …"). Note it whenever a mapping is measured, so it is clear which version of the scan the mapping was measured against. For a file not yet uploaded, compute the hash locally; it is the same algorithm (`QuickXorHash.cs`).

- **When a repaired PDF goes up.** Not before the release that carries its mapping. Older releases have only the original mapping, and they apply it to whatever file they download first. For the PDFs repaired in November 2026: [fsnow, 2026-11-27] "After beta 10 ships". [observed] All 67 in cst-sources `data/pdf-repair-hashes.tsv` went up on 2026-12-08, the day after beta 10 was published, and each file's SharePoint `quickXorHash` and size matched its `repaired_quickxor` and `repaired_bytes`.

#### The ten 2014-2016 PDFs repaired on 2026-12-23 (#1255)

[observed, egret-cst] The repaired copies' `quickXorHash` and page count, to check the uploads against. `Sources.cs` maps these copies and needs no hashes: no release had the old ones.

| PDF | Pages | quickXorHash |
|-----|-------|--------------|
| Khuddakapāṭha–Suttanipāta | 556 | `GHG+t7EGkTtXHT1JBrOmSOwgCUg=` |
| Ekaka–Catukka-nipāta | 657 | `t8GzG6WVgqR9fmCyEurf8yWMnBM=` |
| Vimānavatthu–Therīgāthā | 548 | `Yil7NXRK3XiW+5echFporY/2fNs=` |
| Apadāna-2 | 539 | `D4BK2RHxj/i7wxejfQRL/qbNTsQ=` |
| Milindapañha | 458 | `+qsMz5UsBe5NexA4NI1eZh7l1VM=` |
| Sagāthāvagga-Nidānavagga | 553 | `zQnLHCOXnVKxZwSA4/NWbljE7Ho=` |
| Yamaka-1 | 286 | `LyOrFMSGL6S8VsmPxk3RKQE6MYs=` |
| Paṭṭhāna-4 | 651 | `mBSyzZ8lDYr8m5Jko4GZMnlomS0=` |
| Paṭṭhāna-5 | 453 | `m1Vh328R6dQwbPvrFcMWzkZhLu0=` |
| Vibhaṅga | 478 | `TK3lmBH4VjCiOFlqogNUK4C5zgA=` |

### Phase 2: Page Marker Verification

Systematically verify that each Myanmar page marker in the XML files points to the correct page in the corresponding PDF:

- For each mapped XML file, extract all `<pb ed="M" n="..."/>` markers
- Calculate the expected PDF page using the formula
- Extract or render that PDF page and verify the Myanmar page number appears on it
- Report any mismatches

This could be done by:
- Extracting page images from PDFs and visually/OCR checking Myanmar numerals
- Spot-checking a sample of pages per book (first, last, and a few in the middle)
- Comparing total Myanmar page count in XML against total content pages in PDF

## Key Files

| File | Purpose |
|------|---------|
| `src/CST.Core/Sources.cs` | All XML-to-PDF mappings with `startPage` values |
| `src/CST.Core/SourceMappings.md` | Human-readable documentation of all mappings |
| XML books directory | `~/Library/Application Support/CSTReader/xml/` (217 files) |
| Local PDF cache | `~/Library/Application Support/CSTReader/pdfs/` |

## Known Issues to Address

| Issue | PDF | Details |
|-------|-----|---------|
| 99 duplicate pages, a mislabelled page, and the end of the Itivuttaka missing | KN combined 1957 (Khuddakapāṭha–Suttanipāta) | Checked by hand 2026-11-13. After print 219 (PDF 241) the scan starts again at print 120 (PDF 242); print 219 recurs at PDF 340 and print 220 is PDF 341, so the repeat is 99 PDF pages. Print 275 is labelled "279". Print 276–277 (the end of the Itivuttaka, from ¶112) and the blank 278 are not in the scan. Recorded as `ExtraPagesAfter` (99 × 219) and `MissingPages` `{ 276, 277, 278 }` for `s0504m` and `s0505m`, both now at `startPage` 23; `s0505m`'s old workaround of 117 opened the Suttanipāta two pages early. **Repaired (#1153, #1155); on SharePoint since 2026-12-08.** The repaired file drops the second copy (original PDF 242–340) and has placeholders for print 12, 194 and 276–278; 653 → 554 pages. In it, s0501m–s0505m all start at 25, with no `ExtraPagesAfter`. Print 276–277 carry text, so their placeholders await a scan of the two pages. |
| Blank pages removed | Multiple PDFs | Causes decreasing `startPage` pattern across books in combined PDFs |
| Text pages missing from the scan | Netti-Peṭakopadesa 1957 (`s0519m`) | Print pages 156–157 are not in the PDF and are not blank. `MissingPages` `{ 156, 157 }` keeps later pages right (#1101); `s0520m` shares the PDF and its `startPage` 5 already absorbs the gap. [fsnow: VRI "probably have the physical book but not a better scan"] [suggestion] Scan the two pages from the volume and insert them. The new scan's mapping (no `MissingPages` for `s0519m`, `startPage` 7 for `s0520m`) then goes in `addVersion` entries under its hash, and the old scan's hash in `addSourceVersions` (#1136). |
| Truncated scan | 1957 Sagāthāvagga-Nidānavagga | Holds only the first 6 printed pages of the Nidānavagga (`s0302m`, 1.0243–1.0248); the SharePoint copy is the same size, so it is short at the source (#1099) |
| Text pages missing from the scan | Jātaka-aṭṭhakathā-7 1957 (`s0514a3`) | [fsnow, 2026-11-19: "The s0514a3.att.xml PDF is missing its print pages 2 and 3"] The XML has markers for both, so they carry text. Added to `MissingPages` (now `{ 2, 3, 150 }`) so later pages stay right; a request for either lands on print page 4. [suggestion] Scan the two pages from the volume and insert them. The new scan's mapping, without 2 and 3 in `MissingPages`, then goes in an `addVersion` entry, and the old scan's hash in `addSourceVersions` (#1136). |
| Text pages missing | 1957 Netti-Peṭakopadesa | Print pages 156–157 are absent, and they are text pages, not blanks; listed in `MissingPages` for `s0519m` (#1101) |
| Two printed pages per PDF page | 1957 Vinayalankara Tika Part - 1 (`vin08t`), Pacityadiyojanapali-1-2 (`vin12t`), Abhidhammāvatāra etc. (`abh06t`), Abhidhammatthasaṅgaha ṭīkā (`abh07t`) | The pages are scanned two to a PDF page, which `PdfPageFor` cannot map. Each starts at the PDF page holding print 1 [fsnow, 2026-12-04: "I'd rather that we set the real page 1 of the two page spreads and make a note or comment that those need splitting"], so print 1 opens right and later pages run ahead; all four need splitting. The 1957 Vinayavinicchaya Tika parts 1 and 2 (`vin11t`) were scanned the same way and were split into single pages on SharePoint on 2026-11-14. [fsnow, 2026-11-17: "we haven't handled that case yet and won't for this release"] Print page 1 is the right half of PDF page 4 (`vin08t`), 12 (`vin12t`), 7 (`abh06t`) and 11 (`abh07t`) [fsnow, 2026-12-01]. (#1110, #1167) [observed] Split copies of all four were built 2026-12-14 and reviewed by the maintainer, uploaded to SharePoint 2026-12-14: print 1 at PDF 7 (`vin08t`, 438 pages), 49 (`vin12t`, 786), 13 (`abh06t`, 499) and 21 (`abh07t`, 325). Sources.cs maps each by hash. [observed, fsnow checking on screen, 2026-12-14] Each book's first and last page open right on its split copy; `vin12t`'s start is 49, not the 23 first recorded, and its print 408 and 546, missing from the original, are scanned blank pages in the split copy. |
| Text pages missing, replaced by placeholders | 1957 Vinayavinicchaya Tika Part 2 (`vin11t` vol. 2) | [observed, tester's start-page sheet, 2026-11-18] Print pages 500–501 are missing; two placeholder pages stand in for them, so the page count stays aligned and no `MissingPages` entry should be needed. Volume 2 starts at PDF page 9, mapped by volume (#546). |
| Two printed pages per PDF page | Vinayalankara Tika - 2 1957 (`vin08t` vol. 2) | Like volume 1 (#1167): print 1 is the right half of PDF 6. [observed] A split copy (2026-12-13, 229 → 458 pages, print 1 at PDF 12) was uploaded to SharePoint 2026-12-14; Sources.cs has a version entry for it. |
| No scan of part 2 | Sūrassatinīti (`e1007n`) | The PDF holds part 1 only (back matter from PDF 208). No part-2 scan is on SharePoint (2026-12-13); a wider search is under way. In part 2 View Source opens a placeholder page (#546). [suggestion] An agent's choice; asked whether to grey the button out instead: [fsnow, 2026-12-13] "Let's leave it. I don't have a strong feeling about it." |
| Pages scanned twice | Jātaka-aṭṭhakathā-4 1957 (`s0513a4`) | [fsnow, 2026-11-22: "in that PDF, pages 130 and 131 occur twice"] The scan runs 130, 131, 130, 131, 132. `ExtraPagesAfter` `{ 131, 131 }` keeps print page 132 onward right; start page 7. [suggestion] Remove the two duplicate PDF pages; then the entry comes out |
| Pages scanned twice | Paṭṭhāna-2 1957 (`abh03m8`) | The scan runs 93, 94, 95, 94, 95, 96. `ExtraPagesAfter` `{ 95, 95 }` keeps print page 96 onward right. The repaired copy (2026-12-05) drops the two duplicate pages and maps with no entry; the original keeps it |
| Renamed on SharePoint | 2010 Apadāna-2 / Buddhavaṃsa / Cariyāpiṭaka (`s0510m2`, `s0511m`, `s0512m`) | The mapped filename no longer existed, so the download failed. Repointed at the `(2010)` printing (#1111); a `(2005)` printing is also there. Start page 19 is correct for all three [fsnow, 2026-12-01: "Those are all correct."] (#1110) |
| No Myanmar pages | Sīhaḷa: e1203, e1205, e1209 | The XML has only `ed="O"` pages, so these are mapped by O page (#1100). The O numbers are not the scans' pagination. e1209's PDF is a Burmese edition with translations and commentary that omits the XML's verse 1. The fix is Myanmar page markers in the XML, deferred |
| Blank pages not scanned | 1957 Nidānavagga-Khandhavagga-aṭṭhakathā (print 228, after PDF 244), Pācityādi-aṭṭhakathā (232, after PDF 241), Majjhimapaṇṇāsa-Uparipaṇṇāsa-ṭīkā (210, after PDF 217), Saṃyuttaṭīkā-2 (280 and 392), Kaṅkhāvitaraṇī-aṭṭhakathā (82, after PDF 99); Aṅguttaranikāya Pu-Vi vol. 1 (`e0904n`, 188, after PDF 206) | Found by the source-PDF content check, December 2026 [fsnow checked each on screen]. Each falls where a placeholder belongs [fsnow: missing blank pages get placeholders]. Hashes and status per PDF in [SOURCE_PDF_CONTENT_MAP.md](../../research/SOURCE_PDF_CONTENT_MAP.md); [observed] Each has a repaired copy with a placeholder (2026-12-05 to 12-07), mapped in `Sources.cs` by hash; the originals keep their mappings. They take effect when SharePoint has them. |
| Text pages missing, placeholders awaiting a rescan | Vinayasaṅgahaṭṭhakathā 1957 (print 204, 206, 210, 212), Khuddasikkhā-mūlasikkhā (46), Jātaka-aṭṭhakathā-7 (2, 3), Sāsanavaṃsappadīpikā (`e0702n`, 186–187, the book's last two pages), Sūrassatinīti (`e1007n`, 5, 21) | Content check, December 2026. The placeholders keep print order; the pages need scanning from another copy. |
| Text page missing | Sūrassatinīti (`e1007n`) | Print 5 is not in the scan (PDF 13 is print 4, PDF 14 print 6), and print 1 is PDF 10, not 9. [observed] The original now maps at start 10 with print 5 missing; the rebuilt repaired copy (2026-12-07) has a placeholder for it. Also very blurry from PDF 36. |
| Pages missing from volume-2 runs (#546) | 1957 Jātaka-aṭṭhakathā-5 (`s0513a4` vol. 5: print 76–77, after PDF 79), Paṭisambhidāmagga-aṭṭhakathā-2 (`s0517a` vol. 2: 90–91 after PDF 95; blank 324 after PDF 327), Vimativinodanī-ṭīkā-2 (`vin07t` vol. 2: blank 66, 82, 270, after PDF 82, 97, 284); Anya Majjhimanikāya Pu-Vi vol. 2 (`e0902n`: blank 144, after PDF 155), Aṅguttaranikāya Pu-Vi vol. 2 (`e0904n`: 36–37 after PDF 43, 136–137 after PDF 141) | [observed, kestrel-cst with fsnow checking each page on screen, 2026-12-13] Repaired copies with a placeholder per page were built 2026-12-13, uploaded to SharePoint 2026-12-14; `Sources.cs` maps each by hash (#1208). Each placeholder follows the last page before its gap, so print 1 and every page before the first gap keep their PDF page; the volume-2 mappings (#546) give the original its `missingPages` and the repaired file, by hash, none. The repair also moves `s0514a1` in Jātaka-aṭṭhakathā-5 (print 114 on) two pages later, and `Sources.cs` has a hash-keyed version for it (start 3 → 5). Text pages (a rescan is needed): 76–77, 90–91, 36–37, 136–137. Blank: 66, 82, 270 and 144, each between a page that ends a division part-way down and one that opens the next. 324, between the end of the book and the index, is taken to be blank: [fsnow, 2026-12-14] "print 324 is probably blank. The index usually follows the last text page (niṭṭhitā) so a one-page back matter page of some different type is unlikely. Let's assume blank" The repaired copy has a placeholder for it either way; [observed] a rebuild with a blank placeholder (egret-cst, 2026-12-14) is mapped by hash in `Sources.cs` and replaced the first build on SharePoint the same day. |
| Pages scanned twice | Jātaka-aṭṭhakathā-3 1957 (`s0513a3`), Vibhaṅga-mūlaṭīkā-anuṭīkā (`abh02t`) | `s0513a3`: PDF 417–418 repeat print 406–407; the mapping already skips them. `abh02t`: PDF 267–268 repeat the second run's print 2–3. [observed] The repaired copies (2026-12-05, 2026-12-07) drop them; `s0513a3`'s repaired copy maps with no `ExtraPagesAfter`, and the original keeps it. |
| Wrong book or volume linked | Bālāvatāra gaṇṭhipadatthavinicchayasāra (`e0813n`), Moggallāna vuttivivaraṇapañcikā (`e1201n`) | `e0813n`'s PDF is volume 2 (it starts at para 270; the XML ends at 269). `e1201n`'s PDF is the pañcikā commentary, which the XML did not hold. [fsnow, 2026-12-07: "yes, remove the link" and "Remove it"]; [observed] Both links are removed (#841). e0813n now holds both volumes (VipassanaTech/tipitaka-xml#3413); its volume 1 PDF was uploaded, and each volume opens its own PDF (checked 2026-12-16). e1201n now holds the pañcikā, transcribed from that PDF (VipassanaTech/tipitaka-xml#3583), and is mapped to it again (#1269). |
| Page markers follow another edition | `e0501n` (Paṭṭhānuddesa dīpanīpāṭha), `e0809n`, `e1203n`, `e1205n`, `e1209n` | A straight-run mapping is right only at the first page. `e0501n` exists in three editions with three paginations, two of them scanned; the maintainer is taking it to the team. For the Sīhaḷa books a per-page `pageOverrides` table from verse anchors is drafted [suggestion]; anchors are in the content map. |
| Text pages missing from the scan | 2014-2016 Milindapañha (`s0518m`: print 4–9, 40–99), Sagāthāvagga-Nidānavagga (`s0301m`, `s0302m`: 85) | [observed, fsnow reading page numbers on screen, 2026-12-23] 67 pages. [observed, egret-cst, 2026-12-23] The repaired copies have a placeholder for each, so a straight run maps them (#1255). The repaired copies are not on SharePoint yet (2026-12-23); until they are, pages after a missing one land ahead of the page asked for. The pages still need a rescan. |
| Blank pages not scanned | 2014-2016: ten PDFs, the two above among them (#1255) | [observed, egret-cst, 2026-12-23] 32 blank pages, 13 of them in the back matter; the repaired copies, not on SharePoint yet, have a placeholder for each. In the Vibhaṅga (`abh02m`) print 453 was the last page of the PDF; it now follows 452. |

## Page Marker Format Reference

Myanmar page markers in the XML use this pattern:

```xml
<pb ed="M" n="VOLUME.PAGE"/>
```

- Volume is typically `1` but can be `2`, `3`, etc. for multi-volume works
- Page is zero-padded to 4 digits: `0001`, `0002`, etc.
- Other editions use different `ed` codes: `V` (VRI), `T` (Thai), `P` (PTS)
- A single location may have markers for multiple editions

Example with multiple edition markers:

```xml
<pb ed="M" n="1.0042"/><pb ed="V" n="1.0030"/><pb ed="T" n="1.0025"/>
```
