# -*- coding: utf-8 -*-
"""统计人类 BodyDef 里 depth == Outside 的部位数量（预兆树能吃几口）。"""
import io
import re
import sys

import xml.etree.ElementTree as ET

P = r"D:\SteamLibrary\steamapps\common\RimWorld\Data\Core\Defs\Bodies\Bodies_Humanlike.xml"


def walk(node, out, depth_inherit=None):
    """递归遍历 <li> 节点，收集 def / depth。"""
    for li in node.findall("li"):
        d = li.findtext("def")
        dep = li.findtext("depth")
        if dep is None:
            dep = depth_inherit
        if d:
            out.append((d, dep, li.findtext("customLabel")))
        sub = li.find("parts")
        if sub is not None:
            walk(sub, out, dep)


def main():
    t = io.open(P, encoding="utf-8").read()
    root = ET.fromstring(t)
    for bd in root.findall("BodyDef"):
        if bd.findtext("defName") != "Human":
            continue
        core = bd.find("corePart")
        core_def = core.findtext("def")
        core_depth = core.findtext("depth")
        parts = []
        ps = core.find("parts")
        if ps is not None:
            walk(ps, parts, core_depth)
        # 加核心部位自己
        parts.insert(0, (core_def, core_depth, None))

        outside = [x for x in parts if x[1] == "Outside"]
        inside = [x for x in parts if x[1] == "Inside"]

        print("人类 BodyDef 部位统计")
        print("  corePart = %s (depth=%s)" % (core_def, core_depth))
        print("  Outside 共 %d 个" % len(outside))
        for i in range(0, len(outside), 4):
            chunk = outside[i : i + 4]
            print("    " + ", ".join(
                (x[2] or x[0]) + ("" if x[1] == "Outside" else "") for x in chunk))
        print("  Inside  共 %d 个" % len(inside))

        # 预兆树的筛选：Outside && 非 corePart
        edible = [x for x in outside if x[0] != core_def]
        print()
        print("预兆树可吃的外部部位（Outside 且非 corePart）：%d 个" % len(edible))
        for x in edible:
            print("    - %s" % (x[2] or x[0]))
        return 0
    print("未找到 Human")
    return 1


if __name__ == "__main__":
    sys.exit(main())
