using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;

namespace Botania
{
    /// <summary>
    /// 盖亚事件的全局状态与触发：
    ///  · 玩家完成研究 Botania_Terrasteel 后 3~5 天，天空砸下一块「盖亚碎块」
    ///  · **每个存档只砸一次**。之后所有「重新开始」都由传送门自己处理
    ///    （投降 → 黯淡 → 冷却 → 重新调查），不会再掉第二块碎块。
    ///
    /// 用 MapComponent 而不是 IncidentDef：这一版引擎没有 Harmony，改不了原版
    /// 的随机事件池；自己计时反而更可控，也方便开发者菜单一键测试。
    /// </summary>
    public class MapComponent_GaiaEvent : MapComponent
    {
        private const string TriggerResearch = "Botania_Terrasteel";
        private const string ShardDefName = "Botania_GaiaShard";

        private bool shardSpawned;
        private int triggerTick = -1;

        public MapComponent_GaiaEvent(Map map) : base(map)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref shardSpawned, "gaiaShardSpawned", false);
            Scribe_Values.Look(ref triggerTick, "gaiaTriggerTick", -1);
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();

            if (Find.TickManager.TicksGame % 250 != 0)
            {
                return;
            }

            EnsureScheduled();

            if (shardSpawned || triggerTick < 0)
            {
                return;
            }

            if (Find.TickManager.TicksGame < triggerTick)
            {
                return;
            }

            if (SpawnShard())
            {
                shardSpawned = true;
            }
        }

        /// <summary>研究完成后开始 3~5 天倒计时。只在第一次排期。</summary>
        public void EnsureScheduled()
        {
            if (shardSpawned || triggerTick > 0)
            {
                return;
            }
            ResearchProjectDef proj = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(TriggerResearch);
            if (proj == null || !proj.IsFinished)
            {
                return;
            }
            triggerTick = Find.TickManager.TicksGame + Rand.Range(180000, 300000);
            BotaniaDebug.Log("[Botania] 盖亚事件已排期：" + triggerTick + " tick 后掉落碎块");
        }

        private bool SpawnShard()
        {
            ThingDef shardDef = DefDatabase<ThingDef>.GetNamedSilentFail(ShardDefName);
            if (shardDef == null)
            {
                Log.Error("[Botania] 找不到盖亚碎块 Def: " + ShardDefName);
                return false;
            }

            if (!TryFindShardCell(out IntVec3 cell))
            {
                // 找不到空地就别卡死，10 分钟后再试
                triggerTick = Find.TickManager.TicksGame + 60000;
                return false;
            }

            GenSpawn.Spawn(shardDef, cell, map, Rot4.North, WipeMode.Vanish);
            // 这个引擎里 explosionSound 传 null 会走 PlayOneShot(null) 报错，直接把声音关掉
            GenExplosion.DoExplosion(cell, map, 3f, DamageDefOf.Blunt, null, 40, 0.5f, doSoundEffects: false);

            Find.LetterStack.ReceiveLetter(
                "Botania.GaiaShardFall.Label".Translate(),
                "Botania.GaiaShardFall.Text".Translate(),
                LetterDefOf.NeutralEvent,
                new LookTargets(cell, map));
            return true;
        }

        /// <summary>落点：露天、可站立、15 格内没有玩家建筑。</summary>
        private bool TryFindShardCell(out IntVec3 result)
        {
            bool Validator(IntVec3 c)
            {
                if (!c.InBounds(map) || !c.Standable(map) || c.Roofed(map) || c.Fogged(map))
                {
                    return false;
                }
                foreach (Building b in map.listerBuildings.allBuildingsColonist)
                {
                    if (b.Position.DistanceTo(c) < 15f)
                    {
                        return false;
                    }
                }
                return true;
            }

            return CellFinder.TryFindRandomCellNear(map.Center, map, 45, Validator, out result, 400)
                   || CellFinder.TryFindRandomCellNear(map.Center, map, 90, Validator, out result, 800);
        }

        // ---------------- 开发者菜单 ----------------

        [DebugAction("Botania", "生成盖亚碎块",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSpawnShardNow()
        {
            MapComponent_GaiaEvent mc = Find.CurrentMap?.GetComponent<MapComponent_GaiaEvent>();
            if (mc == null)
            {
                return;
            }
            mc.shardSpawned = false;
            mc.triggerTick = Find.TickManager.TicksGame;
        }

        [DebugAction("Botania", "立即开启盖亚传送门",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSpawnPortalNow()
        {
            Map m = Find.CurrentMap;
            if (m == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("Botania_GaiaPortal");
            if (def == null)
            {
                return;
            }
            IntVec3 cell = Find.CameraDriver.MapPosition;
            if (!cell.Standable(m))
            {
                cell = CellFinder.RandomClosewalkCellNear(cell, m, 10);
            }
            GenSpawn.Spawn(def, cell, m);
        }

        /// <summary>
        /// 开发者工具：召唤 Boss。
        ///
        /// ============ 流程（用户明确要求的形式）============
        ///   1. 点「召唤 Boss」→ 弹出选项卡，列出所有 Boss
        ///   2. 选中一个 Boss → 对话框关闭，进入工具模式
        ///   3. 左键点地图 → 在该格召唤
        ///
        /// 为什么必须这样：
        ///   用 [DebugAction(actionType = ToolMap)] 直接挂这个方法的话，
        ///   引擎的流程是「先点地图格子，再调用方法」，于是变成
        ///   「先选格子再选 Boss」，方向反了，用户明确说这是屎功能。
        ///
        ///   正确做法是 actionType = Action（点菜单项立即执行），
        ///   在方法里自己弹 Dialog_DebugOptionListLister，
        ///   选项用 DebugMenuOptionMode.Tool —— 引擎的
        ///   Dialog_DebugOptionLister.DebugToolMap（行 104-120）会
        ///   Close() 关掉对话框，再设 DebugTools.curTool，
        ///   于是选完 Boss 就自动进入点地图模式。
        ///
        /// 这个工具是 T59 那次「生成盖亚世界之魂（Boss）」的扩展：
        /// 原来只能召盖亚一只，现在把三个 Boss 都收进来。
        /// </summary>
        [DebugAction("Botania", "召唤 Boss",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevSummonBoss()
        {
            List<DebugMenuOption> options = new List<DebugMenuOption>();
            List<PawnKindDef> kinds = BossKinds();
            for (int i = 0; i < kinds.Count; i++)
            {
                PawnKindDef captured = kinds[i];
                options.Add(new DebugMenuOption(captured.LabelCap, DebugMenuOptionMode.Tool,
                    delegate { SpawnBossAt(captured); }));
            }

            if (options.Count == 0)
            {
                Messages.Message("Botania.DevBoss.Empty".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new Dialog_DebugOptionListLister(
                options, "Botania.DevBoss.Title".Translate()));
        }

        /// <summary>
        /// 本模组的 Boss PawnKindDef（按中文名排序）。
        ///
        /// 筛选依据：combatPower >= 400。
        ///   盖亚 800 / 守望者 700 / 魔鹿 450 都进来；
        ///   盖亚之种 Spawnling 是召唤小怪，combatPower 低，不列。
        /// 不写死 defName 列表，以后加 Boss 不用改这里。
        /// </summary>
        private static List<PawnKindDef> BossKinds()
        {
            List<PawnKindDef> result = new List<PawnKindDef>();
            foreach (PawnKindDef def in DefDatabase<PawnKindDef>.AllDefs)
            {
                if (def == null || def.modContentPack == null)
                {
                    continue;
                }
                if (!string.Equals(def.modContentPack.PackageId, "gz.botania",
                        System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (def.combatPower < 400f)
                {
                    continue;
                }
                result.Add(def);
            }
            result.Sort((a, b) => string.Compare(a.LabelCap, b.LabelCap,
                System.StringComparison.CurrentCulture));
            return result;
        }

        /// <summary>在鼠标所指格子召唤指定 Boss。</summary>
        private static void SpawnBossAt(PawnKindDef kind)
        {
            Map m = Find.CurrentMap;
            if (m == null || kind == null)
            {
                return;
            }

            // ToolMap 模式：方法被调用时鼠标就在目标格
            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(m))
            {
                Log.Error("[Botania] 鼠标位置不在地图内");
                return;
            }
            if (!cell.Walkable(m) || cell.Fogged(m))
            {
                IntVec3 near = CellFinder.RandomClosewalkCellNear(cell, m, 4,
                    c => c.Walkable(m) && !c.Fogged(m));
                if (near.IsValid)
                {
                    cell = near;
                }
            }

            // 必须归到盖亚阵营，否则 Faction 为 null，
            // FindNearestEnemy 里判 HostileTo 永远为假 —— 表现为「召唤出来站着不动」
            Pawn boss = PawnGenerator.GeneratePawn(kind, GaiaFaction.Get());
            if (boss == null)
            {
                Log.Error("[Botania] Boss 生成失败: " + kind.defName);
                return;
            }

            // 盖亚保持专属名字，其它 Boss 用 KindDef 默认名
            if (kind.defName == "Botania_GaiaWorldSoul")
            {
                boss.Name = new NameSingle("Botania.GaiaBossName".Translate());
            }

            GenSpawn.Spawn(boss, cell, m);

            BotaniaDebug.Log("[Botania] 开发者召唤 Boss：" + boss.LabelCap);
            Messages.Message("Botania.DevBoss.Spawned".Translate(boss.LabelCap),
                new LookTargets(boss), MessageTypeDefOf.NeutralEvent, false);
        }

        /// <summary>找当前地图上的 Boss：优先选中的，其次离镜头最近的。</summary>
        private static Pawn_GaiaBoss FindBoss()
        {
            Map m = Find.CurrentMap;
            if (m == null)
            {
                return null;
            }
            if (Find.Selector != null && Find.Selector.SingleSelectedThing is Pawn_GaiaBoss selected)
            {
                return selected;
            }
            Pawn_GaiaBoss best = null;
            float bestDist = float.MaxValue;
            IntVec3 cam = Find.CameraDriver.MapPosition;
            IReadOnlyList<Pawn> pawns = m.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn_GaiaBoss boss = pawns[i] as Pawn_GaiaBoss;
                if (boss == null || boss.Dead)
                {
                    continue;
                }
                float d = boss.Position.DistanceToSquared(cam);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = boss;
                }
            }
            return best;
        }

        [DebugAction("Botania", "查看盖亚事件状态",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DevShowState()
        {
            MapComponent_GaiaEvent mc = Find.CurrentMap?.GetComponent<MapComponent_GaiaEvent>();
            if (mc == null)
            {
                return;
            }
            BotaniaDebug.Log($"[Botania] 盖亚事件：碎块已生成={mc.shardSpawned} 触发 tick={mc.triggerTick} 当前 tick={Find.TickManager.TicksGame}");
        }
    }
}
