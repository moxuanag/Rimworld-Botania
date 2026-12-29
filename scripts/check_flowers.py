"""Check DLC gates, references and translations without launching the game.

Run python scripts/check_flowers.py --game <RimWorld> or set RIMWORLD_DIR.
"""
import argparse
from collections import Counter
from itertools import product
import os
from pathlib import Path
import re
from xml.etree import ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
DEFS, LANG = ROOT / "Defs", ROOT / "Languages"
FLOWERS = {
    "TidalFungus": ("Biotech", "ToxifierGenerator", (1.8, 4.2), 26.9),
    "DeathrestOrchid": ("Biotech", "Deathrest", (0.9, 4.8), 8.0),
    "PsyfocusBloom": ("Royalty", "BrainWiring", (1.8, 4.8), 8.0),
}


def by_name(path, kind):
    entries = [e for e in ET.parse(path).findall(kind) if e.get("Abstract", "").lower() != "true"]
    indexed = {e.findtext("defName"): e for e in entries}
    assert None not in indexed and len(indexed) == len(entries), f"Invalid or duplicate {kind} in {path}"
    return indexed


def language(path):
    entries = ET.parse(path).getroot()
    result = {e.tag: e.text for e in entries}
    assert len(entries) == len(result) and all(result.values()), f"Missing or duplicate entries in {path}"
    return result


def check_work_ranges():
    """Both ghost and selection overlays must describe real work, never pool lookup."""
    defs = {e.findtext("defName"): e for p in (DEFS / "ThingDefs_Buildings").glob("*.xml")
            for e in ET.parse(p).findall("ThingDef") if e.findtext("defName")}
    ranges = {"Daybloom": None, "Nightshade": None, "Endoflame": None, "FurnaceOrchid": None,
              "BitterBloom": 8, "RosaArcana": 8, "StormBloom": 15, "LifeOrchid": 5.5, "PureDaisy": 1.5}
    ranges.update({name: data[-1] for name, data in FLOWERS.items()})
    for name, radius in ranges.items():
        flower = defs["Botania_" + name]
        expected = ["Botania.PlaceWorker_RadiusFromComp"] if radius else []
        if name == "FurnaceOrchid":
            expected.append("Botania.PlaceWorker_FurnaceSpacing")
        # The DLC flowers share their placement worker on the abstract parent.
        workers = [w.text for w in flower.findall("placeWorkers/li")]
        assert workers == ([] if name in FLOWERS else expected), (name, workers)
        rings = []
        for comp in flower.findall("comps/li"):
            cls = comp.get("Class", "")
            if cls in ("Botania.CompProperties_RadiusRing", "Botania.CompProperties_SecondaryRing"):
                rings.append(float(comp.findtext("radius")))
            elif cls.startswith("Botania.CompProperties_Mana"):
                assert not any(comp.find(k) is not None for k in ("radius", "poolRadius", "feedRelays")), name
        assert rings == ([radius] if radius else []), (name, rings)
    print("PASS", len(ranges), "flowers with work ranges only")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path,
                        default=os.environ.get("RIMWORLD_DIR"))
    args = parser.parse_args()
    if not __debug__:
        parser.error("Use Python without -O to run the assertions.")
    if not args.game or not (args.game / "Data/Core/Defs").is_dir():
        parser.error("Point --game at your RimWorld 1.7 directory.")

    research_path = DEFS / "ResearchProjectDefs/Botania_Research_AdvancedProducers.xml"
    building_path = DEFS / "ThingDefs_Buildings/Buildings_Botania_AdvancedProducers.xml"
    research = by_name(research_path, "ResearchProjectDef")
    buildings = by_name(building_path, "ThingDef")
    assert buildings.keys() == {f"Botania_{k}" for k in FLOWERS}
    assert research.keys() == {f"{k}Study" for k in buildings}
    other_research = [r for p in (DEFS / "ResearchProjectDefs").glob("*.xml") if p != research_path
                      for r in by_name(p, "ResearchProjectDef").values()]
    materials = {e.findtext("defName") for p in DEFS.rglob("*.xml") if p != building_path
                 for e in ET.parse(p).findall("ThingDef")}
    assert not materials.intersection(buildings), "Duplicate building defName"
    assert not {r.findtext("defName") for r in other_research}.intersection(research), "Duplicate research defName"
    common = ET.parse(building_path).find("ThingDef[@Name='Botania_AdvancedProducerBase']")
    assert common is not None and common.findtext("tickerType") == "Normal"
    assert [w.text for w in common.findall("placeWorkers/li")] == ["Botania.PlaceWorker_RadiusFromComp"]
    check_work_ranges()
    for lang, term in (("English", "network"), ("ChineseSimplified (简体中文)", "网络")):
        keys = language(LANG / lang / "Keyed/Botania.xml")
        for status in ("ProducerWorking", "ProducerNoPool", "ProducerNetworkFull"):
            assert term in keys[f"Botania.{status}"].lower(), (lang, status)

    translations = "Botania_AdvancedProducers.xml"
    source = (ROOT / "Source/CompManaAdvancedFlowers.cs").read_text(encoding="utf-8-sig")
    en = language(LANG / "English/Keyed" / translations)
    zh = language(LANG / "ChineseSimplified (简体中文)/Keyed" / translations)
    assert set(en) == set(zh) == set(re.findall(r'"(Botania\.\w+)"\.Translate\(', source))
    for key in en:
        assert Counter(re.findall(r"\{\d+\}", en[key])) == Counter(re.findall(r"\{\d+\}", zh[key])), key
    for kind, group in [("ResearchProjectDef", research), ("ThingDef", buildings)]:
        localized = language(LANG / "English/DefInjected" / kind / translations)
        assert set(localized) == {f"{n}.{field}" for n in group for field in ("label", "description")}
        if kind == "ThingDef":
            for n, building in group.items():
                zh_desc = building.findtext("description")
                en_desc = localized[n + ".description"]
                assert "魔力网络" in zh_desc and "mana network" in en_desc, n
                assert not re.search(r"\d", zh_desc + en_desc), n

    for name, (dlc, prerequisite, coords, radius) in FLOWERS.items():
        building = buildings["Botania_" + name]
        study = research["Botania_" + name + "Study"]
        assert building.get("ParentName") == common.get("Name")
        assert building.get("MayRequire") == study.get("MayRequire") == "Ludeon.RimWorld." + dlc
        assert building.findtext("researchPrerequisites/li") == study.findtext("defName")
        assert study.findtext("prerequisites/li") == "Botania_GenAdvanced"
        assert study.findtext("hiddenPrerequisites/li") == prerequisite
        assert tuple(float(study.findtext(f"researchView{k}")) for k in "XY") == coords
        assert all(el.tag in materials and int(el.text) > 0 for el in building.find("costList"))
        comp = f"CompProperties_Mana{name}"
        assert f"class {comp} " in source
        assert building.find(f"comps/li[@Class='Botania.{comp}']") is not None
        assert float(building.findtext("comps/li[@Class='Botania.CompProperties_RadiusRing']/radius")) == radius
        tex = building.findtext("graphicData/texPath")
        assert tex == "Things/Building/Botania/" + name
        assert (ROOT / "Textures" / (tex + ".png")).is_file(), tex

    vanilla = {d: {e.findtext("defName") for p in (args.game / "Data" / d / "Defs/ResearchProjectDefs").glob("*.xml")
                   for e in ET.parse(p).findall("ResearchProjectDef")} for d in ("Core", "Biotech", "Royalty")}
    for biotech, royalty in product((False, True), repeat=2):
        enabled = ["Core"] + (["Biotech"] if biotech else []) + (["Royalty"] if royalty else [])
        packages = {"Ludeon.RimWorld." + d for d in enabled}
        available = [r for r in other_research + list(research.values())
                     if r.get("MayRequire") in packages | {None}]
        sites = [(float(r.findtext("researchViewX")), float(r.findtext("researchViewY"))) for r in available]
        assert len(sites) == len(set(sites)), f"Research overlap in {enabled}"
        names = {r.findtext("defName") for r in available}.union(*(vanilla[d] for d in enabled))
        additions = [d for d in list(research.values()) + list(buildings.values()) if d.get("MayRequire") in packages]
        assert len(additions) == 4 * biotech + 2 * royalty
        for d in additions:
            for tag in ("researchPrerequisites", "prerequisites", "hiddenPrerequisites"):
                for node in d.findall(tag + "/li"):
                    assert node.text in names, f"{enabled} unresolved research {node.text}"
        print("PASS", " + ".join(enabled), len(available), "research nodes,", len(additions) // 2, "new flowers")


if __name__ == "__main__":
    main()
