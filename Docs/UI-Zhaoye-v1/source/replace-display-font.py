"""Build the Zhaoye title wordmark with Zhi Mang Xing and audit UI glyph coverage."""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
import json,re,hashlib
ROOT=Path(__file__).resolve().parents[1];A=ROOT/'assets';path=A/'fonts/ZhiMangXing-Regular.ttf'
font=TTFont(path);glyphs=font.getGlyphSet();cmap=font.getBestCmap();upem=font['head'].unitsPerEm
paths=[]
for i,ch in enumerate('照夜'):
    pen=SVGPathPen(glyphs);glyphs[cmap[ord(ch)]].draw(pen)
    paths.append(f'<path d="{pen.getCommands()}" transform="translate({15+i*210},218) scale({210/upem},-{210/upem})"/>')
body=f'<g fill="#EEE6D8">{"".join(paths)}</g><path d="M435 37l22-2-1 50-22 2z" fill="#982F31"/><path d="M440 43l12-1-1 37-12 1z" fill="none" stroke="#EEE6D8" stroke-opacity=".45"/>'
(A/'logo-zhaoye.svg').write_text(f'<svg xmlns="http://www.w3.org/2000/svg" width="460" height="260" viewBox="0 0 460 260">{body}</svg>')
src=Path('Assets/Wuxia/WuxiaGameUi.cs').read_text();chars=set(re.findall(r'[\u4e00-\u9fff]',src));missing=''.join(sorted(c for c in chars if ord(c)not in cmap))
report={'font':'志莽行书 / Zhi Mang Xing','source':'https://github.com/google/fonts/tree/main/ofl/zhimangxing','fontSha256':hashlib.sha256(path.read_bytes()).hexdigest(),'chineseUiCodepointsChecked':len(chars),'missingChineseGlyphs':missing,'displaySymbols':{c:ord(c)in cmap for c in '◇·“”？，、。'},'passed':not missing,'scope':'Title wordmark, screen headings, menu items, victory/defeat titles; key labels and body copy remain Noto Sans SC for readability'}
(ROOT/'source/font-verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n');print(json.dumps(report,ensure_ascii=False))
assert not missing
