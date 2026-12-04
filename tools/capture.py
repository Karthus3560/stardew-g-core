"""Captures the Stardew Valley window's own pixels (PrintWindow), so windows on top don't show.
cap2.py shot out.png | cap2.py gif out.gif seconds [fps] [width] [crop x0,y0,x1,y1 as fractions]"""
import ctypes, sys, time
from ctypes import wintypes
from PIL import Image
u = ctypes.windll.user32; g = ctypes.windll.gdi32
u.SetProcessDPIAware()
def hwnd():
    found = []
    def cb(h, _):
        n = u.GetWindowTextLengthW(h)
        if n and u.IsWindowVisible(h):
            b = ctypes.create_unicode_buffer(n + 1); u.GetWindowTextW(h, b, n + 1)
            if b.value.startswith('Stardew Valley'):
                found.append(h)
        return True
    u.EnumWindows(ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)(cb), 0)
    return found[0]
H = hwnd()
def grab():
    r = wintypes.RECT(); u.GetClientRect(H, ctypes.byref(r)); w, h = r.right, r.bottom
    hdc = u.GetDC(H); mdc = g.CreateCompatibleDC(hdc); bmp = g.CreateCompatibleBitmap(hdc, w, h); g.SelectObject(mdc, bmp)
    u.PrintWindow(H, mdc, 3)  # client area + full content
    class BMI(ctypes.Structure):
        _fields_ = [('biSize', ctypes.c_uint32), ('biWidth', ctypes.c_int32), ('biHeight', ctypes.c_int32), ('biPlanes', ctypes.c_uint16), ('biBitCount', ctypes.c_uint16),
                    ('biCompression', ctypes.c_uint32), ('biSizeImage', ctypes.c_uint32), ('a', ctypes.c_int32), ('b', ctypes.c_int32), ('c', ctypes.c_uint32), ('d', ctypes.c_uint32)]
    bmi = BMI(ctypes.sizeof(BMI), w, -h, 1, 32, 0, 0, 0, 0, 0, 0)
    buf = ctypes.create_string_buffer(w * h * 4)
    g.GetDIBits(mdc, bmp, 0, h, buf, ctypes.byref(bmi), 0)
    g.DeleteObject(bmp); g.DeleteDC(mdc); u.ReleaseDC(H, hdc)
    return Image.frombuffer('RGB', (w, h), buf, 'raw', 'BGRX', 0, 1)
if sys.argv[1] == 'shot':
    im = grab(); im.save(sys.argv[2]); print('saved', im.size, 'mean', sum(im.resize((8, 8)).convert('L').getdata()) / 64)
else:
    out, secs = sys.argv[2], float(sys.argv[3]); fps = int(sys.argv[4]) if len(sys.argv) > 4 else 10; width = int(sys.argv[5]) if len(sys.argv) > 5 else 560
    crop = [float(v) for v in sys.argv[6].split(',')] if len(sys.argv) > 6 else [0, 0, 1, 1]
    frames = []; t0 = time.time()
    while time.time() - t0 < secs:
        t = time.time(); im = grab(); W, Hh = im.size
        im = im.crop((int(crop[0] * W), int(crop[1] * Hh), int(crop[2] * W), int(crop[3] * Hh)))
        frames.append(im.resize((width, int(im.height * width / im.width))))
        time.sleep(max(0, 1 / fps - (time.time() - t)))
    pal = [f.convert('P', palette=Image.ADAPTIVE, colors=128) for f in frames]
    pal[0].save(out, save_all=True, append_images=pal[1:], duration=int(1000 / fps), loop=0, optimize=True)
    print('saved', len(frames), 'frames')
