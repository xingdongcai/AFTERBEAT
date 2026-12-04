"""V1.3 production UI assets: ink wash, dry brush, paper and cinnabar. No glow."""
from pathlib import Path
import random, math, json
ROOT=Path(__file__).resolve().parents[1]
A=ROOT/'assets'
INK,PAPER,RED='#141618','#D9D5CB','#982F31'
rng=random.Random(139)
changed=[]
def save(name,w,h,body,purpose):
    (A/(name+'.svg')).write_text(f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" preserveAspectRatio="none">{body}</svg>')
    changed.append({'id':name,'size':[w,h],'purpose':purpose})
def brush(x,y,w,h,color,alpha=1):
    top=[];bottom=[]
    for i in range(61):
        u=i/60;taper=math.sin(math.pi*u)**.3
        top.append((x+u*w,y+(1-taper)*h*.42+rng.uniform(-1.5,1.5)))
        bottom.append((x+u*w,y+h-(1-taper)*h*.43+rng.uniform(-1.9,1.9)))
    points=' '.join(f'{px:.1f},{py:.1f}'for px,py in top+bottom[::-1])
    body=f'<polygon points="{points}" fill="{color}" opacity="{alpha}"/>'
    for i in range(19):
        yy=y+rng.uniform(.05,.96)*h;xx=x+rng.uniform(0,.3)*w;length=rng.uniform(.2,.7)*w
        body+=f'<path d="M{xx:.1f} {yy:.1f}q{length/2:.1f} {rng.uniform(-2,2):.2f} {length:.1f} {rng.uniform(-2,2):.2f}" stroke="{INK}" stroke-width="{rng.uniform(.2,.8):.2f}" opacity=".38" fill="none"/>'
    return body
for state in ['default','focus','pressed','disabled']:
    body=brush(1,8,472,58,'#080A0B',.12 if state=='disabled' else .18)
    if state in ['focus','pressed']:
        body+='<path d="M6 15L50 10 92 12 171 8 239 13 304 9 396 14 449 17 473 24 452 28 479 32 461 38 472 42 439 45 477 50 447 57 469 59 404 68 337 65 243 69 148 64 91 68 23 62 8 55 30 49 0 43 21 36 5 29 24 25Z" fill="#080A0B" opacity=".97"/>'
        body+=brush(32,12,395,45,PAPER,.025 if state=='focus' else .04)
        body+=f'<path d="M14 29l14-2 2 27-15 3-2-16z" fill="{RED}"/><path d="M18 31l7-1-1 20-7 1" fill="none" stroke="{PAPER}" stroke-width=".65" opacity=".65"/>'
    save('menu-'+state,480,78,body,'暗墨菜单 '+state+'；浓墨干笔与朱印焦点')
body=brush(2,6,76,45,INK,.8)
body+=f'<g fill="none" stroke="{PAPER}" stroke-opacity=".48" stroke-width="1.1"><path d="M2 19l1-14 24-1M40 4l34-1 3 14M77 30l-2 20-25 2M30 52L3 51 2 35"/><path d="M6 8l14-1M61 48l10-1" stroke-opacity=".16"/></g>'
save('keycap',80,56,body,'残墨断边键位签；独立功能字体')
save('divider',720,20,brush(0,9,327,2,PAPER,.35)+brush(392,8,328,2,PAPER,.35)+f'<path d="M355 5l9-1 2 11-10 1z" fill="{RED}"/>','纸白飞白分隔线与朱点')
body='<defs><radialGradient id="wash"><stop stop-color="white" offset="0"/><stop stop-color="white" offset=".55"/><stop stop-color="black" offset="1"/></radialGradient><mask id="fade"><rect width="1024" height="640" fill="url(#wash)"/></mask><filter id="edge"><feTurbulence type="fractalNoise" baseFrequency=".018 .07" numOctaves="3" seed="8"/><feDisplacementMap in="SourceGraphic" scale="20" xChannelSelector="R" yChannelSelector="G"/></filter></defs>'
body+=f'<path filter="url(#edge)" mask="url(#fade)" d="M25 31Q206 9 505 22T996 29L1005 606Q801 628 514 614T24 610Q10 304 25 31Z" fill="{INK}" opacity=".96"/>'
for _ in range(420):
    x=rng.uniform(37,985);y=rng.uniform(38,600);length=rng.uniform(2,21)
    body+=f'<path d="M{x:.1f} {y:.1f}l{length:.1f} {rng.uniform(-1,1):.2f}" stroke="{PAPER}" stroke-width=".3" opacity="{rng.uniform(.015,.05):.3f}"/>'
save('panel-dark',1024,640,body,'墨晕面板；不规则墨缘与淡纸纤维')
save('sword-seal',96,96,brush(9,5,80,84,INK,.9)+f'<path d="M13 21l-2 49 12 11M77 13l9 15-1 49" stroke="{PAPER}" stroke-width="1" stroke-opacity=".38" fill="none"/><g transform="translate(16 16)"><path d="M43 8L40 28L24 45L19 40L35 23Z" fill="{PAPER}"/><path d="M14 35L29 50M13 49L20 42M10 53L15 48" fill="none" stroke="{PAPER}" stroke-width="3"/></g>','墨底剑印；撤掉金色菱形边框')
for name,w in [('health-frame',480),('boss-frame',720)]:
    save(name,w,28,brush(0,3,w,22,INK,.9)+brush(4,2,w-10,1.4,PAPER,.5),'墨缘生命框')
save('gold-fill',8,8,f'<path d="M0 0H8V8H0Z" fill="{PAPER}"/>','兼容旧资源ID；内容已替换为纸白，非金色')
p=ROOT/'asset-manifest.json';manifest=json.loads(p.read_text());manifest['version']='1.3'
for item in changed:
    target=next(a for a in manifest['assets'] if a['id']==item['id']);target.update(item)
manifest['style']={'reference':'影之刃零 / Phantom Blade Zero','ink':INK,'paper':PAPER,'cinnabar':RED,'focus':'浓墨干笔 + 小朱印；禁止金橙、发光、光晕、亮边、硬梯形描边'}
p.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n')
(ROOT/'source/ink-restyle-assets.json').write_text(json.dumps(changed,ensure_ascii=False,indent=2)+'\n')
print('Repainted',len(changed),'SVG assets in monochrome ink style')
