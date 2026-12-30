# pwsh -NoProfile -File scripts/check_boss_skills.ps1 -Game <RimWorld>
# Exercise Gaia's shared aiming code and the stag's ground telegraph against the game assemblies.
param(
    [string]$Game = $env:RIMWORLD_DIR,
    [string]$ModDll = (Join-Path $PSScriptRoot '../Assemblies/Botania.dll')
)
$ErrorActionPreference = 'Stop'
if (-not $Game) { throw 'Pass -Game or set RIMWORLD_DIR to the RimWorld 1.7 directory.' }
$refs = @('Waylith.dll', 'UnityStubs.dll', 'Assembly-CSharp.dll') | ForEach-Object { Join-Path $Game $_ }
$refs += (Resolve-Path -LiteralPath $ModDll).ProviderPath
foreach ($file in $refs) { [void][System.Reflection.Assembly]::LoadFrom($file) }
$source = @'
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Botania;
using UnityEngine;
using Verse;

public static class GaiaAimTest
{
    public static void Run()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var boss = (Pawn_GaiaBoss)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_GaiaBoss));
        // Keep the pawn off-map. Use a nonzero origin to catch absolute vs. relative aim errors.
        typeof(Thing).GetField("mapIndexOrState", flags).SetValue(boss, (sbyte)-1);
        typeof(Thing).GetField("positionInt", flags).SetValue(boss, new IntVec3(100, 0, 90));
        var cast = typeof(Pawn_GaiaBoss).GetMethod("AimCast", flags).CreateDelegate<Action<IntVec3>>(boss);
        var aim = typeof(Pawn_GaiaBoss).GetProperty("Aim", flags).GetMethod.CreateDelegate<Func<Vector3>>(boss);
        void Check(int x, int z)
        {
            var delta = new IntVec3(x, 0, z);
            cast(boss.Position + delta);
            // The nearest cardinal must face the dominant component. Either tie is valid on a diagonal.
            var facing = boss.Rotation.FacingCell;
            if (facing.x * x + facing.z * z != Math.Max(Math.Abs(x), Math.Abs(z)))
                throw new Exception($"Incorrect Gaia facing for {delta}: {facing}");
            var error = (aim() - delta.ToVector3().normalized).sqrMagnitude;
            if (!float.IsFinite(error) || error > 1e-8f)
                throw new Exception($"Incorrect Gaia cast vector for {delta}: {aim()}");
        }
        Check(-8, -4); // Reported leap target.
        for (int x = -64; x <= 64; ++x)
            for (int z = -64; z <= 64; ++z)
                if (x != 0 || z != 0) Check(x, z);
        foreach (var rot in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
        {
            boss.Rotation = rot;
            cast(boss.Position);
            if (boss.Rotation != rot || aim() != rot.FacingCell.ToVector3())
                throw new Exception($"Same-cell cast changed facing: {rot}");
        }
    }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies ($refs + @('System.Runtime'))
[GaiaAimTest]::Run()
Write-Host 'PASS Gaia AimCast at (-8, 0, -4), 16640 offsets and four same-cell facings'

# A loaded telegraph can outlive its caster. Only its impact sprite should shift.
$type = [Botania.GroundTelegraph].GetNestedType('Entry', 'NonPublic')
$entry = [Activator]::CreateInstance($type)
$entry.cell = [Verse.IntVec3]::new(29, 0, 41)
$entry.fadeTexturePath = [Botania.StagRune]::ImpactTexture
$draw = $type.GetMethod('DrawPosition', [Reflection.BindingFlags]'Instance,NonPublic')
foreach ($done in $false, $true) {
    $p = $draw.Invoke($entry, @($done))
    $z = 41.5
    if ($done) { $z += 1 }
    if ($p.x -ne 29.5 -or $p.z -ne $z -or $entry.cell.z -ne 41) { throw "Stag draw offset at warnDone=$done" }
}
$entry.fadeTexturePath = $null
if ($draw.Invoke($entry, @($true)).z -ne 41.5) { throw 'Unrelated telegraph shifted' }
if ([Botania.StagRune]::DiameterCells -ne 6 -or [Botania.StagRune]::ImpactTicks -ne 60) {
    throw 'Recheck the impact sprite anchor and duration'
}
Write-Host 'PASS stag telegraph at target, impact +1 cell, target and other telegraphs unchanged'

$defs = Join-Path $PSScriptRoot '../Defs/ThingDefs_Races'
$gaia = ([xml](Get-Content -LiteralPath "$defs/Races_Botania_Gaia.xml" -Raw -Encoding UTF8)).Defs.ThingDef
$warden = ([xml](Get-Content -LiteralPath "$defs/Races_Botania_Bosses.xml" -Raw -Encoding UTF8)).Defs.ThingDef |
    Where-Object defName -eq 'Botania_TerrasteelWarden'
foreach ($type in 'Sharp', 'Blunt', 'Heat') {
    $stat = "ArmorRating_$type"
    $difference = [double]$gaia.statBases.$stat - [double]$warden.statBases.$stat
    if ([Math]::Abs($difference - 0.05) -gt 0.00001) { throw "Unexpected Gaia armor difference: $stat" }
}
Write-Host 'PASS Gaia base armor exceeds Warden by five percentage points for sharp, blunt and heat'
