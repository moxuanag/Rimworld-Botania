# Changelog

本文件的格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，
版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)，具体判定见 [VERSIONING.md](VERSIONING.md)。

## [0.12.1] - 2026-12-30

> 分支测试版，尚未发布。已纳入第三轮实测反馈，待游戏内复测。

### 变更
- 建筑师菜单改用产魔花、功能花、防御花三张收纳卡。仅显示已解锁的花，按基础、进阶、终极排列。未解锁任何花的卡片隐藏。
- 精灵鹿法阵的水花换成魔法轰击，轰击贴图上移 1 格。重绘泰拉凝聚台、凝聚基座、精灵门上梁与左右立柱、精灵祭坛和泰拉祭坛。八色花瓣和魔力尘各重绘三档堆叠贴图。
- 12 月 31 日按反馈重绘精灵门。白色活木在门顶交织，金色鹿角托起精灵石英。更新开关图标和中英文说明，保留原有占地、门洞与配方。

### 平衡
- 盖亚的锐器、钝器、热能基础护甲从 60%、45%、50% 调至 75%、65%、60%。血量、护盾、阶段和破盾易伤不变。

### 修复
- 修复盖亚朝远处或斜向目标施放世界之跃、大地之怒和射线时出现的 `FromIntVec3 with bad offset` 报错。身体朝向最接近目标的方位，技能仍瞄准实际目标。
- 愈伤花按实际位置判断治疗范围，缺魔时也不会重复搬运圈内伤员。可用床位优先，送到睡位后安置入床。多花救援避开已有搬运目标、落点和人工救援预约。
- 造物花的材料菜单、数量窗口、检视栏与生产命令统一显示本次实际魔力总价。保留材料基础市值 × 数量 × 80 的扣费公式。

## [0.12.0] - 2026-12-28

> 2026-12-29 已纳入第二轮实测反馈，待游戏内复测。

### 新增
- 进阶产能花增加潮汐蕈、死眠兰（生物科技）和灵能蕊（皇权）。按实际入网量结算，研究、造价、范围和产量见 README。
- 阿尔夫海姆之鹿保留爆炸法阵，新增带范围预警的冲锋、冰浪与缠根。
- 新增开发者工具用的沙袋人偶。受到攻击时显示白色伤害数字，普通攻击不会移动人偶，技能仍可击退它。

### 变更
- 泰拉守望者改用泰拉铳、四次大剑斩击和后跳，替换原有三技能。体型、生命和基础护甲不变，武器仅供 Boss 使用。
- 重绘泰拉守望者、盖亚·世界之魂、荆棘花、荆棘钟花、四种秘药及秘药工作台。盖亚改用独立肩关节、胸核蓄力和定向射线，调整跳跃残影与地面特效位置。
- 阿尔夫海姆之鹿改为白鹿和大分叉角，盖亚造物改为长出根爪的种子。泰拉补上装甲靴，阴影体积由 (0.6, 0.8, 0.6) 调为 (0.78, 0.38, 0.5)。秘药工作台四个方向都能看见台面厚度，占地和工位不变。
- 产能花直接接入脚下的网络。移除旧版 6 格找池圈和进阶产能花的网络边线、未接入红框。保留实际作用范围、间距提示和检视中的联网状态。白雏菊只提示相邻八格的转化范围。
- 统一重绘 24 种花和四种秘药。秘药菜单使用单瓶图标，地面按堆叠量显示三档贴图。炮塔花和造物花的建造图标补齐花头或宝珠。

### 修复
- 阿尔夫海姆之鹿、泰拉守望者、盖亚和沙袋人偶的贴图统一下移 0.5 格，纵向偏移分别改为 0.18、0.01、1.08 和 -0.11 格。武器、施法部件、落点残影和人偶伤害数字随之对齐，地面判定不变。
- 校准荆棘钟花、爆萼花和远古陨击花的炮口烟雾与闪光，距中心分别为 0.43、0.844 和 1.841 格。射程和弹道不变。
- 修复远古陨击花放置预览每帧调用超限范围环的问题，补齐大圆闭合及建造时的死区提示。保留 500 格射程和 20 格死区。
- 修正陨石拖尾与下落方向错位的问题。石核居中，尾焰随下落角度转动，伤害和爆炸半径不变。
- 修复泰拉剑气按建筑耐久判定跳过生物的问题。继续排除使用者、己方目标及已死亡的生物。
- 精灵鹿法阵改由地图计时，补齐缺失贴图。切换地图或保存再读档不再依赖画面刷新来结算爆炸。
- 修正盖亚读档后技能冷却表越界、施法预警和落点丢失、击退距离异常及跳跃波及预警范围外目标的问题。
- 修正电暴花缓存和短路吸收、苦丽花结算与存档、启命英联网与细胞年龄。法杖射击失败时归还原支付方，猎人充能排除无法供魔的网络。
- 修复造物花、材料转化、精灵门与泰拉祭坛遇到并堆或没有落点时少料、多料或丢产物的问题。
- 修复 Windows 检出后部署脚本编码损坏，部署前备份原目录，并保留本地工坊绑定状态。

### 存档
- 存档：兼容。旧版未记录的苦丽花计数无法还原。旧版未保存预警区域的盖亚普通施法会取消，正在蓄力的世界之魂会重新预警。读入旧泰拉守望者时清除钢之壁残留效果。

## [0.11.0] - 2026-12-26

> 交接版：把 0.10.1 之后本地累积的 98 个提交推到 GitHub，供另一位模组制作者接手。
> 本版包含已实装内容，也明确列出**尚未完成的点**（见本小节末尾「未完成 / 待办」），请勿把待办当成已实现。

### 新增
- **秘药工作台与四种秘药**：3x1 可旋转工作台（四视角贴图、魔力钢材质、工位朝南）、
  疾风 / 秘法 / 狂怒 / 暗影四种 24 小时加成药剂，暗影药剂含半透明隐身效果。
- **三枚护符**：精灵 / 泰拉 / 盖亚护符，Boss 击杀掉落、不可交易、各带独特佩戴效果。
- **三个 Boss**：阿尔夫海姆之鹿、泰拉守望者、盖亚·世界之魂，含预警法阵与掉落链。
- **活石地板三种**、开发者工具、盖亚护盾气泡、装备态法杖充能等。
- 大量贴图重绘：魔力池、修复器、中继塔、通量场、材料堆叠档、护符图标、秘药台四视角等，
  全部按原版矢量画风与视角重做。

### 平衡
- **27 座建筑建材对齐原版工作台**，花瓣消耗减半；财富值按上轮成本法结果 ×1.5 向上取整到百位。
- **三把森林法杖**建材对齐原版同级武器，财富值向上取整到百位。
- **三枚护符**财富值除以 10 再向上取整到千位：15060 → 2000、30000 → 3000、60000 → 6000。

### 修复
- 秘药台占格、椅子图标朝向、drawSize 按格子几何反推（四视角围圈对齐）。
- 启动日志三处报错（贴图路径 / DrugPolicy 崩溃 / 阴影冲突）。
- 0.10.1 之后累计的多项配置、贴图与本地化修复，逐条见 git log `v0.10.1..HEAD`。

### 未完成 / 待办（交接给下一位模组制作者）
1. **「每条花线每个等级最少 4 朵花」尚未实装**。当前 9 个档位里 8 个不满 4 朵，共缺 21 朵。
   去重后的 21 朵点子、状态表与 DLC 联动条件记录在
   `_dev/Botania-docs/规格_每级四朵花补全.md`（该文件在开发工作区，不在本仓库内）。
2. **产能花进阶档三朵正在设计中、未写任何代码**：
   - 潮汐蕈：仿原版 `ToxifierGenerator`，缓慢污染周围土地以此代价持续产魔，半径内污染满即停摆；
   - 死眠兰：仅在 `Need_Deathrest.Deathresting` 的小人身边供魔；
   - 灵能蕊：扣 `CurrentPsyfocus` 换魔力（原版灵能转魔力）。
   三朵都必须有代价或特殊条件；数值待进游戏实测；研究坐标拟为 (1.80,4.20)/(0.90,4.80)/(1.80,4.80)。
   主人明确「无 DLC 也要有两朵花」这条直接不管，现在默认都有 DLC。
3. **甲/盔 6 件已不可制作**（元素甲/盔、泰拉甲/盔、盖亚甲/盔无 `recipeMaker`），
   因装备披挂贴图反复做不好而放弃，改走护符路线；护符 `costList` 目前仍保留但无配方。
4. **秘药工作台的描述文案与最终贴图不符**：描述仍写「三只小瓶、浸着花瓣的浅凹槽、黄铜蒸馏釜」，
   实际贴图是一小堆花瓣、3 件炼药工具、活木工作板与魔药锅。
5. **9 件顶级装备建材数量**曾提议上调（元素剑/甲/盔、泰拉刃/甲/盔、盖亚甲/盔），未实装。
6. **CHANGELOG / README 的旧数值口径**未逐项复核（README 仍写 36 项研究、84 种物品与建筑；
   实际为 36 项研究、116 个 ThingDef）。

### 存档
- 存档：兼容（新增 Def 与数值调整，未改存档格式）

## [0.10.1] - 2026-12-02

本轮是集中处理游玩反馈的一版：法杖从「能开火」修到「打得准、打得动、没魔会自己充」，
魔力网络清理从「一条都没清过」修到「范围内全清」，丰饶花补齐块堆与土壤两件事，
另加建造卡与两个转化面板的可用性修复。

### 新增
- **法杖没魔自动充能**（仅狩猎时触发）：小人正在狩猎、手里法杖付不起这一发、且未被征召时，
  放弃当前狩猎，走到最近的可用魔力池旁站定，充满后自动回去继续狩猎。带进度条（杖内魔力百分比），
  最长 2500 tick 防卡死。征召模式下保持原行为（改用近战钝击）。
  - 新增 `JobDef Botania_RechargeWand`、`JobDriver_RechargeWand`、`BotaniaJobDefOf`（缓存 JobDef 引用）。
  - 池子筛选：排除中继塔（只认 `CompManaStorage.IsPoolNode`）、魔力 > 0.01、且确实在有效网络里。
- **装备态法杖充能**：拿在手里的法杖也能从魔力网络充电。原实现依赖 `VerbsTick`，而法杖
  `tickerType=Normal`，`Pawn.Tick → EquipmentTrackerTick` 只对非 Normal 的装备调 `VerbsTick`，
  所以装备态 `CompTick` / `VerbTick` 都不执行、完全无法充能。现改由 `MapComponent_ManaNetwork`
  每 30 tick 遍历所有小人的装备，对挂 `CompManaWeapon` 的武器调 `PullFromSource`。
  速度与地面态一致（每秒 25 点，20 秒充满 500）。框架化处理，三把法杖自动全部生效。
- **三把法杖改用自定义 `DamageDef`**（原为 `Bullet` / `Bomb`，伤口显示「枪伤」）：

  | 法杖 | DamageDef | 伤口名 | hediff |
  |---|---|---|---|
  | 森林法杖 | `Botania_ManaDamage` | 魔力损伤 | Cut |
  | 狙击法杖 | `Botania_PiercingManaDamage` | 贯穿性魔力损伤 | Stab |
  | 爆裂法杖 | `Botania_BlastManaDamage` | 爆裂魔力损伤 | Shredded |

  结构照原版 `Damages_RangedWeapon.xml` 的 Bullet，hediff 复用原版（自定义 HediffDef 要配
  stages 与贴图，收益不抵成本；伤口显示名由 `DamageDef.label` 决定，复用 hediff 不影响玩家看到的中文）。
- **丰饶花：移出块堆**。遍历本花半径内的块堆（按 `thingCategories` 含 `ThingCategoryDefOf.Chunks` 认，
  块堆是 Item 不是 Building），搬到半径外最近的可站格，让玩家还能捡到。全图找不到才退化为任意可站格。
  搬迁用 `DeSpawn` + `GenPlace.TryPlaceThing`，不直接改 `Position`（直接改不更新 thingGrid/region，会留幽灵引用）。
  每次结算最多挪 4 处，避免大半径花第一帧把全图块堆搬走造成卡顿。
- **丰饶花：改良土壤**。把范围内肥沃度低于肥沃泥土的地形逐格转成 `SoilRich`（fertility 1.40）。
  - 三档速度（用户指定）：一级 **24 小时/格**、二级 **12 小时/格**、三级 **0.5 小时/格**。档位复用 `Tier` 属性。
  - 三道判据：①不是人造地板 ②不是水和冰 ③肥沃度低于肥沃泥土。
  - 由花向外一圈一圈逐格推进，每次只转一格。进度按秒累积并写入存档，读档接着走。
- **建造卡：取消卡与拆除卡**。植物魔法建造分类补上 `specialDesignatorClasses`
  （`Designator_Cancel` + `Designator_Deconstruct`）。这两张卡不是 `Designator_Build`，
  不会被 ThingDef 扫描自动加进来，必须显式列出。与原版所有建筑类分类（Production / Furniture /
  Power / Security / Misc / Joy / Ship / Temperature）保持一致。
- **精灵门面板显示转换表**。选中后检查面板列出全部配方，例如：
  `活木 ×4 → 梦木（200 魔力 · 10 秒）`、`任意花瓣 ×2 → 精灵之尘（100 魔力 · 5 秒）`。
  数值全部从 XML 的 `rules` 动态生成，改 XML 面板自动跟着变。
- **泰拉凝聚台面板显示转换表**。`魔力钢锭 ×1 + 精灵石英 ×1 → 泰拉钢锭（20000 魔力 · 40 秒）`，
  数值读 `CompProperties` 字段，不写死文案。
- 新增翻译键：`Botania.GateCanConvert`、`Botania.GateAnyOfCategory`、`Botania.TerraAltarCanConvert`（中英双份）。

### 更改
- **法杖射程与连发**（用户指定）：

  | 法杖 | 射程 | 连发 | 每发魔力 | 杖内上限 |
  |---|---|---|---|---|
  | 森林法杖 | 30.9 → **31** | 新增 **2 连发**（间隔 10 tick） | 100 → 25 | 500 |
  | 狙击法杖 | 32.9 → **36** | 单发 | 60 → **50** | 800 |
  | 爆裂法杖 | 12.9 → **13** | 单发 | 60 → **50** | 700 |

  加连发的原因：原版突击步枪 warmup 1.0 / cd 1.70 / dmg 11 与森林法杖完全一致，但步枪是三连发；
  单发时森林法杖 DPS 只有步枪的 1/3（4.07 vs 12.2），比原版猎弓（4.86）还低——这就是
  「狩猎效率不如弓箭」的根因。
- **魔力尘与魔力钢锭改在花药台制作**。`Botania_MakeManaPowder` 与 `Botania_MakeManasteel`
  的 `recipeUsers` 从原版工作台迁到 `Botania_PetalApothecary`。花药台现有 9 个配方
  （7 条花瓣染色 + 研磨魔力尘 + 锻造魔力钢）。
- **花药台造价改为 75 任意石砖**，成品名「花药台」；**简易魔力池改为 75 原木**。
- **异色花瓣改为 20 白瓣 + 5 魔力尘 → 5 个**，不再走 C# 扣魔力，原版配方机制天然挡住白嫖。
- **白雏菊范围环 radius 1.0 → 1.5**。真实转化范围是 `OccupiedRect().ExpandedBy(1)` 的方形 8 格，
  而画环走 `GenDraw.DrawRadiusRing` 按欧氏距离筛格：上下左右距离 1.0、斜角 1.414，
  radius=1.0 只圈住 4 格。radius=1.5 同时覆盖 1.0 与 1.414，正好那 8 格。
- **5 处 `stuffAdjective` 改中文**（活木/活石/魔力钢/梦木/元素），修复成品显示英文材料名。
- **愈伤花三个搬运按钮补图标**，改用原版现成阵营图标（`ForColonists` / `ForSlaves` / `ForPrisoners`）。
- 新增 `Botania_UnfinishedWand` Def 与贴图，3 把法杖不再显示枪械图标。

### 修复
- **荆棘花完全不抽取魔力网络中的魔力**。`Pulse()` 里先算 `affordable = (mana + TotalAvailableMana) / manaPerTarget`，
  为 0 就直接 return，走不到 `TryPayMana`。而 `TotalAvailableMana` 用的 `ManaSourceUtil.AsSource`
  现在只认 `CompManaStorage`（中继塔已改为「纯网络扩展」，返回 null），所以花周围 8 格内没有魔力池
  建筑本体时求和恒为 0，网络里再满的魔力也抽不出来。现改为走 `Core.FindSource(0f)`（网络共享魔力池）。
- **魔力网络清理一条都没清过**（岩屑）。原代码有 `if (!map.areaManager.Home[cell]) continue;`。
  实测用户存档：地图 325×325，Home 区 `trueCount = 1529`（x 122..181 / z 168..212），
  存档里 `Filth_RubbleRock` 共 2012 处（x 77..324 / z 0..324），**落在 Home 区内的：0 处**。
  删掉居住区判定。
- **魔力网络清理跳过血迹**。这条限制是开发过程中自行加上的，用户从未要求。血迹本身就是 Filth，
  也带 Beauty 惩罚（-10 ~ -30）。现在 `CleanFilthInNetworks` 只保留一条判定：
  `if (t == null || t.Destroyed || !(t is Filth)) continue;`，范围内所有 Filth 一律清理
  （岩屑、血迹、灰尘、粪便、呕吐物、尸液……），物品 / 建筑 / 植物 / 尸体不会被碰到。
- **花药台无法工作、右键没有「优先制作」**。`WorkGiver_DoBill.ThingIsUsableBillGiver`
  只认 `fixedBillGiverDefs` 里列出的 Def。花药台是 `Building_WorkTable`（`IBillGiver`），
  但不在任何 `WorkGiverDef` 里。新增 `BotaniaDoBillsApothecary`
  （`giverClass = WorkGiver_DoBill`、`workType = Crafting`、`priorityInType = 90`、同石切台）。
- **狩猎时栈溢出崩溃**（Windows 事件日志 `0xc00000fd`）。给 `Verb_ManaBolt.Available()` 加的
  「魔力不足 → 返回 false」触发了引擎 toil 跳转递归：
  `JobDriver_Hunt` → `Toils_Jump.JumpIfTargetNotHittable` → `Verb.IsStillUsableBy` →
  `Available()` 恒 false → 跳回 `gotoCastPos` → `TryActuallyStartNextToil` 结尾同步 `ReadyForNextToil()`
  → 同一调用栈不断加深 → 栈耗尽。现 `Available()` 恢复原版语义（只调 `base.Available()`），
  魔力不足改在 `TryCastShot` 里返回 false 并 `EndCurrentJob(Incompletable)`，该路径不经过 toil 跳转。
- **开火失败弹窗刷屏**。改为检视面板显示 `Botania.WandLowMana`（中英）。
- **商人库存报错** `Tried to make non-trader-sellable thing for trader stock: Botania_GaiaSpirit`。
  根因是两个原版 API 的筛选条件不一致：`TechprintUtility.GetResearchProjectsNeedingTechprintsNow`
  只按 `TechprintCount != 0` 挑项目、完全不看 `tradeability`，挑出来再交给
  `StockGeneratorUtility.TryMakeForStockSingle`，后者一查 `TraderCanSell()` 不通过就 `Log.Error`。
  且 `StockGenerator_Techprints.GenerateThings` 里 `faction` 可能为 null（轨道商船），
  此时 `heldByFactionCategoryTags` 那条判断整条被跳过，靠 tag 挡不住。
  加 Harmony 补丁在源头过滤，把不可交易的 Techprint 从候选集摘掉。

### 内部
- **`deploy.ps1` 不再删掉 `PublishedFileId.txt`**。原脚本「清空整个 `Mods\[GZ]Botania` 再重建」，
  把游戏上传时写在 `About\` 下的工坊条目 ID 一并删了。引擎侧 `ModMetaData.cs:639-643` 读不到该文件时
  `publishedFileIdInt` 保持 `Invalid`，`Workshop.UploadButtonLabel()` 于是返回「上传到创意工坊」而非
  「更新到创意工坊」，点下去会**新建一个工坊条目**（地址随之改变）。现清空前先读出、清完再写回，
  并在源码 `About\` 下留一份作为双保险。写入必须纯数字、无 BOM、无换行（引擎用 `ulong.Parse` 严格解析）。
- **`deploy.ps1` 编码修正**。该文件是 UTF-16 LE with BOM，改写时若存成无 BOM 的 UTF-8，
  `powershell.exe` 5.1 会按 GBK 读，中文注释变乱码、`` `n `` 转义解析失败，脚本直接语法错误。
  已按原编码写回。
- **诊断日志**全部走 `BotaniaDebug.Log`，模组设置里的「输出调试日志」开关关闭时一行都不输出。

## [0.10.0] - 2026-11-29

### 新增
- **愈伤花（`Botania_HealingBloom`）**：功能花支线的新成员，**自动包扎 + 远程搬运 + 疗愈光环**。
  - 造价：绿色花瓣 ×4 + 魔力尘 ×4；工时 500，耐久 80，市值 210。研究前置「愈伤花研究」（1000 点，工业）。
  - **包扎**：半径 **5 格**内自动寻找需要处理的伤员，每人独立累积工作量，满 **600 tick** 结算一次。
    每次结算按「先重后轻」处理：修断肢 → 治伤疤 → 包扎伤口，每项每轮只做 1 个。
  - **包扎质量按等级对应原版药物**：1 级 = 无药（0.36）、2 级 = 草药（0.70）、3 级 = 工业药（1.00）。
  - **每轮伤口数按等级**：1 级每人 1 个、2 级 2 个、3 级 3 个。
  - **同时照顾人数按等级**：1 级 1 人、2 级 3 人、3 级 5 人。
  - **搬运**：伸出花托把倒地的人带回花旁——有床就放床上，没床就放在花旁。
    范围是**全图 + 居住区**（只搬居住区内的），**只要是倒地的都搬**，不看有没有伤口。
    不会搬已在任意愈伤花医疗范围内的人。按「殖民者 → 友军 → 敌军」排序，同级按剩余寿命最短优先。
    三个独立开关分别控制是否搬殖民者 / 友军 / 敌军；敌军搬来包扎后仍是敌人。
  - **疗愈光环**：半径 5 格内所有小人获得「疗愈光环」Hediff，**免疫获取速度 +10%、伤口恢复速度 +10%**。
    断魔立即移除光环。
  - **2 级追加治伤疤**：把永久性伤口（伤疤）治愈，消耗 500 魔力。
  - **3 级追加修断肢**：按 `BodyDef.AllParts` 定义顺序恢复缺失部位，消耗 2000 魔力。
  - 包扎时持续生成**绿色光点**；治伤疤 / 修断肢时生成**红色粒子**。
  - 等级随研究推进：基础功能花 = 1 级、进阶功能花 = 2 级、终极功能花 = 3 级。
- 新研究卡 `Botania_HealingBloomStudy`（**1000 点**，工业，前置基础功能花），坐标 **(5.50, 2.80)**，
  挂在嗜草花右侧。
- 新 Hediff `Botania_HealingAura`（疗愈光环）：`ImmunityGainSpeed +0.1`、`InjuryHealingFactor +0.1`。
- 新贴图：`Things/Building/Botania/HealingBloom`（128×128）、`Things/Mote/Botania/HealingScar`（64×64）。

### 更改
- **研究页左侧描述改为中文**：`ResearchTabDef` 的 `generalTitle` / `generalDescription` 原先是硬编码英文，
  中文玩家看到的研究页说明是英文；现已改为中文，英文玩家仍由 DefInjected 覆盖，显示不受影响。
- **愈伤花描述补风味句**：「她总是把最亮的那点光，留给别人身上最深的伤口。」

### 修复
- 修复愈伤花只治「可包扎伤口」、不治伤疤与旧断肢的问题。根因：筛选条件用了
  `Hediff.TendableNow()`，而它在第一行就排除 `IsPermanent()` 的伤口，`Hediff_MissingPart` 也只对
  新鲜断肢返回 true。现改为按等级判断「可包扎伤口 / 伤疤 / 断肢」三类。
- 修复伤口已被别处包完后，愈伤花不再搬运该倒地者的问题（原实现多加了「需要包扎」条件）。

### 内部
- **诊断日志**：愈伤花在「收集 / 结算 / 搬运 / 光环」四条路径上加了诊断输出，
  全部走 `BotaniaDebug.Log`，**模组设置里的「输出调试日志」开关关闭时一行都不输出**。
- **文档移出仓库**：`docs/` 与 `AGENTS.md` 移到仓库外的 `_dev/Botania-docs/`，仓库只保留
  `README.md` / `CHANGELOG.md` / `VERSIONING.md`。6 个已实装模块的规格文件整合进开发文档的 §16.5。
- 踩坑记录改写在 `AGENTS.md` 自己的「踩坑记录」章节，不再写进开发文档。

## [0.9.5] - 2026-11-29

### 更名与本地化
- **模组更名为 `[GZ]RimBotania`（边缘植物魔法）**：`packageId` 仍为 `gz.botania`，存档与依赖不受影响。
- **中文改为写入 Defs 默认值**：46 个 Def 文件共 305 条文案（label / description / jobString）内联中文化，
  中文玩家无需翻译文件即可看到完整中文；风味段逐字节保留。
- **补全英文翻译**：新建 11 个缺失的 DefInjected 类型目录（AbilityDef / DamageDef / ThoughtDef / TerrainDef 等），
  英文覆盖 166 个 Def、346 条文案，英文玩家不再看到中文兜底。
- 英文可见文案品牌词 `Botania` → `RimBotania`（`Botania_` 前缀的 defName 保持不变）。
- 重写 `About` 简介为中英双语精炼版本（不再罗列功能清单与数值）。
- 重画模组预览图（1024×1024），同时用作 Steam 创意工坊缩略图。
- 作者名 `GZ` → `鸽子`。

### 新增
- **造物花（`Botania_MatterFlower`）**：终极功能花档的第一朵真花，**手动消耗魔力造物**（不产魔、不作用范围）。
  - **7×7** 建筑，`PassThroughOnly`：小人可以直接从花上走过；贴图 `Things/Building/Botania/MatterFlower`。
  - 造价：**世界之魂 ×1 + 泰拉钢锭 ×35 + 元素锭 ×50 + 活石 ×32**；工时 5000。
  - 三个 Gizmo：**选择材料**（动态扫描材料类物品，按市值降序，排除食物 / 武器 / 护甲 / 家具 / 尸体）、
    **设置数量**（滑块 + 手填双向同步，1~75）、**生产**（完全手动，平时不耗魔）。
  - 造物代价 = **材料市值 × 数量 × 80**；魔力不足一分不扣，附近放不下则不产出、不扣魔力。
  - 花心持续生成向内汇聚的蓝色魔力 mote（花的固有表现，未选中也运行）。
  - 检视面板与信息卡显示当前材料 / 数量 / 本次消耗。
  - 存档键带 `botaniaMatter` 前缀（材料 + 数量）。
- 新研究卡 `Botania_MatterFlowerStudy`（**5000 点**，前置终极功能花，`Ultra`），坐标 **(4.6, 5.6)**；
  科技树 **35 → 36 节点**。终极功能花 `Botania_FuncUltimate` 由此从「空挂点」变成终阶真花的前置。

### 更改
- **魔力地灯并入「植物魔法」建造分类**（原继承自原版灯具的家具分类）。
- 造物花的粒子表现改为**按花分桶**：每朵花一份独立粒子表，多朵花同图或跨图时中央魔力球不再互相顶掉。

### 修复
- 修复多朵造物花共存时中央魔力球互相清除、闪烁的问题。

### 移除
- 删除无效配置 `particleIntervalTicks`（写了不生效，实际节流由代码常量控制）。
- 删除若干无引用的框架死代码（`DebugSkipCooldown`、`CompManaLamp.Lit` 等）。

### 备注（财富值特许例外）
- **造物花 `MarketValue = 100000` 是用户特许手填的固定值**，**刻意不走 §20 的成本法公式**
  （`MV = (Σ 材料MV × 数量 + 工作量 × 0.003) × K`），也不参与强度地板比较。
- 原因：这是「终局手动造物」的定位价，不是按材料反推的价格；用户明确要求手填 10 万。
- 以后调整造物花造价时**不要顺手用 §20 公式重算市值**（见 `docs/造物花规格.md` M1.6 / M9），
  要改就单独问用户。这条例外同时写进了 `docs/植物魔法开发文档.md` §20。

## [0.9.4] - 2026-11-28

### 新增
- **丰饶花（`Botania_FertilityFlower`）**：基础功能花档新增的功能花，替玩家照料范围内的空地。
  - 作物由玩家用按钮选定；成熟后自动收获，收成落在花脚下；别人种的作物熟透了也会收（完整流程见下方「编号扫描」）。
  - 速度与收成随研究成长：一档 **每株 15 秒 · 收成 ×0.5**，进阶功能花后 **8 秒 · ×1.0**，
    终极功能花后 **1 秒 · ×1.5**；作用半径同步 **5 → 6 → 7**。
  - 花瓣开销：自带绿色神秘花瓣仓（上限 75，小人自动搬运补货），**每 7 株耗 1 片**。
  - 进阶功能花后：每晚 0 点按半径内**成熟树**数量产出原木（每棵 3 个、最多 30 棵，
    同一棵树每夜只被一朵丰饶花计算）；不消耗魔力，但花必须在有魔力的网络里。
  - 终极功能花后：解锁「催熟」按钮——固定消耗 1000 魔力、3 秒冷却，
    把半径内**所有**作物推进一步，已经熟透的直接收获。
  - 检视面板与信息卡都会显示当前等级、每株耗时与收成系数。
- **丰饶花改成「编号扫描」工作制**（规格见 `docs/丰饶花扫描与种植规则.md`）：
  - 建造 / 重新安装 / 进阶与终极功能花研究完成时，按当前半径**编号**（上→下、左→右），种植按编号推进；
  - 每格短路判定：地形可种 → 无建筑 → 无树 → 无人工种植植物；任一不满足即标记「不可种」并跳过；
  - 全满足则割除该格植物（草 / 野花 / 灌木 / **野生作物**，有产出按档位系数折算）→ 同 tick 同格种下；
  - 一轮走完检查升级：升级则回扫「旧标记格 + 新增格」→ 重新编号 → 回主扫描；
  - 之后进入**弱扫描**：每 3 游戏小时（7500 tick）按编号逐格收，收完回头补种，补种后再回扫不可种格；
  - **任何**扫描判定失败的格子都会进入「不可种」标记（存档保存），种下即移除。
- **丰饶花新增「生成种植区」按钮**（规格见 `docs/丰饶花种植区生成规则.md`）：
  按当前有效范围生成一个 `Zone_Growing`，作物跟随本花当前选择；
  重复点击只补齐缺格；研究升级导致半径变大时**自动**把新增一圈补进本花区域；
  更换作物时**自动**同步本花区域的作物。不抢占、不修改、不删除玩家的其它区域。
- **研究完成赠花**：基础产能花 / 基础功能花 / 基础防御花 研究完成时，
  各送一朵火红莲 / 丰饶花 / 荆棘花，并附一封绿色信件。**老存档不补发**。
- 新研究卡 `Botania_FertilityFlowerStudy`（1000 点），前置基础功能花。

### 更改
- 科技树 **34 → 35 节点**。
- **明心莲**移到雷暴花下方（`4.6 / 4.8`），前置由基础功能花改为**进阶功能花**，点数 900 → **1200**。
- 三张基础档位卡点数统一下调为 **200**（基础产能花 900 / 基础功能花 500 / 基础防御花 600）。
- `Botania_FunctionalI` 的描述同步（现在开的是噬草花与丰饶花，不再是明心莲）。
- **所有花的描述改成叙事体**（23 条：产能花 7、功能花 3、防御花 4、白雏菊 1、野生神秘花 8）：
  写她的来历与动机，不再罗列机制与参数；数值（等级 / 每株耗时 / 收成系数）只出现在检视面板与信息卡。
  栽培白神秘花（`Botania_MysticFlower_WhiteGarden`）补上了原本缺失的描述。

### 修复
- **神秘花的描述与事实不符**：旧文案写「采下花瓣后植株还在，之后还能再采」，
  但 `PlantProperties.HarvestDestroys => harvestAfterGrowth <= 0`，而神秘花没有设置
  `harvestAfterGrowth`，**采完这一株就没了**。8 条中文 + 8 条英文一并改正，并删掉这类多余表述。
- **删除英文 `DefInjected` 里 3 条过期的 description 覆盖键**（`Thornbell` / `Blastcalyx` / `WhiteGarden`）：
  它们会盖掉 `Defs/` 内联英文，而且本身含「five petals / lone petal」这类违反文案规范的数值表述。
- **花瓣扣费顺序**：改为「付魔力成功后才扣花瓣」，避免魔力见底的那一瞬间白扣一片。
- **魔力池删掉黄色范围环**：黄圈原本画 6 格而它的真实网络半径是 7，长期不一致；现在只保留蓝色魔力网络圈。



<!-- release-notes-end -->

## [0.9.3] - 2026-11-27

本版把两条主线收口：**描述文案全部改成原版写法**（中文为主、零数值、研究卡单段无风味），
**魔力网络的生产与消费统一走网络**（中继塔延伸真正生效）。科技线定稿在 34 节点矩阵树。

### 新增

- **魔力池实时魔力条**：两个池子上方画出淡绿魔力条，储量一眼可见（`Building_ManaPool`）。
- **8 色神秘花野生生成**：白、橙、黄、青、紫、绿、红、黑各 0.01 权重进对应群系。
- **花药台** `Botania_PetalApothecary`：75 任意石砖，彩瓣靠「4 白瓣 + 2 染料」染。
- **魔力修复器、法杖三型、泰拉剑气技能**等 0.9.2 批次内容（详见下方小节）。

### 更改

- **科技线改为 34 节点矩阵树**：主线横排、花支线按 0.9 列距分三块，跨支线前置走 `hiddenPrerequisites`；
  坐标定稿在 `x 0~9.2 / y 0.8~6.2`。
- **描述文案全面重写**：物品 77 条 + 研究卡 34 条。中文是原文、英文是译文；功能段不写数值、
  也不写「一半 / 两倍」这类相对数值；物品风味段逐字节保留，研究卡改为单段无风味。
- **取魔口径统一走魔力网络**：产魔与耗魔都查「设备所在格的魔力网络」，中继塔延伸到的池子算数；
  不在网络覆盖内就不工作（以前耗魔侧只认半径内最近的池子）。
- **手持法杖**：网络优先，无网络时用杖内储能兜底；杖内余额有唯一扣减口。
- **魔力通量场**：改为从所在格网络取魔；贴图重绘（128×128、6 色，与中继塔同族配色）。
- **泰拉剑气**：每道 400 魔力，从持有者所在格的魔力网络抽，凑够才扣。

### 修复

- **23 条研究卡中文描述重复定义**：曾被同时写进主注入文件与分支注入文件，后加载者覆盖新文案（等于白改）；
  现按「Def 在哪个文件、描述就进对应 DefInjected」归位。
- **护甲/武器描述与 Def 不符**：泰拉甲注释曾称「达到或超过原版最好的甲」（实际 109/44/51，低于圣装 120/50/60）；
  武器表曾写「森林法杖 25 伤 / 穿透 1.5 / 射程 26」（实际 11 伤、无穿甲、射程 30.9）等，已全部按 Def 重核。
- **中继塔死文案**：删掉「中继缓冲 / 每跳损耗」两条不再使用的 Keyed 文案（中继已无 buffer、无 hop-loss）。
- **科技树旧坐标描述**：文档与 CHANGELOG 里残留的「11 行 y=0~10」写法与 XML 不符，已同步到现行坐标。

> 存档：兼容。未新增任何 Scribe 字段；换 `thingClass` 的两个魔力池沿用原 `CompManaStorage` 键。

<!-- release-notes-end -->
<!-- 上面这行是给 .github/workflows/release.yml 用的：Release 正文只取
     `## [版本号]` 到本标记之间的内容（摘要 + 新增/更改/修复），后面的历史明细不进 Release。
     以后每版都要在自己那节的末尾放一个同样的标记。 -->

### 魔力网络：消费侧统一 + 池子魔力条 + 通量场重绘（2026-11-26）

- **消费侧取魔统一走网络**（行为变更）：`ManaDeviceCore.TryPay` / `TryPayUpTo` 改用
  `FindSource`（设备**所在格**的魔力网络），与产魔侧 `ManaProducerCore.SourceAt` 同口径。
  此前消费侧仍按「半径内最近的魔力池」取魔（花默认半径 8），与产魔侧不一致：
  中继塔延伸到的网络能产不能花。现在两边一致 —— **中继塔延伸有效，网络覆盖不到就停摆**。
  `CompProperties_ManaDevice.searchRadius` 仅为存档 / XML 兼容保留，不再参与取魔。
  - 老档影响：设备若原本靠「8 格内最近的池」工作、但所在格不在任何池 / 中继的覆盖圆内，
    更新后不再工作。这属于设计意图，不是 bug；把池子或中继挪近即可。
- **魔力池新增实时魔力条**：新增 `Building_ManaPool`，照原版 `Building_Battery` 的做法
  在建筑上方画 `GenDraw.FillableBarRequest`；填充**淡绿**、空槽暗绿灰；
  尺寸由 `def.size` 推导（1×1 = 0.70×0.22、3×3 = 2.10×0.34）。
  两个池（`Botania_ManaPoolSimple` / `Botania_ManaPool`）的 `thingClass` 指向它。
  **不新增任何存档字段**，老档直接加载。
- **魔力通量场贴图重绘**：128×128 RGBA、6 色、四边零外溢；复用 `ManaRelay` 的
  `#7C6042 / #604A34 / #96A5E8` 三色，与中继塔 / 简易池同一套画风。
- **文案同步**：通量场建筑描述、检视栏状态串（中英 Keyed）、`Botania_ManaGrid` 研究卡（中英）
  统一改成「从所在格魔力网络取魔」；并修正英文卡原先错称「解锁中继塔 + 转换线」
  （实际只解锁通量场，中继塔挂在 `Botania_ManaStorage`）。
- **护甲描述对齐**（数值未动）：泰拉甲注释改称「109/44/51，低于圣装 120/50/60」；
  文档内元素盔 62/25/29、泰拉盔 65/26/31、盖亚盔 86/36/43、盖亚甲 144/60/72 折算为真值，
  草案值加删除线。**未改动任何 `ArmorRating_*` 数值**。

### 描述文案改原版风格（2026-11-26）

- **中文为主语言**：中文先写成原文，英文是它的译文，两边语义一致。
- **不写数值，也不写相对数值**：伤害 / 射程 / 冷却 / 魔力消耗 / 容量 / 半径 / 时长 / 造价 /
  生命 / 市值 / 堆叠 / 美观一律不写；「产量是太阳花的一半」这类写法同样禁止，只做定性比较
  （「产量不如太阳花」）。参考原版 `Gun_AssaultRifle`：*"…good range, decent power, and good accuracy."*
- **物品 77 条**：中文功能段全部重写成原版腔调；**风味段（用户撰写）逐字节保留**，仍以空行分隔。
  英文同步改成「功能段 + 空行 + 英文风味段」两段式 —— 其中 68 条原本没有英文风味段，本次补译。
- **研究卡 34 条**：改为**单段**原版风格，**不带风味句**；删掉原有的第二段与
  `Full numbers and derivations: gameplay guide.` 尾句。
- **修掉 4 处措辞**：`Botania_Petal_Orange`「盖花」→「种花」；`Botania_GaiaPortal`
  「它伤不到」→「伤不到它」；`Botania_GaiaSpirit` 补「能」；
  `Botania_Gun_Thornbell` / `Botania_Gun_Blastcalyx`「不是谁都能拿的武器」→「不是能拿在手上的武器」。
- **顺手修掉一个重复定义 bug**：23 条研究卡描述曾被同时写进主注入文件与分支注入文件，
  后加载的分支会盖掉新文案（等于白改）。现按「Def 在哪个文件，描述就放进对应的那个
  DefInjected」归位，34 条各一份、无重复。
- **规范沉淀**：`AGENTS.md` 新增 §1.1「描述文案规范」（中文为主 / 零数值 / 禁相对数值 /
  风味段逐字节保留 / 研究卡例外 / 一个 Def 只能有一处描述）。

### 科技线 v2（2026-11-25）：34 节点矩阵树

> 本节**取代**下方的「0.9.3 批次 · 科技线重做」（三级核心 + 30 个平级节点）与 2026-11-24 的
> 「主干 12 + 三支线 21」。研究页以 34 节点矩阵树为准，完整分层树、矩阵排布与全表见开发文档 §4。

- **新增 8 个分层节点**：`Botania_GenBasic` 基础产能花 900、`Botania_GenAdvanced` 进阶产能花 800、
  `Botania_GenUltimate` 终极产能花 1200、`Botania_FuncAdvanced` 进阶功能花 800、
  `Botania_FuncUltimate` 终极功能花 1200、`Botania_DefAdvanced` 进阶防御花 1000、
  `Botania_DefAncient` 远古防御花 1500、`Botania_ManaLampStudy` 魔力家具 800。
  它们是**档位门**：本身不挂 Def，只当同类花的前置，把「这一档的花一起亮」变成一次明确的投资决定。
- **复用 7 个旧节点、改角色**：`Botania_FunctionalI`（功能花总览 → 基础功能花 500）、
  `Botania_DefenseFlowers`（防御花总览 → 基础防御花 600）、
  `Botania_ManaStorage`（魔力存储 1500 → 魔力网络 2000）、`Botania_ManaGrid`（魔力网络 1800 → 魔力应用 1200）、
  `Botania_Infusion`（魔力灌注 2400 → 精灵 3000）、`Botania_Mending`（魔力修补 1200 → 魔力修复器 1400）、
  `Botania_WandForms`（法杖改型 → 法杖 2000）。
- **删除 7 项**：`Botania_BasicMana`（内容并入「花圃工艺」：魔力尘配方 + 简易魔力池 + 白雏菊）、
  `Botania_PureDaisyStudy`、`Botania_Alfheim`、`Botania_Elementium`（精灵之门与元素装备并入「精灵」）、
  `Botania_StructureRepairerStudy`、`Botania_ItemRepairerStudy`（两项修复器研究并入「魔力修复器」），
  以及 **`Botania_GeneratingI`（被动产能花 400）**：这一层并入「基础产能花」（500 → **900**），
  太阳花 / 夜颠茄改为直接挂基础产能花、归基础层。
- **2026-11-25 二次定稿（矩阵式布局）**：研究页从「一条支线一竖列」改成矩阵。
  **2026-11-26 又压了一轮**（`c575023` 花 0.9 / 主线 1.5、`fab64eb` 块间隔 1.9），现行坐标范围是
  **x 0~9.2 / y 0.8~6.2** ——
  **主线横躺在 y=2.0**（7 个，间距 1.5），**魔导 2×2 贴在主线左上方 x=3.0 / 3.9、y=0.8 / 1.4**
  （4 个，因为引擎不允许负坐标，`ResearchProjectDef.cs:402` 会把负值判成「未设置」报错），
  **每条花支线占两行花、档位卡卡在两行中间 +0.3** ——
  基础层 2.8 / 3.1 / 3.4 共 11 个、进阶层 4.2 / 4.5 /（4.8 尚空）共 6 个、终极层 5.6 / 5.9 / 6.2 共 6 个；
  **x 段 = 支线**（产能 0~1.8、功能 3.7~5.5、防御 7.4~9.2、魔导 3.0 / 3.9），块与块的空档 1.9；
  节点数因此从 35 收到 **34**。逐点坐标见开发文档 §4.1，核对跑 `audit_research_layout.py`。
- **三朵花重新分级**：电暴花 → 挂「进阶功能花」、噬草花 → 挂「基础功能花」、
  荆棘花 → 挂「基础防御花」（荆棘花从功能花支线移进防御花支线）。
- **精灵灯改名**：物品 `Botania_PixieLamp` → `Botania_ManaLamp`，中文名「精灵灯」→「魔力灯」；
  研究节点同步改名 `Botania_PixieLampStudy` → `Botania_ManaLampStudy`（中文名仍是「魔力家具」），
  魔力灯改挂到它下面；组件类 `CompManaLamp`、贴图 `ManaLamp.png`、存档键 `botaniaManaLamp*`、
  检查键 `Botania.ManaLampOn/Off` 全部同步改名，市值不变。
- **跨支线锁**：进阶三档统一要「泰拉」、终极三档统一要「盖亚」——用魔导线
  （魔力钢 → 魔力网络 → 精灵 → 泰拉 → 盖亚）的进度给花线定价。

> **存档**：7 个被删的 defName 不再存在，老档里这 7 项的进度自动作废（读档不报错、其余节点照常）；
> 其余 26 个 defName 保号，已解锁的继续有效——但 `Botania_Mending` / `Botania_ManaStorage` /
> `Botania_ManaGrid` / `Botania_Infusion` 换了含义，老档可能因此提前拿到高级花，属已知取舍。
> 删掉 `Botania_GeneratingI` 的老档最直观：太阳花 / 夜颠茄要按新前置「花圃工艺 → 基础产能花」重点一遍。
### 新增

- **科技线：21 个花 / 器具研究项目** —— 产能花 10、功能花 7、防御花 4；每朵花一个 `ResearchProjectDef`，
  研究描述写它怎么工作 + 一句结论公式。研究页从 0.9.1 的 17 个节点变成 **33 项**（主干 12 + 三支线 21）。
- **神秘花方案 B**：野外只生成白色神秘花（权重 0.02），其余 7 色改为
  「白色花瓣 ×4 + 原版染料 ×2 → 对应色花瓣 ×1」的 7 条配方（手工点 / 裁缝台，需 `Botania_BasicMana`）。
- **白雏菊转化开关图标**：新增 `Textures/UI/Commands/Botania_DaisyToggle.png`（128×128），
  图标路径做成 `CompProperties_ManaTransmuter.toggleIcon` 字段；文案改 Keyed
  （`Botania.DaisyToggle.Label/.Desc`），中英双语。
- **法杖显示「还可发射 N 发」**：装备态 Gizmo 的魔力条下方常驻，按杖内储能与每发消耗实时计算。

### 平衡

- **护甲三套按原版锚点重排**（飞蝗 / 圣装为基准，头盔 = 身甲 × 0.6）：
  元素（飞蝗 ×1.2）锐 1.04 / 钝 0.42 / 热 0.49、质量 11；
  泰拉（飞蝗 ×1.25）1.09 / 0.44 / 0.51、质量 11；
  盖亚（圣装 ×1.2）1.44 / 0.60 / 0.72、质量 18。
- **三根法杖对齐原版**（原来全面偏高）：
  森林 射程 30.9 / 伤害 **11（单发）** / 预热 1.0 + 冷却 1.70；
  狙击 射程 32.9 / 伤害 30 / 预热 1.7 + 冷却 2.7；
  爆破 射程 12.9（偏差 1.9）/ 伤害 50、半径 1.9 / 预热 1.5 + 冷却 2.66。
- **荆棘花**：`damagePerPulse` 3 → 1，`workIntervalTicks` 60 → 90。
- **爆萼花**：攻击间隔 20s → 40s。
- **远古陨击花**：每发魔力 250 → 400，爆炸半径 7.45 → 9.5，攻击间隔 60 → 75s，
  陨石落速 1.2 → 0.7、下落 100~150 → 180~240 tick。

### 调整

- **科技线重构**：花从主干拆成三条支线（产能花 / 功能花 / 防御花），每朵花一个研究项目；
  主干只留 12 项机制、装备、结构、终局。坐标 y=0 产能 / y=1 功能 / y=2 防御，
  原装备线整体下移（y=4/5），`Botania_Garden` 落到 (2,3)。详见开发文档 §4 / §19.21。
- **爆萼花改 2×2**：贴图 256、`turretTopDrawSize 2`、炮口偏移 1.0、HP 180、造价 ×1.5。
- **远古陨击花改 5×5**：贴图 512、`turretTopDrawSize 5`、炮口偏移 4.0、HP 330、
  造价 ×2.5、combatPower 620。
- **建筑师菜单**：只保留「产魔花」「防御花」两个折叠分组，建筑 / 生产建筑 / 功能花改为平铺
  （uiOrder 2901~2906 / 3000~3006 / 3100）。
- **研究描述与中文注入**：四个研究 XML 全部重写 `description`，三份中文注入同步；
  17 个花 / 器具建筑的 `researchPrerequisites` 改指新节点。

### 删除

- 删除泰拉碎岩镐 `Botania_TerrasteelPick`、水晶弓 `Botania_CrystalBow`、水晶箭 `Botania_CrystalArrow`
  （Def + 3 张贴图 + 6 行中文），以及随镐失效的孤儿 Hediff `Botania_TerrasteelHaste`；
  About 简介与泰拉钢研究描述同步去掉镐相关表述。

> **存档**：兼容（只删物品、换数值、加研究）。但**个别旧研究换了含义**
> （`Botania_GeneratingII` = 炉心蕙、`Botania_DefenseI/II/III` = 三朵防御花、`Botania_Mending` 移进功能花支线），
> 老档已解锁的旧节点仍然有效，其余花需要**补研究点**才能解锁。

### 0.9.3 批次（2026-11-25）：花药台 + 花瓣经济 + 科技线重做

> 本批的「科技线重做」**取代**本区块 2026-11-24 那条「科技线重构」（主干 12 + 三支线 21 的结构作废），
> 以本节为准。

#### 花药台

- **新增工作台 `Botania_PetalApothecary`（花药台 / petal apothecary）**：
  原版**任意 75 石砖**建造（`costStuffCount` 75 + `stuffCategories` Stony，照原版 `TableStonecutter` 写法，
  无 `costList`），市值 **515**（手定价：石砖市值近 0，交引擎推导只剩十几块）；
  `1×1`、`Building_WorkTable`、`ITab_Bills`、可连工具柜、可收纳。
- **承接 10 条配方**：森林法杖 3 把（原始 / 狙击型 / 爆破型）+ **7 条彩瓣染色**
  （白瓣 ×4 + 原版 Dye ×2 → 对应彩瓣 ×1，600 工作）；
  这 10 条配方的 `recipeUsers` 现在只有花药台（7 条染色此前挂在手工点 / 裁缝台）。
- **研究门 = 花圃工艺**（`researchPrerequisites` → `Botania_Garden`），与染色配方同一道门。
- 取代旧设计稿里的「花瓣祭坛」：一台石制工作台做完整套制花与染色，不再单开祭坛。

#### 花瓣经济

- **野生 8 色神秘花 `harvestYield` 4 → 1**：野外采集从「一次 4 片」降到「一次 1 片」，
  花瓣从白送变成要经营。
- **新增可播种「高产白神秘花」`Botania_MysticFlower_WhiteGarden`**：
  单株产 **5 片白花瓣**，`harvestAfterGrowth=0` —— **收割即销毁、必须重新播种**；
  研究门 = **神秘花卉**（`sowResearchPrerequisites` → `Botania_Flowers`），`sowTags` = Ground 才是「可播种」。
- 结果：白瓣靠种，其余 7 色只能靠「白瓣 4 + 原版 Dye 2 → 彩瓣 1」在花药台上染。

#### 科技线重做

- **三级核心**（全树唯一带前置的三项）：神秘花卉 **300** → 花圃工艺 **600** → 魔力 **900**。
  顺序按「先有花、再有台子、最后才有魔力」重排（花圃工艺 900 → 600，并提到魔力之前）。
- **其余 30 项研究清空前置**：整块删掉 `<prerequisites>`（不是清空成空 `<li>`），
  只保留点数、名字、描述与 `researchViewX/Y` 坐标，等后续重排先后关系。
- 坐标重排为六列：x=0~2 核心三级、x=3 产能花 10、x=4 功能花 7、x=5 魔导装备 6、x=6 防御花 4 + 网络/终局 3。
- 老档兼容：研究的 defName 一个没删，研究进度按 defName 存在 `ResearchManager` 里，新增结构不会让老档报错。

### 财富值（0.9.2 批次 ⑤）

- **定价改成成本法**：`MV = (Σ 材料MV×数量 + 工作量×0.003) × K`，K = 武器/护甲 3×、
  炮塔/建筑/花 2×、材料/植物 1×；材料阶梯手定价（白瓣 2.4 / 彩瓣 6 / 活木 6 / 活石 7 /
  魔力尘 12 / 梦木 10 / 精灵尘 16 / 精灵石英 20 / 魔力钢 34 / 元素锭 60 / 血肉之种 50 /
  泰拉钢 240 / 盖亚之魂 3000 / 盖亚核心 3000 不变）。
- **强度地板**：「数值高于原版的物品，价格必须高于原版」——`MV = max(成本法, 原版同类 × ≥1.5)`；
  8 项由地板定价：元素剑 3000、泰拉刃 3600、元素甲 2272、元素头盔 1363、
  泰拉甲 3000、泰拉头盔 1800、盖亚甲 4612、盖亚头盔 2767。
- **共写 67 个 Def 的 `MarketValue`**：材料 20、武器 5、护甲 6、炮塔 3、花 12、建筑 13、植物 8；
  `Botania_GaiaCore` 与两只盖亚生物维持原值（弹丸、炮塔枪、Mote、结构件不参与定价）。
- **泰拉钢锭 700 → 240**（盖亚之魂 1200 → 3000 同步重定），把远古陨击花从 42809 压到 12010、
  世界之种苗圃从 34408 压到 16608；后两者仍是全模组最贵的两件，属配方成本所致（详见开发文档 §20.6）。
- **新增审计脚本** `_dev/_botania-dev/balance_audit.py`：逐条比对 `price_table.json` 与 `Defs/` 的
  `<MarketValue>`（容差 0.01，缺值/不符即 FAIL），已接入 `scripts/check_all.py`（**6 项 → 7 项**）。

## [0.9.1] - 2026-11-24

### 平衡
- **炉心蕙（`Botania_FurnaceOrchid`）改为燃料驱动**：
  - 新增原版 `CompRefuelable`（木材 / 化学燃料 / 活木，容量 50），**没有燃料一分不产**；
  - 起温门槛 20°C → **40°C**，产量上限 90/s → **60/s**；
  - 1 单位燃料 = **2000 魔力**（火红莲是 3000），只按「真的送进池子」的量扣燃料；
  - 检视栏新增剩余燃料与预计可产出秒数，没燃料时直接写「罢工：没有燃料」。
  - 目的：堵住「可搬运蒸汽间歇泉 + 密闭房」的零成本挂机产魔；间歇泉现在只能帮你维持高温，
    想产魔必须烧燃料。

> 存档：兼容（新增组件与字段，旧档炉心蕙会以「无燃料」状态加载，加料即可恢复）。

## [0.8.3] - 2026-11-21

### 并入旧分支 `feat/life-orchid` 的生命兰花迭代
旧分支分叉于 10-24，之后独立迭代了 16 个提交但从未合入 main。
这次只移植「生命兰花 / 血肉之种」这条线，不动其余 183 个提交的历史。

- **启命英（生命兰花）**：重写细胞链条——
  - 血肉之种改为「细胞」：新增 `CompFleshSeedCell`（替代旧的 `CompFleshSeedSource`）
  - 选中细胞可看到**代数 / 年龄**，重开不重置年龄
  - 播种设计器并入原版「杂项」分类，不再自建分类
- **血肉核心**：屠宰台压制链路保留（产种子链路已在分支里回退），
  屠宰配方去掉研究门槛、材料 3 → 15、烹饪 10 级
- **血肉之种贴图**：按 RimWorld 风格加黑边重画
- **审计修复（两轮）**：
  - 蔷薇 hediff 泄漏、明心莲计费、启命英越界、苦丽花冷却
  - 法杖付款、修复器计费（含零钱结算）、中继互抽、通量场开关
  - 「恰好够用」判定、读档状态恢复、空源遮挡、年龄精度、莲交接
- 相关中文本地化与提示文案同步

> 说明：本次移植保留了 main 上已有的 183 个提交（Boss、技能、套装、开发者工具等），
> 只把旧分支里「main 还没有的」那部分代码补齐。

## [0.8.2] - 2026-11-21

### 盖亚 Boss
- **美术重做**：按「庄严巨树妖」方向重画本体三向贴图——
  树皮躯干、对称鹿角冠、面具化面部、苔藓披肩、胸口八角石框发光核心，
  底部改为零散光点表现**悬浮**；无腿无臂（手臂作为武器程序绘制），移动时上下浮动。
- **技能贴图全部重画**：火花、挥击弧光、地面裂纹、根须、冲击波、手臂，
  改为低饱和、贴近原版 Mote 的画法。
- **技能体系重做**（按阶段分配）：
  - 一阶段：根须缠绕 1 级 + 大地之怒
  - 二阶段：根须缠绕 2 级 + 大地之怒 + 魔力射线（射线只在此阶段）
  - 三阶段：世界之魂（一次）+ 根须缠绕 3 级 + 大地之怒
  - 世界之跃为独立技能，全阶段可用
- **根须缠绕重做**：15/12/9 秒冷却（荆棘消失后才计冷却）、5/4/3 秒前摇、
  半径 7/10/13 格、目标 3/5/7 个；先长矮藤蔓，5/4/3 秒后长成高大荆棘，
  定身 3/4/5 秒并造成 2/4/6 点腿脚切割伤害。
- **世界之跃**：技能形态（冷却 15 秒、30 格、5 秒前摇、落点残影、3×3 魔力爆炸）；
  兜底形态（卡住时 5 秒前摇后跳到敌人身后，并**沉默 5 秒**、身上变暗）。
- **魔力射线**：蓄力 5 秒 → 2.5 秒，二阶段权重减半。
- **修复卡住**：卡住时先检查自身格是否可走（不可走会挪出），
  再由近到远找真正可达的落点起路；新增 `[卡住明细]` 诊断日志。
- 修复跳斩自定义伤害导致的 `NullReferenceException`（DamageDef 缺 `<hediff>`）。

### 套装
- 新增 **泰拉之赐**：穿齐泰拉甲 + 头盔时移动速度 **+100%**，
  并且**每 2 秒治愈一整处伤口**。
- 盖亚之赐 / 泰拉之赐获得时**不再弹消息**（只在健康面板可见）。

### 开发者工具
- 新增「**生成植物魔法装备**」：开发者菜单「植物魔法」页 →
  弹出本模组武器/护甲列表 → 选中后左键点击地图即在该处生成（与原版 Spawn item 同流程）。
  全部文本走翻译系统，兼容 Dev In Your Language。

### 武器手感
- 三把森林法杖的开火后忙碌姿态统一压到 **0.5 秒**，
  并把差额补到前摇以保持 DPS 不变：
  基础 1.1+0.5、狙击 2.0+0.5、爆破 3.7+0.5（总循环 1.6 / 2.5 / 4.2 秒不变）。
- 爆破弹不再伤害发射者（避免贴脸自伤导致的僵直）。
- 水晶弓冷却 2.2 → 1.6 秒。

### 其它
- 盖亚造物：去掉靠近 Boss 时的随机游荡，追击半径 50 → 25 格。
- 仓库：源码与发布载荷分离（`_dev/Botania-src` 与 `Mods/[GZ]Botania`），
  新增 `deploy.ps1`；README 精简为模组介绍，详细玩法移到 `docs/玩法指南.md`。
- CI：PR 到 main 时自动跑版本号与 XML 检查。

## [0.9.0] - 2026-11-24

### 调整：远古陨击花改为 2×2 并重制贴图

- `size` (1,1) → **(2,2)**；`graphicData/drawSize` 同步 (2,2)；
  `turretTopDrawSize` 1 → **2**；`turretTopOffset` 设为 (0,0)（Vector2）；
  `muzzleForwardOffset` 0.7 → **1.6**（花喉离中心更远，炮口闪光外移）
- 贴图重制为 **256×256**：
  - `AncientStarfall_Base`：远古石板底座（八边形石板 + 石纹 + 苔藓 + 厚萼 + 中央花托带符文柱）
  - `AncientStarfall_Top`：居中盘心 + 三片厚唇 + 钢制喉口 + 魔力核心（朝东，旋转轴居中）
- 生成脚本 `_dev/_botania-dev/make_ancient_starfall_2x2.py`（含轴心/朝东/留边三条自检）
- 文档新增 §19.19.2

### 修复：爆炸视觉半径与伤害半径不一致（植物没了但敌人不掉血）

- 根因一：`explosionEffect GiantExplosion` 是**反物质弹（半径 14.9）**的超大火球，
  而我们的伤害半径只有 **7.45** —— 玩家看到 ~15 格的火球，实际只有 7.45 格会受伤。
  另外 DamageDef 缺 `explosionCellFleck` / 颜色 / `soundExplosion`，逐格视觉完全缺失。
- 修复：
  - `Botania_HeavyManaBomb` 补齐原版 `Bomb` 的爆炸表现字段
    （`explosionCellFleck BlastDry`、`explosionColorCenter/Edge`、`explosionHeatEnergyPerCell 5`、
    `soundExplosion Explosion_Bomb`、`corpseDamageFactor 0.5`、`explosionAffectOutsidePartsOnly false`、
    `combatLogRules Damage_Bomb`）
  - 删除 `GiantExplosion`：火球大小改由伤害半径铺出，**看到多大就打多大**
- 根因二（已修，补记录）：早期 `Botania_HeavyManaBomb` 用 `ParentName="BombSuper"` 导致整条
  DamageDef 加载失败（该 parent 没有 `Name=`），当时这发炮弹实际没有伤害类型
- 文档新增 §19.20 记录完整排查过程与验证方法（数格子）

### 调整：远古陨击花复用原版陨石（Skyfaller）机制

用户提醒「原版本来就有陨石」。确实有，而且比自定义高弧线炮弹更还原，已改成复用：

- 新增 `Botania_MeteorIncoming`（`ParentName="SkyfallerBase"`，与原版陨石事件同一套机制）
  - `<skyfaller>`：爆炸半径 **7.45**、伤害 **Botania_HeavyManaBomb（275）**、
    `speed 1.2`、`cameraShake 0.5`、`ticksToImpactRange 100~150`、落地音效与投影沿用原版
- 新增 `Source/Projectile_ManaMeteor.cs`：覆写 `Projectile.Launch`，
  用引擎算好的落点（**含 forcedMiss 散布**）调 `SkyfallerMaker.SpawnSkyfaller` 后销毁弹体
- 弹体 `Botania_Bullet_HeavyManaShell`：`thingClass` 改为该自定义类，`explosionRadius 0`（不自己炸）
- 新增陨石贴图 `Things/Skyfaller/Botania/Meteor`（128×128，四边留透明边距）
- 数值全部不变：伤害 275 / 半径 7.45 / 冷却 60s / 射程 500 / 死区 20 / 250 魔力

### 调整：远古陨击花改为「召唤陨石」攻击

- 投射物换成陨石表现：新贴图 `ManaMeteor`（燃烧岩块 + 熔岩裂纹 + 尾焰），
  `arcHeightFactor 0.8`（高弧线）、`spinRate 10`（翻滚）、`screenShakeFactor 2`（落地震屏）
- `speed` 保持 41：射程 500 时降到 26 会让飞行长达 30 秒，观感更差
- 伤害 275 / 爆炸半径 7.45 / 起火率 / 弹坑 / 冷却 60s / 射程 500 / 死区 20 / 每发 250 魔力：全部不变
- 中英文案同步：弹体「召唤陨石」，花与炮械描述改为「拽下陨石砸向目标」
- 文档新增 §19.19.1

### 修复：炮塔花缺魔空读秒 + 顶图朝向 90° 偏差；远古陨击花改名与死区

- **缺魔仍读秒**（用户实测）：`TryStartShootSomething` 非 virtual，预热在 `BeginBurst` 之前完成，
  导致「没魔力也读秒、读完不开火」。修法：`Building_ManaTurretGun.Tick` 覆写，
  缺魔时把 `burstWarmupTicksLeft` 清零（保留 currentTarget，所以转向照常）。
  三朵炮塔花共用该类，一次全部修好。
- **炮塔顶贴图朝向错了 90°**：按 `ArtworkRotation=-90` + Unity 旋转约定推导，
  顶图必须**朝东**而非朝北。三张顶图已顺时针旋转 90°，生成脚本同步（重生成不会退回）。
- **远古陨击花**（原「重型迫击炮花」）：
  - defName `Botania_HeavyMortarFlower` → `Botania_AncientStarfall`
  - 炮械 `Botania_Gun_AncientStarfall`；贴图 `AncientStarfall_Base/Top.png`
  - 中文名 **远古陨击花**，研究名「重型防御花」→「远古防御花」
  - 最小射程 29.9 → **20**（按要求缩减 1/3）
- `check_def_refs.py` 的轴心检查改为「垂直于炮口的轴必须居中」，适配朝东画的顶图

### 工程：一条命令交付检查 + 一条命令加物品/建筑

目标是让「不那么懂这个模组的模型」也能安全加内容，靠脚本护栏而不是记忆。

- **`scripts/check_all.py`：交付闸门（一条命令跑全部）**
  - `dotnet build` → validate_mod → check_comp_fields → check_xml_fields →
    check_def_refs → check_component_rules
  - 任何一项 FAIL 直接以非 0 退出，并明确打印「不许部署/提交」
- **`_dev/_botania-dev/scaffold_apply.py`：新增物品/建筑一条命令**
  - `scaffold_apply.py item Botania_XXX --label-zh ...` → Def + 占位贴图 + 中文 DefInjected
  - `scaffold_apply.py building Botania_XXX --group Botania_Buildings ...` → 额外带分类、造价、研究前置
  - 生成后**自动跑 check_all**；不通过就按报错改，不用记规矩
  - 内置护栏：defName 前缀/格式、重名检测、`--cost` 格式、材料名白名单、`--dry-run`
  - 开发中模板自身被 check_all 抓出过一个非法字段（`ai_combatTargeting`），已修
- **`docs/新增内容速查.md`**：一页纸流程（物品 / 建筑 / 花设备炮塔 / 交付 / 报错对照表 / 三个易犯错）
- AGENTS.md §7 改为「交付前只需 `check_all.py`；加物品建筑用 `scaffold_apply.py`」

### 修复：重型魔力战斗部 DamageDef 加载失败 + 新增引用检查脚本

- **报错**：`XML error: Could not find parent node named "BombSuper" for node "DamageDef"`
  - 根因：本引擎的 `ParentName` 只能指向 `Name=` 属性；原版 `BombSuper` 只有 `defName`，没有 `Name=`
  - 修复：`Botania_HeavyManaBomb` 改为**自包含**定义，把 BombSuper/Bomb 的字段抄全
    （workerClass / isExplosive / armorCategory / hediff Shredded / hediffSolid Crack /
    buildingDamageFactor / harmAllLayersUntilOutside 等），伤害仍是 275
- 新增 `_dev/_botania-dev/check_def_refs.py`：
  - 校验所有 `ParentName` 是否能在本模组或原版 Data 的 `Name=` 里找到（这条正好抓上面的 bug）
  - 校验 `turretGunDef` / `defaultProjectile` / `damageDef` / `hediff` / `mote` / 研究前置等引用是否存在
  - 检查炮塔顶贴图的**水平轴心**（偏了旋转就会左右漂）
- AGENTS.md：验证顺序加入该脚本，并新增「ParentName 只能指向 Name=」条款

### 调整：重型防御花研究坐标移回「花」分支（x6,y1）

原先放在 (6,4) 导致「进阶防御花(5,1)」与「盖亚(7,3)」两条长斜线横穿整棵研究树，观感乱。
研究树的 y 轴是分支而非进度，重型虽为后期解锁，分支归属仍是「花」，已移回 y=1，
使防御花线成为一条直线（功能花→防御花→进阶防御花→重型防御花），只保留一条到盖亚的短连线。

### 新增：防御花科技线 + 重型迫击炮花 + 三套贴图重做（2026-11-24）

- **科技线**（接现有树）：功能花+魔力存储 → 防御花(1500, x4,y1) → 进阶防御花(2500, x5,y1)
  → 与盖亚汇合 → 重型防御花(4000, x6,y4)
- **重型迫击炮花** `Botania_HeavyMortarFlower`：
  - 射程 500 / 最小 29.9（同原版迫击炮，全图）
  - 伤害 275、爆炸半径 7.45（= 反物质弹头 550 / 14.9 的一半）
  - 攻击间隔 **60 秒**，偏差 9，预热 4s，每发 250 魔力
  - 新增 `Botania_HeavyManaBomb`（DamageDef）/ 弹体 / 炮械 Def + 弹体贴图
- **贴图重做**：荆棘钟花＝花萼托座、爆萼花＝大王花（花喉朝北）、重型＝巨口；
  统一 128×128、圆心严格落在 (64,64)、顶部小于底座、2px 描边同色系
- 爆萼花射程 100 → **70**（最小射程 10 不变），引擎可完整绘制射程环

### 重构：魔力网络（一套范围 + 中继塔改纯扩展 + 边界显示）

- 新的「网络覆盖」模型取代旧的「池显示环 + 各设备 searchRadius」两套范围：
  - 魔力池半径 **7**、简易池 **4**、中继塔扩展半径 **11**
  - 连通判定：覆盖圆相交即相接（并查集），只有含魔力池的分量有效
  - 同一网络内的魔力池**共享**（等价一个大池）
  - 设备不再有自己的搜索半径；产魔花送魔、功能花取魔都只看「是否在网络覆盖内」
- **中继塔重写为纯网络扩展建筑**：删除容量/储魔/拉取/损耗；未连上时红圈 + 「无可用魔力网络」提示
- 选中网络节点时画**整片网络的边界**（只画边界、内部无线条），解决多圆交叉重叠的观感问题
- 老存档：旧中继塔内的 `mana` 读档后自动转入最近魔力池，不丢失
- 新增框架：`Framework/ManaNetwork.cs`、`MapComponent_ManaNetwork.cs`；
  `ManaDeviceCore.FindSource` / `ManaProducerCore.FindTarget` 改走网络（设备侧零改动）
- 移除各设备 XML 里的 `searchRadius` / `poolRadius` / `manaSearchRadius` 字段

### 框架：overlay 绘制抽成共用件 `BotaniaOverlays`

- 新增 `Source/Framework/OverlayUtil.cs`：`BotaniaOverlays.DrawRadiusRingSafe(center, radius)`
  - 半径 ≤ 引擎上限（`GenRadial.MaxRadialPatternRadius`，约 79 格）→ 用 `GenDraw.DrawRadiusRing`
  - 超限 → 128 段线段画圆，且**自动抬到 `AltitudeLayer.MetaOverlays`**（否则被地形盖住、视觉上等于没画）
- `Building_ManaTurretGun.DrawExtraSelectionOverlays()` 改为调用它，不再自己维护绘制细节
- 以后任何需要画大范围环的建筑（不止炮塔）直接复用，不必再踩半径上限 / 渲染高度这两个坑
- `AGENTS.md`：§1 与 §2 都登记该工具；删除「验证清单文件」的规定（用户认为多余），
  改为「需要用户验证的点直接在对话里列，踩过的坑必须写进文档」

### 修复：爆萼花选中看不到射程环（第二次）

- 现象：上一版修掉「每帧报错」后，射程环**仍然看不见**
- 根因：`GenDraw.DrawLineBetween(A, B, mat)` 不带 layer，线段贴在 y≈0 被地形盖住；
  原版强制目标线是显式把 y 设成 `AltitudeLayer.MetaOverlays.AltitudeFor()` 才可见
- 修复：改用 3 参重载 `DrawLineBetween(A, B, layer)`，线段抬到 MetaOverlays；分段数 96 → 128
- 流程改进：
  - 新增 `docs/游戏内验证清单.md`：所有「看得见的东西」必须登记，并写明 30 秒验证法
  - AGENTS.md 新增两条硬规则：视觉类改动必须进验证清单；画 overlay 前先抄原版调用

### 修复：炮塔花检视文案与大半径射程环报错；荆棘钟花调参

- **检视文案错误**（用户报「一直显示魔力充足，甚至不在魔力网络范围里」）
  - 根因：炮塔没有周期结算，`ManaDeviceCore.HasMana` 一直停在初始值 `true`
  - 修复：`CompManaTurret` 覆写 `CompInspectStringExtra()`，每次显示都实时调用 `HasEnoughManaForBurst()`
- **大半径射程环报错**（用户报「建造迫击炮花之后报错」）
  - 日志：`Cannot draw radius ring of radius 100: not enough squares in the precalculated list`
  - 根因：`GenDraw.DrawRadiusRing` 受 `GenRadial.MaxRadialPatternRadius`（约 79 格）限制
  - 修复：超过上限时改用 `DrawRingWithLines()`（96 段线段画圆），分三档处理不再报错
- **荆棘钟花调参**：射程 28.9 → **30**，攻击间隔 4.8s → **4s**
- 文档新增 §19.15.2 记录这两个坑

### 调整：爆萼花射程定为 100 / 最小射程 10 / 偏差 6

- 用户确认为「基地中远程压制」定位的折中方案（原版迫击炮射出程 500 / 死区 29.9 不适合基地防御）
- 攻击间隔保持 20s，无初始冷却
- 新增 `Building_ManaTurretGun.DrawExtraSelectionOverlays()`：
  引擎只画 < 90 格的射程环，射程 ≥ 90 时由本覆写补画外圈，避免玩家看不到射程

### 修复/调整：炮塔花的瞄准、范围与冷却（2026-11-23）

用户实测反馈，三处都是设计问题：

- **瞄准动作**：删掉 `TryFindNewTarget` 里的「缺魔不索敌」判断。
  原版炮塔靠 `CurrentTarget` 驱动顶部旋转，缺魔就不索敌会让炮塔完全不转向（看起来是死物）。
  现在缺魔只在 `BeginBurst` 拒绝发射，瞄准/预热/转向照常。
- **多余的黄圈**：删除炮塔花的 `CompProperties_RadiusRing` 与 `PlaceWorker_RadiusFromComp`。
  那是「魔力搜索半径」的可视化（黄色），属实现细节；引擎自己会画射程环（白色），叠在一起变两个圈。
- **爆萼花射程**：`range 500 → 45`、`minRange 29.9 → 10`、`forcedMissRadius 9 → 4`。
  原版 29.9 死区是为 500 格攻城炮设计，基地防御炮沿用它几乎无靶可打。
- **爆萼花冷却**：`turretBurstCooldownTime 14 → 20`（用户指定攻击间隔 20s），
  删除 `turretInitialCooldownTime 120`（造好即可用）。
- 文档新增 §19.15.1「射程设计」，记录两朵花的理论射程依据与「炮塔不要挂魔力环」的结论。

### 修复：炮塔花 Def 加载失败与 Mote 字段错误（2026-11-23）

用户日志报错，全部为本引擎与原版字段差异导致：

- `MoteProperties` 只有 `growthRate`，没有 `growRate` / `rotationRate`
  - `<growRate>` → `<growthRate>`，删除 `<rotationRate>`
- `BuildingProperties.turretTopOffset` 在本引擎是 **Vector2**，写 `(0,0,-0.05)` 三元组解析失败
  - 整个 `Buildings_Botania_TurretFlowers.xml` 的 def 加载异常，连带中文翻译注入报 4 个错误
  - 直接删除该字段（默认零偏移）
- `BuildingProperties` 没有 `ai_IsBuildingDestroyer`，已删除
- 新增校验脚本 `_dev/_botania-dev/check_xml_fields.py`：从 decomp 解析 `<building>` / `<mote>` 字段表，
  并检查 `Vector2` / `Vector3` 字段的元数，专抓这类「字段名/向量元数不匹配」的启动报错
- AGENTS.md：验证顺序加入该脚本，并新增「写 building/mote 前先查 decomp 字段表」条款

### 新增：建筑自带的开发调试按钮（选中时出现）

开发者模式（`Prefs.DevMode`）下，选中建筑会多出调试按钮，**框架级自动继承**：

- 全部耗魔设备（`CompManaDevice`）：**立刻结算一次**、**跳过冷却**
- 全部产魔花（`CompManaProducer`）：立刻结算一次、跳过冷却、灌满/清空缓存（缓冲式才有）
- **电暴花**：**注入短路能量（10 瓦日）** —— 不用等电网 Zzztt 就能验证吸收链路
- **魔力池**：灌满魔力 / +10000 魔力 / 清空魔力（文案改为走 Keyed）

新增内容只要继承框架，调试按钮自动获得；Keyed 中英各补 14 条。

### 新增：开发者测试工具（建筑/测试场景/魔力池）

- 「调试操作 → Botania」新增三项：
  - **生成植物魔法建筑**：按组件自动分类 `[产魔]/[耗魔]/[其它]`
  - **生成测试场景（建筑+满魔力池）**：一键生成建筑 + 旁边满魔力池，省掉手动摆池
  - **魔力池：注满 / 抽干**
- 分类按组件类型判断，新增内容自动归类；文字全部走 Translate（兼容 Dev In Your Language）

### 框架 S2 批量迁移（2026-11-23）

一次性迁移 5 个设备/花到框架（行为逐点保留，XML 字段同步改名）：

| 组件 | 类型 | XML 字段变化 |
|---|---|---|
| 明心莲 `CompManaClearMindLotus` | 消耗（覆写 SettleOnce） | `poolRadius` → `searchRadius` |
| 苦丽花 `CompManaBitterBloom` | 产魔 | `radius`→`workRadius`、`poolRadius`→`radius` |
| 阿卡纳蔷薇 `CompManaRosaArcana` | 产魔 | `radius`→`siphonRadius`、`poolRadius`→`radius` |
| 噬草花 `CompManaBlightEater` | 产魔 | `radius`→`plantRadius`、`poolRadius`→`radius`、`ticksBetweenMeals`→`settleIntervalTicks` |
| 荆棘花 `CompThornFlower` | 消耗（覆写 SettleOnce） | `sourceRadius`→`searchRadius`、`pulseTicks`→`workIntervalTicks` |

共同点：删除自建 tick 节流、自写找源/找池、无前缀存档键；改为基类调度 + `Core.FindSource` / `FindTarget`，
旧存档键以 `legacy*` 只读兼容；`check_comp_fields.py` 全绿。

### 框架 S2 续：修复器迁移 + 付款框架补强（2026-11-23）

- `ManaDeviceCore` 补强：
  - `SettleOnce()` 改为 `protected virtual`：允许设备覆写整套周期逻辑
  - 新增 `FindSource(needAtLeast)`：暴露取源能力，供需要自己控制付款/退款的设备使用
- 迁移**修复器 `CompManaRepairer`**（416 行）：
  - props 继承 `CompProperties_ManaDevice`；`manaSearchRadius`→`searchRadius`、`ticksPerCycle`→`workIntervalTicks`
  - comp 继承 `CompManaDevice`，删除自建 tick 累加与 CompTick，改覆写 `SettleOnce`
  - **完整保留老行为**：按实际可修点数计费、魔力不足按比例少修、多抽的零钱退回、可用模组设置关掉目标上限
  - 存档键 `manaRepairerEnabled` 保持不变

### 框架 S1.5 续：产魔钩子 + 火红莲迁移（2026-11-23）

- `CompManaProducer` 新增两个钩子：
  - `OnManaAccepted(acceptedMana)`：池子实际接收产物后回调（火红莲按接收量扣燃料）
  - `OnNoTarget()`：有产物但附近没有池子时回调（允许空烧燃料的花）
- 迁移**火红莲**：改用产魔框架，保留「按池子接收量扣燃料 / 无可选空烧」的老行为，166 → 168 行但去掉了自建节流与找池子
- 文档新增 §19.11「框架清单与分类」：底座 / 消耗框架 / 产能框架 / 横向规范 / 校验工具链 / 已迁移与待迁移

### 框架 S1.5：产魔框架 + 组合式付款（2026-11-23）

- 新增 `Source/Framework/ManaProducerCore.cs`
  - `CompProperties_ManaProducer` / `CompManaProducer`：找池子、缓冲、结算节流、存档、提示文案统一
  - 子类只写 `WantsProduce` / `ProducePerSettle` / `ExtraTick`
- 新增 `IManaDeviceConfig`：props 必须继承原版类型时（如 `CompProperties_Power`）也能复用付款核心
- 迁移**电暴花**（缓冲式）、**太阳花/夜颠茄**（无缓冲式）：行为与提示文案保持不变
- 迁移**通量场**：组合式示范（`CompPowerTrader` + `ManaDeviceCore`），旧存档键 `hasMana` 兼容
- 新增 Keyed：`Botania.ProducerWorking` / `ProducerNoPool` / `ProducerStored`（中英）
- 电暴花 Def：`poolRadius` → `radius`（并入产魔框架统一字段）
- 已知缺口记录：修复器需要「按量付款」，待下一步给核心加 `TryPayUpTo`

### 新增：精灵灯支持改灯光颜色

- 精灵灯的 `CompGlower` 打开 `colorPickerEnabled`，与原版灯完全一致：
  - 未研究 **「高级照明 / ColoredLights」**（原版科技，前置电力，300 点）时，按钮显示为灰色并提示需要该研究
  - 研究完成后可自由改色，并支持复制/粘贴颜色
- 灯光颜色随存档保存（`CompGlower` 自带的 `glowColorOverride`）

### 修复：精灵灯开关与灯光反向（S1 回归）

- 现象：先放灯后放魔力池 → 按钮显示「开」但灯不亮、提示无魔力；派小人关灯反而点亮；重装才恢复
- 根因：直接写 `CompFlickable.SwitchIsOn`，与 `wantSwitchOn` 脱钩（Gizmo 看 want，灯光看 actual）
- 修复：改为实现 `IThingGlower`，由引擎决定亮灭；不再操作 `CompFlickable`
- 同时修复调度相位 bug：`ticksAccum` + `IsHashIntervalTick` 双层节流可能永不触发 → 只保留一处时间比较
- 新增 `_dev/_botania-dev/check_component_rules.py` 静态检查（拦开关直写 / 双重节流 / PostSpawnSetup 结算）
- 文档新增 §19.7「组件交互铁律」，记录事故复盘与五条规则

### 设备框架 S1：`CompManaDevice`（2026-11-23）

把「找魔力源 → 凑够才扣 → 定时结算 → 断魔重试 → 存档」这段逻辑从 10 个文件里收进一套基类。

- 新增 `Source/Framework/ManaDeviceCore.cs`：
  - `CompProperties_ManaDevice`：统一配置（半径 / 每次付费 / 间隔 / 文案 key / 存档键前缀）
  - `ManaDeviceCore`：可组合进任何 Comp 的核心状态机
  - `CompManaDevice`：便捷基类，只需写 `WantsWork` + `DoWork`
- 首个迁移：**精灵灯**（127 行 → 96 行，业务只剩「拨开关」）
- **存档兼容**：沿用旧键 `botaniaPixieLampHasMana` / `botaniaPixieLampNextChargeTick`
- 新增 Keyed：`Botania.DeviceWorking` / `Botania.DeviceNoMana`（中英）
- 验证：`dotnet build` 0 错误；`validate_mod.py` 全部检查通过


### 新增（泰拉套装增益）
- **泰拉之赐**：同时穿着泰拉护甲 + 泰拉头盔时获得
  - **移动速度 +100%**（MoveSpeed +1.0）
  - **快速愈合**：每 2 秒治疗一处伤口（优先治疗最严重的非永久伤口，每次 2 点严重度）
  - 脱下任一件自动移除

### 变更（技能体系重做）
- **按阶段分配技能**：
  - 一阶段：根须缠绕 1 级 + 大地之怒
  - 二阶段：根须缠绕 2 级 + 魔力射线（射线只在此阶段出现）
  - 三阶段：世界之魂（一次）+ 根须缠绕 3 级 + 大地之怒
  - 世界之跃作为独立技能，所有阶段可用（冷却 15 秒）
- **魔力射线**：蓄力 5 秒 → **2.5 秒**；二阶段权重再减半（30 → 15）
- **根须缠绕重做**：
  - 15 / 12 / 9 秒冷却（荆棘消失后才开始计冷却）
  - 5 / 4 / 3 秒前摇，动作改为举武器过顶 + 绿色能量粒子旋转
  - 半径 7 / 10 / 13 格，最多 3 / 5 / 7 个敌方生物
  - 先长矮藤蔓，5 / 4 / 3 秒后长成高大荆棘
  - 定身 3 / 4 / 5 秒，对腿脚造成 2 / 4 / 6 点切割伤害
- **世界之跃**（两种形态）：
  - 技能形态：冷却 15 秒、射程 30 格、前摇 5 秒（武器旋转一周）、落点显示 Boss 残影，
    落地造成 3×3 范围 7 点魔力爆炸伤害
  - 兜底形态：卡住时使用，5 秒前摇后直接传送到目标身后，随后 **沉默 5 秒**
    （不能移动/攻击，身上变暗）

### 新增（世界之跃：突进改为技能）
- 突进不再是「静默瞬移」，改为正式技能 **世界之跃**：
  - 蓄力 **45 tick**，落点先出现 **Boss 半透明残影 + 落点圆圈**（绿色预警）
  - 落地时瞬移 + 冲击环 + 小范围 **12 钝伤 + 击退 2 格**
  - 日志：`施法：世界之跃 -> (x, z)`；期间 Boss 站立不动，像在蓄力
- 突进触发条件收紧：连续卡住 **8 次检测（约 16 秒）** 且**没有可破的墙**才会跃迁，
  跃迁后 **15 秒**内不再跃迁（之前是 5 次/6 秒，容易「稍远就跳」）

### 新增（Boss 表现升级）
- **手臂挥击动画**：Boss 现在始终有两条手臂（程序绘制，随施法进度摆动）。
  - 大地之怒：蓄力时**身体后仰 + 手臂后拉**，最后 20% 前冲挥出，命中后带回冲
  - 魔力射线：蓄力时**双臂前推**并轻微抖动
  - 世界之魂：蓄力时双臂缓慢高举摆动
  - 闲时：轻微呼吸式起伏
- **冲击波特效**：大地之怒命中后 18 tick 内朝施法方向扩散的绿色冲击环
- **阶段切换演出**：变换阶段时脚下扩散大环（90 tick）+ 18 颗火花 + 6 处地面裂纹
- **死亡演出**：Boss 死亡时 26 颗火花/裂纹向外炸开（尸体仍然不保留）
- 新增两张自制贴图：`Things/Mote/Botania/GaiaArm`、`GaiaShockwave`

## [0.8.1] - 2026-11-21

### 变更
- **制作台统一**：元素甲、元素头盔（原机械加工台）与盖亚甲、盖亚头盔（原精密装配台）
  全部改为在**锻造台 / 电力锻造台**制作；至此模组所有装备都能在这两台制作。
- **研磨魔力尘**补上电力锻造台（原先只有手工加工点 + 燃料锻造台）。
- **删除「盖亚小法杖」**物品与贴图：Boss 早已不再装备它（现在用种族自带的肢体攻击），
  该物品既无工作台可造也无实际用途，属于遗留空壳。

- **仓库布局调整**：源码仓库迁移到 `RimWorld\_dev\Botania-src`，
  `Mods\[GZ]Botania` 只保留游戏需要的发布载荷（About / Assemblies / Defs / Languages /
  Textures / Patches / LoadFolders.xml / LICENSE）。
  原因是创意工坊上传会把模组根目录**整个上传**，之前会把 `.git`、`Source`、`docs`
  一并传上去（33 MB → 现在 2.7 MB）。新增 `deploy.ps1` 一键编译并同步载荷。
- **README 精简**：README 只保留模组介绍、核心内容、安装与文档索引；
  物品/建筑/研究/玩法流程/数值总表等详细内容移到 [`docs/玩法指南.md`](docs/玩法指南.md)。

### 平衡与 AI
- **盖亚造物**行动逻辑与 Boss 对齐：优先攻击「野外可达」的敌对目标（小人与炮塔同优先级、
  就近选择）→ 目标都不可达时**砸墙破门** → 没有敌人时**回到 Boss 身边游荡**。
- 盖亚造物与 Boss 改用自定义常量思考树 `Botania_GaiaConstant`，
  去掉原版 `AnimalConstant` 里的「逃离敌人」，修复造物没有敌人时来回乱跑。
- Boss 与小人的目标优先级合并为一档：**谁近打谁**（不再固定小人优先）。
- 破墙搜索范围 12 → 24 格，且只拆朝目标方向的墙；破开后重新判定目标。

### 修复
- 修复 Boss 生成后原地不动：JobGiver 曾把「目标所在格」当作移动终点，该格永远被目标占着，
  导致 Goto 任务瞬间失败并无限重下。
- 修复只放根须缠绕不放大地之怒：扇形只有 60°，对角目标被判定为「不在扇形内」；
  现在改为 90° 楔形（正面 3 格、每远一格左右各 +1）+ 几何判定。
- 修复施法期间被误判为「卡住」导致放完根须后僵住。
- 修复苗圃 Def 因 `<br/>` 无法加载。

## [0.8.0] - 2026-11-21

### 新增
- **盖亚 Boss 事件链**：研究完泰拉钢后 3~5 天，天空砸下 **3×3 盖亚碎块**（蓝色信件通知）
  → 打碎后开出 **盖亚传送门**（3×3 可穿越）→ 派小人做「调查盖亚传送门」工作
  （归研究类，速度受智慧加成）→ 调查完成后开启 **3 波**进攻 → 清空后 Boss 出现。
  打不过可「停止仪式（投降）」：召唤物连同 Boss 一起被收回，传送门黯淡，1 天后可重新调查。
- **盖亚·世界之魂（Boss）**：体型 4 / 血量 healthScale 52 / 护甲 锐 0.60 钝 0.45 热 0.50，
  使用独立种族与独立阵营「盖亚」（隐藏、永久敌对、代码层强制敌对、不可收服），
  不再借用机械族模板，也不会出现驯服/狩猎按钮。
- **护盾系统**：300 / 400 / 500（按阶段），有盾时受击只吃 20% 伤害并有护盾气泡；
  破盾后瘫痪 20 秒（受到 150% 伤害），瘫痪结束护盾瞬满。
- **阶段机制**：血量 66% / 33% 触发蜕变——锁血 5 秒无敌 + 眩晕 + 护盾瞬满，并清除当前眩晕。
- **Boss 技能**（默认无冷却，节奏由施法时间与随机规则决定）：
  大地之怒（90° 楔形，正面 3 格、每远一格左右各 +1，60 钝伤 + 击退）、
  根须缠绕（定身 3 秒 + 每 2 秒自然伤害，命中带根须贴图）、
  魔力射线（5 秒蓄力直线，40 热能 + 点燃）、
  召唤盖亚之种（阶段 II/III 各一次，召唤 3 只盖亚造物）、
  世界之魂（蓄力 20 秒、全程无敌、红区警示 + 墙后安全区，结束后一次性爆发 90 伤 + 2 秒眩晕）。
- **Boss 行为**：按原版突袭者思路选目标——「野外可达」的敌对目标就近攻击（小人与炮塔同优先级），
  全不可达时主动**破墙**（站到墙边后用大地之怒砸），破开后再重新判定；
  极端情况（无墙可破且寻路死锁）触发**突进**兜底。
- **盖亚造物**：Boss 召唤与传送门波次的小怪，取代原版炽蚕占位；
  自带思考树，只做「冲上去近战」，不吃不睡、非机械族。
- **世界之种苗圃**：造价 盖亚核心 1 + 泰拉钢锭 20 + 精灵尘 30，
  把范围内（半径 8）的泰拉钢护甲/头盔培育成盖亚护甲/头盔，优先转化殖民者身上穿着的，保留品质；
  转化清单写在 Def 里，便于以后扩展。
- **盖亚之赐（套装加成）**：同时穿盖亚甲 + 盖亚头盔自动获得——移速 +1.05、工作速度 +60%、
  免疫获得 +90%、受到伤害 −30%、锐/钝护甲各 +30%。
- **模组设置：输出调试日志**（默认关闭）。开启后才把 `[Botania]` 流程日志写进 Player.log。

### 变更
- Boss 死亡后**不再留下尸体**，掉落改为在 `Kill()` 中直接生成（盖亚核心、精灵尘、泰拉钢锭、蓝图）。
- 技能伤害现在可以对**建筑/炮塔**生效（Boss 具备拆家能力）。
- 版本号 0.7.1 → **0.8.0**。

### 修复
- 修复 Boss 读档时崩溃（`int[]` 不能用 `Scribe_Values`，改为 `List<int>` 并换存档键名）。
- 修复「Boss 生成后原地不动 / 只放根须缠绕」：目标格曾被设为目标本身所在格（永远站不上去）、
  大地之怒扇形只有 60° 导致对角线目标被排除。
- 修复苗圃 Def 因 `<br/>` 导致整条 ThingDef 加载失败。
- 修复 Boss 会被收服、会被击倒、会流血的问题（阵营强制、伤害落躯干、疼痛 0、不流血、倒地自动解除）。


### 修复
- **材料堆叠按原版做成「三档」**（游戏内实测 + 用户指正）：
  原版原木从头到尾就是「一根 → 两根 → 三根」，没有第四档。现在每种材料只出
  `X` / `X_a` / `X_b` 三张，多余的 `_c` 全部删除（17 种材料）。
  引擎按 `数量 / 堆叠上限` 的比例选档，75 上限时约 1~25 → 1 个、26~50 → 2 个、51~75 → 3 个。
- **堆叠里每个单位尺寸恒定**：三档都用同一个 62% 缩放，数量变多只靠**错位重叠**摆放，
  不再逐档缩小（原来 62/58/54/50% 会让同一材料在不同数量下像换了个物品）。
- **单个材料不再铺满整格**：62%，接近原版原木的占比。
- **活木 / 梦之木重画为单根原木**（原来是三根一捆，单个就显大）。
- **粉末 / 仙尘也改为三档叠放**（原来用体量增长 0.86/1.00/1.14，与原版不符）。
- **装备穿着图重做定位规则**（3 套 × 2 件 × 6 体型 = 108 张）：
  - 头盔不再偏大（宽度 40px → 32px）
  - 纤细身材不再被拉成三角（改等比缩放，不拉伸）
  - 护甲底部不再露出小人自己的身体（不再拿身体蒙版裁切画作）
- **左右移动时装备没有侧面**：东向原来是把南向水平镜像，正面画作翻过来还是正面。
  现在三套装备各生成了一张**真正的侧面画作**（`out/side/*_side.png`），
  东向用它、北向用正面压暗，不再镜像。
- **护甲不再包含手臂**：护甲轮廓改为按「躯干宽 = 肩宽 × 0.70」重建的多边形，
  天然不含手臂；画作再 cover 缩放裁进轮廓，不会变形也不会露身体。
  男子护甲宽度 63px → **38px**（旧图把袖子也算进去了）。
- **头盔尺寸重定**：不再参照旧贴图（旧图本身偏大），改按「头宽 = 躯干宽 × 0.68」
  直接从身体尺寸推算。男子头盔宽度 40px → **26px**，高 30px。
- **轮廓二值化**：缩放后对 alpha 做阈值处理，去掉 LANCZOS 留下的 2~3px 半透明晕圈
  （那圈毛边在游戏里会让装备看起来更大更糊）。
- **修启动误报**：日志里的 `找不到 StatDef MiningYield` 源于自检写在 `Mod` 构造函数里，
  那时 DefDatabase 还没装载。已移到 `[StaticConstructorOnStartup]`。

- 修复头盔穿着图文件名：引擎 `ApparelGraphicRecordGetter` 规定
  **Overhead 层（头盔）不拼体型**、**Shell 层（护甲）才拼 `_` + bodyType**。
  之前三顶盔都做成 18 张带体型的，引擎找不到就退回物品图标，
  表现为「头盔特别大、还很糊，改尺寸毫无效果」。现改为头盔 3 张、
  护甲 18 张，并删除 45 张无用文件。
- 护甲东向宽度系数 0.55 -> 0.90，修侧面盖不住身体。

- 穿着图改按游戏内实测几何生成：头盔中心 y=78（原来 y=42，高了 36px，所以"顶在头上"），
  护甲起点回到肩线 y=20（原来 y=44，所以肩部露出来）。数据来自引擎自己导出的原版贴图包围盒，
  见开发文档 §15.9。

- 穿着图改为「以原版铁甲（Cataphract）贴图为模板 + 程序化换色」：
  位置、轮廓、镂空与原版**完全一致**（alpha 逐像素相同），只重映射配色。
  彻底解决反复出现的「位置不对 / 覆盖不对 / 背面错」问题。
  - 泰拉钢：青绿；源质：粉紫；盖亚：墨绿金
  - 铁甲贴图是 256x256（DLC 双倍分辨率），成品比原来的 128 更清晰
- 开发工具：vision/recolor_from_vanilla.py（换色）、vision/preview_knight_based.py（与原版并排预览）。

- 修复头盔清晰度：原本头盔贴图是 128x128（护甲 256x256），
  图标又是把 54px 内容放大 2 倍做的，所以又小又糊。
  现在头盔贴图统一放大到 256x256（alpha 二值化回硬边，几何与原版 2 倍逐像素对应），
  图标改为 0.99 倍（几乎 1:1），不再二次放大。
- 头盔 `drawSize` 由 1.00 改为 **0.9**，与原版铁甲头盔一致
  （装甲原版就是默认 1.0，保持不变）。

- 穿着图最终方案：**以原版铁甲（Cataphract）贴图为底 + 染色底图后 img2img 重做材质花纹**。
  - 形状（alpha）始终取原版铁甲：经核对**不含手臂、不含小腿**，不会出现「盔甲包住手臂」
  - 颜色：先把底图染成目标色，再 img2img（strength 0.55、20 步、cfg 6.5）
    —— 直接拿灰色底图重绘实测饱和度只有 0.055，模型会把灰色带进结果
  - 三套：泰拉钢（青绿珐琅）/ 源质（粉紫晶体，已降饱和）/ 盖亚（黑铁金丝，已抬暗部）
  - 尺寸与原版一致：护甲 256x256、头盔 128x128、图标 64x64
- 记录一次严重返工：曾用「身体轮廓」当盔甲 alpha，导致手臂和腿被包进盔甲（已回滚）。
  结论：**盔甲形状不能用身体轮廓**，必须用原版铁甲 alpha。

### 设计决定
- **儿童不穿这三套装备**：只保留成人（`developmentalStageFilter` 保持原版默认）。
  儿童体型的 18 张穿着图保留在模组里，当前不会被绘制；将来若要放开，改一行即可。

### 平衡 / 配方调整
- 盖亚甲、盖亚头盔 → 改为在**精密装配台**（`FabricationBench`）制作
- 元素护甲、元素头盔 → 改为在**机械加工台**（`MachiningTable`）制作
- 制作清单排序重排、消除撞号：泰拉 350/351/352/353，盖亚 360/361
  （原来泰拉镐与盖亚甲同为 354，导致盖亚甲和盖亚头盔之间夹着泰拉镐）

### 新增
- **盖亚甲 / 盖亚头盔（`Botania_GaiaArmor` / `Botania_GaiaHelmet`）实装**：
  科技树终点「盖亚」的终局装备，研究前置 `Botania_Gaia`（需盖亚之魂蓝图）。
  - 盖亚甲：锐器 **140%** / 钝器 **70%** / 热能 **60%**，耐久 460，质量 8，
    移速 **−0.08**，绝缘 18/8，工作量 34000，工艺 9
  - 盖亚头盔：锐器 **84%** / 钝器 **42%** / 热能 **50%**，耐久 320，质量 3，绝缘 8/3，
    工作量 22000，工艺 9（甲盔比例 0.6，与前两套一致）
  - 用料：甲 = 1 泰拉钢锭 + 1 精灵石英 + 1 仙尘；盔 = 1 泰拉钢锭 + 1 仙尘
  - 制造地点：锻造台 / 电锻造台
- 数值口径说明：原计划盖亚甲 130%/65% 是在泰拉甲只有 110%/55% 时定的；
  泰拉甲本版提到 125%/62% 后，按原比例同步上移到 140%/70%，
  保持「Boss 奖励明显强于量产装备」的设计意图。文档已同步。

### 改进
- **材料图标改为原版堆叠画法**，共 72 张（18 种材料 × 4 档）。
  引擎（`Graphic_StackCount`）按**三态**取图，不是「几个就画几个」：
  - `X.png` → 堆叠 = 1 时显示，画 **1 个**
  - `X_a.png` → **中间组**（2 ~ 堆叠上限−1）时显示，画 **2 个并排**
  - `X_b.png` → 备用档，画 3 个金字塔
  - `X_c.png` → **满组**（数量 = 堆叠上限）时显示，画 **3 个金字塔**（下二上一）
- **全部贴图强制居中**：按不透明区域包围盒把几何中心对齐画布中心（校验误差 ≤2px）
- 单位素材换成新画风（256px 出图，压到 12 色 + 近黑勾边），堆叠由程序按排列合成，
  **不再让 AI 画「一堆」**——AI 无法保证每个单位形状一致
- 粉末/仙尘/盖亚之魂不做并排，改用体量增长（0.86 / 1.00 / 1.14）
- 原贴图备份到 `_dev\_botania-dev\backup\materials_20261103_165722\`（不在模组内）
- **装备物品图标改为由穿着图派生**（原版做法）：6 张（泰拉钢 / 元素 / 盖亚 的护甲与头盔），
  取 **Male 朝南**那张穿着图，裁到内容后等比放大到 92% 填满 128 图标，
  背包图标与穿在身上的披挂是同一件东西。旧图标备份在
  `_dev\_botania-dev\backup\apparel_icons_20261103_170701\`

### 平衡调整
- **泰拉甲提为毕业装备**（原先只是「略强于元素甲」的一档）：
  锐器 **110% → 125%**、钝器 **55% → 62%**、热能 **45% → 50%**、
  耐久 **360 → 400**、移速惩罚 **−0.12 → −0.10**、工作量 26000 → 30000
- **泰拉头盔同步**：锐器 **66% → 75%**、钝器 **33% → 37%**、热能 **35% → 40%**、
  耐久 **240 → 280**、工作量 18000 → 20000
- 依据：元素甲为 90%/45%/25%（元素头盔 54%/27%/20%），泰拉钢在科技树上位于元素之后、
  需要泰拉钢锭（精灵之门产物）才能制造，因此三项全部压过元素甲；
  锐器 125% / 钝器 62% 同时达到或超过原版最好的动力甲，热能补到 50% 以修正
  「元素甲热能只有 25%」的短板。头盔维持 0.6 的甲盔比例（元素套也是 0.6），不加移速惩罚。

### 文档

- 新增 `docs/盖亚Boss设计文档.md`：盖亚·世界之魂 Boss 的完整设计（未实现）。

### 文档 / 授权

- 许可证维持 **MIT** 不变（曾评估 CC BY-NC-SA 4.0，因 CC 不建议用于软件、
  且与后续可能的依赖存在兼容性问题，最终未采用）。
- 补充权利归属声明：Botania 原作归 Vazkii；`Botania_*Armor` / `Botania_*Helmet`
  穿着图基于 RimWorld 原版铁甲美术修改，版权归 Ludeon Studios，不在本项目授权范围内。
- 版本号 0.7.1 → **0.7.2**（About.xml）。

## [0.7.1] - 2026-11-03

美术资源重制：元素、泰拉钢、盖亚三套护甲与头盔的穿着贴图全部重画。

### 改进
- **三套装备的穿着贴图全部重制**，共 108 张（每套 6 体型 × 3 方向 = 18 张，
  护甲与头盔分别计算）：元素护甲/头盔、泰拉钢护甲/头盔、盖亚护甲/头盔
- **统一画风**：128×128、12 色平涂、近黑勾边 `#121016`，与 0.7.0 的原版风格对齐
  （原贴图边缘强度仅 3.4~4.4，是软边手绘；新贴图 24.6，为硬边）
- **体型一致性**：同一套装备在各体型上使用同一张画作，按体型宽度等比缩放，
  高度不足时只延展下摆，不再出现「胖子显示图案中间一块、瘦子只剩一条」
- **朝向处理**：南向原图、东向水平镜像、北向亮度 ×0.86
- 原贴图已备份到 `_dev\_botania-dev\backup\apparel_20261103_160407\`（不在模组内）

### 说明
- 盖亚护甲/头盔的 Def 尚未加入（等数值确定），36 张贴图已就位但暂未被任何
  `texPath` 引用，`validate_mod.py` 会给出「贴图未被使用」的提示，属预期
- 物品图标（`Botania_*Armor.png` 等 128×128）本轮未改动

## [0.7.0] - 2026-10-24

> 精灵之门已实机验证通过（2026-10-23）。元素装备、泰拉钢（凝聚台 / 泰拉刃与剑气 / 泰拉碎岩镐）
> 均已实机验证通过（2026-10-24）。

精灵材料的获取链。这一版把「魔力能换到什么」往前推了一格：
新增四种只能由精灵之门造出来的材料，以及一道用三件套拼起来、门洞能走人的门。

### 新增
- **精灵之门**（`Botania_Alfheim`，3500 点，前置「魔力灌注」）实装：
  - 结构是**三件套**：上梁 3×1 + 左柱 1×3 + 右柱 1×3，中间 3×2 真空地、小人能穿过去
  - **投料自动转化**：把材料丢进门洞，它从 8 格内的魔力池/中继塔抽魔力，转够时间吐出成品，
    **不需要派人干活**，也不用打开制造清单
  - **硬性要求魔力**：池子空就停在原地等、进度保留，绝不会「免魔慢速转化」——
    这一点和白雏菊刻意相反（白雏菊没魔力时降速免魔，是为了开局能起量）
  - **门框不完整不工作**：少一根柱子时完全不转，检视栏直接写「门框不完整」
  - 魔力在**完成那一刻**一次性扣，抽不满就还回去；中途搬走材料则进度作废
  - 建造：魔力钢 ×16 + 活木 ×20 + 活石 ×10 + 部件 ×2
    （**不含门自己产出的材料**，否则会「先有门才能建门」）
- **四种精灵材料**（Def + 贴图 + 中英文本地化）：

  | 产物 | 投入 | 魔力 | 耗时 |
  |---|---|---|---|
  | 梦木 ×1 | 活木 ×4 | 200 | 10 秒 |
  | 精灵石英 ×1 | 活石 ×4 | 200 | 10 秒 |
  | 精灵之尘 ×1 | 任意花瓣 ×2 | 100 | 5 秒 |
  | 元素锭 ×1 | 魔力钢 ×2 + 精灵之尘 ×1 | 300 | 30 秒 |

- **盖亚之魂**：蓝图物品，`stackLimit 1`、不可交易，带「解读蓝图」浮动菜单。
  它**不依赖皇权 DLC**：读出蓝图直接 `Find.ResearchManager.AddTechprints` 并给 500 智识经验；
  装了皇权就让位给原版科技蓝图流程（`CompTechprint`）
- 建材形容词本地化：`梦木` / `元素`（新建材都能砌墙，前缀不能是英文）


### 新增（2026-10-24 · 元素装备）
- **元素装备整项**（`Botania_Elementium`，3000 点，前置「精灵之门」）实装：
  - **元素剑**：切割 26 / 刺 22 / 柄 9，穿透 0.35，2.0 秒；元素锭 ×3 + 活木 ×2
  - **水晶弓**：16 伤害 / 射程 30 / 2.2 秒；弓内储 300 魔力、每发 20，
    用 `Verb_ManaBolt` + `CompManaWeapon`，**不耗箭**（弹丸 `Botania_CrystalArrow` 由弓自己凝出）；
    元素锭 ×3 + 活木 ×4
  - **元素甲**：锐器 0.90 / 钝器 0.45 / 耐热 0.25，覆盖躯干·颈·肩·臂·手·腿·足，移速 −0.10；
    元素锭 ×4 + 活木 ×2 + 精灵之尘 ×1
  - **元素头盔**：锐器 0.54 / 钝器 0.27，Overhead 层；元素锭 ×3 + 精灵之尘 ×1
  - **精灵灯**：不耗电的照明（半径 6），从 8 格内魔力源取 **1 魔力 / 60 秒**，
    断魔立刻熄灭、来魔自动亮回；2 精灵石英 + 1 精灵之尘 + 2 魔力钢
- **两件护甲的披挂图**：`wornGraphicPath` + 6 个体型 × 3 个方向 = 18 张
  （`_Male_north` 这种命名；西向由东向镜像，不用画）。
  引擎**不会**回落到无体型后缀的图，缺一张就在渲染那一帧报
  `Failed to find any textures at ..._Male`

### 修复（2026-10-24 · 送料时多人抢同一格刷红字）
- 实机日志：多个搬运工被派到**同一个落点格**，原版 `JobDriver_HaulToCell` 会预定目标格
  （`maxPawns = 1`），第二个必然 `Could not reserve ... for job HaulToCell`，小人站着不动还刷 Warning
- 落点规划加 `pawn.CanReserve(cell)`：每个小人挑自己预定得到的空位，台面外圈八格可并行送料
- 文档踩坑新增 #22（可达 ≠ 没被别人占）
- **实机验证通过（2026-10-24 20:05）**：玩家确认并行送料正常、日志不再报 `Could not reserve`

### 改进（2026-10-24 · 采矿效率上限自检）
- `BotaniaMod` 构造时读 `StatDef MiningYield` 的 `maxValue` 并打一行日志
  - 生效：`[Botania] 采矿效率上限已抬到 6.0（原版 1.25）：碎岩镐的矿物掉落 ×3 可正常生效。`
  - 未生效：`[Botania] MiningYield 上限仍是 1.25，补丁没生效…` 并在日志里警告
  - 目的：补丁是否真的打上，用日志确认，不再靠「掉落数量看着不对」来倒推

### 修复（2026-10-24 · 碎岩镐矿物掉落只有 ×1.25）
- **原因**：原版 `StatDef MiningYield` 带 `<maxValue>1.25</maxValue>`，装备的 `+2` 被硬顶
  - 实测：空手挖钢铁 36，装备后 50；`50 / 40 = 1.25`，正卡在上限
- **修法**：新增 `Patches/Botania_MiningYieldCap.xml`，把上限换成 6.0（600%）
  - 原版自身最高 1.13，永远碰不到新上限 → 不改原版平衡
  - 装备后采矿效率 300%，仍会被采矿技能与操作能力正常缩放
- 文档 §14 补「为什么 ×3 还要一个补丁」、测试清单注明 300%；新增踩坑 #26

### 修复（2026-10-24 · 碎岩镐整条 Def 加载失败）
- **原因**：给碎岩镐写了 `equippedStatFactors`，但 `Verse.ThingDef` 没有这个字段
  - 实机日志：`XML error: <equippedStatFactors> ... doesn't correspond to any field in type ThingDef`
  - 后果不是忽略字段，而是**整条 ThingDef 失败**：碎岩镐在游戏里根本不存在
- **修法**：移动速度 ×2 改走 Hediff
  - 新增 `HediffDef Botania_TerrasteelHaste`（`stages[].statFactors` → `MoveSpeed 2`）
  - 新增 `CompEquipHediff`：`Notify_Equipped` 挂、`Notify_Unequipped` 摘，
    `PostSpawnSetup` 与每 250 tick 兜底；碎岩镐加 `tickerType Normal`
  - 中文：泰拉疾行
- **防呆**（避免同类事故再发生）
  - 新工具 `_dev\_botania-dev\probe\TypeFields`：读 Assembly-CSharp.dll 元数据，列出任意类型的字段/方法（含继承字段）
  - 导出 `thingdef_fields.txt` 白名单（303 个字段）
  - 校验器新增 `check_thingdef_fields()`：ThingDef 里出现不认识的子元素直接报错，并提示相近字段名
  - 回归测试：注入 `equippedStatFactors` → `[X] ... 整条 Def 会加载失败`，恢复后通过

### 改动（2026-10-24 · 剑气改三格宽）
- **剑气宽度 1 格 → 3 格**（玩家要求），长度仍是 48 格
  - 每一步在「中心格 + 周围 8 格」里挑离轴线最近的三格，横向/斜向都是连续的一条带
    （不用固定垂直方向偏移，否则斜向会落到对角格、中间留缝）
  - 伤害按步数结算，同一横排三格同伤害，30 → 10 递减手感不变
  - 预览与结算仍共用 `TerraWavePath.Build`，形状完全一致
  - 几何离线验过：八个方向单连通、steps 1~48 无缺步，正对 144 格 / 斜向 131 格

### 改动（2026-10-24 · 剑气射程 ×4、碎岩镐改纯属性）
- **剑气射程 12 → 48 格**（玩家要求在当前距离上 ×4）
  - `AbilityDef` 的 `range` 与 `TerraWavePath.MaxCells` 同步改成 48，预览/结算仍然共用一份
  - 伤害仍是 30 → 10 线性递减，只是拉长
- **碎岩镐取消 3×3 同步采矿**（`CompTerraPick`、`tickerType`、相关 Keyed 文本一并删除），改为纯属性：
  - 挖掘速度 ×2（`MiningSpeed +1`）
  - 矿物掉落 ×3（`MiningYield +2`；原版规则：只影响资源块/深钻，**岩壁掉石块不翻倍**）
  - 移动速度 ×2（`MoveSpeed` 倍率 2）
  - 近战对齐**传奇玻璃钢战锤**：锤头 Blunt 30、柄 Poke 20、冷却 2.08 秒（基础值，品质再乘）

### 修复/改进（2026-10-24 · 剑气命中与预览、碎岩镐按百分比同步）
- **剑气命中规则改正**：只放过自己人、自家动物、自家建筑；中立/敌对的人、动物、建筑都吃伤害
  - 旧写法用 `Faction == caster.Faction` 间接判断，中立动物（无阵营）实测有漏；
    改成白名单：只有玩家阵营免伤，其余一律结算
- **剑气瞄准不再显示原版蓝色准星**，改画「12 格射程圈 + 剑气实际扫过的 12 格（落点单独标亮）」
  - 新 `Verb_TerraWave : Verb_CastAbility`，重写 `DrawHighlight` 且不调 base（会画准星且可能 NRE）
  - `Ability_TerraWave` 构造时补 `cast.ability = this`，避免 `Verb_CastAbility.OnGUI` 每帧 NRE
  - 预览与结算共用 `TerraWavePath.Cells`，不会出现「预览打到、实际没打到」
- **碎岩镐 3×3 改为按百分比同步**：中心 2000 耐久、外圈 400 耐久时，中心挖完那一刻外圈同时挖完
  - 旧实现按绝对伤害同步，400 的砂岩会先崩，不符合要求
  - 每格各自走原版销毁流程、各自掉落自己的产物
  - 开发者模式会打「挖穿 def（应掉 N）」与「实际掉落：产物 ×数量」两行日志，用于核对掉落数量

### 改进（2026-10-24 · 剑气免魔力 + 碎岩镐 3×3 采矿）
- **泰拉剑气不再消耗魔力**，只受 8 秒冷却限制
  - 原因：扣的是「附近魔力源」的魔力，而装备态没有魔力条显示，玩家只会觉得「按下去没反应」
  - 中文描述同步改为「冷却 8 秒，不耗魔力」，删除 `Botania.TerraWaveNoMana` 提示
- **泰拉碎岩镐改成 3×3 同步采矿**：装备后采矿时，正在挖的那格与周围八格同步掉耐久
  - 实现照抄中心格进度（每 15 tick 比对 `HitPoints` 差值，原样打到周围八格），
    不自己猜原版每击伤害，所以技能/速度/石种/难度变化都自动跟随
  - 中心格挖穿时把剩余耐久补给周围，做到「这格崩，周围一起崩」
  - 只对自然岩石与矿脉生效，不会啃玩家自己的墙
  - 必须写 `tickerType Normal`，否则物品 comp 永远不 tick

### 改进（2026-10-24 · 送料改走原版「搬运」工作）
- 送料不再是「按钮 → 手动插队」，而是**原版搬运工作里的一条正式工作**：
  `WorkGiver_TerraAltarDeliver` 挂在 `Hauling` 下，和「运材料给蓝图/框架」同类
  - 优先级 8，略低于运给蓝图（9），不抢工地供料
  - 交回的是原版 `JobDefOf.HaulToCell`（没有自定义 JobDriver）
  - 四角基座不齐时不送料；台面真缺料、有够得着的材料、有能站的落点才派活
- 台子上的开关改为「允许搬运工送料」，**默认开**；关掉即这条工作对它不成立
- 落点仍是台面外圈八格（中心留给成品）；`haulMode = ToCellNonStorage`
- 删除上一版的轮询派单代码与 4 个状态键（等闲着的搬运工/没有这种材料/已派取料）
- 校验器新增 WorkGiverDef 支持：`workType` 必须存在、`giverClass` 必须在原版或 DLL 里、
  中文本地化覆盖纳入统计（已用错误 workType 回归验证）

### 修复（2026-10-24 · 凝聚台自动搬运没反应）
- **开关点了但没人来搬**：第一版用 `curJob == null` 判「闲人」，而原版待命的小人挂着
  `Wait` / `Wait_Wander`，条件几乎永远不成立。改成「没有 job **或**只是在原地等待/闲逛」
- **材料被搬到台面正中心**：那是成品的产出格（`FinishIngot` 用 `CenterCell`），
  会把产出挤开。落点改成台面**外圈八格**里最空的一格
- `haulMode` 由 `ToCellStorage` 改为 `ToCellNonStorage`：台面不是储物区，
  按储物语义 driver 会要求「能存进去」而直接失败
- 开发者模式下派单会打一条日志（小人 → 材料 ×数量 → 落点），方便回报卡在哪一步

### 改进（2026-10-24 · 凝聚台自动搬运材料）
- 之前材料**只能玩家手动丢到台面上**，没有任何搬运机制。现在选中凝聚台多一个开关
  「**自动搬运材料**」（`Command_Toggle`，状态进存档）：
  - 缺料时挑一个**闲着的搬运工**（归「搬运」工作），排**原版** `JobDefOf.HaulToCell`：
    走到材料堆 → 抓缺口数量 → 放到台面中心
  - 不打断正在干活的小人（只挑手头没活的），派单限流 180 tick
  - 检视栏显示状态：等闲着的搬运工 / 已派去取料 / 殖民地里没有这种材料
  - 不写自定义 JobDef/JobDriver（本引擎那套不生效，见踩坑第 3 条）
- 按钮图标 `UI/Commands/Botania_HaulToAltar`（程序生成：木箱 + 落向台面的箭头）

### 改进（2026-10-24 · 凝聚台一键补齐基座）
- 选中泰拉凝聚台时多一个按钮「**补齐四角基座**」：点一下就在缺的角上直接放基座蓝图，
  不用自己去建造菜单翻、也不用对照格子
  - 已有基座 / 已有蓝图的角自动跳过；被别的东西占住或地形不允许的角计入「放不下」并提示
  - 四根都在时按钮变灰
  - 走的是 `Command_Action` + `GenConstruct.CanPlaceBlueprintAt` / `PlaceBlueprintForBuild`，
    没有自定义 Designator
- 按钮图标 `UI/Commands/Botania_PlacePedestals`（程序生成：矮基座 + 四角标记）

### 改进（2026-10-24 · 凝聚台四角提示）
- **放置蓝图 / 选中建筑时，直接画出四个基座该放的位置**，不用玩家自己数格子：
  - 放蓝图时：已有基座=绿、空位=天蓝、被别的建筑占住=橙
  - 选中已建成的凝聚台：已有=绿、缺=黄
  - 选中还没盖的凝聚台蓝图：四角全黄
- 三个入口共用 `TerraAltarCorners.Of(CellRect)` 一份几何；
  放置预览用 `PlaceWorker_TerraPedestals`，选中态挂在 `MapComponent_Rings`
  （与魔力池范围环同一套：建筑的 `Draw` 不一定调到 `Comp.PostDraw`）

### 修复（2026-10-24 · 凝聚台在建造菜单里搜不到）
- **根因**：`Botania_TerrasteelAltar` / `Botania_TerrasteelPedestal` 漏写 `<designationCategory>`。
  `BuildingBase` 不带这一项，漏了不会报错、生成物品也能刷出来，但建筑师菜单里**根本不存在**。
  两个都补上 `Misc`，并顺手补 `terrainAffordanceNeeded`（台面 Medium / 基座 Light）与
  `constructEffect`
- **注意**：建筑还要**研究完 `Botania_Terrasteel`** 才会出现在菜单里——原版行为是「没研究就不显示」，
  不是灰掉。想跳过研究测试，用开发者模式的「生成物品」
- 校验器新增 `check_architect_menu()`：可建造（有 `costList`）且 `thingClass` 是 `Building`
  的 ThingDef，沿 `ParentName` 继承链找不到 `designationCategory` 就直接 `fail`
  （已做回归测试：删掉这两行立刻报错，还原后通过）

### 修复（2026-10-24 · 泰拉钢首次进游戏的加载报错）
- **泰拉凝聚台整个没出现**：`<passability>Walkable</passability>`。
  引擎枚举 `Verse.Traversability` 只有 `Standable` / `PassThroughOnly` / `Impassable`，
  写错的表现是**整份 `Buildings_Botania_Terrasteel.xml` 不加载**（凝聚台与基座一起消失），
  并且本地化那边接着报 `Translation data for language Simplified Chinese has 2 errors`
  （`Botania_TerrasteelAltar` 的 label / description 找不到 Def）。改成 `Standable`
- **剑气报 `No Verse.KeyBindingDef named Misc13`**：`KeyBindingDefOf` 只预留 `Misc1`–`Misc12`，
  `Misc11/12` 已被绽花与就地转化占用。剑气**不再写 hotKey**，从技能栏点
- **凝聚基座报 `is minifiable but not in any thing category`**：可收纳建筑必须进分类树。
  凝聚台与基座都补了 `BotaniaBuildings`
- **校验器跟着出了三处改动**：
  - `ENUM_PASSABILITY` 换成本来就对的三值，未知值从 `warn` 升级为 `fail`
    （这次没拦住就是因为校验器清单里也写着 `Walkable`——用自己的错知识给自己盖章）；
  - 新增 `check_load_safety()`：`AbilityDef.hotKey` 必须在 `Misc1`–`Misc12` 内；
    有 `minifiedDef` 却没有任何（含继承的）`thingCategories` 直接 `fail`；
  - `ENUM_ALTITUDE` 旧清单同样是编的（`Mote` / `Carpet` 不存在），改成从原版全量 XML 扫出来的 25 个真值
- 以上两条新检查都做了**回归测试**（故意塞回 `Walkable` 与 `Misc13`，确认报错；再还原）

### 新增（2026-10-24 · 泰拉钢）
- **泰拉钢整项**（`Botania_Terrasteel`，4000 点，前置「精灵之门」）实装，研究项不再是占位：
  - **泰拉凝聚台**（`Botania_TerrasteelAltar`，3×3）：把**魔力钢锭 ×1 + 精灵石英 ×1**
    丢在台面上，从 8 格内的魔力源一次性抽 **20 000 魔力**，2 400 tick 后在台心长出泰拉钢锭。
    材料与魔力都在**开工时**扣，中途拆不掉、也不用派人干活
  - **凝聚基座**（`Botania_TerrasteelPedestal`，1×1）：立在 3×3 的四个对角格。
    **缺一根平台就不工作**，检视栏直接写还缺几根——不让玩家靠猜
  - **泰拉钢锭**：终局主料，`Graphic_StackCount`，市价 700；**1 锭 = 1 件装备**
  - **泰拉刃**：切割 30 / 刺 26 / 柄 10，穿透 0.45，2.0 秒；装备后获得「**泰拉剑气**」
  - **泰拉剑气**：身前 12 格直线，伤害 30 → 10 逐格递减，穿透 0.45，**抽 400 魔力**，
    冷却 8 秒；同阵营的小人与建筑不吃伤害
  - **泰拉甲**：锐器 **1.10** / 钝器 0.55 / 耐热 0.45，移速 −0.12；
    **泰拉头盔**：锐器 **0.66** / 钝器 0.33，`FullHead` + Overhead 层
  - **泰拉碎岩镐**：`equippedStatOffsets` 给 `MiningSpeed +0.5`（即采矿速度 ×1.5），
    兼作近战工具（刺 18 / 柄 8）
- **泰拉甲 / 泰拉头盔的披挂图**：6 体型 × 3 方向 = 18 张/件，与元素装备同一套几何、换泰拉钢配色
- **程序生成的三张贴图**：凝聚台（384×384，四角插槽 + 中央法力环）、凝聚基座、剑气技能图标
- 精灵之门的做法在这一项上延续：**结构不完整就不工作**，且状态全部写在检视栏里
- 不做**魔力玻璃钢**（玩家 2026-10-24 定）：精灵石英直接进泰拉钢配方，少一层中间材料

### 修复（2026-10-24 · 元素装备实测反馈）
- **元素头盔穿不上**：`bodyPartGroups` 写了 `Head`，而原版 `BodyPartGroupDef` 只有
  `UpperHead` / `FullHead`。引用解析失败后列表为空，物品能造、能看，但小人穿不上，
  只在日志里留一行 `Could not resolve cross-reference ... named Head`。改用 `FullHead`，
  并给校验器加了 `check_apparel_refs()`
- **两件护甲穿上没有外观**：补 `wornGraphicPath`，并按 6 体型 × 3 方向出满 18 张披挂图
  （第一版只画了三张无体型后缀的，实机报 `Failed to find any textures at ..._Male`；
  校验器已加 `check_worn_graphics()`）
- **水晶弓装备后没有魔力条、也没有「充能」按钮**：`CompManaWeapon` 的 Gizmo 走的是
  「物品自己的 Gizmo」，已装备物品要由 `CompEquippable.CompGetEquippedGizmosExtra()` 出口。
  改为 `<comps Inherit="False">` 整段接管 + `CompProperties_Equippable_Wand`（与法杖同一套）
- **精灵灯节奏**：建好立刻结算（不再先亮一会儿）；亮着 60 秒扣一次，熄了 5 秒后重试，
  池子搬过来几乎立刻亮

### 修复（2026-10-24 · 元素装备第二轮实测）
- **水晶箭朝向**：弹丸贴图基准方向是**北**，第一版画成朝东，飞到正东时被再转 90°，
  实机就是「箭头朝下平移」。改为朝北 + 左右对称
- **元素甲/盔披挂图重画**：4 倍超采样抗锯齿、甲片渐变 + 描边 + 高光 + 铆钉、
  布衣内衬、柔和投影；比例按工坊护甲贴图量出的身体轮廓对齐

### 修复（2026-10-24 · 精灵门开关图标）
- **精灵门开关 gizmo 没图标**：补 `Textures/UI/Commands/Botania_GateToggle.png`
  （128×128 透明底，程序生成的拱门 + 门洞青光），`Command_Toggle.icon` 用 `ContentFinder` 取

### 合并（2026-10-24 · 启命英）
- 并入茶叶的 `feat/life-orchid`：启命英（11×11 肉床上的生命游戏）+ 血肉之种 + 血肉床地形
  + 播种设计器 + 调试工具，全部走 `Patches/Botania_Anomaly.xml`，**没装异象 DLC 时不存在**
- 合并时修掉两处：
  - 血肉之种漏了 `MaxHitPoints`（原版 `ResourceBase` 只给 `useHitPoints=true`，不给血量，
    会报 ConfigError）→ 补 60
  - `DefInjected/RecipeDef` 被对方版本整体覆盖，丢了两条配方翻译 → 恢复
- 贴图生成脚本 `gen_life_orchid.py` / `gen_passive_flowers.py` 移到 `_dev`（模组里不留开发脚本）
- 随后又并入两笔收尾：产出 12 → 40 / 格（单代上限 600 → 900）、重开不刷新细胞寿命、
  启停按钮补图标（`UI/Icons/Botania/StartGenerations` / `PauseGenerations`）、播种分类中文化

### 已知问题
- 元素剑「命中 20% 追加 8 点伤害」的小精灵演出未做（需要近战命中钩子）

### 修复
- **建材前缀中英混排**：`Thing.LabelNoCount` 拼的是 `<stuff.LabelAsStuff> + def.label`，
  而 `LabelAsStuff` 直接返回 `stuffProps.stuffAdjective` 的**原文、不走翻译**，
  所以每个 stuffAdjective 都必须有自己的 DefInjected 键；校验器已加自动检查
- **不可通行且可建造的建筑 `fillPercent` 必须是 1**：门框最初沿用现有建筑的 0.5，
  实机报 `Config error in Botania_AlfheimGateLintel: impassable, player-buildable building
  that can be shot/seen over`；校验器已加 `check_impassable_fill()`
- **绕过皇权 DLC 的三处门**：`CompTechprint` 的浮动菜单、`ResearchManager.ApplyTechprint`、
  以及 `JobDriver_ApplyTechprint` 收尾播放的 `SoundDefOf.TechprintApplied`（该 SoundDef 只在皇权里定义，
  没有 DLC 时是 null，直接 NRE）

### 变更
- 精灵石英的输入最终定为 **活石 ×4**（原计划「玻璃 ×4」，但环世界根本没有玻璃这个物品）
- 元素锭比其它三种慢三倍（30 秒），因为它是元素装备的唯一主料

## [0.6.0] - 未发布

法杖改型与三朵进阶产能花。这一版第一次引入 Harmony 补丁。

### 新增
- **法杖改型**研究（`Botania_WandForms`，2000 点，前置「魔力网络」）实装，解锁两个改造配方
- **森林法杖·狙击型**：50 伤害 / 穿透 2.4 / 射程 40 / 预热 1.0 + 冷却 1.5 秒 / 命中率四档 85；
  杖内 800、每发 60；无耐久惩罚，但**不带法术**
- **森林法杖·爆破型**：子弹 40 + 落点十字爆炸 10 / 射程 16 / 预热 1.2 + 冷却 3.0 秒 /
  命中率 75·70·65·60；杖内 700、每发 60；**不带法术**
- 改造配方（工作台可用，消耗基础法杖，不可逆，改造后满蓄）：
  - 狙击型 = 森林法杖 ×1 + 25 活木 + 15 活石 + 20 魔力钢 + 2 零部件
  - 爆破型 = 森林法杖 ×1 + 15 活木 + 25 活石 + 20 魔力钢 + 4 零部件
- 新弹丸：**魔力长枪**（紫罗兰细针）、**魔力爆弹**（橙红火团）
- 自定义弹丸类 `Projectile_WandBlast`：命中后在落点生成 **5 格十字**爆炸，打空也炸，**会误伤友军与建筑**

- **炉心蕙**（furnace orchid）——只在封闭、有屋顶的房间里工作：
  - 产量 = `0.20 × (T − 20) × √A`，A 是这朵花分到的有效面积（房间面积 ÷ 花数，上限 150）
  - 每朵花要分到 **超过 11 格** 才启动（花自己那格不计入有效面积，所以 12 格房间正好能放 1 朵）
  - 产量硬上限 **90 魔力/秒**（= 3 座火红莲）：温度再高也不涨；12 格房在 150°C 正好封顶
  - 两朵花八邻接时不工作，放置阶段就会被挡住——留一格既是美观也是防火
  - 室温 **>150°C 开始掉 HP**（每高 1°C 每秒 0.04 HP），**≥195°C 起每秒 1% 概率自燃**
  - 露天、无屋顶或房间不封闭时魔力瞬间归零，选中等信息栏会写明原因
- **电暴花**（storm bloom）——监听电网短路（`ShortCircuitUtility.DoShortCircuit`）：
  - 短路发生时读取电网储能，按 **200 魔力/瓦日** 换算，附近 15 格内的花按就近顺序瓜分
  - 每朵花自己的缓存只有 **2400**，装满为止，之后每秒往最近的魔力池推
- **阿卡纳蔷薇**（rosa arcana）——抽附近小人的学习潜力：
  - 半径 8，每个「还有得学」的小人每秒产 6 魔力
  - 范围内小人获得 **灵思被引**（学习 ×0.5、心情 −2），离开范围自动消失
  - **全技能满级**的小人抽不出任何魔力
- 研究 **进阶产能花**（`Botania_GeneratingII`，工业，1500 点，前置「被动产能花」）解锁以上三朵

- **花线三朵**（分工：花由茶叶负责）：
  - **噬草花**（`Botania_BlightEater`）：半径 6 内每 **3 秒**吃掉一株**枯萎病作物**，产出 **1500 魔力**；
    连吃 **10 株**要停下来消化 **30 秒**（`restTicks`）；只吃病株，健康作物不碰。
  - **苦丽花**（`Botania_BitterBloom`）：半径 8 内的小人每完成一次工作就喂它——
    产量**按这次工作实际涨的经验折算**（`经验 × 10`，单次封顶 400），
    所以盖屋顶这种零成本小活只有十点几；低于 5 经验的零碎活额外吃 **60 秒冷却**，
    堵死「反复拆建屋顶」的刷法。做功者获得「劳累」hediff（移速 −10/−20/−30%，0.5 天自愈）
    与「劳累」念头（心情 −2，可叠 3 层）。
    - WorkGiver 派下来的活（建造 / 采矿 / 搬运 / 种植）挂 `Pawn_JobTracker.EndCurrentJob`；
    - 账单类活（缝制 / 屠宰 / 做饭 / 锻造）挂 `GenRecipe.MakeRecipeProducts`——
      它们「一张单连续做很多件」，完成一件并不会结束 job，只能从成品产出那一刻取信号。
  - **明心莲**（`Botania_ClearMindLotus`）：半径 8，**20 魔力/人/秒**，分两档生效：
    - **建筑来源的干扰**（机械族心灵干扰器，`conditionCauser` 是 Building）→ **全额挡住**，
      `ThoughtWorker_PsychicDrone` 的结果直接改成 Inactive；
    - **剧情事件那种无实体的干扰** → **心情惩罚减半**（补丁挂在 `Thought.MoodOffset` 上按 defName 过滤），
      不做全免——全免会让玩家以为这朵花坏了；
    - 两种情况都要付费，3 秒一次整次结算，断魔即失效；检视栏会写明当前是「压制」还是「削弱」。
  - 三朵都挂半径环与放置预览；前两朵归「进阶产能花」，明心莲归「功能花」。
- **启命英**（`Botania_LifeOrchid`，终极产能花，需异象 DLC）：
  - 在 **11×11 肉床**（`Botania_FleshBed`，用扭曲肉铺）上跑**生命游戏**（B3/S23），
    每 **TickRare** 推一代；位图用两个 `ulong`，邻居数小循环算，**不实现 CompTick**；
  - **按变化量计价**：产量 = `(新生格 + 死亡格) × 40`，单代封顶 900（自然凋亡不算变化、不付钱）；
    静止的方块 / 蜂巢变化为 0 → 产量 0，只有振荡子和滑翔机有收益；
  - 每格**连续存活超过 30 代自然凋亡**，逼迫玩家周期性扰动；喂种子时除了买 20 代，
    还会在空位随机点活 5 格（这就是「扰动」手段），场上全空时则播一个 30% 的随机局面；
  - 燃料是 **血肉之种**（`Botania_FleshSeed`）：原版**血肉心脏**上有「抽取血肉之种」按钮
    （3 天冷却、一次 2 枚，心脏被摧毁时掉 4 枚），另外屠宰台可以把 **3 份扭曲肉压成 1 枚种子**；
  - 肉床、种子配方、心脏按钮三段内容都在 `Patches/Botania_Anomaly.xml` 里，
    用 `MayRequire="Ludeon.RimWorld.Anomaly"` 门住，没装 DLC 时完全不生成。

### 变更
- **野外神秘花密度减半**：单色 `wildPlants` 权重 0.08 → **0.04**，
  8 色合计 0.64 → **0.32**（0.5.0 是按「一种普通野花」的密度定的，实机偏多）。
  只改我们自己的 `Patches/Botania_WildPlants.xml`，不碰原版 Def
- 基础森林法杖：命中率 45 / 65 / 80 / 85 → **四档统一 80**；
  每发耗魔 50 → **100**（满杖从 10 发变成 **5 发**）
- 改造配方改由 `recipeMaker + costList` 生成（原版武器同一条路）：
  `costList` 里直接放着基础法杖，所以账单语义仍是「消耗一根法杖 + 材料」；
  不能只写 `recipeMaker` 不给 `costList`（它是从 `BaseHumanMakeableGun` 继承来的，
  缺了会报 `has a recipeMaker but no costList`）
- 新增隐含配方的中文账单名（`DefInjected/RecipeDef/ImpliedDefs.xml`）。
  顺带修掉一个老问题：**基础森林法杖的制造账单名之前一直是英文**
- 「法杖改型」研究描述从占位文案改为正式文案
- 法术归属改为按 `CompWand` 判定（原本按 `CompManaWeapon`）：
  手里只有狙击型 / 爆破型时**不会**获得绽花与就地转化

- 炉心蕙的启动门槛定为 **>11 格**：它自己站的那格不算进有效面积，原先写 12 会把最小可用房间推到 13 格，很别扭
- 炉心蕙加 **90 魔力/秒硬上限**（按 3 座火红莲算）：温度再高也不涨，防止「把房间烧得越热越划算」变成唯一解
- 炉心蕙产量系数 `manaScale` 从 0.12 提到 **0.20**：让曲线更陡，12 格房在 **150°C 正好封顶**（也就是开始掉血的那条线），再往上既不增产也不安全

### 技术
- 引入 **Harmony**：新增补丁 `Patch_ShortCircuit`，前缀记录电网储能、后缀按比例把瓦日数分给电暴花；
  异常只记警告，不影响原版短路逻辑
- `About.xml` 把 `brrainz.harmony` 加进 `loadAfter`；`Botania.csproj` 增加 0Harmony 编译期引用
  （`Private=false`，运行时不随包分发）
- `About.xml` 增加 `modDependencies`，缺 Harmony 时模组列表会直接提示；
  两个补丁类由 `PatchAll()` 反射调用，代码里没有引用，**不要当死代码删除**
- 清理 4 个旧实现遗留、代码已不再引用的 Keyed 键：
  `Botania.PassiveDormant`、`Botania.PassiveLifespan`、`Botania.WandManaHediff`、`Botania.WandManaHediffTip`
- 全量自检：321 处 Def 引用、贴图路径、Keyed 键与 C# 字符串引用全部可解析

### 修复
- **阿卡纳蔷薇的心情 Thought 整个解析失败**：我在阶段里加了 `<defName>`，但这版引擎的
  `ThoughtStage` 没有这个字段（只有 `label` / `labelSocial` / `labelAbstract` / `description` /
  `baseMoodEffect` / `baseOpinionOffset` / `visible`），引擎直接报
  `XML error: <defName>... doesn't correspond to any field in type ThoughtStage`，
  ThoughtDef 整个没建成，跟着的 2 条中文翻译也注入失败。
  顺带搞清了翻译键的规则：列表元素那一段不是 `defName`，而是引擎给打了 `[TranslationHandle]`
  的字段的归一化文本 —— `ThoughtStage` 上是 `untranslatedLabel`（= label 的小写、空格转下划线），
  所以正确写法是 `Botania_ThoughtSiphoned.stages.thought_siphoned.label`
- 校验器补了两项：`ThoughtDef` 阶段字段白名单检查、以及按 `[TranslationHandle]` 规则解析
  `stages.<句柄>.<字段>` 这种键（以前只认 `li/defName`）
- **爆破型伤害远超面板**：爆炸改为自行逐格结算，伤害不再交给 `GenExplosion`。
  1. 引擎的 `DamageWorker.ExplosionCellsToHit` 除了按半径取格，还会做视线过滤，
     并对每个「空地」补一圈相邻墙体（`openCells.Concat(adjWallCells)`），
     实际命中格数随地形浮动 —— 贴墙炸时能炸到远多于 5 格。
     现在把「中心 + 上下左右」显式算好传 `overrideCells`。
  2. 即便如此，实测爆炸对墙体仍稳定为面板值的两倍（每格 80 而非 40）。
     逐条核对反编译后未能定位到多出的那一倍，因此**不再依赖引擎结算伤害**：
     十字 5 格里的每个 Thing 由 `Projectile_WandBlast` 显式 `TakeDamage` 一次，
     每格每物只结算一次，不受取格、视线、墙体扩散影响。
     `GenExplosion` 仍然调用，但 `damAmount` 传 0 —— 只保留屏幕震动、闪光与爆炸音。
  3. 子弹本体伤害类型从 `Bomb` 改为 `Bullet`。
     `Bomb` 对不可通行建筑有 4 倍倍率，拿它当直击伤害会让「40 点子弹」打墙变成 160。
     原版子弹一律用 `Bullet`。
- **炉心蕙与蔷薇补完显示与判定**：
  - 炉心蕙挂 `CompProperties_RadiusRing(6)` + `PlaceWorker_RadiusFromComp`，选中与放置时都能看到
    「魔力送得到哪」；信息栏在 >150°C 时显示每秒掉多少 HP，≥195°C 时提示已达自燃温度；
  - 蔷薇的放置预览原本画的是 6 格供魔范围（`PlaceWorker_ManaRadius`），与选中时的 8 格抽取环不符，
    统一改成 `PlaceWorker_RadiusFromComp`；
  - 蔷薇的「在学习」判定加入「当前 job 是 Research」：技能有每日经验上限，跑满之后人还在研究、
    经验却不涨，原先只看增量会让整朵花突然停产。
- **法杖伤害会吃品质加成**（原本就有，只是之前没意识到）：
  `RangedWeapon_DamageMultiplier` 带 `StatPart_Quality`，大师 ×1.25、传奇 ×1.5。
  所以传奇品质的爆破型子弹是 60 而不是面板上的 40。这是原版规则，未做改动。

### 兼容性
- **存档兼容**：只新增物品、配方与弹丸，没有删除或重命名任何 Def
- 已经在用的基础法杖会直接吃到新数值（伤害与射程不变，命中率与耗魔变了）
- 与 `[CY]Botania` 仍然无法同时启用（Def 重名）

## [0.5.0] - 2026-10-22

科技线重排、花色精简，以及魔力经济的重新分层。

### 新增

- **荆棘花**（`Botania_ThornFlower`，研究「功能花」）：1×1 防御建筑，造价 4 魔力钢 + 6 活木 + 2 红花瓣。
  - 半径 **10 格**，每 **60 tick（1 秒）** 结算一次；
  - 对范围内**敌对目标**造成 3 点切割伤害，每目标每次消耗 **2 魔力**；
  - **自带 150 魔力缓冲**：战斗时先扣缓冲，不够才向附近的池子 / 中继塔抽；
    只在范围内没有敌人时回充（25 魔力/秒），所以开战后缓冲只出不进；
  - 同时挂上「被荆棘缠住」减速（移动速度 ×0.7），**不消耗魔力**；
  - 魔力不足时按「能打几个打几个」处理，由近到远，不预支、不白扣；
  - 不伤害友军与中立单位，倒地目标也跳过；
  - 命中时在目标脚下生成荆棘特效。
- 新增 `HediffDef Botania_ThornsSlow`、`ThingDef Botania_Mote_Thorn` 与对应贴图。
- **简易魔力池**（`Botania_ManaPoolSimple`，研究「魔力」）：1×1，造价 15 活石 + 15 活木，
  储 **2000** 魔力。作为开局那一档的容器，与大型魔力池共用均摊逻辑。
- **新研究「魔力存储」**（1500 点，前置「魔力钢」，位于魔力钢与魔力灌注之间）：
  解锁原来的 **100 000** 容量魔力池。研究页由 15 项增至 **16 项**。

### 变更

- **花色 16 → 8**：保留白、黑、红、橙、黄、绿、青、紫；品红、淡蓝、黄绿、粉、灰、
  淡灰、蓝、棕共 8 色的花与花瓣（16 个 ThingDef、40 张 PNG、32 条翻译）一并移除。
  野外生成单色权重由 0.04 提高到 0.08，**总密度保持 0.64 不变**。
- **森林法杖**：配方从「6 魔力钢锭 + 8 活木」改为「12 活木 + 12 活石」，
  研究归属从「魔力」移到「花圃工艺」。造价由约 68.6 降到约 57.6，且不再依赖魔力钢。
- **新增研究「被动产能花」**（400 点，前置「产能花」）：太阳花与夜颠茄从「产能花」
  移到这里，「产能花」只留火红莲。
- **建筑科技归属**：魔力池 → 「魔力」；魔力中继塔 → 「魔力网络」；魔力通量场 → 「魔力灌注」。
  「魔力钢」现在只解锁魔力钢锭配方，作为后续三层的共同前置。
- **神秘花播种**从「魔力」移到「神秘花卉」，根项目不再是空节点。
- **活木与活石不再有手工配方**：「培养活木」「塑造活石」两个配方已删除，
  这两种材料**只能由白雏菊转化**得到。白雏菊从「省事」变成唯一入口。
- **白雏菊降速机制**：附近没有可用魔力网络（没有池子/中继塔，或它们都空了）时，
  它**不会停工**，而是把转化间隔从 300 tick 拉长到 **1500 tick（×5）**，并且**不消耗魔力**。
  这保证了「还没有魔力池」的开局阶段依然能产出活木活石。状态栏提示「转化速度降至 1/5」。
- **白雏菊造价**：`4 白花瓣 + 2 活木` → `4 白花瓣 + 4 原木`。
  活木改为只能由白雏菊生产后，原配方会形成「要活木才能造白雏菊」的死循环，必须去掉活木依赖。
- **魔力池归属调整**：100 000 容量的大池子移入新研究「魔力存储」，
  「魔力」只解锁简易魔力池。
- **荆棘花频率**：30 tick（0.5 秒）→ **60 tick（1 秒）**，DPS 由 6 降到 3，
  耗魔由 4 魔力/秒/目标降到 2 魔力/秒/目标。缓冲 150 仍是 75 次命中。
- **「魔力修补」位置**：从 (3,2) 下移到 (3,4)，垂直位于「魔力网络」正下方，不挡主路径。
- **「魔力灌注」前置**：由「魔力钢」改为「魔力存储」，因此从魔力钢到大池子到灌注台是一条直线。
- 研究页由 15 项增至 **16 项**。

### 修复

- **白雏菊现在画两圈范围**：外圈（黄，6 格）是**吸魔**范围，内圈（绿，1 格）是它**实际能转化**
  的那 8 格。以前只有外圈，看不出它到底吃哪些格子。为此新增 `CompProperties_SecondaryRing`，
  与 `CompProperties_RadiusRing` 分成两个类型——`TryGetComp` 对同一类型只返回第一个，
  同类型挂两圈会取不到第二圈。放置蓝图时两圈一起预览。
- 修正新增的 `Botania_ManaStorage` / `Botania_ManaPoolSimple` 描述末尾带换行，
  导致启动时报 `Config error: description has trailing whitespace`
  （蓝图 `Frame_*` 继承同一段文本，所以同一条错误会算两遍）。
- README 新增「零、总览」，把数据流、科技线、物品清单、机制总表集中在一处。

### 兼容性

- **旧存档不兼容**：删除了 8 种花与花瓣的 Def。旧档里若存在这些物品，
  加载时会报「找不到 ThingDef」，可能直接导致存档读不进去。请**开新档**。
- **删除了两个配方**：旧档里若有未完成的「培养活木 / 塑造活石」工作单，会被丢弃。
- **白雏菊造价变更不影响已建成的建筑**，只影响新造。
- **魔力池的 defName 未变**，已建成的 100 000 池子照常工作；只是新造它需要先研「魔力存储」。

## [0.4.2] - 2026-10-22

新增两座「用魔力维护耐久」的建筑，并把法杖法术改成灵能式技能。

### 新增

- **建筑恢复器**（`Botania_StructureRepairer`，1×1）
  - 造价 10 魔力钢 + 15 活石 + 1 零部件，工作 1400，耐久 180；
  - 修复半径 **8**，每秒一个周期，默认最多 **5** 个目标，越破的优先；
  - 每个目标最多 **+5 耐久/周期**，**5 魔力 / 点耐久**；
  - 只修**自己阵营已建成**的建筑，跳过蓝图 / 框架 / 施工中 / 他人建筑 / 尸体。
- **装备修复器**（`Botania_ItemRepairer`，1×1）
  - 造价 10 魔力钢 + 12 活木 + 1 零部件，工作 1200，耐久 150；
  - 修复半径 **6**，每秒一个周期，默认最多 **5** 个目标；
  - 每个目标最多 **+6 耐久/周期**，**5 魔力 / 点耐久**；
  - 修地上 / 仓库里的武器、工具、服装，**不会去修尸体**。
- 两者共用新组件 `CompManaRepairer`：按实际抽到的魔力**打折修复**，抽不到就停手，不空转不扣费；
  选中后有「修复开关」（扳手图标），检视显示范围、单周期上限与上周期实际修复量。
- 都带 `CompProperties_RadiusRing`，**选中或放蓝图时**都会显示作用范围。
- **模组设置**（选项 → 模组设置 → 植物魔法）：建筑恢复与装备修复**各自独立**的开关与上限，
  默认都是「开启限制、每次 5 个」；关掉即为「范围内全部修复」。
- 中继塔放蓝图时，会把**整张魔力网络的覆盖范围**一并画出来（逐跳变淡，魔力池用金色区分）。

### 变更

- **法杖法术改为灵能式技能**：`绽花` / `就地转化` 从 verb 改为 `AbilityDef`，
  征召后出现在技能栏，外观与用法对齐原版灵能技能；**鼠标悬停按钮时才显示范围环**。
- **技能超出射程会走过去**：目标在 6 格外时，小人自动走到能施法的位置再释放。
- **魔力条走装备通道**：`CompEquippable.CompGetEquippedGizmosExtra()` 提供的只读魔力条，
  位置在征召按钮旁，样式参照原版精神力条，悬停显示剩余发数。
- **中继塔吞吐提到 40 魔力/秒**（原 10），缓存 6000。

### 平衡参考

| | 满负荷耐久/秒 | 满负荷魔力/秒 | 相当于 |
|---|---|---|---|
| 建筑恢复器（5 目标） | 25 | 125 | 约 4 座火红莲 |
| 装备修复器（5 目标） | 30 | 150 | 约 5 座火红莲 |

### 修复（第三轮实机反馈）

- **魔力条一直显示 0**：法杖初始魔力就是 0，且「被拿着」时不会自充，等于永远空杖。
  现在新建的法杖是满的，读旧档也会把 0 魔力的杖补满一次（`initialized` 标记，只补一次）。
- **魔力不再显示在健康面板**：`Botania_WandMana` 整套已经彻底移除（类、HediffDef、翻译），
  只保留征召按钮旁那一条魔力条；数值读的是手里那根法杖，所以不同魔杖有不同总量与消耗。
- **范围圈一直挂在地图上**：这一版引擎对整排按钮都会调 `GizmoUpdateOnMouseover`，
  现在改成只有鼠标真的在按钮矩形内才画。
- **选中中继塔只画自己那一环**：改成与蓝图预览一致，选中即画整张网络。
- **魔力弹打超出射程时没有任何提示**：`Verb_ManaBolt.OrderForceTarget` 里补一条明确提示。
- **`IdeoRelic ... missing CompStyleable`**：上一版为消除重复装备组件用了 `Inherit="False"`，
  连带丢了父模板的 `CompProperties_Styleable`，已补回（同时保留 `Forbiddable`）。

- **「从魔力池充能」按钮找不到**：这个按钮原本只挂在法杖自己身上（等于只有法杖**躺在地上
  被选中**时才有）。现在拿在小人手里也会出现，就在魔力条旁边；同时补了「已经是满的」提示，
  说明文字也写明需要站在 6 格内。

### 变更（法术的选点方式）

按玩家视角重做了施法交互：

- **删掉「走过去施法」**：连续两版都没能可靠生效，直接移除（连同「施法时直接在脚下释放」
  这个保底设置一起删掉），不留下半残的功能。
- **范围圈改为跟随鼠标**：点技能按钮进入选点后，影响范围画在**鼠标所在格**上
  （新 `Verb_WandCast.DrawHighlight`）；左键落点后范围消失、法术在该格结算。
- **平时小人身上不再有任何圈**：删掉原来的悬停预览（它会把圈一直挂在小人身上）。

### 修复

- **催熟后植物贴图不刷新**：改 `Growth` 不会自动重画网格，现在手动把该格
  `MapMeshDirty(MapMeshFlagDefOf.Things)`，成熟度涨了画面立刻跟着变。
- **中继塔半径 6 → 8**（供给半径与范围环同步）。

### 新增（完整研究线 + 两种被动产能花）

- **独立研究页「植物魔法」**，14 个项目分 5 层：
  神秘花卉 300 → 魔力 900 → { 产能花 600、花圃工艺 900 → 功能花 1200、魔力钢 1500 }，
  其上还有魔力修补 / 魔力灌注 / 魔力网络 → 法杖改型，以及精灵之门 → 元素装备 / 泰拉钢 → 盖亚。
  后 6 个是后续版本的内容预留，目前只占位置。
- **太阳花**（`Botania_Daybloom`）：4 黄花瓣 + 2 魔力尘，**白天产 8 魔力/秒**，半径 6，15 天枯萎。
- **夜颠茄**（`Botania_Nightshade`）：4 黑花瓣 + 2 魔力尘，**夜间产 4 魔力/秒**，半径 6，15 天枯萎。
- 两者共用新组件 `CompManaPassiveFlower`：每 60 tick 结算一次，昼夜读**实时天空光强**
  （`map.skyManager.CurSkyGlow`，日食/火山灰会让太阳花停摆），存活时间与累计量都进存档，
  到期自行枯萎；选中时显示「正在产魔 / 等白天 / 等夜晚 / 附近没有魔力池 / 还剩几天」。

### 变更（科技归属与数值）

- **科技归属重排**：魔力池、魔力中继塔、魔力通量场、魔力钢锭配方 → 挂「魔力钢」；
  建筑恢复器、装备修复器 → 挂「魔力修补」（解锁路径 300 → 900 → 1500 → 1200 = 3900 点）；
  火红莲、太阳花、夜颠茄 → 挂「产能花」。
- **三种建材的墙体耐久**按物资倍率重设：活木 **400**、活石 **600**、魔力钢 **1000**
  （原版墙基底 300 相乘）；活木与活石额外带 **+8 美观**，与黑曜石同级。
- **法杖就地转化改为每堆一次 10 个**，消耗按实际产量结算（20 魔力量/个，一堆 200），
  杖内 500 魔力约够转 2 堆半。
- 研究项目坐标统一为两位小数，中文项目名去掉冗余的「植物魔法：」前缀。

### 清理（代码瘦身）

- 删除 `Hediff_WandMana`（类 + HediffDef + 中英 Keyed + DefInjected）、
  `CompManaWeapon.RemoveOldHediff` 及其三处调用 —— 功能早被 `Gizmo_ManaBar` 取代。
- 删除 `CompWand.TryPayMana` 里永远执行不到的备援分支
  （法杖必定带 `CompManaWeapon`，而 `TrySpend` 内部已会向附近魔力池借）。
- 删除无引用的 `CompManaFluxfield.HasMana`。
  净减约 140 行。

### 兼容性

- **旧存档不兼容**：技能从 verb 改为 `AbilityDef`、范围环从 `MapComponent_WandRange` 并入
  `MapComponent_Rings`，旧档里残留的类名会报「找不到类」。请**开新档**。

### 研究骨架与被动产能花（并入本版）

这一节原本单独记为 0.5.0，已并入 0.4.2。这一版只搭「树」和「花」，绝大多数研究项目还没有接入内容。

### 新增

- **研究标签页** `Botania`：所有植物魔法项目集中在新标签里，不再挤原版研究页。
- **研究树骨架（14 个项目）**：从「神秘花卉」到「盖亚」，按时代排好点数、前置与坐标；
  其中 12 个是占位项目（描述里标了 `Placeholder`），只有 `Botania_BasicMana` 承接已有内容。
- **被动产能花**：
  - 太阳花（`Botania_Daybloom`）：白天 8 魔力/秒，零输入；
  - 夜颠茄（`Botania_Nightshade`）：夜间 4 魔力/秒，产量为太阳花的一半（对应原版 2 倍间隔）；
  - 两者都有 15 天枯萎周期，选中时显示剩余天数与当前状态（工作 / 休眠 / 无池）。
- 研究 `Botania_GeneratingI` 现在是「神秘花卉 → 魔力 → 产能花」三级链的最后一环。

## [0.4.1] - 2026-10-20

实机测试反馈修复。这一版解决了「法杖装上却没有任何按钮」的问题，并补上了范围显示。

### 修复

- **配置错误** `Config error in Botania_WandOfTheForest: has duplicate thingCategory WeaponsRanged`：
  父级 `BaseHumanMakeableGun` 已经给了 `WeaponsRanged`，武器 Def 又写了一遍，已删除重复声明。
- **两个法术改成 verb**（`Verb_WandBloom` / `Verb_WandConvert`）：
  这一版引擎不会把**装备**上 Comp 的 gizmo 显示到小人身上（原版只有服装侧的 `CompApparelReloadable`），
  所以按钮必须走 verb —— 和原版跳跃背包的「跳跃」同一条路。用法：选中持杖小人 → **征召** → 点「绽花」/「就地转化」→ 指定 6 格内的目标格。
- **魔力储备**：新增 hediff `Botania_WandMana`，持杖小人健康面板里显示 `魔力储备 320 / 500`，
  底部带进度条；换掉法杖自动消失，打空了会自动补到 0 附近。
- 法杖丢在地上被选中时，仍保留一组带图标的按钮（此时不会与 verb 重复）。

### 新增

- **选中建筑显示作用范围**：魔力池、火红莲、魔力通量场、魔力中继塔、白雏菊建好之后左键选中，
  会画出半径 6 的供给/搜索范围（之前只有放蓝图时才有）。
- **持杖范围环**：选中持杖小人时画出两个圈——青色是施法距离 6 格，绿色是绽花影响半径 4 格。
- 技能图标：`Textures/UI/Icons/Botania/Bloom.png`、`Transfer.png`（64×64）。

### 文案

- 白雏菊描述明确写成**石砖**（花岗岩砖、石灰岩砖这类切好的石块），不是河边的石块堆，并分段换行。
- 活石描述删掉「裂了自己会慢慢长好」——该机制**尚未实现**，等后续建筑再补。

## [0.4.0] - 2026-10-20（**未单独发布**，内容并入 0.4.1）

> 这一版只提交到了仓库、没有发 Release，所以版本号直接顺延到 0.4.1。
> 按 `VERSIONING.md` 的约定，**不补发旧号**。

森林法杖从「腰带工具」改为「远程武器」。

### 变更

- **森林法杖改为武器**（`equipmentType = Primary`，占主武器槽）：
  - 杖内储能 **500** 点，每发消耗 **50** 点（满杖 10 发）；
  - 射出 **魔力弹**：25 点枪弹伤害、穿透 1.5（**对齐原版狙击枪子弹**）；
  - `RangedWeapon_Cooldown = 1.0`，预热 0.6 秒 → **约 1 秒一发**；
  - 射程 26，精度 45/65/80/85；
  - 魔力不足时就近向魔力池/中继塔借（半径 6），借不到才打不出并提示；
  - 按钮「从魔力池充能」，按钮文字实时显示存量（如 `从魔力池充能 (250/500)`）；
  - 保留原有「绽花」「就地转化」，同样改为消耗杖内魔力。
- 新增 `Verb_ManaBolt`（开火前扣魔力，没打出去会退还）、`CompManaWeapon`（储能/充能）、`EquipUtil`（拿在手里时定位持有者）。
- 新增贴图：武器 `Things/Item/Equipment/WeaponRanged/Botania/WandOfTheForest.png`（256）、魔力弹 `Things/Projectile/Botania/ManaBolt.png`（128）。
- 校验器：新增「抛射物不算可获取物品」的豁免。

### 平衡说明

狙击枪是 25 伤害 / 预热 3.5 秒 + 冷却 1.5 秒；法杖是 25 伤害 / 预热 0.6 秒 + 冷却 1.0 秒，
**DPS 约为狙击枪的 3 倍**，代价是每发 50 魔力（500 储能 = 10 发 = 250 点总伤害），
离开魔力网后打空就得回去充能。

## [0.3.0] - 2026-10-20

第一件魔力工具。

### 新增

- **森林法杖（Wand of the Forest）**：腰带层装备，造价 4 魔力钢 + 6 活木，制作台为手工点 / 燃料锻造台 / 电动锻造台。
  装备后给穿戴者两个按钮（选中法杖物品本身也能用）：
  - **绽花**：半径 4 格内所有植物成长 +25%，每株消耗 20 魔力；
  - **就地转化**：脚边 3×3 内的原木 → 活木、石块 → 活石，最多 9 堆，每堆 20 魔力。
  - 法杖**自己不带魔力**，一律向 8 格内最近的魔力池 / 中继塔借取；凑不齐就整次拒付并提示，不做半吊子。
- 新增 `ManaTransmutation` 公共类：白雏菊与森林法杖共用同一张转化规则表。

## [0.2.0] - 2026-10-20

自动化材料线的起点。

### 新增

- **活石（Livingrock）**：石类建材，`stuffProps` 归入 `Stony`、外观 `Bricks`，耐久倾向比花岗岩更高；
  可作墙与家具的材料，也能用配方合成（4 石块 + 1 魔力尘 → 4 活石）。
- **白雏菊（Pure Daisy）**：1×1 转化花，每 5 秒把**相邻格**的原木 → 活木、石块 → 活石，每次消耗 20 魔力。
  - 不需要小人操作，是模组第一个「放下就自己干活」的生产设备；
  - 只处理直接躺在地上、且未被禁用的物品，不会动容器里的东西；
  - 魔力不足时不转化，且会把已抽出的魔力退回；
  - 自带「转化开关」，可随时停机；
  - 放置蓝图时显示半径 6 的魔力供给范围。

### 变更

- 校验器：`StuffAppearanceDef` 改为从原版动态读取（不再漏报 `Bricks`）；
- 校验器：可达性推导新增「转化设备输出」来源，并支持原版类别（如 `StoneBlocks`）作为原料。

## [0.1.0] - 2026-10-20

首个公开版本。

### 新增

- **魔力系统**：独立的 `CompManaStorage`，不接入原版电力网；魔力池容量 100 000。
- **神秘花 16 色**：野生生长于 6 种生物群系，可研究后播种，采集得同色花瓣（不伤根会再生）。
- **材料链**：花瓣 → 魔力尘 → 魔力钢锭 / 活木，两者均带 `stuffProps`，可作建材。
- **魔力池**：3×3，可与紧贴的其它魔力池自动均摊魔力（每 250 tick 结算一次）。
- **火红莲**：消耗木头 / 活木 / 化合燃料产出魔力，约 30 魔力/秒；无池可存时不空烧。
- **魔力通量场**：把附近魔力转换为 1000 W 电力，抽不到魔力即停转。
- **魔力中继塔**：从池子或上游塔抽魔力存入自身缓冲，把供给范围向外延伸，**每跳损耗 10%**。
- **开发者工具**：魔力池与中继塔在开发者模式下提供灌满 / 清空按钮。
- **蓝图范围环**：放置魔力池或中继塔时显示半径 6 的供给范围。
- **中文完整本地化**：46 个 Def 全覆盖，含建材形容词。

### 修复

- 修复材料 Def 的 `useHitPoints` 与 `Flammability`/`DeteriorationRate` 冲突导致的 Def 配置错误。
- 修复物品贴图未按 `Graphic_StackCount` 目录规范组织导致的贴图加载失败。
- 修复火红莲 `fuelFilter` 引用不存在的 `Coal` 导致的交叉引用错误。
- 修复研究卡与研究树其它节点重叠的位置问题。
- 修复中文语言目录名不规范（`ChineseSimplified`）导致整包翻译不加载的问题。
- 修复蓝图范围环圆心偏移到建筑右上角的问题。
- 修复魔力池均摊逻辑挂在 `CompTickRare` 而 Def 为 `Normal` tickerType、导致均摊从未生效的问题。
