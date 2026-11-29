using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Botania
{
    /// <summary>
    /// 魔力通量场：把设备所在格「魔力网络」中的魔力转化为电力（对应 Botania 的 Mana Fluxfield）。
    /// 每 60 tick 按电网**实际用电需求**结算一次：1 魔力 = 5 W，不设供能上限。
    /// 需求口径见 _dev/Botania-docs/植物魔法开发文档.md §16.5.2 P1/P2——绝不用 CurrentEnergyGainRate() 反推需求
    /// （净增益会被电池充放电干扰），而是直接统计各用电设备的额定 PowerConsumption。
    ///
    /// 框架迁移（0.8.4 S2 · 组合式示范）：
    /// 本设备的父类必须是 <see cref="CompPowerTrader"/>（要接电网），无法继承 CompManaDevice，
    /// 因此改为**组合** <see cref="ManaDeviceCore"/>：节流、存档由核心负责，
    /// 本文件只保留「需求多少 → 付多少魔 → 输出多少电」。
    /// </summary>
    public class CompProperties_ManaFluxfield : CompProperties_Power, IManaDeviceConfig
    {
        /// <summary>每瓦电力需要消耗的魔力（默认 0.2 → 1 魔力 = 5 W）。</summary>
        public float manaPerWatt = 0.0066667f;  // 1 魔力 = 150 W

        /// <summary>旧版「搜索半径」字段：仅为存档 / XML 兼容保留，不再参与取魔（取魔走所在格的魔力网络）。</summary>
        public float searchRadius = 6f;

        public CompProperties_ManaFluxfield()
        {
            compClass = typeof(CompManaFluxfield);
        }

        // ---- IManaDeviceConfig：把本设备的字段映射成核心需要的配置 ----

        float IManaDeviceConfig.SearchRadius => searchRadius;

        /// <summary>
        /// 付费额由 Settle() 按电网需求实时算出并直接传给 Core.TryPay，
        /// 这里返回 0 只是接口占位——任何固定「每秒魔力」口径都是错的（规格 P1）。
        /// </summary>
        float IManaDeviceConfig.ManaPerWork => 0f;

        int IManaDeviceConfig.WorkIntervalTicks => 60;

        int IManaDeviceConfig.RetryIntervalTicks => 60;

        float IManaDeviceConfig.ManaTolerance => 0.01f;

        string IManaDeviceConfig.WorkingKey => "Botania.FluxfieldWorking";

        string IManaDeviceConfig.NoManaKey => "Botania.FluxfieldNoMana";

        string IManaDeviceConfig.HasManaSaveKey => "botaniaFluxfieldHasMana";

        string IManaDeviceConfig.NextWorkSaveKey => "botaniaFluxfieldNextWorkTick";

        /// <summary>旧版存档键：老档里就存在 hasMana 这个字段。</summary>
        string IManaDeviceConfig.LegacyHasManaKey => "hasMana";

        string IManaDeviceConfig.LegacyNextWorkKey => null;

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (manaPerWatt <= 0f)
            {
                yield return "manaPerWatt must be greater than 0.";
            }
            if (searchRadius < 0f)
            {
                yield return "searchRadius must not be negative.";
            }
            // 发电设备的固定消耗必须是 0：实际输出由 Settle() 动态写入 PowerOutput（正数 = 发电）。
            // basePowerConsumption 在 CompProperties_Power 里是私有的，通过 PowerConsumption 读取。
            if (PowerConsumption != 0f)
            {
                yield return "basePowerConsumption must be 0 (output is set dynamically by CompManaFluxfield).";
            }
        }
    }

    public class CompManaFluxfield : CompPowerTrader
    {
        /// <summary>规格 P2.4：极端 mod 组合下的需求硬保护，正常电网永远碰不到。</summary>
        private const float MaxDemandWatts = 100000f;

        /// <summary>上一次结算的电网需求（W），供检视面板显示。</summary>
        private float lastDemand;

        /// <summary>上一次结算的魔力消耗（魔力/秒），供检视面板显示。</summary>
        private float lastManaCost;

        private ManaDeviceCore core;

        public CompProperties_ManaFluxfield ManaProps => (CompProperties_ManaFluxfield)props;

        private IManaDeviceConfig Config => (IManaDeviceConfig)props;

        private ManaDeviceCore Core => core ??= new ManaDeviceCore(this, Config);

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.Spawned)
            {
                return;
            }
            if (!Core.ShouldWorkNow())
            {
                return;
            }
            Settle();
        }

        /// <summary>
        /// 这台设备「是否打算用电」—— 用 <see cref="FlickUtility.WantsToBeOn"/> 读玩家的开关意图，
        /// **不看 <see cref="CompPowerTrader.PowerOn"/>**。
        /// 原因见 <see cref="Settle"/> 里关于死锁的注释：PowerOn 是果不是因。
        /// </summary>
        private static bool WantsToBeOn(CompPowerTrader comp)
        {
            if (comp == null || comp.parent == null)
            {
                return false;
            }
            return FlickUtility.WantsToBeOn(comp.parent);
        }

        private void Settle()
        {
            // 1) 玩家关掉 → 不耗魔、输出 0（规格 P3.3）
            CompFlickable flickable = parent.TryGetComp<CompFlickable>();
            if (flickable != null && !flickable.SwitchIsOn)
            {
                Core.SetHasMana(false);
                Core.ScheduleNext(true);
                PowerOutput = 0f;
                lastDemand = 0f;
                lastManaCost = 0f;
                return;
            }

            // 2) 统计电网总需求（规格 P2；绝不用 CurrentEnergyGainRate()，见 P1）
            //
            // ⚠ 关键：**不能**用 other.PowerOn 过滤（曾经这么写导致死锁）：
            //   引擎里 PowerNet 靠 `num + num2 >= 0 - comp.EnergyOutputPerTick` 逐台把设备 PowerOn 打开
            //   （decomp PowerNet.cs:238），所以「设备是否通电」取决于「电网里有没有电」。
            //   如果通量场又按「只统计已通电设备」来算需求，就会：
            //     没电源 → 设备 PowerOn=false → 需求 0 → 输出 0 → 还是没电源（死锁，电网永远起不来）。
            //   因此这里只看「这台设备本身要不要用电」（额定消耗 > 0）以及「玩家有没有手动关掉它」。
            float demand = 0f;
            CompPower powerComp = parent.GetComp<CompPower>();
            PowerNet net = powerComp != null ? powerComp.PowerNet : null;
            if (net != null)
            {
                List<CompPowerTrader> comps = net.powerComps;
                for (int i = 0; i < comps.Count; i++)
                {
                    CompPowerTrader other = comps[i];
                    if (other == null || other == this) continue;           // P2.3 排除自身
                    if (other.Props.PowerConsumption <= 0f) continue;       // P2.1 只要用电侧
                    // 玩家手动关掉的设备不占额度（用 Flickable 的「意图」判断，不看 PowerOn）
                    if (!WantsToBeOn(other)) continue;
                    demand += other.Props.PowerConsumption;
                }
            }
            demand = Mathf.Min(demand, MaxDemandWatts);   // P2.4 极端保护 100000

            // 3) 无需求 → 不耗魔、输出 0（规格 P3.4）
            if (demand <= 0.01f)
            {
                Core.ScheduleNext(true);
                PowerOutput = 0f;
                lastDemand = 0f;
                lastManaCost = 0f;
                return;
            }

            // 4) 按需求供能，1 魔力 = 5 W（规格 P3；不设供能上限，禁止 CurrentEnergyGainRate）
            float manaCost = demand * ManaProps.manaPerWatt;
            bool paid = Core.TryPay(manaCost);
            Core.ScheduleNext(paid);
            PowerOutput = paid ? demand : 0f;    // P3.2 不半供：电力输出为正数 = 发电
            lastDemand = demand;
            lastManaCost = manaCost;
        }

        public override string CompInspectStringExtra()
        {
            string baseString = base.CompInspectStringExtra();
            string ours = Core.InspectString();
            string flux = "Botania.FluxfieldOutput".Translate(PowerOutput.ToString("F0"))
                + "\n" + "Botania.FluxfieldDemand".Translate(lastDemand.ToString("F0"))
                + "\n" + "Botania.FluxfieldManaCost".Translate(lastManaCost.ToString("F0"));
            if (!ours.NullOrEmpty())
            {
                flux = ours + "\n" + flux;
            }
            if (baseString.NullOrEmpty())
            {
                return flux;
            }
            return baseString + "\n" + flux;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Core.ExposeData();
        }
    }
}
