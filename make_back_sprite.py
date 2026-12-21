# -*- coding: utf-8 -*-
"""处理背面单图：抠棋盘格 -> 去水印 -> 裁剪 -> 替换 up 并重建合并 sheet"""
from PIL import Image
from collections import deque

SRC = r"g:\untiy\game\MyCrpgGamePlayer\generated-images\Pixel_art_RPG_character__SINGL_2026-09-15T09-25-14.png"
OUT_UP = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites\player_idle_up.png"
OUT_SHEET = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites\player_idle_4dir_static.png"
SPR = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites"
PAD = 6

img = Image.open(SRC).convert("RGBA")
w, h = img.size
px = img.load()
print("源图:", w, h)

# ---- 1. 从边缘洪水填充：棋盘格是浅灰/白交替（低饱和、高亮度），角色有深色描边挡住 ----
def is_checker(p):
    r, g, b, a = p
    return r > 178 and g > 178 and b > 178 and abs(r - g) < 14 and abs(g - b) < 14

visited = [[False] * w for _ in range(h)]
q = deque()
for x in range(w):
    for y in (0, h - 1):
        if is_checker(px[x, y]) and not visited[y][x]:
            visited[y][x] = True; q.append((x, y))
for y in range(h):
    for x in (0, w - 1):
        if is_checker(px[x, y]) and not visited[y][x]:
            visited[y][x] = True; q.append((x, y))
while q:
    x, y = q.popleft()
    px[x, y] = (0, 0, 0, 0)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        nx, ny = x + dx, y + dy
        if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx] and is_checker(px[nx, ny]):
            visited[ny][nx] = True; q.append((nx, ny))

# ---- 2. 清角落水印（角色居中，右下角水印区无角色）----
for y in range(int(h * 0.88), h):
    for x in range(int(w * 0.78), w):
        if px[x, y][3] != 0:
            px[x, y] = (0, 0, 0, 0)

# ---- 3. 裁剪到内容 ----
xs = [x for y in range(h) for x in range(w) if px[x, y][3] != 0]
ys = [y for y in range(h) for x in range(w) if px[x, y][3] != 0]
x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
up = img.crop((x0 - PAD, y0 - PAD, x1 + PAD + 1, y1 + PAD + 1))

# ---- 3.5 缩放到与其他三张一致的身高（约 350px）----
target_h = 350
scale = target_h / up.height
new_size = (max(1, round(up.width * scale)), target_h)
up = up.resize(new_size, Image.LANCZOS)
up.save(OUT_UP)
print("player_idle_up.png:", up.size, "(缩放", round(scale, 3), ")")

# ---- 4. 重建合并 sheet（底边对齐）----
order = []
for name in ("player_idle_left", "player_idle_right", "player_idle_up", "player_idle_down"):
    order.append((name, Image.open(rf"{SPR}\{name}.png").convert("RGBA")))
cell_w = max(i.width for _, i in order) + PAD * 2
cell_h = max(i.height for _, i in order) + PAD * 2
sheet = Image.new("RGBA", (cell_w * 4, cell_h), (0, 0, 0, 0))
for i, (name, im) in enumerate(order):
    sheet.paste(im, (i * cell_w + (cell_w - im.width) // 2, cell_h - PAD - im.height), im)
sheet.save(OUT_SHEET)
print("sheet:", sheet.size)
