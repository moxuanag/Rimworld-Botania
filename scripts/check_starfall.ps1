# pwsh -NoProfile -File scripts/check_starfall.ps1 -Game <RimWorld>
# Test real mod sources with RimWorld 1.7 geometry, gun defs and radial lookup.
# Replace only rendering with an in-memory recorder. No game or mod files are written.
param([string]$Game = $env:RIMWORLD_DIR)
$ErrorActionPreference = 'Stop'
if (-not $Game) { throw 'Pass -Game or set RIMWORLD_DIR to the RimWorld 1.7 directory.' }
$root = Split-Path $PSScriptRoot
$refs = @('Waylith.dll', 'UnityStubs.dll', 'Assembly-CSharp.dll') |
    ForEach-Object { Join-Path $Game $_ }
foreach ($file in $refs) { [void][System.Reflection.Assembly]::LoadFrom($file) }

$direct = Get-ChildItem (Join-Path $root 'Source') -Filter '*.cs' -Recurse |
    Select-String -Pattern 'GenDraw\s*\.\s*DrawRadiusRing\s*\('
if (@($direct).Count -ne 1 -or $direct.Filename -ne 'OverlayUtil.cs') {
    throw "Check direct DrawRadiusRing calls: $direct"
}

$source = @'
using System;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Botania;
using GenDraw = RingRecorder;
using SolidColorMaterials = RingRecorder;

public class TestShot : Verb_Shoot {}

// A +Z flame must point back along the actual flight path for every facing.
public class MeteorProbe : Skyfaller
{
    public static void Test(float speed)
    {
        var obj=(MeteorProbe)RuntimeHelpers.GetUninitializedObject(typeof(MeteorProbe));
        obj.def=(ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        obj.def.skyfaller = new SkyfallerProperties { speed=speed, rotateGraphicTowardsDirection=true };
        var gfx=(Graphic_Single)RuntimeHelpers.GetUninitializedObject(typeof(Graphic_Single));
        gfx.data=(GraphicData)RuntimeHelpers.GetUninitializedObject(typeof(GraphicData));
        gfx.data.drawRotated=false;
        if(obj.def.skyfaller.movementType != SkyfallerMovementType.Accelerate) throw new Exception("Expected accelerating meteor");
        foreach(float a in new[]{-150f,-90f,-33.7f,-15f,0f,23f,33.7f,90f,180f}) {
            obj.angle=a;
            var p = SkyfallerDrawPosUtility.DrawPos_Accelerate(Vector3.zero, 11, a, speed, false, null);
            var q = SkyfallerDrawPosUtility.DrawPos_Accelerate(Vector3.zero, 10, a, speed, false, null);
            obj.GetDrawPositionAndRotation(ref p, out float angle);
            foreach(Rot4 r in new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}) {
                Vector3 trail = gfx.QuatFromRot(r) * Quaternion.Euler(Vector3.up*angle) * Vector3.forward;
                float dot = Vector3.Dot(trail, (p-q).normalized);
                if(!float.IsFinite(dot) || dot < 0.99999f) throw new Exception("angle "+a+" dot "+dot);
            }

        }
    }
}

public static class RingRecorder
{
    private static readonly IntVec3 Center = new IntVec3(103, 7, 109);
    private static readonly List<float> Rings = new List<float>();
    private static Color expected, material;
    private static Vector3 first, previous;
    private static float lineRadius;
    private static int lines;
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    private static void Reset(float outer, Color color)
    {
        Rings.Clear();
        lines = 0;
        expected = color;
        lineRadius = outer;
    }
    public static Material SimpleSolidColorMaterial(Color color)
    {
        material = color;
        return null;
    }
    public static void DrawRadiusRing(IntVec3 center, float radius, Color color)
    {
        Require(center == Center && color.Equals(expected), "Wrong native center or color");
        Require(radius > 0 && radius < GenRadial.MaxRadialPatternRadius, "Would log radial overflow");
        Require(GenRadial.NumCellsInRadius(radius) > 0, "No cells recorded");
        Rings.Add(radius);
    }
    public static void DrawLineBetween(Vector3 a, Vector3 b, float layer, Material mat, float width)
    {
        Require(layer == AltitudeLayer.MetaOverlays.AltitudeFor() && a.y == 0 && b.y == 0, "Layer");
        Require(material.Equals(expected) && width == 0.2f, "Wrong line color or width");
        Vector3 center = Center.ToVector3Shifted();
        center.y = 0;
        if (lines == 0) first = a;
        else Require(a.Equals(previous), "Discontinuity");
        float chord = 2 * lineRadius * Mathf.Sin(Mathf.PI / 128);
        Require(Math.Abs((b - a).magnitude - chord) < 0.001f, "Unexpected chord across ring");
        Require(Math.Abs((b - center).magnitude - lineRadius) < 0.001f, "Wrong radius");
        previous = b;
        lines++;
    }
    private static void Finish(bool expectsLines)
    {
        Require(expectsLines ? lines == 128 && first.Equals(previous) : lines == 0, "Open or missing ring");
    }
    public static void CheckBoundary()
    {
        Color color = new Color(0.1f, 0.4f, 0.9f, 0.6f);
        float max = GenRadial.MaxRadialPatternRadius;
        foreach (float r in new [] { -1f, 0f, float.NaN, float.PositiveInfinity, max - 0.01f, max, max + 0.01f, 500f })
        {
            Reset(r, color);
            BotaniaOverlays.DrawRadiusRingSafe(Center, r, color);
            Finish(float.IsFinite(r) && r >= max);
            Require(r > 0 && r < max ? Rings.Count == 1 && Rings[0] == r : Rings.Count == 0, "Boundary");
        }
        Reset(0, Color.white);
        new PlaceWorker_TurretRadius().DrawGhost(null, Center, default, default, null);
        Require(Rings.Count == 0 && lines == 0 && PlaceWorker_TurretRadius.TurretRangeOf(null) == 0, "Null gun");
    }
    public static string CheckGun(float range, float minRange)
    {
        // Skip ThingDef's default texture initialization for a headless process.
        ThingDef tower = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        ThingDef gun = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        tower.building = new BuildingProperties { turretGunDef = gun };
        var verbs = new List<VerbProperties> {
            new VerbProperties { range = 1, verbClass = typeof(object) },
            new VerbProperties { range = range, minRange = minRange, verbClass = typeof(TestShot) }
        };
        typeof(ThingDef).GetField("verbs", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(gun, verbs);
        Require(PlaceWorker_TurretRadius.TurretRangeOf(tower) == range, "Wrong verb chosen");
        bool large = range >= GenRadial.MaxRadialPatternRadius;
        Reset(range, Color.white);
        new PlaceWorker_TurretRadius().DrawGhost(tower, Center, default, default, null);
        Finish(large);
        Require(Rings.Count == (large ? 0 : 1) + (minRange > 0 ? 1 : 0), "Duplicate or missing ring");
        if (!large) Require(Rings[0] == range, "Wrong outer ring");
        if (minRange > 0) Require(Rings[Rings.Count - 1] == minRange, "Wrong dead zone");
        return "range " + range + ", native rings [" + string.Join(", ", Rings) + "], segments " + lines;
    }
}
'@
foreach ($path in 'Source/Framework/OverlayUtil.cs','Source/PlaceWorker_TurretRadius.cs') {
    $source += [Environment]::NewLine + ((Get-Content (Join-Path $root $path) -Raw) -replace '(?m)^using [^;]+;', '')
}
Add-Type -TypeDefinition $source -ReferencedAssemblies ($refs + @('System.Collections', 'System.Runtime'))
$xml=[xml](Get-Content -Encoding utf8 -Raw -LiteralPath (Join-Path $root 'Defs/DamageDefs/DamageDefs_Botania_HeavyShell.xml'))
$meteor=$xml.Defs.ThingDef | Where-Object { $_.defName -eq 'Botania_MeteorIncoming' }
if($meteor.graphicData.drawRotated -ne 'false' -or $meteor.skyfaller.rotateGraphicTowardsDirection -ne 'true'){throw 'Wrong angle flags'}
[MeteorProbe]::Test([float]$meteor.skyfaller.speed)
Write-Output 'Checked meteor trail at nine angles and all four rotations'
[RingRecorder]::CheckBoundary()
Write-Output "Checked native cutoff $([Verse.GenRadial]::MaxRadialPatternRadius), color, altitude, closed geometry, invalid inputs"

$buildings = [xml](Get-Content (Join-Path $root 'Defs/ThingDefs_Buildings/Buildings_Botania_TurretFlowers.xml') -Raw)
$guns = [xml](Get-Content (Join-Path $root 'Defs/ThingDefs_Items/Weapons_Botania_TurretFlowers.xml') -Raw)
$count = 0
foreach ($tower in $buildings.Defs.ThingDef) {
    if ($tower.placeWorkers.li -notcontains 'Botania.PlaceWorker_TurretRadius') { continue }
    $gun = $guns.Defs.ThingDef | Where-Object { $_.defName -eq $tower.building.turretGunDef }
    $shot = $gun.verbs.li | Where-Object { $_.verbClass -eq 'Botania.Verb_ManaTurretShot' }
    if (!$shot -or !$shot.range) { throw "Missing gun for $($tower.defName)" }
    foreach ($radius in $shot.range, $shot.minRange) {
        if ([float]$radius -ge [Verse.GenRadial]::MaxRadialPatternRadius -and [float]$radius -lt 90) {
            throw "Vanilla Building_TurretGun would draw an unsafe ring: $radius"
        }
    }
    Write-Output "$($tower.defName) $([RingRecorder]::CheckGun($shot.range, [float]$shot.minRange))"
    $count++
}
if ($count -ne 3) { throw "Expected three guns, got $count" }
