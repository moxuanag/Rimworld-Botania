"""Verify directional sprite pivots, outlines and attack art. Requires Pillow."""
from pathlib import Path
from xml.etree import ElementTree as ET

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Textures/Things"
DEFS = ROOT / "Defs"


def read_sprite(path, size):
    sprite = Image.open(path)
    assert sprite.mode == "RGBA" and sprite.size == size, path
    a = sprite.getchannel("A")
    hist = a.histogram()
    assert hist[0] and hist[-1] and sum(hist[1:-1]), path
    assert sum(1 for _, rgba in sprite.getcolors(sprite.width * sprite.height) if rgba[3] == 255) > 100, path
    return sprite, a.getbbox()


def check_pawns():
    defs = {e.findtext("defName"): e for p in (DEFS / "ThingDefs_Races").glob("*.xml")
            for e in ET.parse(p).findall("PawnKindDef")}
    for name in ("ElfStag", "TerrasteelWarden", "TrainingDummy", "GaiaSpawnling"):
        graphic = defs["Botania_" + name].find("lifeStages/li/bodyGraphicData")
        assert graphic.findtext("graphicClass") == "Graphic_Multi", name
        base = ROOT / "Textures" / graphic.findtext("texPath")
        dim = 128 if name == "GaiaSpawnling" else 256
        bottoms = set()
        for direction in ("south", "east", "north"):
            _, (x1, _, x2, y2) = read_sprite(f"{base}_{direction}.png", (dim, dim))
            assert abs(x1 + x2 - dim) <= 1, (name, direction, "off center")
            bottoms.add(y2)
        assert len(bottoms) == 1, (name, bottoms)
        if name != "GaiaSpawnling":
            offset = float(graphic.findtext("drawOffset").strip("()").split(",")[2])
            ground = (min(bottoms) / dim - 0.5) * float(graphic.findtext("drawSize"))
            assert abs(offset - ground) < 0.01, (name, offset, ground)
        print(f"PASS {name} south/east/north baseline {min(bottoms)}/{dim}")


def check_bench():
    sides = {}
    for direction in ("north", "south", "east", "west"):
        horiz = direction in ("north", "south")
        size = (768, 256) if horiz else (256, 768)
        im, (left, top, right, bottom) = read_sprite(ART / f"Building/Botania/ElixirBench_{direction}.png", size)
        assert (right-left, bottom-top) == ((691, 230) if horiz else (230, 691)), direction
        assert abs(left + right - im.width) <= 1 and abs(top + bottom - im.height) <= 1, direction
        if not horiz:
            sides[direction] = im
    east, west = sides["east"], sides["west"]
    assert all(east.getpixel((x, y)) == west.getpixel((east.width-1-x, y))
               for y in range(east.height) for x in range(east.width)), "east/west mirror"
    print("PASS elixir bench layout and horizontal mirror")


def check_meteor():
    im, (left, top, right, bottom) = read_sprite(ART / "Skyfaller/Botania/Meteor.png", (128, 128))
    # The engine supplies the angle. The orange tip goes above the central green crystal.
    tip = [x for x in range(im.width) if im.getpixel((x, top + 2))[3] > 127]
    assert tip and abs(min(tip) + max(tip) + 1 - im.width) <= 2
    assert top < 10 and bottom > 80 and abs(left + right - im.width) <= 1
    _, g, b, a = im.getpixel((64, 64))
    assert g > 180 and b > 140 and a == 255, "misaligned meteor core"
    print("PASS centered meteor with upright flame")


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run without -O to enable assertions.")
    check_pawns()
    check_bench()
    check_meteor()
