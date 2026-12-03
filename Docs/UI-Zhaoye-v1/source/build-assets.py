from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
import json

ROOT = Path(__file__).resolve().parents[1]
A = ROOT / 'assets'
INK, PAPER, RED, GOLD = '#25282D', '#D9D5CB', '#982F31', '#D99A4B'
assets = []

def svg(name, w, h, body, purpose, border=None):
    (A / (name + '.svg')).write_text(f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{body}</svg>')
    assets.append(dict(id=name, svg='assets/'+name+'.svg', png='assets/'+name+'.png', size=[w,h], alpha=True, purpose=purpose, unityBorder=border or [0,0,0,0]))

icons = {
 'icon-light': '<path d="M14 49L45 15L43 29L26 43Z" fill="currentColor"/><path d="M11 19Q32 9 51 22"/>',
 'icon-heavy': '<path d="M11 50L43 11L45 29L28 43Z" fill="currentColor"/><path d="M25 53L53 23M9 25Q27 10 44 15"/>',
 'icon-guard': '<path d="M16 13L49 48M48 13L15 48M10 39L24 52M40 52L54 39"/><path d="M32 7L55 17L51 38Q44 52 32 58Q20 52 13 38L9 17Z" opacity=".4"/>',
 'icon-dodge': '<path d="M29 12L43 21L35 33L50 43L42 53M34 31L21 39L17 51M12 23L25 23M8 31L21 31"/><circle cx="40" cy="10" r="4" fill="currentColor"/>',
 'icon-sword': '<path d="M43 8L40 28L24 45L19 40L35 23Z" fill="currentColor"/><path d="M14 35L29 50M13 49L20 42M10 53L15 48"/>',
 'icon-warning': '<path d="M32 5L59 32L32 59L5 32Z"/><path d="M32 18V36" stroke-width="4"/><circle cx="32" cy="45" r="2" fill="currentColor"/>',
}
for name, body in icons.items():
    svg(name,64,64,f'<g color="{PAPER}" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="square" stroke-linejoin="miter">{body}</g>',name)
svg('sword-seal',96,96,f'<path d="M48 3L91 48L48 93L5 48Z" fill="{INK}" fill-opacity=".9" stroke="{GOLD}"/><path d="M48 11L83 48L48 85L13 48Z" fill="none" stroke="{PAPER}" stroke-opacity=".3"/><g transform="translate(16 16)"><path d="M43 8L40 28L24 45L19 40L35 23Z" fill="{PAPER}"/><path d="M14 35L29 50M13 49L20 42M10 53L15 48" fill="none" stroke="{PAPER}" stroke-width="3"/></g>','玩家剑印')
for state in ['default','focus','pressed','disabled']:
    opacity={'default':'.03','focus':'.17','pressed':'.28','disabled':'.025'}[state]
    body=f'<path d="M1 6L469 1L478 18L471 64L476 76L0 73Z" fill="{GOLD}" fill-opacity="{opacity}"/>'
    if state in ['focus','pressed']:
        body+=f'<path d="M1 9V67M14 77L374 73L468 74" stroke="{GOLD}" stroke-opacity=".7"/><path d="M20 32L27 39L20 46L13 39Z" fill="{GOLD}"/>'
    svg('menu-'+state,480,78,body,'菜单 '+state,[32,12,24,12])
svg('divider',720,20,f'<path d="M0 10H340M380 10H720" stroke="{GOLD}" stroke-opacity=".42"/><path d="M360 4L366 10L360 16L354 10Z" fill="none" stroke="{GOLD}"/>','细金分隔线',[12,0,12,0])
for name,w in [('health-frame',480),('boss-frame',720)]:
    svg(name,w,28,f'<path d="M1 2H{w-10}L{w-1} 14L{w-10} 26H1Z" fill="{INK}" fill-opacity=".92" stroke="{PAPER}" stroke-opacity=".5"/><path d="M4 5H{w-12}L{w-6} 14L{w-12} 23H4Z" fill="none" stroke="{GOLD}" stroke-opacity=".17"/>','血条外框',[12,8,20,8])
for name,color in [('health-fill',PAPER),('boss-fill',RED),('gold-fill',GOLD)]:
    svg(name,8,8,f'<path d="M0 0H8V8H0Z" fill="{color}"/>','运行时水平裁切的填充')
svg('panel-dark',128,128,f'<path d="M0 0H128V128H0Z" fill="{INK}" fill-opacity=".96"/><path d="M1 17V1H17M111 1H127V17M127 111V127H111M17 127H1V111" fill="none" stroke="{GOLD}" stroke-opacity=".6"/>','通用面板九宫格',[24,24,24,24])
svg('keycap',80,56,f'<path d="M1 1H79V55H1Z" fill="{INK}" fill-opacity=".8" stroke="{PAPER}" stroke-opacity=".4"/><path d="M6 49H74" stroke="{PAPER}" stroke-opacity=".14"/>','按键框；文字由 TMP 绘制',[10,10,10,10])

font=TTFont(A/'fonts/MaShanZheng-Regular.ttf')
glyphs=font.getGlyphSet(); cmap=font.getBestCmap(); upem=font['head'].unitsPerEm
paths=[]
for i,ch in enumerate('照夜'):
    pen=SVGPathPen(glyphs); glyphs[cmap[ord(ch)]].draw(pen)
    paths.append(f'<path d="{pen.getCommands()}" transform="translate({15+i*210},218) scale({210/upem},-{210/upem})"/>')
svg('logo-zhaoye',460,260,f'<g fill="{PAPER}">{"".join(paths)}</g><path d="M435 37H457V87H435Z" fill="{RED}"/><path d="M440 43H452V81H440Z" fill="none" stroke="{PAPER}" stroke-opacity=".45"/>','标题照夜；字形已轮廓化')
(ROOT/'asset-manifest.json').write_text(json.dumps({'version':'1.0','designResolution':[1920,1080],'safeInsets':[96,54,96,54],'spriteImport':{'textureType':'Sprite (2D and UI)','sRGB':True,'alphaIsTransparency':True,'mipMaps':False,'filter':'Bilinear','compression':'None for text/logo; normal for panels','pixelsPerUnit':100},'assets':assets},ensure_ascii=False,indent=2)+'\n')
print(f'Created {len(assets)} SVG assets and manifest')
