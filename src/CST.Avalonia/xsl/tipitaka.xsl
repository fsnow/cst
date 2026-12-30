<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet xmlns:xsl = "http://www.w3.org/1999/XSL/Transform" version = "1.0" >

<!-- #42: the book's font face, supplied by the app at transform time.

     This stylesheet replaces the fourteen per-script copies that differed ONLY in the font-family line
     (#574 made that true and verified it: every other byte was identical). The face is now a setting
     rather than something a user edits here, and the size is covered by per-script zoom (#572) - which
     between them were the two reasons anyone ever edited these files.

     The default is deliberately a visible marker rather than a real font stack: the app always supplies a
     value, so seeing this in rendered output means the parameter was not passed and the resolution path
     in BookFontResolver needs looking at. Falling back to a plausible font would hide that. -->
<xsl:param name="bookFontFamily">MISSING-BOOK-FONT-PARAMETER, serif</xsl:param>

<!-- An @font-face rule for a font that ships with the app, or empty. (#1266) -->
<xsl:param name="bookFontFace"/>


<xsl:template match = "/" > 
<html>
<head>
<title></title>
<script>
function setHitsVisibility(isVisible)
{ 
  var c = getStyleClass('hit');
  if (isVisible)
  {
    c.style.backgroundColor = 'blue';
    c.style.color = 'white';
  }
  else
  {
    c.style.backgroundColor = 'white';
    c.style.color = 'black';
  }
}

function setFootnotesVisibility(isVisible)
{
  getStyleClass('note').style.display = (isVisible ? 'inline' : 'none');
}

function getStyleClass (className) {
	for (var s = 0; s &lt; document.styleSheets.length; s++)
	{
		if(document.styleSheets[s].rules)
		{
			for (var r = 0; r &lt; document.styleSheets[s].rules.length; r++)
			{
				if (document.styleSheets[s].rules[r].selectorText == '.' + className)
				{
					return document.styleSheets[s].rules[r];
				}
			}
		}
		else if(document.styleSheets[s].cssRules)
		{
			for (var r = 0; r &lt; document.styleSheets[s].cssRules.length; r++)
			{
				if (document.styleSheets[s].cssRules[r].selectorText == '.' + className)
					return document.styleSheets[s].cssRules[r];
			}
		}
	}
	
	return null;
}
</script>
<style>
<xsl:value-of select="$bookFontFace"/>
body { 
  font-family: <xsl:value-of select="$bookFontFamily"/>;
  background: white;
}

span {}
.note {color: blue}
.bld {font-weight: bold; }
.paranum {font-weight: bold; }
.hit {background-color: blue; color: white; }
.context {background-color: green; color: white; }

p {
  border-top: 0in; border-bottom: 0in;
  padding-top: 0in; padding-bottom: 0in;
  margin-top: 0in; margin-bottom: 0.5cm;
}

.indent { font-size: 12pt; text-indent: 2em; margin-left: 3em;}

.bodytext { font-size: 12pt; text-indent: 2em;}

.hangnum { font-size: 12pt; text-indent: 2em;}

/* A hanging number and the paragraph it hangs beside, as one grid row (#575). The paragraph starts at 4em, as
   before. The number sits in the 4em gutter, right-justified in a box at least 2em wide, so a short number
   starts at 2em as before and a wider one starts further left instead of running into the paragraph. Only a
   number wider than the whole gutter widens it and moves the paragraph over. Each keeps its own paragraph and
   class. */
.hanggrid { display: grid; grid-template-columns: minmax(4em, max-content) 1fr; align-items: baseline; }
.hanggrid > .hangnum { grid-column: 1; justify-self: end; min-width: 1.7em; padding-right: 0.3em; margin: 0;
                       text-indent: 0; text-align: left; white-space: nowrap; }
.hanggrid > p:not(.hangnum) { grid-column: 2; margin-left: 0; text-indent: 0; }

/* Namo tassa, and nitthita -- no unique structural distinction */
.centered { font-size: 12pt; text-align:center;}

.unindented { font-size: 12pt;}

.book { font-size: 21pt; text-align:center; font-weight: bold;}

.chapter { font-size: 18pt; text-align:center; font-weight: bold;}

.nikaya { font-size: 24pt; text-align:center; font-weight: bold;}

.title { font-size: 12pt; text-align:center; font-weight: bold;}

.subhead { font-size: 12pt; text-align:center; font-weight: bold;}

.subsubhead { font-size: 12pt; text-align:center; font-weight: bold;}

/* Gatha line 1 */
.gatha1 { font-size: 12pt; margin-bottom: 0em; margin-left: 4em;}

/* Gatha line 2 */
.gatha2 { font-size: 12pt; margin-bottom: 0em; margin-left: 4em;}

/* Gatha line 3 */
.gatha3 { font-size: 12pt; margin-bottom: 0em; margin-left: 4em;}

/* Gatha last line */
.gathalast { font-size: 12pt; margin-bottom: 0.5cm; margin-left: 4em;}

/* Gatha last line that the print centers. A double indent, not text-align: center, which centers on the pane and
   on a wide screen puts the line far to the right of its verse. (#1274) */
.gathacentrelast { font-size: 12pt; margin-bottom: 0.5cm; margin-left: 8em;}
/* Beside a hanging number, whose 4em gutter is the first half of the indent. */
.hanggrid > p.gathacentrelast:not(.hangnum) { margin-left: 4em; }

/* Dark Mode Support */
@media (prefers-color-scheme: dark) {
  body {
    background: black;
    color: white;
  }

  .note {
    color: #7aa2f7;
  }

  .hit {
    background-color: #0066cc;
    color: white;
  }

  .context {
    background-color: #2d7a2d;
    color: white;
  }
}

/* Print (#500). Browsers omit backgrounds when printing, so the white-on-blue/green
   highlight spans print white-on-white - invisible. Reset them to plain black text,
   keeping hits bold so they stay findable on paper.
   !important is required on two counts: it overrides the dark-mode rules above, and it
   beats the inline colors the highlight script sets on each span (BookDisplayView, #224)
   - those are normal inline declarations, which lose to an important rule.
   The body/.note resets make dark-mode printing deterministic instead of depending on
   whether the browser forces a light color-scheme for print. */
@media print {
  body { background: white !important; color: black !important; }
  .note { color: black !important; }
  .hit {
    background: none !important;
    background-color: transparent !important;
    color: black !important;
    font-weight: bold;
  }
  .context {
    background: none !important;
    background-color: transparent !important;
    color: black !important;
  }
}
</style>
</head>
<body>
<a name="top"></a>
<xsl:apply-templates select="/*"/>
</body>
</html>
</xsl:template>

<xsl:template match='div'>
  <!-- if the id attribute is set, create an HTML anchor for the div -->
  <xsl:if test="@id">
    <a>
      <xsl:attribute name="name">
        <xsl:value-of select="@id"/>
      </xsl:attribute>
      <!-- A text's start, which the page tracker treats as a page boundary (#1205). -->
      <xsl:if test="@type='book'">
        <xsl:attribute name="data-book">1</xsl:attribute>
      </xsl:if>
    </a>
  </xsl:if>
<xsl:apply-templates/>
</xsl:template>

<!-- A numbered paragraph's anchors. A printed paragraph number is not unique within a book: the numbering
     restarts per section in about half the corpus (#447). So besides the bare form, the paragraph gets one
     anchor per enclosing div that has an id, outermost first:
       para{n}                    the bare number; the first match wins where it repeats
       para{n}_{book div id}      e.g. para5_an4; tells the sub-books of a Multi volume apart
       para{n}_{section id}       e.g. para5_kn1_2, and para5_kn1_2_1 inside that; one per level
     The deepest is the one the reader stores, because it depends only on where the paragraph sits. The levels
     above it are there so that a stored or cited anchor keeps working when a finer div is added later, and so
     that every qualifier the resolver accepts names a real anchor. [fsnow, 2026-11-22: "1. a."]
     Outermost first matters: the page script breaks ties between anchors at one position by document order,
     and the last one is what it saves. -->
<xsl:template name="para-anchors">
  <xsl:if test="@n">
    <xsl:variable name="n" select="@n"/>
    <a>
      <xsl:attribute name="name">
        <xsl:text>para</xsl:text>
        <xsl:value-of select="$n"/>
      </xsl:attribute>
    </a>
    <xsl:for-each select="ancestor::div[@id]">
      <a>
        <xsl:attribute name="name">
          <xsl:text>para</xsl:text>
          <xsl:value-of select="$n"/>
          <xsl:text>_</xsl:text>
          <xsl:value-of select="@id"/>
        </xsl:attribute>
      </a>
    </xsl:for-each>
  </xsl:if>
</xsl:template>

<!-- A block's style follows its rend, whatever the element: p, head and trailer with the same rend render alike.
     [fsnow, 2026-12-14] "Whether it is p or head shouldn't matter for the styling. Only the rend." Only hangnum is
     p alone: its hanging layout pairs a p with the p after it. -->
<xsl:template match='p[@rend="bodytext"]|head[@rend="bodytext"]|trailer[@rend="bodytext"]'>
<p class="bodytext">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<!-- A hanging number takes the paragraph right after it into one grid row (#575); that paragraph is then
     skipped where it would otherwise be output. Another hanging number is never taken. A hangnum with no
     number that holds words, with a space between them (3 in the corpus, in abh06t and e0601n), is a line
     of verse: it renders on its own, because a grid column sized to an unwrapped line can push it past the
     left edge. A label with no space - "(क)", "क.", "२." (86, in vin11t, e1009n, s0505m and others) - hangs
     like a number. -->
<xsl:template match='p[@rend="hangnum"][not(@n) and contains(normalize-space(.), " ")]' priority="2">
<p class="hangnum"><xsl:apply-templates/></p>
</xsl:template>

<xsl:template match='p[@rend="hangnum"]'>
<div class="hanggrid">
<p class="hangnum">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
<xsl:apply-templates select="following-sibling::*[1][self::p][not(@rend='hangnum')]" mode="hang"/>
</div>
</xsl:template>

<xsl:template match="p[not(@rend='hangnum')][preceding-sibling::*[1][self::p[@rend='hangnum'][@n or not(contains(normalize-space(.), ' '))]]]" priority="5"/>

<!-- The paragraph in a hanging-number row: its usual class alone (centre is 'centered'; BookDisplayView's
     page script matches classes exactly), and its own para anchors. -->
<xsl:template match="p" mode="hang">
<p>
  <xsl:attribute name="class">
    <xsl:choose>
      <xsl:when test="@rend='centre'">centered</xsl:when>
      <xsl:otherwise><xsl:value-of select="@rend"/></xsl:otherwise>
    </xsl:choose>
  </xsl:attribute>
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="unindented"]|head[@rend="unindented"]|trailer[@rend="unindented"]'>
<p class="unindented">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="indent"]|head[@rend="indent"]|trailer[@rend="indent"]'>
<p class="indent">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match="note">
<span class="note">[<xsl:apply-templates/>]</span>
</xsl:template>

<xsl:template match='hi[@rend="bold"]'>
<span class="bld"><xsl:apply-templates/></span>
</xsl:template>

<xsl:template match='hi[@rend="hit"]'>
<span class="hit"><xsl:attribute name="id"><xsl:value-of select="@id"/></xsl:attribute><xsl:apply-templates/></span>
</xsl:template>

<xsl:template match='hi[@rend="context"]'>
<span class="context"><xsl:apply-templates/></span>
</xsl:template>

<xsl:template match='hi[@rend="paranum"]'>
<span class="paranum"><xsl:apply-templates/></span>
</xsl:template>

<xsl:template match='p[@rend="centre"]|head[@rend="centre"]|trailer[@rend="centre"]'>
<p class="centered">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="subsubhead"]|head[@rend="subsubhead"]|trailer[@rend="subsubhead"]'>
<p class="subsubhead">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='hi[@rend="dot"]'>
<xsl:apply-templates/>
</xsl:template>

<xsl:template match='p[@rend="book"]|head[@rend="book"]|trailer[@rend="book"]'>
<p class="book">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="chapter"]|head[@rend="chapter"]|trailer[@rend="chapter"]'>
<p class="chapter">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="subhead"]|head[@rend="subhead"]|trailer[@rend="subhead"]'>
<p class="subhead">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="nikaya"]|head[@rend="nikaya"]|trailer[@rend="nikaya"]'>
<p class="nikaya">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="title"]|head[@rend="title"]|trailer[@rend="title"]'>
<p class="title">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="gatha1"]|head[@rend="gatha1"]|trailer[@rend="gatha1"]'>
<p class="gatha1">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="gatha2"]|head[@rend="gatha2"]|trailer[@rend="gatha2"]'>
<p class="gatha2">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="gatha3"]|head[@rend="gatha3"]|trailer[@rend="gatha3"]'>
<p class="gatha3">
<xsl:apply-templates/>
</p>
</xsl:template>

<xsl:template match='p[@rend="gathalast"]|head[@rend="gathalast"]|trailer[@rend="gathalast"]'>
<p class="gathalast">
<xsl:apply-templates/>
</p>
</xsl:template>

<!-- Anchors here too: a one-line verse is this style alone. -->
<xsl:template match='p[@rend="gathacentrelast"]|head[@rend="gathacentrelast"]|trailer[@rend="gathacentrelast"]'>
<p class="gathacentrelast">
  <xsl:call-template name="para-anchors"/>
<xsl:apply-templates/>
</p>
</xsl:template>

<!-- A verse the app numbers, in a book with neither paragraph numbers nor page breaks (#1193). The element is
     never in the corpus: BookDisplayViewModel.AddVerseAnchors adds it to the document before this transform.
     An empty anchor, so the text renders exactly as before; the page script reads the verse on screen from it. -->
<xsl:template match="cstverse">
<a>
<xsl:attribute name="name">
<xsl:value-of select="@name"/>
</xsl:attribute>
</a>
</xsl:template>

<!-- A page marker's anchor. A book that holds several texts may number each from page 1 (abh02t, abh06t, abh09t),
     so the same name occurs more than once; data-div names the text, by the id of the book div that holds the
     marker, so the page readout and View Source can tell them apart (#1205). Such a marker also gets an id that
     names its text, {ed}{n}_{book div id} (M0.0100_abh2a), as a paragraph's anchors do (#447): it is what Go To,
     navigate and the reading position use to reach a page in a text other than the first (#1215). -->
<xsl:template match="pb">
<a>
<xsl:attribute name="name">
<xsl:value-of select="@ed"/><xsl:value-of select="@n"/>
</xsl:attribute>
<xsl:if test="ancestor::div[@type='book'][1]/@id">
<xsl:attribute name="id">
<xsl:value-of select="@ed"/><xsl:value-of select="@n"/><xsl:text>_</xsl:text><xsl:value-of select="ancestor::div[@type='book'][1]/@id"/>
</xsl:attribute>
<xsl:attribute name="data-div">
<xsl:value-of select="ancestor::div[@type='book'][1]/@id"/>
</xsl:attribute>
</xsl:if>
</a>
</xsl:template>

</xsl:stylesheet>