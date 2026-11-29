# Steam 创意工坊描述文案

> 本文件保存各模组的 Steam 页面描述，供之后修改时直接取用。
> 最后更新：2026-11-29

## 使用说明（重要）

| 位置 | 用途 | 格式 |
|---|---|---|
| `About/About.xml` 的 `<description>` | 游戏内「模组信息」面板显示；**Steam 上传时会自动填入页面描述** | 纯文本，不支持 BBCode |
| Steam 页面描述编辑器 | 玩家在创意工坊看到的页面 | 支持 BBCode，需手动粘贴 |

引擎源码依据：`Verse/ModMetaData.cs:697` → `GetWorkshopDescription() => Description`，即读取 `About.xml` 的 `<description>`。
引擎**完全不读取** `About/Describe.html`（全反编译代码搜索无此逻辑）。

**注意**：上传模组时若 `<description>` 有内容，会覆盖页面上手动写的描述。上传后需再手动粘一次 BBCode 版。

---

## [GZ]RimBotania（边缘植物魔法）

Steam ID：`3847812202`

### BBCode 版（粘贴到 Steam 页面）

```
把植物魔法（Botania）的灵感搬进环世界——一套独立于电网的魔力体系。

[h2]这是什么？[/h2]
不铺电缆、不烧燃料。采集神秘花，研磨魔力尘，锻造魔力钢，建起魔力池与产魔花，再用中继塔把魔力网络延伸到基地每个角落。灯、修复器、通量场、功能花，全都靠魔力驱动。

[h2]核心特性[/h2]
[list]
[*][b]独立魔力网络[/b]：与电力系统完全分离，断电不影响魔力设备
[*][b]8 色神秘花[/b]：白、橙、黄、青、紫、绿、红、黑，采集后可得对应花瓣
[*][b]三大花系[/b]：产能花、功能花、防御花
[*][b]产能花[/b]：火红莲、苦丽花、太阳花、夜颠茄、阿卡纳蔷薇、炉心蕙、启命英、造物花
[*][b]功能花[/b]：白雏菊、明心莲、噬草花、丰饶花、电暴花
[*][b]防御花炮塔[/b]：荆棘钟花、爆萼花、远古陨击花，各带专属部件，可发射魔力弹与召唤陨石
[*][b]魔力设施[/b]：魔力池、简易魔力池、魔力中继塔、魔力通量场、建筑恢复器、装备修复器、魔力地灯
[*][b]花药台与泰拉凝聚台[/b]：花药台合成花瓣类产物，泰拉凝聚台配凝聚基座锻造泰拉钢
[*][b]精灵之门[/b]：上梁、左立柱、右立柱三件套
[*][b]装备[/b]：元素剑 / 甲 / 头盔，泰拉刃 / 甲 / 头盔，盖亚甲 / 头盔
[*][b]法杖[/b]：森林法杖、狙击型、爆破型
[*][b]终局[/b]：盖亚核心、盖亚之魂蓝图、盖亚·世界之魂、盖亚传送门、盖亚造物
[/list]

[h2]科技线[/h2]
36 项研究，从神秘花卉起步，经魔力钢、魔力网络、法杖、精灵，到泰拉与盖亚。

[h2]前置条件[/h2]
[list]
[*][b]必需[/b]：Harmony
[*][b]游戏版本[/b]：RimWorld 1.7
[*][b]存档兼容[/b]：可安全加入现有存档；移除本模组会导致魔力相关建筑与物品丢失
[/list]

[h2]开发状态[/h2]
仍在持续开发中，核心玩法已完整可玩。

[h2]关于 AI[/h2]
开发过程中使用了 AI 辅助（代码、文案、贴图），所有内容均经人工审核与实测。

[h2]反馈[/h2]
遇到问题欢迎在评论区留言，也可以加 QQ 群：2598512497
附上日志能大幅提高排查效率：
[code]%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\Player.log[/code]

[h2]English[/h2]
A RimWorld mod inspired by Botania from Minecraft — a mana system independent of the power grid.

Gather mystic flowers, grind petals into mana powder, forge manasteel, build mana pools and generating flowers, then extend the network with relay towers. Lamps, menders, fluxfields and functional flowers all run on mana.

[b]Features[/b]
[list]
[*]Independent mana network, separate from electricity
[*]8 colors of mystic flowers: white, orange, yellow, cyan, purple, green, red, black
[*]Three flower lines: generating, functional, and defensive turrets
[*]Defensive turrets: thornbell, blastcalyx, ancient starfall — each with its own barrel part, firing mana bolts or calling down meteors
[*]Mana infrastructure: mana pool, simple mana pool, relay tower, fluxfield, structure mender, item mender, mana floor lamp
[*]Petal apothecary and terrasteel altar with pedestals
[*]Alfheim Gate: lintel plus left and right pillars
[*]Gear: elementium and terrasteel sword, armor and helmet; Gaia armor and helmet
[*]Wands: wand of the forest, sniper, blast
[*]Endgame: Gaia core, Gaia spirit blueprint, Gaia world soul, Gaia portal, Gaia spawnling
[/list]

[b]Research[/b]
36 projects, from mystic flowers through manasteel, mana network, wands and the Alfheim, to terrasteel and Gaia.

[b]Requirements[/b]
Harmony is required. RimWorld 1.7.

[b]Status[/b]
Actively developed. Core gameplay is complete and playable.

[b]Feedback[/b]
Questions or bug reports? Leave a comment or join our QQ group: 2598512497
Attaching your log file helps a lot:
[code]%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\Player.log[/code]
```

### 纯文本版（可写入 About.xml 的 `<description>`）

```
把植物魔法（Botania）的灵感搬进环世界——一套独立于电网的魔力体系。

不铺电缆、不烧燃料。采集神秘花，研磨魔力尘，锻造魔力钢，建起魔力池与产魔花，再用中继塔把魔力网络延伸到基地每个角落。灯、修复器、通量场、功能花，全都靠魔力驱动。

内容包括 36 项研究：8 色神秘花、产能花 8 种、功能花 5 种、防御花炮塔 3 种，以及魔力池、中继塔、通量场、花药台、泰拉凝聚台、精灵之门、元素与泰拉装备、三种森林法杖，到盖亚终局。

依赖：需要 Harmony。游戏版本 1.7。

A RimWorld mod inspired by Botania from Minecraft — a mana system independent of the power grid.

Gather mystic flowers, grind petals into mana powder, forge manasteel, build mana pools and generating flowers, then extend the network with relay towers. Lamps, menders, fluxfields and functional flowers all run on mana.

Includes 36 research projects: 8 colors of mystic flowers, 8 generating flowers, 5 functional flowers, 3 defensive turrets, plus mana pools, relay towers, fluxfields, the petal apothecary, terrasteel altar, Alfheim Gate, elementium and terrasteel gear, three wands of the forest, and the Gaia endgame.

Requires Harmony. RimWorld 1.7.
```

---

## [GZ]粮（Compressed Cookie）

Steam ID：`3585519217`

### BBCode 版（粘贴到 Steam 页面）

```
高性价比的压缩饼干，和节省空间的食物立方——用最少的材料养活最多的殖民者。

[h2]这是什么？[/h2]
两种极简食物。压缩饼干耐储存、能顶饿、吃了心情好；食物立方体积小、重量轻，既能直接吃，也能当烹饪原料。都在原版炉灶里做。

[h2]核心特性[/h2]
[list]
[*][b]压缩饼干[/b]：耐储存，劣化极慢；吃了有心情加成
[*][b]食物立方[/b]：分成素食与肉食两种，重量极轻，适合远征与航天
[*][b]可作原料[/b]：食物立方能直接丢进原版烹饪配方里
[*][b]多档批量制作[/b]：每种都有小批量与大批量配方，按需选择
[/list]

[h2]配方档位[/h2]
[table]
[tr][th]物品[/th][th]配方档位[/th][/tr]
[tr][td]压缩饼干[/td][td]x4 / x40 / x80[/td][/tr]
[tr][td]食物立方（素）[/td][td]x1 / x10 / x100[/td][/tr]
[tr][td]食物立方（肉）[/td][td]x1 / x10 / x100[/td][/tr]
[/table]

[h2]材料转化比[/h2]
[table]
[tr][th]物品[/th][th]单个所需营养[/th][th]单个价值[/th][th]重量[/th][/tr]
[tr][td]压缩饼干[/td][td]0.15[/td][td]15[/td][td]0.1[/td][/tr]
[tr][td]食物立方（素/肉）[/td][td]0.1[/td][td]1[/td][td]0.01[/td][/tr]
[/table]

[h2]前置条件[/h2]
[list]
[*][b]无前置模组[/b]，可独立运行
[*][b]游戏版本[/b]：RimWorld 1.6 / 1.7
[*][b]存档兼容[/b]：可安全加入现有存档；移除后相关物品会消失
[/list]

[h2]开发状态[/h2]
功能已完成并稳定，后续只做平衡微调。

[h2]English[/h2]
Cost-effective compressed cookies and space-saving food cubes — feed the most colonists with the least material.

[b]Features[/b]
[list]
[*][b]Compressed Cookie[/b]: extremely slow to deteriorate, gives a mood bonus when eaten
[*][b]Food Cube[/b]: vegetarian and meat variants, very light, ideal for caravans and space travel
[*][b]Cookable[/b]: food cubes work as ingredients in vanilla recipes
[*][b]Bulk recipes[/b]: small and large batch options for each item
[/list]

No dependencies. RimWorld 1.6 / 1.7.
```

---

## [GZ]CK Speed（未发布）

Steam ID：无（尚未上传）

### BBCode 版（粘贴到 Steam 页面）

```
吃压缩饼干，工作速度翻五倍——连你操控的机械体也一起加速。

[h2]这是什么？[/h2]
一个轻量的联动模组。食用 [GZ]粮 的压缩饼干后，殖民者获得工作速度加成；如果他操控着机械体，机械体也会同步加速。

[h2]核心特性[/h2]
[list]
[*][b]工作速度加成[/b]：吃压缩饼干后获得显著的工作速度提升
[*][b]机械体同步[/b]：有 Bond 关系的机械体同样受益
[*][b]持续时间[/b]：一天
[/list]

[h2]前置条件[/h2]
[list]
[*][b]必需[/b]：[GZ]粮（Compressed Cookie）
[*][b]游戏版本[/b]：RimWorld 1.6 / 1.7
[/list]

[h2]English[/h2]
Eat a compressed cookie and work five times faster — your mechanoids speed up too.

[b]Requires[/b] [GZ] Compressed Cookie. RimWorld 1.6 / 1.7.
```

---

## 待办

- [ ] 决定是否把「纯文本版」写入 `About.xml` 的 `<description>`
- [ ] 各模组 Steam 页面粘贴 BBCode 版
- [ ] CK Speed 上传创意工坊
