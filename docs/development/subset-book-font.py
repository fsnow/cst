# Makes src/CST.Avalonia/book-fonts/NotoSerifTibetan.woff2 (#1266).
#   pip install fonttools brotli
#   python3 subset-book-font.py NotoSerifTibetan.ttf NotoSerifTibetan.woff2
# The source is the variable font of Noto Serif Tibetan 2.103 from github.com/google/fonts (ofl/notoseriftibetan).
# Subset Noto Serif Tibetan to what a book in Tibetan script can contain, weights 400 to 700, as WOFF2.
import sys, io
from fontTools.ttLib import TTFont
from fontTools import subset
from fontTools.varLib import instancer
src,out=sys.argv[1:3]
f=TTFont(src)
u=[c for c in f.getBestCmap() if 0x0F00<=c<=0x0FFF or 0x20<=c<=0x7E or c in(0xA0,0x200B,0x200C,0x200D,0x2010,0x2011,0x2012,0x2013,0x2014,0x2018,0x2019,0x201C,0x201D,0x2026,0x25CC,0x0964,0x0965,0x0970)]
o=subset.Options(); o.layout_features=['*']; o.name_IDs=['*']; o.notdef_outline=True
s=subset.Subsetter(o); s.populate(unicodes=u); s.subset(f)
b=io.BytesIO(); f.save(b); b.seek(0)
f=instancer.instantiateVariableFont(TTFont(b),{'wght':(400,400,700)}); f.flavor='woff2'; f.save(out)
print(len(u),'chars; ascii',sum(c<0x7f for c in u),[hex(c) for c in u if not 0xf00<=c<=0xfff and c>0x7e])
