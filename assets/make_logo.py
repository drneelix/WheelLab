# Sajat WheelLab logo: kormany + rezgeshullam. Futtatas: python3 assets/make_logo.py
import math, os, struct
from PIL import Image, ImageDraw
here = os.path.dirname(os.path.abspath(__file__))

def draw(size, off=False):
    S = 1024
    top, bot = ((110,116,128),(70,74,84)) if off else ((45,108,246),(20,184,166))
    grad = Image.new('RGB', (S, S))
    g = ImageDraw.Draw(grad)
    for y in range(S):
        t = y/(S-1)
        g.line([(0,y),(S,y)], fill=tuple(int(a+(b-a)*t) for a,b in zip(top,bot)))
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0,0,S-1,S-1], radius=230, fill=255)
    im = Image.new('RGBA', (S, S), (0,0,0,0)); im.paste(grad, (0,0), mask)
    d = ImageDraw.Draw(im)
    small = size <= 24
    w = (255,255,255,255)
    c = S/2; R = 400 if small else 370; rim = 130 if small else 92
    d.ellipse([c-R,c-R,c+R,c+R], outline=w, width=rim)
    inner = R - rim/2
    hub = 120 if small else 165
    for ang in (180, 0, 90):
        a = math.radians(ang)
        d.line([(c,c),(c+inner*math.cos(a), c+inner*math.sin(a))], fill=w, width=rim)
    d.ellipse([c-hub,c-hub,c+hub,c+hub], fill=w)
    if not small:
        ink = tuple(int((a+b)/2) for a,b in zip(top,bot)) + (255,)
        pts = [(c-118,c),(c-62,c),(c-30,c-74),(c+28,c+74),(c+62,c),(c+118,c)]
        d.line(pts, fill=ink, width=34, joint='curve')
        for p in (pts[0], pts[-1]):
            d.ellipse([p[0]-17,p[1]-17,p[0]+17,p[1]+17], fill=ink)
    return im.resize((size, size), Image.LANCZOS)

def write_ico(path, imgs):
    # klasszikus BMP bejegyzesek (32 bit + AND maszk): a .NET Icon osztaly is olvassa
    blobs = []
    for im in imgs:
        n = im.width
        xor = im.transpose(Image.FLIP_TOP_BOTTOM).tobytes('raw', 'BGRA')
        andmask = bytes(((n + 31) // 32) * 4 * n)
        head = struct.pack('<IiiHHIIiiII', 40, n, n * 2, 1, 32, 0, len(xor) + len(andmask), 0, 0, 0, 0)
        blobs.append(head + xor + andmask)
    offset = 6 + 16 * len(imgs)
    out = struct.pack('<HHH', 0, 1, len(imgs))
    for im, b in zip(imgs, blobs):
        out += struct.pack('<BBBBHHII', im.width % 256, im.height % 256, 0, 0, 1, 32, len(b), offset)
        offset += len(b)
    with open(path, 'wb') as f:
        f.write(out + b''.join(blobs))

sizes = [256,128,64,48,40,32,24,20,16]
for name, off in (('wheellab', False), ('wheellab-off', True)):
    write_ico(os.path.join(here, name+'.ico'), [draw(s, off) for s in sizes])
draw(256).save(os.path.join(here, 'logo.png'))
