"""Verify directional sprite pivots, outlines and attack art. Requires Pillow."""
from pathlib import Path
from xml.etree import ElementTree as ET

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Textures/Things"
DEFS = ROOT / "Defs"


def read_sprite(path, size, min_colors=101):
    sprite = Image.open(path)
    assert sprite.mode == "RGBA" and sprite.size == size, path
    a = sprite.getchannel("A")
    hist = a.histogram()
    assert hist[0] and hist[-1] and sum(hist[1:-1]), path
    assert sum(1 for _, rgba in sprite.getcolors(sprite.width * sprite.height) if rgba[3] == 255) >= min_colors, path
    return sprite, a.getbbox()


def check_pawns():
    defs = {e.findtext("defName"): e for p in (DEFS / "ThingDefs_Races").glob("*.xml")
            for e in ET.parse(p).findall("PawnKindDef")}
    for name in ("ElfStag", "TerrasteelWarden", "GaiaWorldSoul", "TrainingDummy", "GaiaSpawnling"):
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
            # The three bosses and dummy now touch the south edge of the occupied cell.
            # Check all facings including the mirrored west view and any XML overrides.
            size = float(graphic.findtext("drawSize"))
            root = (min(bottoms) / dim - 0.5) * size
            for facing in ("North", "East", "South", "West"):
                offset = graphic.findtext("drawOffset" + facing, graphic.findtext("drawOffset"))
                x, y, z = map(float, offset.strip("()").split(","))
                assert x == y == 0 and abs(z - root + 0.5) < 0.01, (name, facing, z - root)
            if name == "GaiaWorldSoul":
                assert size == 4 and min(bottoms) == 229, "Check Gaia's arm pivots and leap anchor"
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


def check_flowers_and_elixirs():
    flowers = ("Daybloom Nightshade Endoflame StormBloom FurnaceOrchid BitterBloom LifeOrchid "
               "RosaArcana PureDaisy ClearMindLotus FertilityFlower HealingBloom BlightEater")
    colors = "Black Cyan Green Orange Purple Red White Yellow"
    for folder, names, baseline in (("Building/Botania", flowers.split(), 119),
                                    ("Plant/Botania", ["MysticFlower_" + c for c in colors.split()], 126)):
        for name in names:
            _, (left, _, right, bottom) = read_sprite(ART / folder / (name + ".png"), (128, 128))
            assert bottom == baseline and abs(left + right - 128) <= 1, name

    drugs = ET.parse(DEFS / "ThingDefs_Items/Items_Botania_Elixir.xml").findall("ThingDef")
    assert len(drugs) == 4
    for drug in drugs:
        folder = ROOT / "Textures" / drug.findtext("graphicData/texPath")
        assert drug.findtext("graphicData/graphicClass") == "Graphic_StackCount", folder
        assert drug.findtext("uiIconForStackCount") == "1", folder
        assert {p.stem for p in folder.glob("*.png")} == {folder.name + s for s in ("", "_a", "_b")}, folder
        for suffix, height in (("", 222), ("_a", 214), ("_b", 238)):
            _, (l, t, r, b) = read_sprite(folder / (folder.name + suffix + ".png"), (256, 256))
            assert abs(l + r - 256) <= 1 and t + b == 256 and b - t == height, (folder, suffix)
    print("PASS flower baselines and four elixirs at three stack sizes")


def check_layered_flowers():
    buildings = DEFS / "ThingDefs_Buildings"
    turrets = ET.parse(buildings / "Buildings_Botania_TurretFlowers.xml")
    guns = {g.findtext("defName"): g for g in
            ET.parse(DEFS / "ThingDefs_Items/Weapons_Botania_TurretFlowers.xml").findall("ThingDef")}
    default_size = turrets.findtext("ThingDef[@Name='Botania_BaseTurretFlower']/building/turretTopDrawSize")
    for name, dim in (("Thornbell", 128), ("Blastcalyx", 256), ("AncientStarfall", 512), ("MatterFlower", 448)):
        defs = ET.parse(buildings / "Buildings_Botania_Matter.xml") if name == "MatterFlower" else turrets
        flower = defs.find(f"ThingDef[defName='Botania_{name}']")
        # The existing Thornbell leaves use a flat 31-color palette.
        base_path = ROOT / "Textures" / (flower.findtext("graphicData/texPath") + ".png")
        base, _ = read_sprite(base_path, (dim, dim), min_colors=31 if name == "Thornbell" else 101)
        menu, _ = read_sprite(ROOT / "Textures" / (flower.findtext("uiIconPath") + ".png"), (dim, dim))
        assert menu.tobytes() != base.tobytes(), name
        if name == "MatterFlower":
            continue
        gun = guns[flower.findtext("building/turretGunDef")]
        top, (_, _, right, _) = read_sprite(ROOT / "Textures" / (gun.findtext("graphicData/texPath") + ".png"), (dim, dim))
        # Thornbell fires from the thorn tips. The other two have a mint-green muzzle.
        tip = right
        if name != "Thornbell":
            mouth = [x for y in range(dim) for x in range(int(dim * .7), dim)
                     for r, g, _, a in [top.getpixel((x, y))] if g - r > 18 and g > 199 and a > 200]
            tip = (min(mouth) + max(mouth) + 1) / 2
        size = float(flower.findtext("building/turretTopDrawSize", default_size))
        distance = float(flower.findtext("comps/li[@Class='Botania.CompProperties_ManaTurret']/muzzleForwardOffset"))
        assert abs((tip / dim - .5) * size - distance) < .01, (name, tip, distance)
    print("PASS layered flower menu icons and rotating muzzle offsets")


def check_ritual_art():
    # The center of the widest white flash is one cell below the 6x6 sprite midpoint.
    impact, _ = read_sprite(ART / "Mote/Botania/StagWaterColumn768.png", (768, 768))
    pixels = impact.load()
    def flash(y):
        return [x for x in range(768) if min(pixels[x, y]) >= 239]

    row = max(range(768), key=lambda y: len(flash(y)))
    xs = flash(row)
    assert len(xs) > 200 and abs(row - 512) <= 2 and abs(min(xs) + max(xs) - 767) <= 5, row
    print("PASS stag impact anchored at (384, 512) on the 768px canvas")

    art = ART / "Building/Botania"
    for name in ("TerrasteelCore", "TerrasteelPedestal", "ElfAltar", "TerraAltar"):
        dim = 256 if name == "TerrasteelPedestal" else 512
        im, (l, t, r, b) = read_sprite(art / (name + ".png"), (dim, dim))
        assert abs(l + r - dim) <= 2 and abs(t + b - dim) <= 2, name
        assert (im.getpixel((dim // 2, dim // 2))[3] == 0) == (name == "ElfAltar"), name
    beam, _ = read_sprite(art / "AlfheimGateLintel.png", (768, 256))
    left, _ = read_sprite(art / "AlfheimGatePillarLeft.png", (256, 768))
    right, _ = read_sprite(art / "AlfheimGatePillarRight.png", (256, 768))
    assert all(left.getpixel((x, y)) == right.getpixel((255-x, y)) for y in range(768) for x in range(256))
    # The 5x3 gate joins only along the top tile. Both leaves and livingwood cross each seam.
    for post, edge, end in ((left, 255, 0), (right, 0, 767)):
        pillar_rows = {y for y in range(256) if post.getpixel((edge, y))[3] > 128}
        canopy_rows = {y for y in range(256) if beam.getpixel((end, y))[3] > 128}
        assert len(pillar_rows & canopy_rows) > 64, "disconnected canopy"
        assert len(pillar_rows ^ canopy_rows) <= 4, "misaligned canopy"

    # The quartz grows on the inner half of the trunk. The opposite pillar mirrors it.
    quartz = [x for y in range(256, 512) for x in range(256)
              for r, g, b, a in [left.getpixel((x, y))] if a > 215 and g - r > 76 and b - r > 60]
    assert len(quartz) > 500 and min(quartz) >= 128, "quartz must face the doorway"
    read_sprite(ROOT / "Textures/UI/Commands/Botania_GateToggle.png", (128, 128))
    print("PASS ritual buildings, elven gate seams, inward quartz and gate toggle")


def check_resource_stacks():
    colors = "Black Cyan Green Orange Purple Red White Yellow".split()
    for name in ["Petal_" + color for color in colors] + ["ManaPowder"]:
        folder = ART / "Item/Resource/Botania" / name
        assert {p.stem for p in folder.glob("*.png")} == {name, name + "_a", name + "_b"}, name
        previous_area = 0
        for suffix in ("", "_a", "_b"):
            im, (l, t, r, b) = read_sprite(folder / (name + suffix + ".png"), (128, 128))
            area = sum(im.getchannel("A").histogram()[128:])
            assert l > 0 and t > 0 and r < 128 and b < 128 and area > previous_area, (name, suffix)
            previous_area = area
    print("PASS eight petal colors and mana powder at all three stack sizes")


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run without -O to enable assertions.")
    check_pawns()
    check_bench()
    check_meteor()
    check_flowers_and_elixirs()
    check_layered_flowers()
    check_ritual_art()
    check_resource_stacks()
