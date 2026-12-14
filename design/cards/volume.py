# Запекает объём в готовые карты: скруглённая фаска по краю (свет сверху-слева),
# толщина снизу-справа и лёгкое тиснение масти и индексов. Без глянца.
import cv2, numpy as np, glob, os, sys
src, dst = sys.argv[1], sys.argv[2]
os.makedirs(dst, exist_ok=True)
for p in sorted(glob.glob(src + '/*.png')):
    name = os.path.basename(p)[:-4]
    im = cv2.imread(p, cv2.IMREAD_UNCHANGED).astype(np.float32)
    rgb, a = im[:, :, :3], im[:, :, 3] / 255
    h, w = a.shape
    # --- фаска: нормаль из размытой альфы
    sa = cv2.GaussianBlur(a, (0, 0), 7)
    gx = cv2.Sobel(sa, cv2.CV_32F, 1, 0, ksize=3); gy = cv2.Sobel(sa, cv2.CV_32F, 0, 1, ksize=3)
    mag = np.sqrt(gx * gx + gy * gy) + 1e-6
    light = (gx + gy * 1.25) / mag / 1.6            # >0 на верхнем/левом крае, <0 на нижнем/правом
    dist = cv2.distanceTransform((a > 0.5).astype(np.uint8), cv2.DIST_L2, 5)
    band = np.clip(1 - dist / 16, 0, 1) ** 1.6       # ширина фаски 16 px
    shade = light * band
    up = np.clip(shade, 0, 1)[..., None]; dn = np.clip(-shade, 0, 1)[..., None]
    rgb = rgb + (255 - rgb) * up * 0.38 - rgb * dn * 0.42
    # толщина: тёмная кромка снизу и справа
    thick = np.clip(1 - dist / 4, 0, 1) * np.clip(-light, 0, 1)
    rgb = rgb * (1 - thick[..., None] * 0.35)
    # --- лёгкий изгиб листа: верх чуть светлее, низ чуть темнее
    yy = np.linspace(1.03, 0.95, h, dtype=np.float32)[:, None, None]
    rgb = rgb * yy
    # --- тиснение краски (кроме рубашки и портретной части фигур)
    if name != 'back':
        lum = rgb.mean(2)
        bgl = cv2.GaussianBlur(lum, (0, 0), 25)
        ink = np.clip((bgl - lum - 25) / 40, 0, 1) * (dist > 18)
        if name[0] in 'JQK':                       # у фигур — только индекс в углу
            m = np.zeros_like(ink); m[:200, :120] = 1; ink *= m
        si = cv2.GaussianBlur(ink, (0, 0), 1.6)
        ex = cv2.Sobel(si, cv2.CV_32F, 1, 0, ksize=3); ey = cv2.Sobel(si, cv2.CV_32F, 0, 1, ksize=3)
        e = (ex + ey) * 0.5                          # рельеф: блик снизу-справа от штриха, тень сверху-слева
        hi = np.clip(-e, 0, 1)[..., None]; lo = np.clip(e, 0, 1)[..., None]
        rgb = rgb + (255 - rgb) * hi * 0.55 - rgb * lo * 0.35
    out = np.dstack([np.clip(rgb, 0, 255), im[:, :, 3]]).astype(np.uint8)
    cv2.imwrite(f'{dst}/{name}.png', out)
print('ok')
