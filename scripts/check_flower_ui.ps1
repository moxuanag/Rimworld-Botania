# RimWorld 1.7. Run after building Botania.dll. No UI assets, save or map are loaded.
param([string]$Game = $env:RIMWORLD_DIR, [string]$ModAssembly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Game) { throw 'Pass -Game or set RIMWORLD_DIR.' }
if (-not $ModAssembly) { $ModAssembly = Join-Path $root 'Assemblies/Botania.dll' }
$refs = @('Waylith.dll','UnityStubs.dll','Assembly-CSharp.dll') | ForEach-Object { Join-Path $Game $_ }
$refs += (Resolve-Path -LiteralPath $ModAssembly).ProviderPath
foreach ($file in $refs) { [void][System.Reflection.Assembly]::LoadFrom($file) }

# Run the real flower card code, replacing the UI classes that require a loaded game.
$code = @'
using System;
using System.Runtime.CompilerServices;
using Designator = UiButton;
using Designator_Build = BuildButton;
using Designator_Dropdown = UiDropdown;
using DesignationCategoryDef = UiCategory;
'@ + [Environment]::NewLine + (Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Source/FlowerDropdown.cs')) + @'

class UiCategory : Def { public List<UiButton> AllResolvedDesignators = new(); }
class UiButton {
    public float Order;
    public bool Unlocked;
    public virtual bool Visible => Unlocked;
    public virtual string Label => "";
}
class BuildButton : UiButton {
    public DesignatorDropdownGroupDef designatorDropdown;
    public BuildButton PlacingDef => this;
}
class UiDropdown : UiButton {
    private UiButton activeDesignator;
    public UiButton Selected => activeDesignator;
    public List<UiButton> Elements = new();
    public void Add(UiButton b) { Elements.Add(b); activeDesignator ??= b; }
    public void SetActiveDesignator(UiButton b, bool explicitlySet) => activeDesignator = b;
}
public static class FlowerUiProbe {
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static void Card(string name, string label) {
        Check(typeof(RimWorld.Designator_Dropdown).GetField("activeDesignator", BindingFlags.Instance|BindingFlags.NonPublic)?.FieldType == typeof(Verse.Designator), "verify the RimWorld dropdown API");
        var group = new DesignatorDropdownGroupDef { defName=name, label=label };
        var raw = new UiDropdown();
        var a = new BuildButton { designatorDropdown=group, Order=1 };
        var b = new BuildButton { designatorDropdown=group, Order=2, Unlocked=true };
        var c = new BuildButton { designatorDropdown=group, Order=3, Unlocked=true };
        raw.Add(c); raw.Add(a); raw.Add(b);
        var cards = new List<UiButton> { raw };
        Botania.FlowerDropdown.Organize(cards);
        var card = (UiDropdown)cards[0];
        Check(card.Label == label && card.Order == 1, name);
        Check(card.Elements[0] == a && card.Elements[1] == b && card.Elements[2] == c, name);
        Check(card.Visible && card.Selected == b, "locked first flower");
        card.SetActiveDesignator(c,true);
        a.Unlocked=true;
        Check(card.Visible && card.Selected == c, "lost player selection");
        c.Unlocked=false;
        Check(card.Visible && card.Selected == a, "locked flower after switching save");
        a.Unlocked=b.Unlocked=false;
        Check(!card.Visible, "empty card");
    }
    public class Price : StatWorker {
        public static float Value;
        public override float GetValueUnfinalized(StatRequest req, bool applyPostProcess) => Value;
    }
    public static void Prices(float multiplier) {
        // Supply a market-value stat without bootstrapping every DefOf in the game.
        var binding=typeof(DefOfHelper).GetField("bindingNow",BindingFlags.NonPublic|BindingFlags.Static);
        binding.SetValue(null,true);
        try { StatDefOf.MarketValue = new StatDef { workerClass=typeof(Price) }; }
        finally { binding.SetValue(null,false); }
        var flower = new Botania.CompMatterFlower { props=new Botania.CompProperties_MatterFlower { manaMultiplier=multiplier } };
        var item=(ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        var type=flower.GetType();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var calc=type.GetMethod("CostFor",flags);
        var format=type.GetMethod("FormatCost",BindingFlags.Static|BindingFlags.NonPublic);
        type.GetField("matterMaterial",flags).SetValue(flower,item);
        foreach (float price in new[]{0.12345f,1.9f,3.125f,500f})
        foreach (int count in new[]{1,3,75}) {
            Price.Value=price;
            type.GetMethod("SetCount",flags).Invoke(flower,new object[]{count});
            float cost=(float)calc.Invoke(flower,new object[]{item,count});
            var text=(string)format.Invoke(null,new object[]{cost});
            Check(cost==price*count*multiplier && Math.Abs(cost-float.Parse(text))<0.0001f, text);
            Check((float)type.GetProperty("CurrentCost",flags).GetValue(flower)==cost, "cost mismatch");
        }
        foreach (var method in new[]{type.GetMethod("ShowMaterialMenu",flags),type.GetMethod("TryProduce",flags),
                    type.GetNestedType("Dialog_MatterCount",BindingFlags.NonPublic).GetMethod("DoWindowContents")}) {
            byte[] il=method.GetMethodBody().GetILAsByteArray();
            bool usesCost=false;
            for(int i=0;i+4<il.Length;i++)
                if ((il[i]==0x28 || il[i]==0x6F) && BitConverter.ToInt32(il,i+1)==calc.MetadataToken) usesCost=true;
            Check(usesCost, method.Name+" must use CostFor");
        }
    }
}
'@
Add-Type -TypeDefinition $code -ReferencedAssemblies ($refs + @('System.Runtime','System.Collections'))

$buildings = Get-ChildItem (Join-Path $root 'Defs/ThingDefs_Buildings') -Filter '*.xml' | ForEach-Object {
    ([xml](Get-Content -Raw -Encoding UTF8 -LiteralPath $_.FullName)).Defs.ThingDef
}
$category = [xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Defs/DesignationCategoryDefs/DesignationCategoryDefs_Botania.xml'))
$parents = @{}
foreach ($building in $buildings) {
    if ($building.Abstract -eq 'True') { $parents[$building.Name] = $building }
}
$groups = [ordered]@{
    ManaFlowers = 'Daybloom Nightshade Endoflame BitterBloom RosaArcana TidalFungus DeathrestOrchid PsyfocusBloom FurnaceOrchid LifeOrchid'
    FunctionFlowers = 'PureDaisy FertilityFlower HealingBloom StormBloom ClearMindLotus MatterFlower'
    DefenseFlowers = 'ThornFlower Thornbell Blastcalyx AncientStarfall'
}
$last = 0
foreach ($key in $groups.Keys) {
    $name = "Botania_$key"
    $def = $category.Defs.DesignatorDropdownGroupDef | Where-Object defName -eq $name
    if (-not $def.label -or $def.useGridMenu -eq 'true') { throw "Invalid card $name" }
    [FlowerUiProbe]::Card($name,$def.label)
    $children = $buildings | Where-Object {
        $_.defName -and ($_.designatorDropdown ?? $parents[$_.ParentName].designatorDropdown) -eq $name
    } | Sort-Object { [int]$_.uiOrder }
    if (($children.defName -replace '^Botania_', '' -join ' ') -ne $groups[$key]) { throw "Wrong flower order: $name" }
    foreach ($child in $children) {
        if (($child.designationCategory ?? $parents[$child.ParentName].designationCategory) -ne 'Botania' -or
            -not $child.researchPrerequisites.li -or [int]$child.uiOrder -le $last) { throw $child.defName }
        $last = [int]$child.uiOrder
    }
    "PASS $name $($children.Count) sorted flowers, hidden and selected entries"
}

$matter = $buildings | Where-Object defName -eq 'Botania_MatterFlower'
$cost = ($matter.comps.li | Where-Object Class -eq 'Botania.CompProperties_MatterFlower').manaMultiplier
if ([float]$cost -le 0) { throw 'Missing matter cost' }
[FlowerUiProbe]::Prices([float]$cost)
foreach ($language in 'ChineseSimplified (简体中文)','English') {
    $data = [xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root "Languages/$language/Keyed/Botania.xml"))
    $label = $data.LanguageData.'Botania.Matter.MaterialCost' -f 'Steel',3,456
    if ($label -notmatch 'Steel.*3.*456.*(mana|魔力)') { throw $label }
}
'PASS material picker, quantity, inspection and production share the same price for 12 price/quantity pairs'
