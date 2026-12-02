# -*- coding: utf-8 -*-
"""
把文生图得到的「绿色粗藤」处理成 RimWorld 可用的 128x128 透明贴图。

处理步骤：
  1. 白底转透明（含抗锯齿边缘的半透明白）
  2. 抹掉右下角「AI生成」水印（该区域只有浅灰文字，没有藤蔓主体）
  3. 裁到内容包围盒，居中补成正方形
  4. 缩放到 128x128

输出：Textures/Things/Mote/Botania/ThornVine.png
"""
import io
import os
import sys

from PIL import Image

SRC = r"D:\SteamLibrary\steamapps\common\RimWorld\trae-images\trae-20261202-132104-ad0564.jpg"
DST = os.path.join(
    r"D:\SteamLibrary\steamapps\common\RimWorld\_dev\Botania-src",
    "Textures", "Things", "Mote", "Botania", "ThornVine.png",
)

# 水印所在的相对区域（按 1920 基准量出来的），留点余量
# 水印文字大概在 x 1330~1460, y 1320~1420
WM_BOX_REL = (0.660, 0.655, 0.790, 0.755)


def main() -> int:
    if not os.path.isfile(SRC):
        print("找不到源图: %s" % SRC)
        return 1

    im = Image.open(SRC).convert("RGBA")
    w, h = im.size
    print("源图: %dx%d" % (w, h))

    px = im.load()

    # ---- 1) 白底转透明 ----
    # 阈值：三通道都 >= 240 视为背景纯白；边缘按亮度做 alpha 渐变
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            mx = max(r, g, b)
            mn = min(r, g, b)
            sat = mx - mn
            # 很白且几乎无彩色 -> 背景
            if mx >= 238 and sat <= 12:
                px[x, y] = (r, g, b, 0)
            elif mx >= 225 and sat <= 16:
                # 抗锯齿边缘：按亮度给部分透明
                alpha = int(255 * (238 - mx) / 13.0)
                alpha = max(0, min(255, alpha))
                px[x, y] = (r, g, b, alpha)

    # ---- 2) 抹掉水印 ----
    x0 = int(w * WM_BOX_REL[0])
    y0 = int(h * WM_BOX_REL[1])
    x1 = int(w * WM_BOX_REL[2])
    y1 = int(h * WM_BOX_REL[3])
    print("水印区域: (%d,%d)-(%d,%d)" % (x0, y0, x1, y1))
    killed = 0
    for y in range(y0, y1):
        for x in range(x0, x1):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            # 水印是浅灰/浅白文字，饱和度极低、亮度高
            mx = max(r, g, b)
            mn = min(r, g, b)
            sat = mx - mn
            if sat <= 30 and mx >= 150:
                px[x, y] = (r, g, b, 0)
                killed += 1
    print("水印清除像素: %d" % killed)

    # ---- 3) 裁到内容包围盒 ----
    bbox = im.getbbox()
    print("内容包围盒: %s" % (bbox,))
    if bbox is None:
        print("整张图都是空的")
        return 1
    im = im.crop(bbox)
    cw, ch = im.size
    print("裁剪后: %dx%d" % (cw, ch))

    # ---- 4) 居中补成正方形 ----
    side = max(cw, ch)
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.paste(im, ((side - cw) // 2, (side - ch) // 2), im)

    # ---- 5) 缩放到 120x120，再居中贴到 128x128 透明画布 ----
    #
    # 为什么必须留边：validate_mod.py 有一条硬规则
    #     if alpha[2, 2] > 8: bad.append("左上角不透明（贴图会外溢）")
    # 藤蔓是从四角伸出来的，直接缩到 128x128 会让左上角像素不透明，
    # 游戏里会溢出到相邻格子。四周各留 4px 透明边即可满足，视觉上看不出差别。
    PAD = 4
    inner = 128 - PAD * 2          # 120
    small = canvas.resize((inner, inner), Image.LANCZOS)
    out = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    out.paste(small, (PAD, PAD), small)

    os.makedirs(os.path.dirname(DST), exist_ok=True)
    out.save(DST, "PNG")

    # 自检：确认四个角都是透明的
    px2 = out.load()
    corners = [px2[2, 2], px2[125, 2], px2[2, 125], px2[125, 125]]
    print("四角 alpha: %s" % ([c[3] for c in corners],))
    if any(c[3] > 8 for c in corners):
        print("警告：仍有角不透明，校验器会报错")

    print("已保存: %s  (%d bytes)" % (DST, os.path.getsize(DST)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
