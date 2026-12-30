using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Botania
{
    public partial class Pawn_GaiaBoss
    {
        private const float BodyDrawSize = 4f;
        private const float Pixel = BodyDrawSize / 256f;
        // 由根尖（y=229）定位缩放残影，缩放时根尖不随图心漂移。
        private const float RootToCenter = (229f - 128f) * Pixel;
        private Vector3 RootOffset => BossSkillFx.BodyOffset(this) - Vector3.forward * RootToCenter;
        private const int BeamFlashTicks = 16;
        private static readonly Material CoreLight = MaterialPool.MatFrom(
            "Things/Mote/Botania/GaiaSpark", ShaderDatabase.Transparent);
        private static readonly Material RootMarker = MaterialPool.MatFrom(
            "Things/Mote/Botania/GaiaRoots", ShaderDatabase.Transparent);
        private static readonly Material BeamHalo = SolidColorMaterials.SimpleSolidColorMaterial(
            new Color(0.15f, 1f, 0.58f, 0.42f));
        private static readonly Material BeamWhite = SolidColorMaterials.SimpleSolidColorMaterial(
            new Color(0.97f, 1f, 0.82f, 0.97f));
        private int beamFlashUntil = -1;
        private Vector3 beamEnd;
        private Vector3 Aim => new Vector3(castDirX, 0f, castDirZ);
        private float Progress(int duration) => Mathf.Clamp01((Now - skillStageStart) / (float)Math.Max(1, duration));

        private void AimCast(IntVec3 target)
        {
            // FromIntVec3 只适用于单位步长。身体按水平角转向，射线和动作保留实际瞄准方向。
            Vector3 aim = (target - Position).ToVector3().Yto0().normalized;
            if (aim.sqrMagnitude < 0.01f) aim = Rotation.FacingCell.ToVector3();
            else Rotation = Rot4.FromAngleFlat(aim.AngleFlat());
            castDirX = aim.x;
            castDirZ = aim.z;
        }

        // 末端取预警格沿瞄准方向的最远投影，靠近地图边缘时缩短射线。
        private void BeginBeamFlash(List<IntVec3> cells)
        {
            float distance = 0f;
            foreach (IntVec3 cell in cells)
                distance = Mathf.Max(distance, Vector3.Dot((cell - Position).ToVector3(), Aim));
            if (distance <= 0f) return;
            beamEnd = Position.ToVector3Shifted() + Aim * distance;
            beamFlashUntil = Now + BeamFlashTicks;
        }

        // 1.7 的 PawnRenderer 在 DrawAt 之外读取位置。所有渲染阶段共享同一姿态，
        // 让本体、肩关节和核心同步移动。动作只改变绘制位置，不改攻击格。
        public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
        {
            if (Spawned && !Dead) drawLoc += PoseOffset();
            base.DynamicDrawPhaseAt(phase, drawLoc, flip);
        }

        private Vector3 PoseOffset()
        {
            if (currentSkill == GaiaSkill.EarthWrath)
            {
                float progress = Progress(GaiaSkills.EarthWrathWarn);
                float thrust = progress < 0.8f ? -0.22f * progress / 0.8f
                    : Mathf.Lerp(-0.22f, 0.45f, (progress - 0.8f) / 0.2f);
                return Aim * thrust;
            }
            if (Now - lastEarthWrathImpactTick < 18)
                return Aim * (0.45f * (1f - (Now - lastEarthWrathImpactTick) / 18f));
            if (currentSkill == GaiaSkill.Leap)
                return Vector3.forward * (0.36f * Progress(GaiaSkills.LeapWindup));
            if (currentSkill == GaiaSkill.ManaBeam)
                return Aim * (-0.12f * Progress(GaiaSkills.ManaBeamCharge));
            if (beamFlashUntil > Now)
                return Aim * (0.18f * (beamFlashUntil - Now) / BeamFlashTicks);
            if (worldSoulActive)
                return Vector3.forward * (0.14f + 0.055f * Mathf.Sin(Now * 0.075f));
            return pather?.Moving == true ? Vector3.forward * (0.06f * Mathf.Sin(Now * 0.12f)) : Vector3.zero;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (!Spawned || Dead) return;
            try
            {
                Vector3 center = drawLoc + BossSkillFx.BodyOffset(this);
                DrawArm(center, -1);
                DrawArm(center, 1);
                DrawCore(center);
                // 地面效果与格子对齐，不能跟随躯干的抬升和前冲。
                Vector3 ground = Position.ToVector3Shifted();
                DrawEarthWrathShockwave(ground, Aim);
                DrawPhaseIntro(ground);
                DrawSilenceOverlay(center);
                DrawShieldBubble(center);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Botania] 盖亚施法绘制失败：" + e, 9172631);
            }
        }

        // 施法者不在镜头内时，目标位置的预警仍然可见。
        internal void DrawCastTargets()
        {
            DrawLeapGhost();
            foreach (EntanglePending root in entanglePending)
            {
                if (!root.cell.InBounds(Map)) continue;
                Vector3 position = root.cell.ToVector3Shifted();
                position.y = AltitudeLayer.MoteLow.AltitudeFor();
                float size = Mathf.Lerp(0.65f, 1.45f, 1f - (root.growAt - Now) / 300f);
                Matrix4x4 marker = default;
                marker.SetTRS(position, Quaternion.identity, new Vector3(size, 1f, size));
                Graphics.DrawMesh(MeshPool.plane10, marker, RootMarker, 0);
            }
        }

        private void DrawArm(Vector3 center, int side)
        {
            // 对齐三向图金色肩球，侧面时远臂绘制在身体后方。
            bool profile = Rotation.IsHorizontal;
            int facing = Rotation == Rot4.East ? 1 : -1;
            bool far = profile && side == facing;
            float x = profile ? (far ? 7f : -6f) * facing : side * (Rotation == Rot4.North ? 56f : 59f);
            Vector3 pivot = center + new Vector3(x, 0f, profile ? 22f : 23f) * Pixel;
            pivot.y = far ? AltitudeLayer.Pawn.AltitudeFor() - 0.03f : AltitudeLayer.MoteOverhead.AltitudeFor();

            float spread = 18f + 4f * Mathf.Sin(Now * 0.04f);
            float reach = 0f;
            if (worldSoulActive)
                spread = 78f + 69f * Progress(GaiaSkills.WorldSoulCharge) + 4f * Mathf.Sin(Now * 0.055f);
            else if (currentSkill == GaiaSkill.Leap)
                spread += 360f * Progress(GaiaSkills.LeapWindup);
            else if (currentSkill == GaiaSkill.Entangle)
                spread = 46f + 20f * Mathf.Sin(Progress(skillWarnUntil - skillStageStart) * Mathf.PI);
            else if (currentSkill == GaiaSkill.EarthWrath)
            {
                float t = Progress(GaiaSkills.EarthWrathWarn);
                spread = Mathf.Lerp(18f, 105f, t / 0.8f);
                reach = Mathf.Clamp01((t - 0.8f) / 0.2f);
            }
            else if (Now - lastEarthWrathImpactTick < 18)
                reach = 1f - (Now - lastEarthWrathImpactTick) / 18f;
            else if (currentSkill == GaiaSkill.ManaBeam || Now < beamFlashUntil)
                reach = currentSkill == GaiaSkill.ManaBeam ? Progress(GaiaSkills.ManaBeamCharge) : 1f;

            float angle = -side * spread;
            if (reach > 0f)
            {
                float targetAngle = Mathf.Atan2(-castDirX, -castDirZ) * Mathf.Rad2Deg;
                angle = Mathf.LerpAngle(angle, targetAngle + side * (profile ? 16f : 9f), reach);
            }
            Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);
            // 64×256 手臂贴图的关节在 (32, 23)，旋转中心必须始终落在肩球。
            const float height = 2.08f;
            Vector3 armCenter = pivot + turn * Vector3.back * (height * (128f - 23f) / 256f);
            Matrix4x4 matrix = default;
            matrix.SetTRS(armCenter, turn, new Vector3(0.52f, 1f, height));
            Graphics.DrawMesh(MeshPool.plane10, matrix, ArmMat, 0);
        }

        private void DrawCore(Vector3 center)
        {
            // 正面核心 (128,141)，侧面核心 (164,134)，背面藏在树甲后。
            float side = Rotation == Rot4.East ? 1f : Rotation == Rot4.West ? -1f : 0f;
            Vector3 core = center + new Vector3(36f * side, 0f, side == 0f ? -13f : -6f) * Pixel;
            core.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.025f;
            if (Rotation == Rot4.North) core.z += 0.35f;
            float charge = worldSoulActive ? Progress(GaiaSkills.WorldSoulCharge) :
                currentSkill == GaiaSkill.ManaBeam ? Progress(GaiaSkills.ManaBeamCharge) :
                currentSkill == GaiaSkill.Entangle ? Progress(skillWarnUntil - skillStageStart) : 0f;
            if (beamFlashUntil > Now)
            {
                float width = (beamFlashUntil - Now) / (float)BeamFlashTicks;
                GenDraw.DrawLineBetween(core, beamEnd, core.y, BeamHalo, 0.72f * width);
                GenDraw.DrawLineBetween(core, beamEnd, core.y + 0.01f, BeamWhite, 0.22f * width);
                charge = width;
            }
            if (charge <= 0f || Rotation == Rot4.North) return;
            float size = 0.4f + charge * (0.9f + 0.12f * Mathf.Sin(Now * 0.21f));
            Matrix4x4 flash = default;
            flash.SetTRS(core, Quaternion.AngleAxis(Now * 2f, Vector3.up), new Vector3(size, 1f, size));
            Graphics.DrawMesh(MeshPool.plane10, flash, CoreLight, 0);
        }
    }
}
