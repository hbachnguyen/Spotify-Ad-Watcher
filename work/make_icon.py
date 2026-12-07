"""Render the watcher's five-bar mark into a multi-resolution Windows icon."""
from __future__ import division
import struct

def rounded(x, y, left, top, right, bottom, radius):
    dx = x - min(max(x, left + radius), right - radius)
    dy = y - min(max(y, top + radius), bottom - radius)
    return dx * dx + dy * dy <= radius * radius

def frame(size):
    pixels = bytearray()
    scale = 16.0 / size
    for row in reversed(range(size)):
        for col in range(size):
            tile = ink = 0
            for sy in range(4):
                for sx in range(4):
                    x = (col + (sx + .5) / 4) * scale
                    y = (row + (sy + .5) / 4) * scale
                    if rounded(x, y, .15, .15, 15.85, 15.85, 3.8):
                        tile += 1
                        idx = int((x - 2) // 2.5)
                        if 0 <= idx < 5:
                            center = 3 + idx * 2.5
                            height = (3, 6.5, 10, 7.5, 4)[idx]
                            if rounded(x, y, center-.8, 8-height/2, center+.8, 8+height/2, .8):
                                ink += 1
            mix = ink / float(tile or 1)
            pixels.extend([int(a + (b-a)*mix + .5) for a,b in ((53,242),(76,249),(155,255))] + [int(tile*255/16+.5)])
    stride = ((size + 31)//32)*4
    mask = bytearray(stride*size)
    for i in range(size*size):
        if pixels[i*4+3] == 0:
            row,col = divmod(i,size)
            mask[row*stride+col//8] |= 128 >> (col%8)
    return struct.pack('<IiiHHIIiiII',40,size,size*2,1,32,0,len(pixels),0,0,0,0) + pixels + mask

sizes = (16,20,24,32,40,48,64,128,256)
parts = [frame(size) for size in sizes]
header = struct.pack('<HHH',0,1,len(parts))
offset = 6 + 16*len(parts)
for size,part in zip(sizes,parts):
    header += struct.pack('<BBBBHHII',size%256,size%256,0,0,1,32,len(part),offset)
    offset += len(part)
with open('Watcher.ico', 'wb') as output:
    output.write(header + b''.join(parts))
