using System.Numerics;
using HarmonyLib;
using Meitou.Content;
using Meitou.Game.Ui;
using Meitou.Data.Ui;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Stat = Meitou.Data.Gameplay.Bodies.StatsEnumerated;

void Check(bool pass, string label)
{
    if (!pass) throw new Exception(label);
    Console.WriteLine("OK " + label);
}

void Near(float? actual, float expected, string label) =>
    Check(actual is float value && Math.Abs(value - expected) < .001f, $"{label} ({actual}, expected {expected})");

const string name = "PersonalityQuirks-Meitou";
var path = Path.Combine(Path.GetFullPath("../../../../bin/Release/net11.0", AppContext.BaseDirectory), name + ".mod");
using (var stream = File.OpenRead(path))
    Check(FcsReader.Read(stream).Records.Count == 0, "Empty FCS mod");
var db = new GameDatabase();
var population = new PopulationData { Db = db, Sites = [], Factions = [] };
if (args.Contains("--es")) Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with { Code = "es_ES", IsDefault = false });
var host = ModHost.Load(new([new ModInfo(name, path, ModSource.Local)], db, population, () => null, GameVersion: new(0,59,2)));
Check(host.Mods.Count == 1 && host.Refused.Count == 0, "Release mod loader " + string.Join(" ", host.Notices));
var Injured = AccessTools.Method(host.Mods.Single().Assemblies.Single().GetType("PersonalityQuirks.Panic"), "BadlyInjured").CreateDelegate<Func<CharacterCold, bool>>();
var settings = host.Settings.Single().Settings;
Check(settings.Count == 4 && host.KeyActions.Count == 0 && host.UiExtensions.Count == 1, "MCM, no debug hotkey, HUD registration");
// Build the real Mods page entries without a renderer. These local switches have no server or preset dependency.
var rowsType = typeof(ModHost).Assembly.GetType("Meitou.Game.Settings.ModSettingsRows", true)!;
var rows = Activator.CreateInstance(rowsType, new object[] { null });
var buildEntry = AccessTools.Method(rowsType, "ModSettingEntry");
foreach (var setting in settings)
{
    var row = buildEntry.Invoke(rows, [setting, "mod:personality-quirks-meitou", 1, null]);
    Check(AccessTools.Property(row.GetType(), "Toggle").GetValue(row) is not null &&
        AccessTools.Property(row.GetType(), "Label").GetValue(row) is string { Length: > 0 }, "MCM switch " + setting.Key);
}
var combat = new CombatSystem([], CombatConstants.BaseGame, GameConstants.Default, BodyOptions.Default, AnimationLengths.Empty);
var flee = new FleeSystem(population.Relations, combat);
var system = host.Simulation!.Systems.Single().Create(new SystemBuildContext(population, [flee]))!;
var ground = new OpenGroundWalkability((x, z) => 300);
using var world = new World(new WorldSettings { Seed = 17, Threads = 1, PublishSnapshots = false }, ground,
    [new PlayerSystem(), new MovementSystem(new PathService(ground, true)), system]);
var head = new BodyPartTemplate { StringId = "head", Type = BodyPartType.Head };
var arm = new BodyPartTemplate { StringId = "arm", Type = BodyPartType.Arm };
var race = new RaceData { Name = "test", StringId = "test", Anatomy = [new(head,100,100), new(arm,100,100)] };
var weapon = new WeaponInstance(new WeaponData { StringId = "blade", CanBlock = true, SkillCategory = 1 }, default);
CharacterCold Actor(Tag tag, bool player = true)
{
    var c = new CharacterCold { Race = race, Medical = MedicalState.Create(race, 50), Stats = new(), IsPlayer = player,
        Name = tag.ToString(), Personality = (int)tag, Fighter = new Fighter(weapon), Inventory = new() };
    foreach (var stat in new[] { Stat.Strength, Stat.MeleeAttack, Stat.MeleeDefence, Stat.Dodge, Stat.Stealth, Stat.Science,
        Stat.Labouring, Stat.Medic, Stat.Assassination }) c.Stats[stat] = 50;
    world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 300, 1000), WalkSpeed = 15, MaxSpeed = 40 }, c, 0);
    return c;
}
var c = Actor(Tag.Honorable);
var npc = Actor(Tag.Dumb, false);
var rolled = Actor(Tag.None);
world.TellReady(false);
void Refresh(Tag tag)
{
    c.Personality = (int)tag;
    ((IWorldReady)system).Ready(world, false);
}
Check(rolled.Personality > 0, "Meitou assigns missing personalities");
Near(CombatSystem.MeleeDefence(world, 0), 52.5f, "Honorable");
Near(npc.Stats[Stat.Labouring], 50, "NPC buffs off");
Refresh(Tag.Brave);
Near(CombatSystem.MeleeDefence(world, 0), 55, "Brave");
Refresh(Tag.ColdCruel);
Near(CombatSystem.AttackSkill(world, 0), 52.5f, "Cold");
Refresh(Tag.Maniacal);
Near(CombatSystem.AttackSkill(world, 0), 55, "Maniacal attack");
Near(CombatSystem.MeleeDefence(world, 0), 45, "Maniacal defence");
c.Stats[Stat.MeleeDefence] = -10;
Near(CombatSystem.MeleeDefence(world, 0), -11, "Negative defence");
Refresh(Tag.Brave);
Near(CombatSystem.MeleeDefence(world, 0), -9, "Negative defence with bonus");
var stealth = Orders.Stealth(c);
Refresh(Tag.Traitorous);
Near(Orders.Stealth(c), stealth * 1.1f, "Traitorous");
c.Stats[Stat.Stealth] = 99;
Near(Orders.Stealth(c), 1, "Stealth cap");
Refresh(Tag.Normal);
var dodge = CombatSystem.EffectiveDodge(world, 0)!.Value;
Refresh(Tag.Fearful);
Near(CombatSystem.EffectiveDodge(world, 0), dodge * 1.1f, "Fearful");
Refresh(Tag.Smart);
Near(c.Stats[Stat.Science], 55, "Smart");
Near(c.Stats.Stored(Stat.Science), 50, "No trained skill change");
Refresh(Tag.Dumb);
Near(c.Stats[Stat.Science], 50, "Old effect removed");
Near(c.Stats[Stat.Labouring], 55, "Dumb");
Refresh(Tag.WarmKind);
Refresh(Tag.WarmKind);
Near(c.Stats[Stat.Medic], 55, "Kind with no stacking");
Near(c.Stats[Stat.Assassination], 47.5f, "Kind penalty");
Near(c.Stats[Stat.Robotics], 1, "No robot bonus");
Check(c.OrderQueue.Count == 0, "No medical orders");
settings.Single(s => s.Key == "PlayerStats").Set(false);
settings.Single(s => s.Key == "NpcStats").Set(true);
Refresh(Tag.WarmKind);
Near(c.Stats[Stat.Medic], 50, "Player buffs off");
Near(npc.Stats[Stat.Labouring], 55, "NPC buffs on");
npc.IsPlayer = true;
Refresh(Tag.Fearful);
Near(npc.Stats[Stat.Labouring], 50, "Recruitment");
Check(!Injured(c), "Healthy player");
c.Medical.Parts.Single(p => p.Template.Type == BodyPartType.Arm).Flesh = 10;
Check(!Injured(c), "Arm excluded");
c.Medical.Parts.Single(p => p.Template.Type == BodyPartType.Head).Flesh = 50;
Check(!Injured(c), "Half health threshold");
c.Medical.Parts.Single(p => p.Template.Type == BodyPartType.Head).Flesh = 49;
Check(Injured(c), "Head injury");
c.Medical.Parts.Single(p => p.Template.Type == BodyPartType.Head).Flesh = 100;
c.Medical.Blood = 1;
Check(Injured(c), "Blood loss");
world.Player.Faction = c.Faction;
var squad = new Squad { Id = world.Squads.NextId(), TemplateId = "test", Faction = c.Faction };
world.Squads.Add(squad);
c.SquadId = squad.Id;
squad.Members.Add(world.Characters.IdOf(0));
squad.Leader = squad.Members[0];
world.Commands.Enqueue(new MoveOrder([world.Characters.IdOf(0)], new(15000, 300, 1000)) { Tick = world.Tick });
world.RunTick(false);
var original = c.OrderQueue.Front;
Check(original is not null, "Move order queued");
int second = (int)MathF.Round(1 / world.TickSeconds);
bool Running() => c.OrderQueue.Front?.Row == TaskType.RunAwayForced;
void Fight(int seconds)
{
    for (int i = 0; i < second * seconds && !Running(); i++)
    {
        c.InCombat = true;
        world.RunTick(false);
    }
}
settings.Single(s => s.Key == "PlayerPanic").Set(false);
Fight(30);
Check(!Running(), "MCM disables panic");
settings.Single(s => s.Key == "PlayerPanic").Set(true);
Fight(180);
Check(Running() && c.Running?.Row == TaskType.RunAway, "Fearful ordered to flee");
Check(c.OrderQueue.Count == 2 && c.OrderQueue[1] == original, "Move order preserved");
c.InCombat = false;
world.RunTicks(9 * second);
Check(Running() && c.OrderQueue.Count == 2, "One active panic order");
world.RunTicks(2 * second);
Check(!Running() && c.OrderQueue.Front == original && original.Started, "Panic releases the queue");
Fight(12);
Check(!Running(), "Panic cooldown");
c.InCombat = false;
npc.IsPlayer = false;
npc.Personality = (int)Tag.Fearful;
settings.Single(s => s.Key == "NpcPanic").Set(false);
void NpcFight(int seconds)
{
    for (int i = 0; i < second * seconds && npc.OrderQueue.Count == 0; i++)
    {
        npc.InCombat = true;
        world.RunTick(false);
    }
}
NpcFight(30);
Check(npc.OrderQueue.Count == 0, "NPC panic disabled");
settings.Single(s => s.Key == "NpcPanic").Set(true);
NpcFight(180);
Check(npc.OrderQueue.Front?.Row == TaskType.RunAwayForced, "Uninjured NPC panic");
settings.Single(s => s.Key == "NpcPanic").Set(false);
world.RunTicks(second * 2);
Check(npc.OrderQueue.Count == 0, "Disabling panic ends active flight");
settings.Single(s => s.Key == "PlayerStats").Set(true);
c.Personality = (int)Tag.WarmKind;
world.RunTicks(2 * second);
Near(c.Stats[Stat.Medic], 55, "Live MCM update");
var ui = host.UiExtensions.Single();
var extras = ((ISnapshotSource)system).Publish(world);
var unit = new CharacterSnapshot(world.Characters.IdOf(0), null, default, 0, []);
var snapshot = new WorldSnapshot(world.Tick, [unit]) { Extras = [extras] };
var context = new UiCharacterContext(unit, snapshot, () => world.Tick, _ => throw new Exception("UI issued command"));
var lines = (IReadOnlyList<UiCharacterLine>)AccessTools.Method(ui.GetType(), "Lines").Invoke(ui, [context]);
Check(lines.Single().Tooltip.Contains("+10%"), "HUD shows active effects");
AccessTools.Field(ui.GetType(), "_view").SetValue(ui, extras);
UiControl Panel(string name, UiRect bounds) => new(name, "Widget", bounds, "", "", "", true, new Dictionary<string,string>(), default);
var controls = new List<UiControl>
{
    Panel("AttributesPanel", new(484, 284, 233, 167)),
    Panel("lbDescription", new(480, 570, 255, 20))
};
var stats = AccessTools.Property(typeof(ModHost), "StatsContent").GetValue(host);
AccessTools.Method(stats.GetType(), "Contribute").Invoke(stats, [unit.Id, controls]);
Check(controls.Count == 4 && controls[3].Caption.Contains("+10%") && controls[2].Bounds.Y > 451 &&
    controls[3].Bounds.Y + controls[3].Bounds.Height < 570, "Faithful stats layout leaves attributes and description free");

if (args.Contains("--native"))
{
    Refresh(Tag.Fearful);
    AccessTools.Field(ui.GetType(), "_view").SetValue(ui, ((ISnapshotSource)system).Publish(world));
    NativeCheck.Run(unit, Check);
}
enum Tag { None, Honorable, Traitorous, Smart = 5, Dumb, Brave = 9, Fearful, WarmKind, ColdCruel, Normal, Maniacal }
