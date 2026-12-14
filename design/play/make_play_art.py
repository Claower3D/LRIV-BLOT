import cairocffi as cairo, math, numpy as np
from PIL import Image, ImageFilter
OUT='/tmp/play/out/'; import os; os.makedirs(OUT,exist_ok=True)
CARDS='/tmp/deck/out3d/'

def to_pil(surf):
    w,h=surf.get_width(),surf.get_height()
    a=np.ndarray((h,w,4),np.uint8,surf.get_data()).copy()
    b,g,r,al=[a[:,:,i].astype(np.float32) for i in range(4)]
    m=np.maximum(al,1)/255
    return Image.fromarray(np.dstack([np.clip(r/m,0,255),np.clip(g/m,0,255),np.clip(b/m,0,255),al]).astype(np.uint8),'RGBA')

def rr(ctx,x,y,w,h,r):
    ctx.new_sub_path()
    ctx.arc(x+w-r,y+r,r,-math.pi/2,0); ctx.arc(x+w-r,y+h-r,r,0,math.pi/2)
    ctx.arc(x+r,y+h-r,r,math.pi/2,math.pi); ctx.arc(x+r,y+r,r,math.pi,1.5*math.pi); ctx.close_path()

def gold(ctx,x0,y0,x1,y1):
    g=cairo.LinearGradient(x0,y0,x1,y1)
    for t,c in [(0,(1,.93,.62)),(.25,(.93,.68,.2)),(.5,(.62,.38,.07)),(.72,(.98,.8,.36)),(1,(.7,.45,.1))]: g.add_color_stop_rgb(t,*c)
    return g

# ---------- плитка: чёрный лак + золотая рамка (9-slice, рамка 70 px)
def tile(name,glow=False):
    W,H=600,800
    s=cairo.ImageSurface(cairo.FORMAT_ARGB32,W,H); c=cairo.Context(s)
    if glow:
        for i in range(14,0,-1):
            rr(c,14-i,14-i,W-28+2*i,H-28+2*i,48+i); c.set_source_rgba(1,.8,.3,.035); c.fill()
    # внешняя рамка
    rr(c,14,14,W-28,H-28,48); c.set_source(gold(c,0,0,W,H)); c.fill()
    rr(c,22,22,W-44,H-44,42); c.set_source(gold(c,W,0,0,H)); c.fill()
    rr(c,28,28,W-56,H-56,38); c.set_source_rgb(.35,.2,.04); c.fill()
    # лак
    rr(c,32,32,W-64,H-64,35)
    g=cairo.LinearGradient(0,32,0,H-32); g.add_color_stop_rgb(0,.10,.06,.06); g.add_color_stop_rgb(.5,.03,.015,.02); g.add_color_stop_rgb(1,.06,.02,.025)
    c.set_source(g); c.fill_preserve()
    rg=cairo.RadialGradient(W/2,H*.38,10,W/2,H*.38,W*.75); rg.add_color_stop_rgba(0,.45,.05,.09,.55); rg.add_color_stop_rgba(1,.2,0,.02,0)
    c.set_source(rg); c.fill()
    # тонкая внутренняя нить
    rr(c,46,46,W-92,H-92,26); c.set_line_width(2); c.set_source_rgba(.91,.72,.29,.55); c.stroke()
    # уголки-завитки
    for (x,y,sx,sy) in [(46,46,1,1),(W-46,46,-1,1),(46,H-46,1,-1),(W-46,H-46,-1,-1)]:
        c.save(); c.translate(x,y); c.scale(sx,sy)
        c.move_to(0,40); c.curve_to(0,14,14,0,40,0); c.set_line_width(5); c.set_source(gold(c,0,0,40,40)); c.stroke()
        c.arc(14,14,6,0,2*math.pi); c.fill()
        c.restore()
    # верхний блик лака (матовый, мягкий)
    rr(c,40,40,W-80,140,30); lg=cairo.LinearGradient(0,40,0,180); lg.add_color_stop_rgba(0,1,1,1,.07); lg.add_color_stop_rgba(1,1,1,1,0); c.set_source(lg); c.fill()
    to_pil(s).save(OUT+name)

tile('play-tile.png'); tile('play-tile-on.png',glow=True)

# ---------- иллюстрации режимов из колоды (520x380)
def card(code,w):
    im=Image.open(CARDS+code+'.png'); return im.resize((w,int(w*1.4)),Image.LANCZOS)

def shadowed(base,im,x,y,ang):
    r=im.rotate(ang,resample=Image.BICUBIC,expand=True)
    a=r.split()[3]; sh=Image.new('RGBA',r.size,(0,0,0,0)); sh.putalpha(a.point(lambda v:v*0.55))
    sh=sh.filter(ImageFilter.GaussianBlur(8))
    base.alpha_composite(sh,(int(x-r.width/2+6),int(y-r.height/2+10)))
    base.alpha_composite(r,(int(x-r.width/2),int(y-r.height/2)))

def fan(name,codes,w=170,spread=16,dy=6,cx=260,cy=215):
    base=Image.new('RGBA',(520,380),(0,0,0,0))
    n=len(codes)
    for i,cd in enumerate(codes):
        o=i-(n-1)/2
        shadowed(base,card(cd,w),cx+o*w*0.42,cy+abs(o)*dy*3,-o*spread)
    base.save(OUT+name)

fan('mode-bots.png',['JH','QH','KH'])
fan('mode-online.png',['AS','AH','AD','AC'],w=150,spread=14)
fan('mode-friend.png',['JC','JD'],w=180,spread=12)
fan('mode-tour.png',['KS','KH','KD','KC'],w=150,spread=14)

# ---------- стопки фишек (360x300)
COL={'red':((.70,.07,.16),(1,1,1)),'green':((.06,.42,.29),(1,1,1)),'black':((.12,.09,.07),(.96,.94,.9)),'yellow':((.95,.72,.12),(1,.97,.88)),'blue':((.10,.22,.6),(1,1,1))}
def chip(c,cx,cy,rx,ry,th,col):
    body,stripe=COL[col]
    # бортик
    c.save()
    c.move_to(cx-rx,cy); c.line_to(cx-rx,cy+th)
    c.save(); c.translate(cx,cy+th); c.scale(rx,ry); c.arc_negative(-1+1,0,1,math.pi,0) if False else c.arc_negative(0,0,1,math.pi,0); c.restore()
    c.line_to(cx+rx,cy); c.close_path()
    c.set_source_rgb(*[v*.62 for v in body]); c.fill_preserve(); c.clip()
    for k in (-3,-1,1,3):
        x=cx+rx*math.sin(k*0.36)
        wdt=rx*0.11*math.cos(k*0.36)
        c.rectangle(x-wdt/2,cy,wdt,th+ry+2); c.set_source_rgb(*[v*.8 for v in stripe]); c.fill()
    # объём бортика: темнее к краям
    lg=cairo.LinearGradient(cx-rx,0,cx+rx,0); lg.add_color_stop_rgba(0,0,0,0,.45); lg.add_color_stop_rgba(.35,0,0,0,0); lg.add_color_stop_rgba(.7,0,0,0,0); lg.add_color_stop_rgba(1,0,0,0,.5)
    c.rectangle(cx-rx,cy,2*rx,th+ry+2); c.set_source(lg); c.fill()
    c.restore()
    # верх
    c.save(); c.translate(cx,cy); c.scale(rx,ry); c.arc(0,0,1,0,2*math.pi); c.restore()
    c.set_source_rgb(*body); c.fill()
    for k in range(8):
        a0=k*math.pi/4+0.15
        c.save(); c.translate(cx,cy); c.scale(rx,ry)
        c.move_to(math.cos(a0)*.72,math.sin(a0)*.72); c.arc(0,0,1,a0,a0+0.32); c.arc_negative(0,0,.72,a0+0.32,a0); c.close_path(); c.restore()
        c.set_source_rgb(*stripe); c.fill()
    c.save(); c.translate(cx,cy); c.scale(rx,ry); c.arc(0,0,.62,0,2*math.pi); c.restore()
    c.set_source_rgb(*stripe); c.set_line_width(3); c.stroke()
    c.save(); c.translate(cx,cy); c.scale(rx,ry); c.arc(0,0,.56,0,2*math.pi); c.restore()
    c.set_source_rgb(*[min(1,v*1.08+.03) for v in body]); c.fill()
    # мягкий объём сверху
    c.save(); c.translate(cx,cy); c.scale(rx,ry); c.arc(0,0,1,0,2*math.pi); c.restore()
    rg=cairo.RadialGradient(cx-rx*.3,cy-ry*.5,2,cx,cy,rx*1.1); rg.add_color_stop_rgba(0,1,1,1,.18); rg.add_color_stop_rgba(1,0,0,0,.18)
    c.set_source(rg); c.fill()

def stack(name,cols):
    W,H=360,300
    s=cairo.ImageSurface(cairo.FORMAT_ARGB32,W,H); c=cairo.Context(s)
    # тень на столе
    c.save(); c.translate(W/2+8,H-40); c.scale(150,40); c.arc(0,0,1,0,2*math.pi); c.restore()
    rg=cairo.RadialGradient(W/2+8,H-40,10,W/2+8,H-40,150); rg.add_color_stop_rgba(0,0,0,0,.55); rg.add_color_stop_rgba(1,0,0,0,0); c.set_source(rg); c.fill()
    # колонки: cols = [(color,count,dx)]
    for col,n,dx,dyb in cols:
        for i in range(n):
            chip(c,W/2+dx,H-70-dyb-i*15,78,30,15,col)
    to_pil(s).save(OUT+name)

stack('stake-red.png',[('red',3,0,0)])
stack('stake-green.png',[('green',4,-50,0),('green',2,60,-12)])
stack('stake-black.png',[('black',6,-55,0),('black',4,60,-12)])
stack('stake-yellow.png',[('yellow',8,-90,0),('yellow',6,10,-14),('yellow',4,100,0)])
# тренировка — колода рубашкой вверх
base=Image.new('RGBA',(360,300),(0,0,0,0))
for i in range(6): shadowed(base,card('back',150).rotate(90,expand=True),180-i*1.5,175-i*4,8)
base.save(OUT+'stake-free.png')
print('ok')
