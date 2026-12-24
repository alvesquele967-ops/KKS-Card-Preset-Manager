"""Read KKReshade's published frame. Does not capture the desktop or switch focus."""
import argparse
import ctypes as ct
from ctypes import wintypes as wt
from contextlib import contextmanager
from pathlib import Path
import struct
import time
import sys
from PIL import Image

kernel = ct.WinDLL("kernel32", use_last_error=True)
kernel.OpenFileMappingW.argtypes = (wt.DWORD, wt.BOOL, wt.LPCWSTR)
kernel.OpenFileMappingW.restype = wt.HANDLE
kernel.MapViewOfFile.argtypes = (wt.HANDLE, wt.DWORD, wt.DWORD, wt.DWORD, ct.c_size_t)
kernel.MapViewOfFile.restype = ct.c_void_p
kernel.CloseHandle.argtypes = (wt.HANDLE,)
kernel.UnmapViewOfFile.argtypes = (ct.c_void_p,)
READ, HEADER, MAX = 4, 12, 7680*4320*4


@contextmanager
def shared():
    h = kernel.OpenFileMappingW(READ, False, "KKReshade_Screenshot_SHM")
    if not h:
        raise RuntimeError("未找到 KKReshade 的输出，请确认游戏已加载 KKReshade.addon。")
    try:
        ptr = kernel.MapViewOfFile(h, READ, 0, 0, HEADER+MAX)
        if not ptr:
            raise ct.WinError(ct.get_last_error())
        try:
            yield ptr
        finally:
            kernel.UnmapViewOfFile(ptr)
    finally:
        kernel.CloseHandle(h)


def frame(region=None):
    with shared() as base:
        raw = ct.string_at(base, HEADER)
        w, h, c = struct.unpack("<III",raw)
        if not (w and h and c in (3,4) and w*h*c <= MAX):
            raise ValueError(f"无有效 ReShade 帧 {w}×{h}×{c}")
        x, y, rw, rh = region if region else (0,0,w,h)
        if x < 0 or y < 0 or rw <= 0 or rh <= 0 or x+rw > w or y+rh > h:
            raise ValueError(f"请求的范围超过当前帧 {w}×{h}")
        ptr = base + HEADER + (y*w+x)*c
        def read():
            if rw == w:
                return ct.string_at(ptr, rw*rh*c)
            return b"".join(ct.string_at(ptr+i*w*c,rw*c) for i in range(rh))
        for _ in range(5):
            pixels = read()
            if ct.string_at(base,HEADER) != raw:
                raise RuntimeError("Studio 正在切换分辨率，请稍后再试。")
            if read() == pixels:
                return Image.frombytes("RGB",(rw,rh),pixels,"raw","RGBX" if c==4 else "RGB"),(w,h)
        raise RuntimeError("读取期间帧发生变化，请重试。")


def grab(path,region=None):
    im, size = frame(region)
    path = Path(path)
    path.parent.mkdir(exist_ok=True,parents=True)
    with path.open("xb") as png:
        im.save(png,format="PNG",compress_level=3)
    if sys.stdout is not None:
        print(f"KKReshade {size[0]}×{size[1]} / {im.size} -> {path}")
    return im
