# After compiling Botania, run with pwsh -NoProfile -File scripts/check_healing.ps1 -Game <RimWorld>.
# Exercise the installed engine's grid, reservations, bed slots and the compiled mod's haul decisions.
param([string]$Game = $env:RIMWORLD_DIR, [string]$Mod = "$PSScriptRoot/../Assemblies/Botania.dll")
$ErrorActionPreference = 'Stop'
if (-not $Game) { throw 'Pass -Game or set RIMWORLD_DIR to the RimWorld 1.7 directory.' }
$refs = @('Waylith.dll', 'UnityStubs.dll', 'Assembly-CSharp.dll') | ForEach-Object { Join-Path $Game $_ }
$refs += (Resolve-Path -LiteralPath $Mod).ProviderPath
foreach ($file in $refs) { [void][System.Reflection.Assembly]::LoadFrom($file) }
$source = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;
using Verse.AI;
using Botania;

public class HealingProbe : CompHealingBloom
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static T Raw<T>() => (T) RuntimeHelpers.GetUninitializedObject(typeof(T));
    static void Set<T>(T obj, string field, object value) => typeof(T).GetField(field, Fields).SetValue(obj, value);
    static object Get<T>(T obj, string field) => typeof(T).GetField(field, Fields).GetValue(obj);
    static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
    object Call(string name, params object[] args) => typeof(CompHealingBloom).GetMethod(name, Fields).Invoke(this, args);
    static void Place(Thing thing, IntVec3 pos) => Set(thing, "positionInt", pos);
    static HealingProbe Flower(ThingDef def, int x)
    {
        var b = Raw<Building>();
        b.def = def;
        Place(b, new IntVec3(x, 0, 10));
        var f = new HealingProbe { parent = b, props = new CompProperties_HealingBloom {radius = 5} };
        Set<ThingWithComps>(b,"comps",new List<ThingComp>{f});
        return f;
    }

    public static void Run()
    {
        // Private empty world in the test process, no game or save files.
        // ListerThings checks ThingDefOf.MinifiedThing during lookups.
        var binding = typeof(DefOfHelper).GetField("bindingNow",BindingFlags.NonPublic | BindingFlags.Static);
        binding.SetValue(null,true);
        RuntimeHelpers.RunClassConstructor(typeof(ThingDefOf).TypeHandle);
        binding.SetValue(null,false);
        var map = Raw<Map>();
        var game = Raw<Game>();
        Current.Game = game;
        Set(game,"maps",new List<Map>{map});
        var init = Raw<GameInitData>();
        init.playerFaction = Raw<Faction>();
        Set(game,"initData",init);
        map.info = Raw<MapInfo>();
        map.info.Size = new IntVec3(40, 1, 40);
        map.cellIndices = new CellIndices(map);
        map.thingGrid = new ThingGrid(map);
        map.listerThings = new ListerThings(ListerThingsUse.Global, null);
        map.reservationManager = new ReservationManager(map);
        map.areaManager = new AreaManager(map);
        var home = Raw<Area_Home>();
        Set<Area>(home,"areaManager",map.areaManager);
        var grid = new BoolGrid(map);
        Set<Area>(home,"innerGrid",grid);
        Set(map.areaManager,"areas",new List<Area>{home});
        var def = Raw<ThingDef>();
        def.defName = "Botania_HealingBloom";
        var a = Flower(def, 10);
        var b = Flower(def, 25);
        var byDef = (Dictionary<ThingDef,List<Thing>>) Get(map.listerThings,"listsByDef");
        byDef.Add(def, new List<Thing>{a.parent,b.parent});
        var p = Raw<Pawn>();
        p.health = Raw<Pawn_HealthTracker>();
        Set(p.health,"healthState",PawnHealthState.Down);
        Set<Thing>(p,"factionInt",init.playerFaction);
        map.mapPawns = new MapPawns(map);
        ((List<Pawn>) Get(map.mapPawns,"pawnsSpawned")).Add(p);
        foreach (bool mana in new[]{true,false}) {
            a.Core.SetHasMana(mana);
            b.Core.SetHasMana(!mana);
            for(int x = -6; x <= 6; x++) for(int z = -6; z <= 6; z++) {
                var c = a.parent.Position + new IntVec3(x,0,z);
                bool covered = x*x + z*z <= 25;
                Require((bool)a.Call("InAnyHealingRange",c) == covered, "incorrect self coverage "+c);
                Require((bool)b.Call("InAnyHealingRange",c) == covered, "incorrect other coverage "+c);
                if(!covered) continue;
                Place(p,c);
                grid[c]=true;
                Require((bool)a.Call("CanHaul",p), "fixture not haulable");
                a.Call("TryHaul");
                b.Call("TryHaul");
                Require(!(bool)a.Call("HaulPending",p,IntVec3.Invalid), "rehauled inside radius "+c);
            }
        }
        Console.WriteLine("PASS all 81 cells with two flowers, swapped payment states and no beds");
        var bed = Raw<Building_Bed>();
        bed.def = Raw<ThingDef>();
        bed.def.size = new IntVec2(2,2);
        Place(bed, new IntVec3(13,0,10));
        var assign = new CompAssignableToPawn_Bed{parent=bed};
        Set<ThingWithComps>(bed,"comps",new List<ThingComp>{assign});
        var other = Raw<Pawn>();
        p.def = other.def = Raw<ThingDef>();
        p.def.defName = "Human";
        p.thingIDNumber = 1;
        assign.AssignedPawnsForReading.Add(other);
        assign.AssignedPawnsForReading.Add(p);
        var slot = bed.GetSleepingSlotPos(1);
        Place(p,a.parent.Position);
        Require((IntVec3)a.Call("HaulDestination",p,bed)==slot, "no bed upgrade or wrong double-bed slot");
        var queue = (IList)Get<CompHealingBloom>(a,"haulAnims");
        var anim = Activator.CreateInstance(queue.GetType().GenericTypeArguments[0]);
        anim.GetType().GetField("pawn").SetValue(anim,other);
        anim.GetType().GetField("destCell").SetValue(anim,slot);
        queue.Add(anim);
        Require((bool)b.Call("HaulPending",other,IntVec3.Invalid),"double pickup");
        Require(!((IntVec3)b.Call("HaulDestination",p,bed)).IsValid,"booked slot claimed twice");
        queue.Clear();
        var reservations = map.reservationManager.ReservationsReadOnly;
        reservations.Add(new ReservationManager.Reservation(other,Raw<Job>(),1,-1,p,null));
        Require(!(bool)a.Call("CanHaul",p),"interrupted manual rescue");
        reservations.Clear();
        Require((bool)a.Call("CanHaul",p),"rescue remained blocked after release");
        map.fogGrid = Raw<FogGrid>();
        map.edificeGrid = new EdificeGrid(map);
        map.pathing = Raw<Pathing>();
        using var paths = new PathGrid(map, Raw<PathGridDef>());
        var context = new PathingContext(map,paths);
        Set(map.pathing,"normal",context);
        Set(map.pathing,"fenceBlocked",context);
        p.def.race = Raw<RaceProperties>();
        def.passability = Traversability.PassThroughOnly;
        map.thingGrid.ThingsListAt(a.parent.Position).Add(a.parent);
        Place(p,new IntVec3(17,0,10));
        Require(!(bool)a.Call("CanHaul",p),"outside home area");
        grid[p.Position]=true;
        var landing = (IntVec3)a.Call("HaulDestination",p,null);
        Require(landing.IsValid && landing != a.parent.Position && landing.InHorDistOf(a.parent.Position,5),"no valid landing");
        Place(p,landing);
        grid[landing]=true;
        Require(!((IntVec3)a.Call("HaulDestination",p,null)).IsValid,"immediate repeat after landing");
        Place(p,new IntVec3(17,0,10));
        var wall = Raw<Building>();
        wall.def = Raw<ThingDef>();
        wall.def.passability = Traversability.Impassable;
        for(int i=0; i<GenRadial.NumCellsInRadius(5); i++)
            map.thingGrid.ThingsListAt(a.parent.Position+GenRadial.RadialPattern[i]).Add(wall);
        Require(!((IntVec3)a.Call("HaulDestination",p,null)).IsValid,"blocked circle fell back to another cell");
        Require(!(bool)a.Call("TryStartHaul",p),"launched without valid landing");
        Console.WriteLine("PASS home area, ground rescue, no second haul and no launch into blocked circle");
        Set<CompHealingBloom>(a,"haulColonists",false);
        Require(!(bool)a.Call("CanHaul",p),"ignored faction toggle");
        Console.WriteLine("PASS assigned double-bed slot, cross-flower claims, manual rescue and toggle");
    }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies ($refs + @('System.Collections','System.Runtime','System.Console'))
[HealingProbe]::Run()
