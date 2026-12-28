# CST Reader — UI Smoke Test

A printable, click-through checklist for validating a build on a target machine — especially a
**bare-metal Windows** box, where behavior can differ from the macOS dev machine. Run top to bottom,
marking each step **Pass / Fail / N/A** and jotting anything odd in **Notes**.

**How to use**
- Print it, or open side-by-side with the app.
- Do it on a **fresh install** first (no prior `%APPDATA%\CSTReader` / `~/Library/Application Support/CSTReader`), then optionally a second pass as a returning user.
- If a step fails, note the exact repro and, where relevant, grab the log (`%APPDATA%\CSTReader\logs\` on Windows). For anything display/window/GPU related, set logging to **Debug** first (Settings → Logging, or edit `settings.json`), reproduce, then attach the log.

**Legend** — ⊞ = **Windows-specific risk** (most likely to differ from macOS; test with extra care). ⭐ = make-or-break.

---

## Test environment (fill in)

| | |
|---|---|
| OS + version | |
| Display resolution + **scale %** (⊞ e.g. 1920×1080 @ 150%) | |
| App version / build (Help/About or installer name) | |
| Install method (installer / portable zip / `dotnet run`) | |
| Fresh install or returning user | |
| Date / tester | |

---

## 1. Install & first launch  ⊞

- [ ] Installer runs without admin/UAC (per-user) and completes. *(Or: portable zip unpacks and `CST.Avalonia.exe` runs.)*  ⊞
- [ ] SmartScreen "unknown publisher" is the only warning (expected, unsigned beta); "More info → Run anyway" launches it.  ⊞
- [ ] Start Menu shortcut exists; launches the app.  ⊞
- [ ] **First run downloads the corpus** (progress shown on the Welcome page: "Downloading … (N/220)").
- [ ] Corpus finishes, then **"Building search index"** progresses to 220, then the Welcome banner clears.
- [ ] Dictionary data (DPD) downloads/installs without error.
- [ ] No crash, no hang, CPU settles after startup.

## 2. Main window & window management  ⊞ ⭐

- [ ] **Window opens fully on-screen, centered, a normal size** (not oversized/edge-to-edge, not off-screen).  ⊞ *(regression check for #428)*
- [ ] Title bar shows **minimize / maximize / restore / close**, and the window can be **dragged, resized, maximized, and restored**.  ⊞
- [ ] Maximize then Restore returns to a sensible windowed size.
- [ ] Resize to the minimum — content stays usable (no clipped/overlapping controls).
- [ ] (Multi-monitor, if available) window behaves on the secondary display.

## 3. Select-a-Book tree

- [ ] The **Select a Book** panel shows the Tipiṭaka tree (Vinaya / Sutta / Abhidhamma …).
- [ ] Expand/collapse nodes; the tree scrolls.
- [ ] Double-click (or open) a book → it opens in a book tab.
- [ ] Open several books → multiple tabs; switching tabs shows the right book.

## 4. Book display & script conversion  ⊞ ⭐

- [ ] A book renders as formatted text (headings, paragraphs, page/paragraph markers) — **not** a blank page or a raw-XML / "XSL file not found" error.  ⊞ *(bundled-xsl regression check for #403)*
- [ ] Change **Pali Script** (toolbar dropdown) and confirm the open book re-renders in each — spot-check across families:  ⊞
  - [ ] Latin (Roman)
  - [ ] Devanagari
  - [ ] Bengali / Gujarati / Gurmukhi / Kannada / Malayalam / Telugu (Indic)
  - [ ] Sinhala
  - [ ] Myanmar
  - [ ] Thai
  - [ ] Khmer
  - [ ] Tibetan
  - [ ] Cyrillic
- [ ] Each script shows **real glyphs, no tofu (□) / missing-glyph boxes**, on the base OS with **no manually-installed fonts**.  ⊞
- [ ] Scroll a long book smoothly; the view doesn't go **blank/black** and stay that way (see §10).  ⊞
- [ ] The toolbar's **Links** menu lists the book's Mūla / Aṭṭhakathā / Ṭīkā, and each item opens that text at the matching paragraph.
- [ ] Links with several texts per level (#174): the DN1 aṭṭhakathā (s0101a) lists Mūla, "Ṭīkā: Līnatthappakāsanā" and "Ṭīkā: Abhinavaṭīkā"; at ¶300 the Abhinavaṭīkā opens s0105t at ¶300. In vin06t, scrolled into the Pācittiya (vin3), Mūla and Aṭṭhakathā open vin02m2 and vin02a2 at the same paragraph. In AN (s0402m2), a link from a vagga opens the commentary's ¶ in that vagga, not the first ¶ with that number. Abhidhamma books show a fourth level, Anuṭīkā.
- [ ] The toolbar's **Sources** menu lists the book's source PDFs (1957 first), and each item opens its PDF at the current page.
- [ ] Book linking (cross-references) opens the target.
- [ ] Edit an open book's XML file in an editor and save: within a second the book reloads with the edit, at the same place and the same chapter selected (#1239).  ⊞

## 5. Search & result highlighting  ⭐

- [ ] Open the **Search** panel; run a simple single-word search (e.g. a common Pāli word) → results appear with occurrence counts.
- [ ] Click a result → the book opens/scrolls to the hit with the term **highlighted**.
- [ ] Next/previous hit navigation moves the highlight through the book.
- [ ] Multi-word / phrase / wildcard search returns sensible results.
- [ ] Search works after switching Pali Script.

## 6. Dictionary & Look Up

- [ ] Open the **Dictionary** panel → it loads (English + Hindi entries available).
- [ ] Type a headword → definitions show.
- [ ] Select a word in a book → **Look Up in Dictionary** (menu or shortcut) brings the Dictionary forward with that word.  ⊞ *(shortcut may not fire on Windows — see §8)*
- [ ] DPD-backed lemma/deconstruction info appears where available.

## 7. Dock: panels, float, split, tabs  ⊞ ⭐

- [ ] Toggle the Select-a-Book / Search / Dictionary panels via the **View** menu — they show/hide.  ⊞
- [ ] Drag a book tab to **split** the dock (side-by-side) → both render.  ⊞
- [ ] **Float** a book into its own window → it renders; **unfloat** / re-dock it → still renders, no crash.  ⊞ ⭐ *(CEF re-parent — the highest macOS-fragility area; watch for blank views or crashes, #39)*
- [ ] Drag tabs to reorder / move between docks.
- [ ] Close a floating window; close a book tab — no crash, remaining books fine.

## 8. Menus & keyboard shortcuts  ⊞

- [ ] The in-window **menu bar** (View / Tools / Window) is visible and its items work **by clicking**.  ⊞ *(POC-2)*
- [ ] Tools ▸ Go To… , Look Up in Dictionary, Search for Selection, View Source — each **click** performs its action.  ⊞
- [ ] Go To a repeated paragraph number in Khuddakapāṭha (s0501m): reading in chapter 2, paragraph 8 goes straight to chapter 2's; reading in chapter 3, which has no paragraph 8, the dialog lists the chapters that have one and OK goes to the chosen one. Paragraph 99 says the book has none and OK stays off (#447).  ⊞
- [ ] **Keyboard shortcuts** (with a book focused): try each and record which fire —  ⊞ *(#111; menu currently shows ⌘ glyphs — try the Ctrl equivalents)*
  - [ ] Ctrl+G → Go To
  - [ ] Ctrl+C → Copy selection
  - [ ] Ctrl+A → Select All
  - [ ] Ctrl+E / Ctrl+Shift+E → View Source / View Second Source (the first and second in the book's Sources menu)
  - [ ] Ctrl+D → Look Up ; Ctrl+F → Search for Selection
  - Notes (which worked / which didn't; was a book focused?): __________________________

## 9. Settings / Preferences  ⊞

- [ ] There is a **way to open Settings/Preferences** from the UI.  ⊞ *(known gap on Windows — no menu path yet; note how you got there, or that you couldn't)*
- [ ] Settings window opens; navigate the categories (Pali Script Fonts / Logging / XML Data Updates / AI / Directories / Configuration).
- [ ] **Configuration → Graphics → "Use hardware acceleration"** checkbox is present (Windows only) and toggling + restart takes effect.  ⊞ *(#401)*
- [ ] Change a Pali-script **font** for a script → the open book reflects it.
- [ ] Change the **Logging** level → new log lines appear at that level.
- [ ] Settings persist across a restart.

## 10. Graphics / rendering stability  ⊞ ⭐

- [ ] Over sustained use (open/close books, float/unfloat, switch tabs, scroll), the reader view **does not go black/blank and stay that way**.  ⊞ *(#401 — the virtualized-GPU stall; if it happens: does clicking/selecting text restore it? capture repro + whether hardware-accel is on)*
- [ ] If black-outs occur: turn **hardware acceleration off** (§9), restart, and confirm they stop.  ⊞

## 11. View Source PDF  ⊞

- [ ] Tools ▸ View Source (or Alt+1/2) on a book that has a source PDF → the **Burmese/CST PDF opens** to the right page.  ⊞ *(local `file://` path handling — a Windows path risk area)*
- [ ] PDF scrolls / pages correctly.

## 12. Updates (XML corpus & DPD dictionary)  ⊞

- [ ] With updates enabled, a later launch **checks for and applies** XML/DPD updates without error (status shown, "active after restart").
- [ ] (If testable) a DPD update while the app is running **installs and activates on the next launch** — no crash, no orphaned temp files.  ⊞ *(#394 staged-swap on Windows)*

## 13. State persistence across restart

- [ ] Open several books, set a script, resize/move the window, then **quit and relaunch**.
- [ ] Same books reopen, script is remembered, and the **window returns to its size/position** (not oversized/off-screen).  ⊞
- [ ] Scroll position within a book is roughly restored.

## 14. Shutdown & uninstall  ⊞

- [ ] Closing the main window exits cleanly (no lingering `CST.Avalonia` / `Xilium.CefGlue.BrowserProcess` in Task Manager).  ⊞
- [ ] Uninstall (Add/Remove Programs) removes the app; user data under `%APPDATA%\CSTReader` behavior is as expected.  ⊞

## 15. Appearance: light & dark mode  ⊞

The app has no theme setting — it follows the OS — so dark mode is tested by switching the OS, both before launch and with the app open. **Merlin cannot run this section**: unactivated Windows greys out Personalization. Use Kingfisher or Placid (see RELEASE_PROCESS, "Neither Windows VM answers every question"). Do the whole section once in light and once in dark.

- [ ] Chrome (dock tabs, tool panes, menu bar, Settings, status bar): nothing dark-on-dark or light-on-light.
- [ ] A book page: legible, and in dark mode white text on black.
- [ ] **Dictionary → select a word → Meaning pane**: its background matches the panel and the text is legible.  ⊞ *(#1001 on Windows, #1267 on macOS — the pane was white with near-white text in dark mode)*
- [ ] **Switch the OS theme with the app open**: the Meaning pane and an open book page both follow.
- [ ] The Welcome page follows the theme.
- [ ] **Right-click** in a book, in the Dictionary's Meaning pane, and on the Welcome page.  ⊞ *(#1001 — Windows showed an empty pop-up box; as of the fix, nothing should appear on Windows)*

---

## Windows-specific risk map (the seams most likely to differ from macOS)

1. **Window sizing/position on scaled displays** (#428) — §2, §13.
2. **Bundled xsl/dictionaries/book-fonts found beside the exe** (#403) — §4 (blank page / "XSL file not found" if broken; a book in Tibetan script shows dotted circles if `book-fonts` is missing, #1266).
3. **14-script font rendering on base Windows** (no manual fonts) — §4.
4. **CEF re-parenting** on float/unfloat/split (#39) — §7.
5. **Black-view / GPU stall** under virtualized or quirky GPUs (#401) — §10.
6. **Keyboard shortcuts** (cmd→ctrl; does CEF eat keys?) (#111) — §8.
7. **Settings reachability** on Windows (no menu path yet) — §9.
8. **View-Source PDF `file://` paths** — §11.
9. **DPD staged-swap install** (#394) — §12.
10. **Install/uninstall + process cleanup** — §1, §14.
11. **SmartScreen / unsigned installer** friction — §1.
12. **Multi-monitor / DPI changes** — §2, §13.
13. **Dark mode and right-click in CEF panes** (#1001) — §15. Not testable on Merlin.

---

## Results summary

| Section | Pass | Fail | Notes |
|---|---|---|---|
| 1 Install & first launch | | | |
| 2 Window management | | | |
| 3 Book tree | | | |
| 4 Book display & scripts | | | |
| 5 Search | | | |
| 6 Dictionary | | | |
| 7 Dock float/split | | | |
| 8 Menus & shortcuts | | | |
| 9 Settings | | | |
| 10 Rendering stability | | | |
| 11 View Source PDF | | | |
| 12 Updates | | | |
| 13 State persistence | | | |
| 14 Shutdown & uninstall | | | |
| 15 Appearance (light/dark) | | | |

**Blocker(s):** ______________________________________________

**Overall:** ☐ ship-able beta ☐ needs fixes (list issues to file/reference)
