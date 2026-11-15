"""Assembles a picture of the backpack window from the skin sprites — to judge the art without opening Unity.

Run after skin.py and render.js:  python3 tools/UiGen/preview.py <out.png>
The layout numbers repeat BackpackWindow.cs; this is a look at the sprites, not a test of the game's layout code.
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
UI = os.path.join(HERE, "..", "..", "My project", "Assets", "_Project", "Resources", "UI")
ICONS = os.path.join(HERE, "..", "..", "My project", "Assets", "_Project", "Resources", "Icons", "items")
LAYOUT = json.load(open(os.path.join(HERE, "svg", "layout.json")))
S = LAYOUT["scale"]


def sprite(name):
    return Image.open(os.path.join(UI, name + ".png")).convert("RGBA")


def sliced(name, width, height, tint=None):
    """Stretches a sprite to a size the way a sliced UI image does: corners keep their size, the middle stretches."""
    src = sprite(name)
    left, bottom, right, top = [v * S for v in LAYOUT["borders"][name]]
    w, h = width * S, height * S
    out = Image.new("RGBA", (w, h))
    xs = [(0, left, 0, left), (left, src.width - right, left, w - right), (src.width - right, src.width, w - right, w)]
    ys = [(0, top, 0, top), (top, src.height - bottom, top, h - bottom), (src.height - bottom, src.height, h - bottom, h)]
    for sx0, sx1, dx0, dx1 in xs:
        for sy0, sy1, dy0, dy1 in ys:
            if dx1 > dx0 and dy1 > dy0:
                out.paste(src.crop((sx0, sy0, sx1, sy1)).resize((dx1 - dx0, dy1 - dy0)), (dx0, dy0))
    if tint:
        r, g, b = tint
        pixels = out.split()
        out = Image.merge("RGBA", (pixels[0].point(lambda v: v * r // 255), pixels[1].point(lambda v: v * g // 255),
                                   pixels[2].point(lambda v: v * b // 255), pixels[3]))
    return out


def font(size, bold=False):
    for path in ("/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf" % ("-Bold" if bold else ""),
                 "/usr/share/fonts/truetype/liberation/LiberationSans-%s.ttf" % ("Bold" if bold else "Regular")):
        if os.path.exists(path):
            return ImageFont.truetype(path, size * S)
    return ImageFont.load_default()


def main():
    slot, gap, columns, rows = 60, 4, 7, 5
    pad, header_h, tab_h, pill_h = 16, 40, 34, 36
    grid_w = columns * slot + (columns - 1) * gap
    width = grid_w + pad * 2
    height = 8 + header_h + 8 + tab_h + 8 + rows * slot + (rows - 1) * gap + 10 + pill_h + pad
    canvas = Image.new("RGBA", (width * S + 80, height * S + 80), (70, 76, 86, 255))
    ox, oy = 40, 40
    draw = ImageDraw.Draw(canvas)

    def put(image, x, y):
        canvas.alpha_composite(image, (ox + int(x * S), oy + int(y * S)))

    put(sliced("window", width, height), 0, 0)
    put(sliced("header", width - 16, header_h), 8, 8)
    draw.text((ox + 26 * S, oy + (8 + header_h / 2) * S), "РЮКЗАК", font=font(20, True), fill=(236, 226, 200), anchor="lm")
    put(sprite("close"), width - 8 - 4 - 32, 8 + 4)

    names = ["Экипировка", "Расходники", "Лут", "Ресурсы", "Квестовые"]
    tab_w = (grid_w - gap * (len(names) - 1)) / len(names)
    y = 8 + header_h + 8
    for i, name in enumerate(names):
        x = pad + i * (tab_w + gap)
        put(sliced("tab_selected" if i == 1 else "tab", int(tab_w), tab_h), x, y)
        draw.text((ox + (x + tab_w / 2) * S, oy + (y + tab_h / 2) * S), name, font=font(12), anchor="mm",
                  fill=(255, 224, 138) if i == 1 else (226, 222, 212))

    y += tab_h + 8
    items = {3: ("wolf_core", (90, 230, 90)), 4: ("health_potion", (88, 84, 97)), 7: ("swordsman_sword", (76, 140, 255)), 9: ("golem_heart", (76, 140, 255))}
    size = 20
    for i in range(columns * rows):
        cx, cy = pad + (i % columns) * (slot + gap), y + (i // columns) * (slot + gap)
        cell = sliced("slot", slot, slot)
        if i >= size:                                       # cells beyond the section's capacity are dimmed
            cell.putalpha(cell.split()[3].point(lambda v: v * 2 // 5))
        put(cell, cx, cy)
        if i in items:
            icon, tint = items[i]
            put(Image.open(os.path.join(ICONS, icon + ".png")).convert("RGBA").resize(((slot - 12) * S, (slot - 12) * S)), cx + 6, cy + 6)
            put(sliced("slot_frame", slot, slot, tint), cx, cy)
        if i == 3:                                          # the cell under the pointer
            put(sliced("slot_frame", slot, slot, (255, 208, 80)), cx, cy)

    y += rows * slot + (rows - 1) * gap + 10
    put(sliced("pill", 190, pill_h), pad, y)
    put(sprite("currency_gold"), pad + 6, y + 4)
    draw.text((ox + (pad + 190 - 12) * S, oy + (y + pill_h / 2) * S), "20 189 473", font=font(16, True), fill=(240, 232, 210), anchor="rm")
    draw.text((ox + (pad + grid_w) * S, oy + (y + pill_h / 2) * S), "4 / 20", font=font(14), fill=(170, 166, 156), anchor="rm")
    canvas.save(sys.argv[1])
    print(f"window {width} x {height}")


if __name__ == "__main__":
    main()
