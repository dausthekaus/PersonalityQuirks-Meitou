using Meitou.Simulation.Production;
using Meitou.Data.Gameplay.Construction;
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
var workshop = Array.IndexOf(args, "--workshop");
var folder = workshop >= 0 ? Path.GetFullPath(args[workshop + 1])
    : Path.GetFullPath("../../../../bin/Release/net11.0", AppContext.BaseDirectory);
var path = Path.Combine(folder, name + ".mod");
using (var stream = File.OpenRead(path))
    Check(FcsReader.Read(stream).Records.Count == 0, "Empty FCS mod");
var db = new GameDatabase();
var population = new PopulationData { Db = db, Sites = [], Factions = [], Relations = FactionRelations.Build([
    new FactionData { Name = "a", Id = "a", DefaultRelation = -100 },
    new FactionData { Name = "b", Id = "b", DefaultRelation = -100 }]) };
if (args.Contains("--es")) Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with { Code = "es_ES", IsDefault = false });
var mods = new List<ModInfo> { new(name, path, workshop >= 0 ? ModSource.Workshop : ModSource.Local) };
if (args.Contains("--craftcrit"))
    mods.Insert(0, new("CraftCrit-Meitou", Path.GetFullPath("../MeitouCraftCrit/artifacts/CraftCrit-Meitou/CraftCrit-Meitou.mod"), ModSource.Local));
var host = ModHost.Load(new(mods, db, population, () => null, GameVersion: new(0,59,2)));
Check(host.Mods.Count == mods.Count && host.Refused.Count == 0, "Release mod loader " + string.Join(" ", host.Notices));
var assembly = host.Mods.Last().Assemblies.Single();
using (var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "meitou.json"))))
    Check(assembly.GetName().Version.ToString(3) == manifest.RootElement.GetProperty("version").GetString(),
        "Assembly version matches meitou.json");
var Injured = AccessTools.Method(assembly.GetType("PersonalityQuirks.Panic"), "BadlyInjured").CreateDelegate<Func<CharacterCold, bool>>();
var settings = host.Settings.Last().Settings;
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
var system = host.Simulation!.Systems.Last().Create(new SystemBuildContext(population, [flee, combat]))!;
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
        Stat.Athletics, Stat.Farming, Stat.FriendlyFire, Stat.Labouring, Stat.Medic, Stat.Assassination }) c.Stats[stat] = 50;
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
rolled.Personality = (int)Tag.Normal;
Refresh(Tag.Honorable);
Near(CombatSystem.MeleeDefence(world, 0), 57.5f, "Honorable");
Near(npc.Stats[Stat.Labouring], 50, "NPC buffs off");
Refresh(Tag.Brave);
Near(CombatSystem.MeleeDefence(world, 0), 55, "Brave");
Refresh(Tag.ColdCruel);
Near(CombatSystem.AttackSkill(world, 0), 55, "Cold");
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
Near(CombatSystem.EffectiveDodge(world, 0), dodge, "Fearful");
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
var id = world.Characters.IdOf(0);
var other = world.Characters.IdOf(1);
var ally = world.Characters.IdOf(2);
var speed = (ICombatSpeedFilter)system;
var attention = (ITargetScoreFilter)system;
var blows = (IBlowReactionFilter)system;
var hits = (ICombatHitFilter)system;
float Reload() => speed.Rate(world, new(world.Tick, id, CombatSpeedKind.Reload, 1));
float Score(bool taunt) => attention.Score(world, new(world.Tick, other, id, TargetChoiceKind.Fight, new() { Taunt = taunt }, 100));
c.Stats[Stat.MeleeDefence] = 50;
Refresh(Tag.Brave);
Near(Score(false), 105, "Brave attention");
Check((c.Orders & CharacterOrders.Taunt) == 0, "No forced Taunt");
c.Orders |= CharacterOrders.Taunt;
Near(Score(true), 130, "Taunt attention");
Near(CombatSystem.AttackSkill(world, 0), 55, "Taunt attack");
Near(CombatSystem.MeleeDefence(world, 0), 60, "Taunt defence");
c.Orders &= ~CharacterOrders.Taunt;
Refresh(Tag.Fearful);
Near(Reload(), 1.05f, "Fearful reload");
Near(c.Stats[Stat.Athletics], 55, "Athletics");
Refresh(Tag.Smart);
Near(c.Stats[Stat.Farming], 47.5f, "Farming");
Near(c.Stats[Stat.Labouring], 47.5f, "Labouring");
var machine = new Meitou.Simulation.Production.Machine { Site = "smith", Data = new MachineData { Id = "bench", Name = "bench", Stat = 8 }, Smith = id };
var boost = AccessTools.Method(system.GetType().Assembly.GetType("PersonalityQuirks.Methodical"), "Boost")
    .CreateDelegate<Func<float, object, Meitou.Simulation.Production.Machine, float>>();
var cacheType = typeof(ProductionSystem).Assembly.GetType("Meitou.Simulation.Production.SmithViewCache");
var cache = Activator.CreateInstance(cacheType, db);
AccessTools.Method(cacheType, "Of").Invoke(cache, [world]);
var craftState = new CraftState();
craftState.Queue.Add(new CraftJob(new CraftRecipe(new(CraftKind.Armour,"test",null,0,0), "test",1,[],0)));
int Preview() => ((List<CraftPrediction>)AccessTools.Method(cacheType, "Predictions")
    .Invoke(cache,[machine,new CraftBench(), craftState, 42.5f])).Single().Critical;
Check(Preview() == 6, "Smith view previews 6% instead of 5%");
Near(boost(.05f,world,machine), .06f, "Methodical relative crit");
Near(boost(.99f,world,machine), 1, "Methodical cap");
npc.IsPlayer = true;
npc.Personality = (int)Tag.Normal;
rolled.Personality = (int)Tag.WarmKind;
Refresh(Tag.WarmKind);
Check(Preview() == 5, "Ordinary smith preview");
Near(boost(.05f,world,machine), .05f, "Ordinary crit");
Near(c.Stats[Stat.FriendlyFire], 52.5f, "Kind precision");
foreach (var skill in new[] { Stat.Labouring, Stat.Science, Stat.Engineering, Stat.Robotics, Stat.SmithingWeapon,
    Stat.SmithingArmour, Stat.SmithingBow, Stat.Farming, Stat.Cooking })
    Near(npc.Stats[skill], 1.05f * npc.Stats.Stored(skill), "Non-stacking Cheerful " + skill);
rolled.Personality = (int)Tag.Honorable;
rolled.InCombat = c.InCombat = true;
Refresh(Tag.Honorable);
Near(c.Stats[Stat.FriendlyFire], 52.5f, "Honorable precision");
Near(CombatSystem.MeleeDefence(world, 1), 52.5f, "Non-stacking Rallying");
world.Characters.Next[1].Position.X += 100;
Refresh(Tag.Honorable);
Near(CombatSystem.MeleeDefence(world, 1), 52.5f, "Rally at ten metres");
world.Characters.Next[1].Position.X += 1;
Refresh(Tag.Honorable);
Near(CombatSystem.MeleeDefence(world, 1), 50, "No Rally beyond ten metres");
world.Characters.Next[1].Position.X -= 101;
rolled.InCombat = c.InCombat = false;
Refresh(Tag.Honorable);
Near(CombatSystem.MeleeDefence(world, 1), 50, "Rally ends outside combat");
rolled.Personality = (int)Tag.Normal;
npc.IsPlayer = false;
var packet = new DamagePacket(10,20,30,4,1,.2f);
DamagePacket Hit(int sequence, long tick = 0)
{
    var hit = new PendingHit { Tick = tick, Attacker = id, Victim = other, Source = CombatHitSource.Melee,
        Packet = packet, Sequence = sequence };
    hits.HitLanding(world, ref hit);
    return hit.Packet;
}
Refresh(Tag.ColdCruel);
npc.Medical.Parts[0].Flesh = 49;
Check(Hit(0) == packet, "No friendly Sadistic");
npc.Faction = 1;
npc.Medical.Parts[0].Flesh = 50;
Check(Hit(0) == packet, "Sadistic excludes exactly 75%");
npc.Medical.Parts[0].Flesh = 49;
Check(Hit(0) == packet with { Cut = 11, Blunt = 22, Pierce = 33 }, "Sadistic channels");
npc.Medical.Parts[0].Flesh = 100;
Refresh(Tag.Traitorous);
var read = new CombatSlot[3];
AccessTools.Field(typeof(CombatSystem), "_read").SetValue(combat, read);
read[1] = new() { Generation = other.Generation, TargetSlot = 0, TargetGeneration = id.Generation };
Check(Hit(1) == packet, "Duel");
read[1].TargetSlot = 2;
read[1].TargetGeneration = ally.Generation;
Near(Hit(1).Cut, 11, "Dirty Tactics");
Refresh(Tag.Dumb);
int lucky = Enumerable.Range(0,1000).First(n => Hit(n).Sum == 2 * packet.Sum);
Check(Hit(lucky) == packet, "Luck cooldown");
Check(Hit(lucky, 89 * (long)MathF.Round(1 / world.TickSeconds)) == packet, "Luck still cooling at 89 seconds");
npc.Faction = 0;
npc.Personality = (int)Tag.Dumb;
Refresh(Tag.WarmKind);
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
world.Commands.Enqueue(new MoveOrder([world.Characters.IdOf(0)], new(80000, 300, 1000)) { Tick = world.Tick });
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
var leg = new BodyPartTemplate { StringId = "leg", Type = BodyPartType.Leg };
var injuredRace = race with { Anatomy = [new(head,100,100), new(leg,100,100)] };
var originalBody = c.Medical;
c.Medical = MedicalState.Create(injuredRace, 50);
c.Medical.Parts.Single(p => p.Template.Type == BodyPartType.Leg).Flesh = 10;
Fight(300);
Check(!Running(), "Severe leg injury prevents flight");
c.Medical = originalBody;
Fight(600);
Check(Running() && c.Running?.Row == TaskType.RunAway, "Fearful ordered to flee");
Check(c.OrderQueue.Count == 2 && c.OrderQueue[1] == original, "Move order preserved");
c.InCombat = false;
world.RunTicks(3 * second);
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
NpcFight(60);
Check(npc.OrderQueue.Count == 0, "Healthy NPC stays");
npc.Medical.Blood = 1;
NpcFight(300);
Check(npc.OrderQueue.Front?.Row == TaskType.RunAwayForced, "Injured NPC panic");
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

var ratings = system.GetType().Assembly.GetType("PersonalityQuirks.Ratings");
var avoid = AccessTools.Method(ratings, "Avoidance").CreateDelegate<Func<float, CharacterCold, Stat, float>>();
var spread = AccessTools.Method(ratings, "Deviation").CreateDelegate<Func<float, CharacterCold, float>>();
foreach (var (tag, cone, chance) in new[] {
    (Tag.Traitorous, .90f, .45f), (Tag.Smart, .95f, .525f), (Tag.Dumb, 1.05f, .475f),
    (Tag.Brave, 1.05f, .525f), (Tag.ColdCruel, .95f, .475f), (Tag.Normal, 1f, .5f),
    (Tag.WarmKind, 1f, .5f), (Tag.Honorable, 1f, .5f), (Tag.Fearful, 1f, .5f), (Tag.Maniacal, 1f, .5f) })
{
    Refresh(tag);
    Near(spread(1, c), cone, tag + " shot spread");
    Near(avoid(.5f, c, Stat.Crossbows), chance, tag + " friendly fire");
    Near(avoid(.5f, c, Stat.Turrets), .5f, tag + " turret unchanged");
}
Refresh(Tag.Smart);
Near(avoid(.99f, c, Stat.Crossbows), 1, "Avoidance cap");
settings.Single(s => s.Key == "PlayerStats").Set(false);
Refresh(Tag.Smart);
Near(spread(1, c), 1, "Disabled crossbow bonus");
Near(avoid(.5f, c, Stat.Crossbows), .5f, "Disabled avoidance bonus");
settings.Single(s => s.Key == "PlayerStats").Set(true);
c.InCombat = true;
Refresh(Tag.Maniacal);
var reaction = new BlowReactionAsk(world.Tick, CombatHitSource.Melee, other, id, 0, 0, default, 1, 1, BlowReactionKind.Light);
var observer = (ICombatHitObserver)system;
void Strike(CombatHitSource source = CombatHitSource.Melee, float cut = 10) =>
    observer.HitResolved(world, new CombatHit(world.Tick, source, other, id, 0, 0, 0,
        new HitDamage(cut, 0, 0), default, default, default, 0, 0, false, true, true, false));
world.RunTicks(90 * second);
Near(Reload(), 1, "Combat alone never triggers Frenzy");
Strike(cut: 0);
Strike(CombatHitSource.Execution);
Near(Reload(), 1, "Absorbed hits and executions excluded");
c.InCombat = false;
Strike();
Near(Reload(), 1.2f, "First damaging hit triggers Frenzy immediately");
Near(avoid(.5f, c, Stat.Crossbows), .4f, "Frenzy avoidance");
Check(blows.Reaction(world, reaction) == BlowReactionKind.None, "Light flinch suppressed");
Check(blows.Reaction(world, reaction with { Kind = BlowReactionKind.Heavy }) == BlowReactionKind.Heavy, "Heavy unaffected");
world.RunTicks(9 * second);
Strike();
Near(Reload(), 1.2f, "Frenzy still active");
world.RunTicks(second + 1);
Near(Reload(), 1, "Repeated hit does not extend Frenzy");
world.RunTicks(69 * second - 1);
Strike();
Near(Reload(), 1, "Cooldown at 79 seconds");
world.RunTicks(second);
Near(Reload(), 1, "No automatic activation at 80 seconds");
Strike(CombatHitSource.Projectile);
Near(Reload(), 1.2f, "Projectile at 80 seconds reactivates Frenzy");
if (args.Contains("--native"))
{
    Refresh(args.Contains("--smart") ? Tag.Smart : Tag.Maniacal);
    AccessTools.Field(ui.GetType(), "_view").SetValue(ui, ((ISnapshotSource)system).Publish(world));
    NativeCheck.Run(unit, Check);
}
enum Tag { None, Honorable, Traitorous, Smart = 5, Dumb, Brave = 9, Fearful, WarmKind, ColdCruel, Normal, Maniacal }
