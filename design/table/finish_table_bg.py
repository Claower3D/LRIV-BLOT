import cv2, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
im=cv2.imread('/tmp/tbl/up.png')
H,W=im.shape[:2]
# --- бархат: убрать «хрустящий» шум, сохранить складки
inset=int(W*0.026)
smooth=cv2.edgePreservingFilter(im,flags=1,sigma_s=40,sigma_r=0.25)
smooth=cv2.addWeighted(smooth,0.8,cv2.GaussianBlur(im,(0,0),1.2),0.2,0)
m=np.zeros((H,W),np.float32); m[inset:H-inset,inset:W-inset]=1
m=cv2.GaussianBlur(m,(0,0),8)[...,None]
f=im.astype(np.float32)*(1-m)+smooth.astype(np.float32)*m
# --- цвет: глубже тени, чуть теплее свет
b,g,r=f[...,0],f[...,1],f[...,2]
lum=(0.3*r+0.59*g+0.11*b)/255
curve=np.clip(lum,0,1)**1.12
k=(curve/np.maximum(lum,1e-3))[...,None]
f=f*k
f[...,2]*=1.04; f[...,1]*=0.97
# --- свет над центром стола и виньетка к рамке
yy,xx=np.mgrid[0:H,0:W].astype(np.float32)
cx,cy=W/2,H*0.5
d=np.sqrt(((xx-cx)/(W*0.36))**2+((yy-cy)/(H*0.36))**2)
spot=np.clip(1-d,0,1)**1.6
f=f*(1+0.55*spot[...,None])+np.array([10,14,40],np.float32)*spot[...,None]*0.6
dv=np.sqrt(((xx-cx)/(W*0.62))**2+((yy-cy)/(H*0.62))**2)
vig=np.clip((dv-0.55)/0.6,0,1)
f=f*(1-0.45*vig[...,None]*m)
out=np.clip(f,0,255).astype(np.uint8)
img=Image.fromarray(out[...,::-1]).convert('RGBA')
# --- тиснёная золотая надпись
font=ImageFont.truetype('/home/claude/lriv-blot/unity/LRIV-BLOT/Assets/Resources/Fonts/PlayfairDisplay-Black.ttf',int(H*0.115))
txt='LRIV BLOT'
tmp=ImageDraw.Draw(img); bb=tmp.textbbox((0,0),txt,font=font)
tw,th=bb[2]-bb[0],bb[3]-bb[1]
x=(W-tw)//2-bb[0]; y=int(H*0.445)-th//2-bb[1]
def layer(dx,dy):
    L=Image.new('L',(W,H),0); ImageDraw.Draw(L).text((x+dx,y+dy),txt,font=font,fill=255); return L
mask=layer(0,0)
# тень (вдавленность) и блик снизу
sh=Image.new('RGBA',(W,H),(10,0,2,0)); sh.putalpha(layer(-3,-4).filter(ImageFilter.GaussianBlur(3)).point(lambda v:v*0.75))
hl=Image.new('RGBA',(W,H),(255,200,120,0)); hl.putalpha(layer(2,3).filter(ImageFilter.GaussianBlur(1.5)).point(lambda v:v*0.35))
glow=Image.new('RGBA',(W,H),(255,170,60,0)); glow.putalpha(layer(0,0).filter(ImageFilter.GaussianBlur(28)).point(lambda v:v*0.22))
img.alpha_composite(glow); img.alpha_composite(sh); img.alpha_composite(hl)
# золото: вертикальный градиент
gy=np.linspace(0,1,H,dtype=np.float32)[:,None]
t=np.clip((gy*H-y-bb[1])/th,0,1)
stops=[(0,(255,241,189)),(.45,(233,185,73)),(.55,(170,115,25)),(1,(240,200,100))]
gold=np.zeros((H,1,3),np.float32)
for i in range(len(stops)-1):
    a,ca=stops[i]; b2,cb=stops[i+1]
    sel=(t>=a)&(t<=b2); u=(t-a)/(b2-a)
    for c in range(3): gold[...,c]=np.where(sel,ca[c]+(cb[c]-ca[c])*u,gold[...,c])
gold=np.repeat(gold,W,1)
G=Image.fromarray(gold.astype(np.uint8)).convert('RGBA'); G.putalpha(mask.point(lambda v:v*0.62))
img.alpha_composite(G)
img.convert('RGB').save('/tmp/tbl/table-bg.jpg',quality=92)
img.convert('RGB').resize((W//2,H//2)).save('/tmp/tbl/preview.jpg',quality=85)
print('ok',W,H)
