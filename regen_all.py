# -*- coding: utf-8 -*-
"""重生成最终交付：四方向单站 4 张 + 正脸 1 张，统一身高，覆盖旧文件"""
from PIL import Image
from collections import deque

GEN = r"g:\untiy\game\MyCrpgGamePlayer\generated-images"
SPR = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites"
PAD = 6

def flood_clear_checker(img, light_thresh=178, sat=14):
    """从边缘洪水填充清除白底/棋盘格（低饱和浅色）"""
    w, h = img.size
    px = img.load()
    def is_bg(p):
        r, g, b, a = p
        return r > light_thresh and g > light_thresh and b > light_thresh and abs(r - g) < sat and abs(g - b) < sat
    visited = [[False] * w for _ in range(h)]
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg(px[x, y]) and not visited[y][x]:
                visited[y][x] = True; q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if is_bg(px[x, y]) and not visited[y][x]:
                visited[y][x] = True; q.append((x, y))
    while q:
        x, y = q.popleft()
        px[x, y] = (0, 0, 0, 0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx] and is_bg(px[nx, ny]):
                visited[ny][nx] = True; q.append((nx, ny))
    return img

def clear_corner(img, fx=0.78, fy=0.88):
    """清除右下角水印区（角色不在此区域）"""
    w, h = img.size
    px = img.load()
    for y in range(int(h * fy), h):
        for x in range(int(w * fx), w):
            if px[x, y][3] != 0:
                px[x, y] = (0, 0, 0, 0)
    return img

def clear_enclosed_bg(img):
    """清除封闭在角色内部的背景区（如两腿之间的棋盘格）——
    判据：低饱和浅色分量中，灰色格子占比高(棋盘格特征)，避免误伤白衬衫领"""
    w, h = img.size
    px = img.load()
    def is_bg(p):
        r, g, b, a = p
        return a != 0 and r > 178 and g > 178 and b > 178 and abs(r - g) < 14 and abs(g - b) < 14
    def is_gray_cell(p):
        r, g, b, a = p
        return a != 0 and 185 < r < 240 and abs(r - g) < 14 and abs(g - b) < 14
    seen = [[False] * w for _ in range(h)]
    for y0 in range(h):
        for x0 in range(w):
            if is_bg(px[x0, y0]) and not seen[y0][x0]:
                q = deque([(x0, y0)]); seen[y0][x0] = True; pts = []
                gray = 0
                while q:
                    x, y = q.popleft(); pts.append((x, y))
                    if is_gray_cell(px[x, y]): gray += 1
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        nx, ny = x + dx, y + dy
                        if 0 <= nx < w and 0 <= ny < h and not seen[ny][nx] and is_bg(px[nx, ny]):
                            seen[ny][nx] = True; q.append((nx, ny))
                if len(pts) > 250 and gray > len(pts) * 0.2:
                    for (x, y) in pts:
                        px[x, y] = (0, 0, 0, 0)
                else:
                    # 几何判据（相对自身）：竖条 = 高>150px 且 宽<高的一半（两腿间残留的形状）
                    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
                    cw, ch = max(xs) - min(xs) + 1, max(ys) - min(ys) + 1
                    if len(pts) > 300 and ch > 150 and cw < ch * 0.5:
                        for (x, y) in pts:
                            px[x, y] = (0, 0, 0, 0)
    return img

def crop_content(img, pad=PAD):
    w, h = img.size
    px = img.load()
    xs = [x for y in range(h) for x in range(w) if px[x, y][3] != 0]
    ys = [y for y in range(h) for x in range(w) if px[x, y][3] != 0]
    return img.crop((max(0, min(xs) - pad), max(0, min(ys) - pad),
                     min(w, max(xs) + pad + 1), min(h, max(ys) + pad + 1)))

def segments_x(img, band, min_w=40):
    """给定 y 范围，按 x 投影切出内容段"""
    w = img.width
    px = img.load()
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
    return [sg for sg in segs if sg[1] - sg[0] > min_w]

# ============ 1. 四方向 sheet ============
sheet_src = Image.open(rf"{GEN}\Using_the_input_image_as_the_A_2026-09-15T10-13-48.png").convert("RGBA")
sheet_src = flood_clear_checker(sheet_src)
sheet_src = clear_enclosed_bg(sheet_src)
sheet_src = clear_corner(sheet_src, 0.9, 0.94)
w, h = sheet_src.size
px = sheet_src.load()
ys = [y for y in range(h) for x in range(w) if px[x, y][3] != 0]
band = (min(ys), max(ys))
segs = segments_x(sheet_src, band)
print("四方向 sheet 检测到", len(segs), "个精灵, y范围", band)

names = ["player_idle_left", "player_idle_right", "player_idle_up", "player_idle_down"]
sprites = []
for i, (x0, x1) in enumerate(segs[:4]):
    sp = crop_content(sheet_src.crop((x0 - PAD, band[0] - PAD, x1 + PAD, band[1] + PAD)))
    sprites.append(sp)
    print(names[i], sp.size)

# ============ 2. 正脸单图 ============
front_src = Image.open(rf"{GEN}\Using_the_input_image_as_the_A_2026-09-15T10-15-27.png").convert("RGBA")
front_src = flood_clear_checker(front_src)
front_src = clear_enclosed_bg(front_src)
front_src = clear_corner(front_src)
front = crop_content(front_src)
print("正脸原始尺寸:", front.size)

# ============ 3. 统一身高（以四方向中最高的为基准）============
target_h = max(sp.height for sp in sprites)
def scale_to(im, th):
    sc = th / im.height
    return im.resize((max(1, round(im.width * sc)), th), Image.LANCZOS)

finals = [scale_to(sp, target_h) for sp in sprites]
front_final = scale_to(front, target_h)

for name, im in zip(names, finals):
    im.save(rf"{SPR}\{name}.png")
    print("保存", name, im.size)
front_final.save(rf"{SPR}\player_idle_front.png")
print("保存 player_idle_front", front_final.size)

# ============ 4. 合并 sheet（左/右/上/下，底边对齐）============
order = list(zip(names, finals))
cell_w = max(i.width for _, i in order) + PAD * 2
cell_h = target_h + PAD * 2
out = Image.new("RGBA", (cell_w * 4, cell_h), (0, 0, 0, 0))
for i, (name, im) in enumerate(order):
    out.paste(im, (i * cell_w + (cell_w - im.width) // 2, cell_h - PAD - im.height), im)
out.save(rf"{SPR}\player_idle_4dir_static.png")
print("合并 sheet:", out.size)
