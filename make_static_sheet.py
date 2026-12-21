# -*- coding: utf-8 -*-
"""最终交付：从 idle 图各取一帧 -> 4 张独立静态方向图 + 合并 sheet"""
from PIL import Image

SRC = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites\player_idle_4dir_sheet.png"
OUT_DIR = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites"
PAD = 6

img = Image.open(SRC).convert("RGBA")
w, h = img.size
px = img.load()
bands = [(65, 401), (405, 641), (665, 1003), (1003, h)]  # 1正(镜头) 2背 3侧左 4侧右

def frames_of(band):
    y0, y1 = band
    proj = [sum(1 for y in range(y0, y1) if px[x, y][3] != 0) for x in range(w)]
    segs, in_seg = [], False
    for x, c in enumerate(proj):
        if c > 2 and not in_seg:
            s = x; in_seg = True
        elif c <= 2 and in_seg:
            segs.append((s, x)); in_seg = False
    if in_seg:
        segs.append((s, w))
    return [sg for sg in segs if sg[1] - sg[0] > 40]

def crop(band, seg):
    y0, y1 = band
    x0, x1 = seg
    return img.crop((max(0, x0 - PAD), max(0, y0 - PAD), min(w, x1 + PAD), min(h, y1 + PAD)))

# 挑睁眼、帧完整的帧：正面 index 2，左侧面 index 1，右侧面(镜像行) index 4
front = crop(bands[0], frames_of(bands[0])[2])   # 面向镜头（向下）
left  = crop(bands[2], frames_of(bands[2])[1])   # 朝左（睁眼帧）
right = crop(bands[3], frames_of(bands[3])[4])   # 朝右（镜像行睁眼帧）
# 背面用单独重生成的完整图（idle 图背面行缺脚）
back = Image.open(rf"{OUT_DIR}\player_idle_up.png").convert("RGBA")

# 用户要的顺序：左、右、前(背面向前)、面向镜头
order = [("player_idle_left", left), ("player_idle_right", right),
         ("player_idle_up", back), ("player_idle_down", front)]

for name, im in order:
    im.save(rf"{OUT_DIR}\{name}.png")
    print(name, im.size)

# 合并 sheet（底边对齐，等间距）
cell_w = max(i.width for _, i in order) + PAD * 2
cell_h = max(i.height for _, i in order) + PAD * 2
sheet = Image.new("RGBA", (cell_w * 4, cell_h), (0, 0, 0, 0))
for i, (name, im) in enumerate(order):
    x = i * cell_w + (cell_w - im.width) // 2
    y = cell_h - PAD - im.height   # 底边对齐
    sheet.paste(im, (x, y), im)
sheet_path = rf"{OUT_DIR}\player_idle_4dir_static.png"
sheet.save(sheet_path)
print("sheet:", sheet_path, sheet.size)
