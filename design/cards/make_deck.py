import cairocffi as cairo, numpy as np, math, io
from PIL import Image, ImageDraw, ImageFont, ImageFilter
W,H=500,700; R=30
FONT='/home/claude/lriv-blot/unity/LRIV-BLOT/Assets/Resources/Fonts/PlayfairDisplay-Black.ttf'
OUT='/tmp/deck/out/'
RED=((0.90,0.17,0.22),(0.62,0.04,0.11)); BLACK=((0.25,0.25,0.27),(0.02,0.02,0.03))
SUITS={'S':BLACK,'H':RED,'D':RED,'C':BLACK}

def rrect(ctx,x,y,w,h,r):
    ctx.new_sub_path()
    ctx.arc(x+w-r,y+r,r,-math.pi/2,0); ctx.arc(x+w-r,y+h-r,r,0,math.pi/2)
    ctx.arc(x+r,y+h-r,r,math.pi/2,math.pi); ctx.arc(x+r,y+r,r,math.pi,3*math.pi/2); ctx.close_path()

# suit paths in unit box [-1,1]^2, y down
def heart(ctx):
    ctx.move_to(0,0.95)
    ctx.curve_to(-0.35,0.6,-1.0,0.25,-1.0,-0.3)
    ctx.curve_to(-1.0,-0.75,-0.62,-0.98,-0.3,-0.98)
    ctx.curve_to(-0.1,-0.98,0,-0.85,0,-0.62)
    ctx.curve_to(0,-0.85,0.1,-0.98,0.3,-0.98)
    ctx.curve_to(0.62,-0.98,1.0,-0.75,1.0,-0.3)
    ctx.curve_to(1.0,0.25,0.35,0.6,0,0.95); ctx.close_path()
def diamond(ctx):
    ctx.move_to(0,-1); ctx.curve_to(0.25,-0.62,0.48,-0.3,0.78,0)
    ctx.curve_to(0.48,0.3,0.25,0.62,0,1); ctx.curve_to(-0.25,0.62,-0.48,0.3,-0.78,0)
    ctx.curve_to(-0.48,-0.3,-0.25,-0.62,0,-1); ctx.close_path()
def spade(ctx):
    ctx.move_to(0,-1)
    ctx.curve_to(-0.3,-0.55,-1.0,-0.2,-1.0,0.25)
    ctx.curve_to(-1.0,0.62,-0.62,0.78,-0.35,0.78)
    ctx.curve_to(-0.18,0.78,-0.07,0.7,-0.04,0.6)
    ctx.curve_to(-0.08,0.8,-0.2,0.92,-0.38,1.0)
    ctx.line_to(0.38,1.0)
    ctx.curve_to(0.2,0.92,0.08,0.8,0.04,0.6)
    ctx.curve_to(0.07,0.7,0.18,0.78,0.35,0.78)
    ctx.curve_to(0.62,0.78,1.0,0.62,1.0,0.25)
    ctx.curve_to(1.0,-0.2,0.3,-0.55,0,-1); ctx.close_path()
def club(ctx):
    for cx,cy in [(0,-0.5),(-0.52,0.12),(0.52,0.12)]:
        ctx.new_sub_path(); ctx.arc(cx,cy,0.44,0,2*math.pi)
    ctx.new_sub_path(); ctx.arc(0,0.05,0.25,0,2*math.pi)
    ctx.move_to(-0.06,0.3); ctx.curve_to(-0.08,0.7,-0.2,0.9,-0.38,1.0); ctx.line_to(0.38,1.0)
    ctx.curve_to(0.2,0.9,0.08,0.7,0.06,0.3); ctx.close_path()
SHAPE={'H':heart,'D':diamond,'S':spade,'C':club}

def draw_suit(ctx,s,cx,cy,size,flip=False,shadow=True):
    ctx.save(); ctx.translate(cx,cy); ctx.scale(size/2,size/2)
    if flip: ctx.rotate(math.pi)
    c1,c2=SUITS[s]
    SHAPE[s](ctx); ctx.set_fill_rule(cairo.FILL_RULE_WINDING)
    ctx.set_source_rgb(*((0.784,0.078,0.165) if s in "HD" else (0.086,0.086,0.10))); ctx.fill()
    ctx.restore()

def base_card():
    surf=cairo.ImageSurface(cairo.FORMAT_ARGB32,W,H); ctx=cairo.Context(surf)
    rrect(ctx,1,1,W-2,H-2,R)
    g=cairo.RadialGradient(W/2,H*0.45,60,W/2,H/2,H*0.72)
    g.add_color_stop_rgb(0,0.975,0.93,0.82); g.add_color_stop_rgb(0.6,0.94,0.86,0.68); g.add_color_stop_rgb(1,0.84,0.70,0.45)
    ctx.set_source(g); ctx.fill()
    # thin gold edge
    rrect(ctx,3,3,W-6,H-6,R-2)
    gold=cairo.LinearGradient(0,0,W,H)
    gold.add_color_stop_rgb(0,0.86,0.68,0.32); gold.add_color_stop_rgb(0.5,0.66,0.48,0.18); gold.add_color_stop_rgb(1,0.86,0.68,0.32)
    ctx.set_line_width(6); ctx.set_source(gold); ctx.stroke()
    return surf,ctx

def to_pil(surf):
    buf=surf.get_data(); a=np.ndarray((H,W,4),np.uint8,buf).copy()
    # cairo premultiplied BGRA -> RGBA straight
    b,g,r,al=[a[:,:,i].astype(np.float32) for i in range(4)]
    m=np.maximum(al,1)/255
    rgba=np.dstack([np.clip(r/m,0,255),np.clip(g/m,0,255),np.clip(b/m,0,255),al]).astype(np.uint8)
    return Image.fromarray(rgba,'RGBA')

LABEL={'7':'7','8':'8','9':'9','T':'10','J':'J','Q':'Q','K':'K','A':'A'}
def index(img,rank,s,both=True):
    d=ImageDraw.Draw(img)
    col=(200,20,42,255) if s in 'HD' else (22,22,26,255)
    txt=LABEL[rank]; size=96 if txt!='10' else 80
    f=ImageFont.truetype(FONT,size)
    bb=d.textbbox((0,0),txt,font=f)
    cx=62; tw=bb[2]-bb[0]
    corner=Image.new('RGBA',(W,H),(0,0,0,0)); cd=ImageDraw.Draw(corner)
    cd.text((cx-tw/2-bb[0],24-bb[1]),txt,font=f,fill=col)
    img.alpha_composite(corner)
    if both: img.alpha_composite(corner.rotate(180))

PIPS={ # (x,y) in unit [0,1] within pip area
 '7':[(0,0),(1,0),(.5,.25),(0,.5),(1,.5),(0,1),(1,1)],
 '8':[(0,0),(1,0),(.5,.25),(0,.5),(1,.5),(.5,.75),(0,1),(1,1)],
 '9':[(0,0),(1,0),(0,1/3),(1,1/3),(.5,.5),(0,2/3),(1,2/3),(0,1),(1,1)],
 'T':[(0,0),(1,0),(.5,1/6),(0,1/3),(1,1/3),(0,2/3),(1,2/3),(.5,5/6),(0,1),(1,1)],
}
def make(rank,s):
    surf,ctx=base_card()
    if rank in PIPS:
        x0,x1,y0,y1=172,328,135,565
        for px,py in PIPS[rank]:
            draw_suit(ctx,s,x0+px*(x1-x0),y0+py*(y1-y0),98,flip=py>0.5)
        img=to_pil(surf)
    elif rank=='A':
        draw_suit(ctx,s,W/2+12,H/2+20,250)
        img=to_pil(surf)
    else:
        img=to_pil(surf)
        por=Image.open(f'/tmp/deck/raw/{rank}{s}.png').convert('RGB')
        th=H-8; sc=th/por.height
        por=por.resize((int(por.width*sc+.5),th),Image.LANCZOS)
        pw,ph=por.size
        ox=W-pw+18; oy=4
        # match the portrait's ivory background to the card's cream
        arr=np.asarray(por).astype(np.float32)
        bgc=np.median(np.concatenate([arr[:40,:40].reshape(-1,3),arr[:40,-40:].reshape(-1,3)]),0)
        yy,xx=np.mgrid[0:ph,0:pw].astype(np.float32)
        # soft mask: fade left edge (index column), top and bottom edges, keep the figure
        diff=np.abs(arr-bgc).sum(2)
        fig=np.clip((diff-18)/40,0,1)
        fig=np.asarray(Image.fromarray((fig*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))).astype(np.float32)/255
        fig=np.maximum(fig,0.0)
        edge=np.clip((xx-10)/90,0,1)*np.clip((pw-xx-4)/40,0,1)*np.clip((yy-4)/40,0,1)*np.clip((ph-yy-4)/40,0,1)
        m=np.clip(fig*1.15,0,1)*edge
        lay=np.dstack([arr,m*255]).astype(np.uint8)
        layer=Image.new('RGBA',(W,H),(0,0,0,0)); layer.alpha_composite(Image.fromarray(lay,'RGBA'),(ox,oy))
        # keep inside rounded card
        cm=Image.new('L',(W,H),0); ImageDraw.Draw(cm).rounded_rectangle((3,3,W-4,H-4),radius=R-2,fill=255)
        layer.putalpha(Image.fromarray(np.minimum(np.asarray(layer.split()[3]),np.asarray(cm))))
        img.alpha_composite(layer)
    # corner suit under index (both corners)
    cs=cairo.ImageSurface(cairo.FORMAT_ARGB32,W,H); cc=cairo.Context(cs)
    court = rank in 'JQK'
    draw_suit(cc,s,62,158,54,shadow=False)
    if not court: draw_suit(cc,s,W-62,H-158,54,flip=True,shadow=False)
    img.alpha_composite(to_pil(cs))
    index(img,rank,s,both=not court)
    img.save(OUT+f'{rank}{s}.png')
    return img

def back():
    surf=cairo.ImageSurface(cairo.FORMAT_ARGB32,W,H); ctx=cairo.Context(surf)
    rrect(ctx,1,1,W-2,H-2,R)
    g=cairo.RadialGradient(W/2,H/2,40,W/2,H/2,H*0.7); g.add_color_stop_rgb(0,0.72,0.08,0.12); g.add_color_stop_rgb(1,0.36,0.02,0.05)
    ctx.set_source(g); ctx.fill()
    gold=cairo.LinearGradient(0,0,W,H); gold.add_color_stop_rgb(0,0.99,0.88,0.52); gold.add_color_stop_rgb(0.5,0.75,0.55,0.2); gold.add_color_stop_rgb(1,0.98,0.84,0.46)
    # frames
    rrect(ctx,6,6,W-12,H-12,R-4); ctx.set_source(gold); ctx.set_line_width(7); ctx.stroke()
    rrect(ctx,24,24,W-48,H-48,R-14); ctx.set_line_width(2); ctx.stroke()
    # quilted lattice with gold rivets
    ctx.save(); rrect(ctx,28,28,W-56,H-56,R-16); ctx.clip()
    step=56
    ctx.set_source_rgba(0.95,0.75,0.35,0.55); ctx.set_line_width(1.6)
    for k in range(-20,30):
        ctx.move_to(k*step,0); ctx.line_to(k*step+H,H); ctx.move_to(k*step,0); ctx.line_to(k*step-H,H)
    ctx.stroke()
    for i in range(-2,12):
        for j in range(-2,16):
            x=i*step+(step/2 if j%2 else 0); y=j*step/2
            ctx.new_sub_path(); ctx.arc(x,y,3.2,0,2*math.pi)
    ctx.set_source(gold); ctx.fill()
    # soft quilt shading
    for i in range(-2,12):
        for j in range(-2,16):
            x=i*step+(step/2 if j%2 else 0)+step/2; y=j*step/2
            rg=cairo.RadialGradient(x-6,y-6,2,x,y,step*0.5); rg.add_color_stop_rgba(0,1,0.6,0.5,0.10); rg.add_color_stop_rgba(1,0,0,0,0.10)
            ctx.set_source(rg); ctx.arc(x,y,step*0.5,0,2*math.pi); ctx.fill()
    ctx.restore()
    # central medallion
    ctx.save(); ctx.translate(W/2,H/2)
    ctx.scale(1,1.25); ctx.new_sub_path(); ctx.arc(0,0,92,0,2*math.pi); ctx.restore()
    ctx.set_source_rgb(0.32,0.02,0.05); ctx.fill_preserve(); ctx.set_source(gold); ctx.set_line_width(5); ctx.stroke()
    ctx.save(); ctx.translate(W/2,H/2); ctx.scale(1,1.25); ctx.new_sub_path(); ctx.arc(0,0,80,0,2*math.pi); ctx.restore()
    ctx.set_line_width(1.5); ctx.stroke()
    img=to_pil(surf)
    d=ImageDraw.Draw(img); f=ImageFont.truetype(FONT,92)
    t='LB'; bb=d.textbbox((0,0),t,font=f)
    txt=Image.new('RGBA',(W,H),(0,0,0,0)); td=ImageDraw.Draw(txt)
    td.text((W/2-(bb[2]-bb[0])/2-bb[0],H/2-(bb[3]-bb[1])/2-bb[1]+4),t,font=f,fill=(240,200,110,255))
    sh=txt.filter(ImageFilter.GaussianBlur(3)); sha=Image.new('RGBA',(W,H),(0,0,0,0)); sha.putalpha(sh.split()[3].point(lambda v:v*0.6))
    img.alpha_composite(sha,(2,4)); img.alpha_composite(txt)
    # small crown dots
    img.save(OUT+'back.png'); return img

cards=[]
for s in 'SHDC':
    for r in ['7','8','9','T','J','Q','K','A']:
        cards.append(make(r,s))
b=back()
# contact sheet
sheet=Image.new('RGBA',(8*260+20,5*362+20),(28,6,10,255))
for i,c in enumerate(cards+[b]):
    t=c.resize((250,350),Image.LANCZOS); sheet.alpha_composite(t,(10+(i%8)*260,10+(i//8)*362))
sheet.convert('RGB').save('/tmp/deck/sheet.jpg',quality=88)
print('ok')
