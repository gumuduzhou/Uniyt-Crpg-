# -*- coding: utf-8 -*-
"""精准去水印：只删中性灰像素（不动深棕靴子/橙发），再抠白底、镜像补第四方向"""
from PIL import Image
from collections import deque

SRC = r"g:\untiy\game\MyCrpgGamePlayer\processed_image_img89463851-a64a85f5-454e-4afd-ae44-2d9616106e54_1.png"
DST = r"G:\untiy\game\MyCrpgGamePlayer\Assets\Sprites\player_idle_4dir_sheet.png"

img = Image.open(SRC).convert("RGBA")
w, h = img.size
px = img.load()

# ---- 第1步：精准清除水印（右下角区域内的中性灰像素）----
def is_watermark_gray(p):
    r, g, b, a = p
    return abs(r - g) < 22 and abs(g - b) < 22 and 85 < r < 220

removed = 0
# 先统计 y 分布
from collections import Counter
ydist = Counter()
for y in range(880, h):
    for x in range(860, w):
        if is_watermark_gray(px[x, y]):
            ydist[y // 20 * 20] += 1
print("灰色像素y分布:", dict(sorted(ydist.items())))

for y in range(880, h):
    for x in range(860, w):
        if is_watermark_gray(px[x, y]):
            px[x, y] = (0, 0, 0, 0); removed += 1
print("清除灰色水印像素:", removed)

# ---- 第2步：洪水填充抠白底 ----
def is_bg(p):
    r, g, b, a = p
    return r > 235 and g > 235 and b > 235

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

# ---- 第3步：清理四周残留的白色噪边（紧邻透明的近白像素）----
for y in range(h):
    for x in range(w):
        r, g, b, a = px[x, y]
        if a != 0 and r > 240 and g > 240 and b > 240:
            # 检查四邻是否大多为透明（说明是孤立的残留背景）
            transparent = 0
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
                nx, ny = x + dx, y + dy
                if not (0 <= nx < w and 0 <= ny < h) or px[nx, ny][3] == 0:
                    transparent += 1
            if transparent >= 5:
                px[x, y] = (0, 0, 0, 0)

# ---- 第4步：找第3行（侧面）行带并镜像补第4行 ----
rows_proj = [sum(1 for x in range(w) if px[x, y][3] != 0) for y in range(h)]
bands = []
in_band = False
for y, c in enumerate(rows_proj):
    if c > 5 and not in_band:
        start = y; in_band = True
    elif c <= 5 and in_band:
        bands.append((start, y)); in_band = False
if in_band:
    bands.append((start, h))
bands = [b for b in bands if b[1] - b[0] > 50]
print("行带:", bands)

b0, b1 = bands[2]
sheet = Image.new("RGBA", (w, h + (b1 - b0)), (0, 0, 0, 0))
sheet.paste(img, (0, 0))
mirrored = img.crop((0, b0, w, b1)).transpose(Image.FLIP_LEFT_RIGHT)
sheet.paste(mirrored, (0, h))
sheet.save(DST)
print("输出:", DST, sheet.size)
