"""Draws the sprites of the "stone" window skin (own vector art, no third-party assets).

Run:  python3 tools/UiGen/skin.py  &&  node tools/UiGen/render.js
Output: My project/Assets/_Project/Resources/UI/<name>.png, with transparency, drawn at twice the size they have on the
reference screen (1920x1080), so they stay sharp on larger screens.
The stretchable margins of every sprite (9-slice borders, in reference pixels) are listed in BORDERS here and in
Scripts/Client/UI/UiSkin.cs — keep the two in step.  preview.py assembles the backpack window from the sprites.
"""
import hashlib
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "svg")
UNITY_PROJECT = os.path.join(HERE, "..", "..", "My project")
ASSET_ROOT = "Assets/_Project/Resources/UI"
SCALE = 2          # texture pixels per reference pixel

INK = "#07080a"
STEEL_LIGHT, STEEL, STEEL_DARK = "#6b7686", "#3d4551", "#22272f"
WELL, WELL_DARK = "#1d2128", "#121419"
GOLD, GOLD_LIGHT, GOLD_DARK = "#e6b33a", "#ffe08a", "#8a5f10"

# name -> (width, height) on the reference screen, and the stretchable margin (left, bottom, right, top).
SIZES = {"window": (96, 96), "header": (96, 40), "close": (32, 32), "tab": (64, 34), "tab_selected": (64, 34),
         "slot": (64, 64), "slot_frame": (64, 64), "pill": (64, 36), "currency_gold": (28, 28)}
BORDERS = {"window": (22, 22, 22, 22), "header": (20, 10, 20, 10), "tab": (12, 12, 12, 12), "tab_selected": (12, 12, 12, 12),
           "slot": (14, 14, 14, 14), "slot_frame": (12, 12, 12, 12), "pill": (14, 14, 14, 14)}


def svg(name, body, defs=""):
    w, h = SIZES[name]
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w * SCALE}" height="{h * SCALE}" viewBox="0 0 {w} {h}">'
            f'<defs>{defs}</defs>{body}</svg>')


def lin(i, stops, x2=0, y2=1):
    body = "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in stops)
    return f'<linearGradient id="{i}" x1="0" y1="0" x2="{x2}" y2="{y2}">{body}</linearGradient>'


def rad(i, stops, cx=0.5, cy=0.5, r=0.7):
    body = "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in stops)
    return f'<radialGradient id="{i}" cx="{cx}" cy="{cy}" r="{r}">{body}</radialGradient>'


def rivet(x, y, r=2.2):
    return (f'<circle cx="{x}" cy="{y}" r="{r}" fill="#8f9aaa" stroke="{INK}" stroke-width="0.6"/>'
            f'<circle cx="{x - 0.6}" cy="{y - 0.6}" r="{r * 0.4}" fill="#d5dce6"/>')


def window():
    """The window frame: a steel rim with rivets around a dark stone field."""
    defs = lin("rim", [(0, STEEL_LIGHT), (0.5, STEEL), (1, STEEL_DARK)]) + lin("field", [(0, "#252a32"), (1, "#1a1d23")])
    body = (f'<rect x="1" y="1" width="94" height="94" rx="9" fill="url(#rim)" stroke="{INK}" stroke-width="1.6"/>'
            f'<rect x="3" y="3" width="90" height="90" rx="7" fill="none" stroke="#9aa6b6" stroke-opacity="0.35" stroke-width="1"/>'
            f'<rect x="9" y="9" width="78" height="78" rx="4" fill="url(#field)" stroke="{INK}" stroke-width="1.4"/>'
            f'<rect x="10.5" y="10.5" width="75" height="75" rx="3" fill="none" stroke="#000000" stroke-opacity="0.45" stroke-width="1.2"/>'
            + rivet(5.2, 5.2, 1.7) + rivet(90.8, 5.2, 1.7) + rivet(5.2, 90.8, 1.7) + rivet(90.8, 90.8, 1.7))
    return svg("window", body, defs)


def header():
    """The title plate at the top of a window."""
    defs = lin("plate", [(0, "#56606e"), (0.45, "#3a424e"), (1, "#262b33")])
    body = (f'<rect x="1" y="1" width="94" height="38" rx="5" fill="url(#plate)" stroke="{INK}" stroke-width="1.4"/>'
            f'<path d="M5 3.2 H91" stroke="#b9c3d1" stroke-opacity="0.45" stroke-width="1"/>'
            f'<path d="M5 36.6 H91" stroke="#000000" stroke-opacity="0.5" stroke-width="1.2"/>'
            + rivet(7, 7) + rivet(89, 7) + rivet(7, 33) + rivet(89, 33))
    return svg("header", body, defs)


def close():
    defs = lin("btn", [(0, "#4a525e"), (1, "#22262d")]) + lin("x", [(0, GOLD_LIGHT), (1, GOLD)])
    body = (f'<rect x="1" y="1" width="30" height="30" rx="5" fill="url(#btn)" stroke="{INK}" stroke-width="1.4"/>'
            f'<rect x="2.6" y="2.6" width="26.8" height="26.8" rx="3.6" fill="none" stroke="#aab4c2" stroke-opacity="0.35" stroke-width="1"/>'
            f'<path d="M10 10 L22 22 M22 10 L10 22" stroke="{INK}" stroke-width="6" stroke-linecap="round"/>'
            f'<path d="M10 10 L22 22 M22 10 L10 22" stroke="url(#x)" stroke-width="3.4" stroke-linecap="round"/>')
    return svg("close", body, defs)


def tab(selected):
    name = "tab_selected" if selected else "tab"
    if selected:
        defs = lin("fill", [(0, "#4a4026"), (1, "#2a2415")]) + rad("glow", [(0, GOLD + "55"), (1, GOLD + "00")], 0.5, 1.0, 0.8)
        body = (f'<rect x="1.5" y="1.5" width="61" height="31" rx="7" fill="url(#fill)" stroke="{INK}" stroke-width="1.2"/>'
                f'<rect x="1.5" y="1.5" width="61" height="31" rx="7" fill="url(#glow)"/>'
                f'<rect x="3" y="3" width="58" height="28" rx="5.6" fill="none" stroke="{GOLD}" stroke-width="1.8"/>'
                f'<rect x="4.6" y="4.6" width="54.8" height="24.8" rx="4.4" fill="none" stroke="{GOLD_LIGHT}" stroke-opacity="0.35" stroke-width="0.8"/>')
    else:
        defs = lin("fill", [(0, "#343a44"), (1, "#22262d")])
        body = (f'<rect x="1.5" y="1.5" width="61" height="31" rx="7" fill="url(#fill)" stroke="{INK}" stroke-width="1.2"/>'
                f'<rect x="3" y="3" width="58" height="28" rx="5.6" fill="none" stroke="#8792a2" stroke-opacity="0.4" stroke-width="1"/>')
    return svg(name, body, defs)


def slot():
    """A cell: a dark well sunk into the stone."""
    defs = rad("well", [(0, "#262b33"), (1, WELL_DARK)], 0.5, 0.45, 0.75)
    body = (f'<rect x="1" y="1" width="62" height="62" rx="6" fill="#4d5562" />'
            f'<path d="M1 7 a6 6 0 0 1 6 -6 H57 a6 6 0 0 1 6 6" fill="none" stroke="#0a0b0d" stroke-opacity="0.7" stroke-width="2"/>'
            f'<rect x="1" y="1" width="62" height="62" rx="6" fill="none" stroke="{INK}" stroke-width="1.2"/>'
            f'<rect x="4" y="4" width="56" height="56" rx="4" fill="url(#well)" stroke="{INK}" stroke-width="1.4"/>'
            f'<path d="M6 58 H58 V6" fill="none" stroke="#6f7a8a" stroke-opacity="0.35" stroke-width="1"/>'
            f'<path d="M6 58 V6 H58" fill="none" stroke="#000000" stroke-opacity="0.55" stroke-width="1.6"/>')
    return svg("slot", body, defs)


def slot_frame():
    """A white frame over a cell; the game tints it (rarity of the item, hover)."""
    body = (f'<rect x="4" y="4" width="56" height="56" rx="4" fill="none" stroke="#ffffff" stroke-width="2.6"/>'
            f'<rect x="6.4" y="6.4" width="51.2" height="51.2" rx="2.6" fill="none" stroke="#ffffff" stroke-opacity="0.3" stroke-width="2"/>')
    return svg("slot_frame", body)


def pill():
    """The plate behind a currency amount."""
    defs = lin("fill", [(0, "#14161a"), (1, "#1f232a")])
    body = (f'<rect x="1.5" y="1.5" width="61" height="33" rx="8" fill="url(#fill)" stroke="{INK}" stroke-width="1.2"/>'
            f'<rect x="3" y="3" width="58" height="30" rx="6.6" fill="none" stroke="#6f7a8a" stroke-opacity="0.45" stroke-width="1"/>'
            f'<path d="M8 4.2 H56" stroke="#000000" stroke-opacity="0.6" stroke-width="1.4"/>')
    return svg("pill", body, defs)


def currency_gold():
    """The sign of a currency in the wallet line: `currency_<Icon of the currency>`."""
    defs = rad("gold", [(0, "#fff8c8"), (0.55, GOLD), (1, GOLD_DARK)], 0.38, 0.32, 0.8)
    body = (f'<circle cx="14" cy="14" r="12.4" fill="url(#gold)" stroke="{INK}" stroke-width="1.2"/>'
            f'<circle cx="14" cy="14" r="8.6" fill="none" stroke="{GOLD_DARK}" stroke-width="1.2"/>'
            f'<path d="M14 8.6 L15.6 12.4 L19.6 12.8 L16.6 15.5 L17.5 19.5 L14 17.3 L10.5 19.5 L11.4 15.5 L8.4 12.8 L12.4 12.4 Z" fill="#fff3b0" stroke="{GOLD_DARK}" stroke-width="0.6"/>')
    return svg("currency_gold", body, defs)


SPRITES = {"window": window, "header": header, "close": close, "tab": lambda: tab(False), "tab_selected": lambda: tab(True),
           "slot": slot, "slot_frame": slot_frame, "pill": pill, "currency_gold": currency_gold}

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def texture_meta(guid):
    """The import settings of tools/IconGen (a single sprite, no mipmaps, no compression), with transparency kept."""
    template = open(os.path.join(UNITY_PROJECT, "Assets/_Project/Resources/Icons/items/gold.png.meta"), encoding="utf-8").read()
    lines = template.split("\n")
    lines[1] = "guid: " + guid
    text = "\n".join(lines)
    return text.replace("alphaIsTransparency: 0", "alphaIsTransparency: 1")


def write_meta(asset_path, text):
    """Creates the Unity .meta of an asset unless it exists (an existing GUID must never change)."""
    meta = os.path.join(UNITY_PROJECT, asset_path + ".meta")
    if not os.path.exists(meta):
        os.makedirs(os.path.dirname(meta), exist_ok=True)
        with open(meta, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)


def main():
    os.makedirs(OUT, exist_ok=True)
    write_meta(ASSET_ROOT, FOLDER_META.format(guid=hashlib.md5(ASSET_ROOT.encode()).hexdigest()))
    for name, draw in SPRITES.items():
        with open(os.path.join(OUT, name + ".svg"), "w", encoding="utf-8") as f:
            f.write(draw())
        path = f"{ASSET_ROOT}/{name}.png"
        write_meta(path, texture_meta(hashlib.md5(path.encode()).hexdigest()))
    json.dump({"scale": SCALE, "sizes": SIZES, "borders": BORDERS}, open(os.path.join(OUT, "layout.json"), "w"))
    print(f"{len(SPRITES)} sprites written to {OUT}")


if __name__ == "__main__":
    main()
