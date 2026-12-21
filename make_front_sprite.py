# -*- coding: utf-8 -*-
"""正面立绘：抠棋盘格 -> 去水印 -> 裁剪缩放 -> 存 front + 更新 down + 重建 sheet"""
from PIL import Image
from collections import deque

SRC = r"g:\untiy\game\MyCrpgGamePlayer\generated-images\Pixel_art_RPG_character__SINGL_2026-09-15T09-32-43.png"
SPR = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites"
PAD = 6

img = Image.open(SRC).convert("RGBA")
w, h = img.size
px = img.load()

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

# 角落水印（角色居中，右下角无角色）
for y in range(int(h * 0.88), h):
    for x in range(int(w * 0.78), w):
        if px[x, y][3] != 0:
            px[x, y] = (0, 0, 0, 0)

xs = [x for y in range(h) for x in range(w) if px[x, y][3] != 0]
ys = [y for y in range(h) for x in range(w) if px[x, y][3] != 0]
front = img.crop((min(xs) - PAD, min(ys) - PAD, max(xs) + PAD + 1, max(ys) + PAD + 1))

target_h = 350
scale = target_h / front.height
front = front.resize((max(1, round(front.width * scale)), target_h), Image.LANCZOS)
front.save(rf"{SPR}\player_idle_front.png")
print("player_idle_front.png:", front.size)

# 用新正面替换 down，重建合并 sheet（左、右、上、下）
order = []
for name in ("player_idle_left", "player_idle_right", "player_idle_up", "player_idle_front"):
    order.append((name, Image.open(rf"{SPR}\{name}.png").convert("RGBA")))
cell_w = max(i.width for _, i in order) + PAD * 2
cell_h = max(i.height for _, i in order) + PAD * 2
sheet = Image.new("RGBA", (cell_w * 4, cell_h), (0, 0, 0, 0))
for i, (name, im) in enumerate(order):
    sheet.paste(im, (i * cell_w + (cell_w - im.width) // 2, cell_h - PAD - im.height), im)
sheet.save(rf"{SPR}\player_idle_4dir_static.png")
print("sheet:", sheet.size)
