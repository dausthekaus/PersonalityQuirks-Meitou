using Meitou.Data.Gameplay;
using Meitou.Simulation.Combat;
using System.Runtime.CompilerServices;
using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;

namespace PersonalityQuirks;

internal sealed record TraitView(IReadOnlyDictionary<CharacterId, Trait> Traits);

internal sealed partial class QuirkSystem(GameDatabase db, Func<int, string?> factionId, FleeSystem? flee,
    CombatSystem? combat, FactionRelations relations,
    RngPurpose purpose, Options options) : IWorldReady, ISnapshotSource, IStateHashed
{
    private const string Key = "personality-quirks-meitou.passive";
    private readonly Panic? _panic = flee is null ? null : new Panic(flee, purpose, options);
    private readonly ConditionalWeakTable<CharacterCold, Applied> _applied = new();
    private TraitView _view = new(new Dictionary<CharacterId, Trait>());
    private long _nextRefresh;
    private long _spawns = -1;

    private sealed class Applied
    {
        public Tag Tag;
        public CharacterStats? Stats;
        public ModifierSet? Set;
        public int Signs;
        public Aura Aura;
        public bool Frenzy;
    }

    public void Ready(World world, bool fromSave) => Refresh(world);

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (world.Tick >= _nextRefresh || world.Characters.Spawns != _spawns) Refresh(world);
    }

    // Resolve the engine's own dialogue roll on the simulation thread. Publish by replacement only.
    internal void Refresh(World world)
    {
        var table = world.Characters;
        _spawns = table.Spawns;
        if (world.Tick >= _nextRefresh) _nextRefresh = world.Tick + Second(world);
        bool changed = false;
        int count = 0;
        _cells.Clear();
        long nextEvent = long.MaxValue;
        foreach (var id in _luck.Keys)
            if (_luck[id] <= world.Tick || !table.TryResolveNext(id, out _)) _luck.Remove(id);
        foreach (var id in _frenzy.Keys)
            if (_frenzy[id].Next <= world.Tick || !table.TryResolveNext(id, out _)) _frenzy.Remove(id);
        for (int i = 0; i < table.HighWater; i++)
        {
            ref readonly var hot = ref table.Next[i];
            if (!hot.Alive || table.Cold(i) is not { Departed: false, Stats: { } stats } c) continue;
            var id = new CharacterId(i, hot.Generation);
            var tag = (Tag)Personality.Of(world, db, id, c, factionId(c.Faction));
            var effective = options.Stats(c.IsPlayer) ? tag : Tag.None;
            if (effective == Tag.Maniacal && _frenzy.TryGetValue(id, out var pending))
                nextEvent = Math.Min(nextEvent, pending.Until > world.Tick ? pending.Until : pending.Next);
            var trait = new Trait(tag, c.IsPlayer, Phase(world, id, effective));
            count++;
            if (!_view.Traits.TryGetValue(id, out var previous) || previous != trait) changed = true;
            if (effective == Tag.None || c.Medical is not { Incapacitated: false } ||
                !(tag == Tag.WarmKind || tag == Tag.Honorable && c.InCombat)) continue;
            var cell = Cell(hot.Position);
            if (!_cells.TryGetValue(cell, out var list)) _cells[cell] = list = [];
            list.Add(i);
        }
        for (int i = 0; i < table.HighWater; i++)
        {
            ref readonly var hot = ref table.Next[i];
            if (!hot.Alive || table.Cold(i) is not { Stats: { } stats } c) continue;
            var id = new CharacterId(i, hot.Generation);
            bool enabled = !c.Departed && options.Stats(c.IsPlayer);
            var tag = enabled ? (Tag)c.Personality : Tag.None;
            var aura = enabled ? Nearby(world, i, c) : Aura.None;
            bool frenzy = tag == Tag.Maniacal && _frenzy.TryGetValue(id, out var timer) && world.Tick < timer.Until;
            Apply(world, id, c, stats, tag, aura, frenzy);
        }

        _nextRefresh = Math.Min(_nextRefresh, nextEvent);
        if (!changed && count == _view.Traits.Count) return;
        var traits = new Dictionary<CharacterId, Trait>(count);
        for (int i = 0; i < table.HighWater; i++)
        {
            ref readonly var hot = ref table.Next[i];
            if (hot.Alive && table.Cold(i) is { Departed: false, Stats: not null } c)
            {
                var id = new CharacterId(i, hot.Generation);
                var tag = (Tag)c.Personality;
                traits.Add(id, new(tag, c.IsPlayer, options.Stats(c.IsPlayer) ? Phase(world, id, tag) : ""));
            }
        }
        _view = new(traits);
    }

    private string Phase(World world, CharacterId id, Tag tag)
    {
        if (tag != Tag.Maniacal || !_frenzy.TryGetValue(id, out var timer)) return "";
        if (world.Tick < timer.Until) return "Active";
        if (world.Tick < timer.Until + 20 * Second(world)) return "Recovery";
        return world.Tick < timer.Next ? "Cooldown" : "";
    }

    [Flags]
    private enum Aura { None = 0, Rally = 1, Cheer = 2 }
    private readonly Dictionary<(int, int), List<int>> _cells = [];
    private static (int, int) Cell(System.Numerics.Vector3 p) =>
        ((int)MathF.Floor(p.X / 100), (int)MathF.Floor(p.Z / 100));

    private Aura Nearby(World world, int slot, CharacterCold recipient)
    {
        if (_cells.Count == 0) return Aura.None;
        var table = world.Characters;
        var p = table.Next[slot].Position;
        var (x, z) = Cell(p);
        Aura aura = Aura.None;
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -1; dz <= 1; dz++)
        {
            if (!_cells.TryGetValue((x + dx, z + dz), out var sources)) continue;
            foreach (int i in sources)
            {
                if (i == slot) continue;
                var d = table.Next[i].Position - p;
                if (d.X * d.X + d.Z * d.Z > 10000) continue;
                var source = table.Cold(i)!;
                if (!CharacterFacts.RegardsFriendly(world, combat?.Memory, combat?.Relations ?? relations,
                    new(i, table.Next[i].Generation), source, new(slot, table.Next[slot].Generation), recipient)) continue;
                aura |= source.Personality == (int)Tag.Honorable ? Aura.Rally : Aura.Cheer;
            }
        }
        return aura;
    }

    private static readonly StatsEnumerated[] Work = [
        StatsEnumerated.Labouring, StatsEnumerated.Science, StatsEnumerated.Engineering,
        StatsEnumerated.Robotics, StatsEnumerated.SmithingWeapon, StatsEnumerated.SmithingArmour,
        StatsEnumerated.SmithingBow, StatsEnumerated.Farming, StatsEnumerated.Cooking
    ];

    private void Apply(World world, CharacterId id, CharacterCold c, CharacterStats stats, Tag tag, Aura aura, bool frenzy)
    {
        if (tag == Tag.None && aura == Aura.None && !_applied.TryGetValue(c, out _)) return;
        var previous = _applied.GetOrCreateValue(c);
        int signs = tag switch
        {
            Tag.Smart => Sign(StatsEnumerated.Science) + 2 * Sign(StatsEnumerated.Labouring) + 4 * Sign(StatsEnumerated.Farming),
            Tag.Honorable => Sign(StatsEnumerated.FriendlyFire),
            Tag.Fearful => Sign(StatsEnumerated.Athletics),
            Tag.Dumb => Sign(StatsEnumerated.Labouring),
            Tag.WarmKind => 4 * Sign(StatsEnumerated.FriendlyFire) + Sign(StatsEnumerated.Medic) + 2 * Sign(StatsEnumerated.Assassination),
            _ => 0
        };
        bool cheer = (aura & Aura.Cheer) != 0;
        if (cheer)
            foreach (var stat in Work) signs = signs * 2 + (Sign(stat) < 0 ? 1 : 0);
        if (previous.Aura == aura && previous.Frenzy == frenzy && previous.Stats == stats && previous.Tag == tag && previous.Signs == signs) return;

        previous.Set?.RemoveAll(Key);
        previous.Set?.RemoveAll(Key + ".cheer");
        previous.Aura = aura;
        previous.Frenzy = frenzy;
        previous.Set = null;
        if (previous.Tag != tag && (tag == Tag.Smart || previous.Tag == Tag.Smart)) Methodical.Invalidate(world);
        previous.Tag = tag;
        previous.Stats = stats;
        previous.Signs = signs;
        Ratings.Set(c, tag, (aura & Aura.Rally) != 0, frenzy);
        if (cheer)
            foreach (var stat in Work) Scale(stat, .05f, Key + ".cheer");
        switch (tag)
        {
            case Tag.Honorable: Scale(StatsEnumerated.FriendlyFire, .05f); break;
            case Tag.Fearful: Scale(StatsEnumerated.Athletics, .10f); break;
            case Tag.Smart:
                Scale(StatsEnumerated.Science, .10f);
                Scale(StatsEnumerated.Labouring, -.05f);
                Scale(StatsEnumerated.Farming, -.05f);
                break;
            case Tag.Dumb: Scale(StatsEnumerated.Labouring, .10f); break;
            case Tag.WarmKind:
                Scale(StatsEnumerated.FriendlyFire, .05f);
                Scale(StatsEnumerated.Medic, .10f);
                Scale(StatsEnumerated.Assassination, -.05f);
                break;
        }

        int Sign(StatsEnumerated stat) => stats.Stored(stat) < 0 ? -1 : 1;

        void Scale(StatsEnumerated stat, float fraction, string key = Key)
        {
            previous.Set ??= world.Modifiers.ForCharacter(id);
            previous.Set.Set(key, ModifierTarget.Of(stat), ModifierOp.Multiply, 1 + Sign(stat) * fraction);
        }
    }

    public void SlowWorld(World world) => _panic?.Step(world);
    public object Publish(World world) => _view;
    public void Hash(ref StateHasher hasher)
    {
        _panic?.Hash(ref hasher);
        foreach (var (id, next) in _luck.OrderBy(x => x.Key.Slot))
        {
            hasher.Add(id);
            hasher.Add(next);
        }
        foreach (var (id, timer) in _frenzy.OrderBy(x => x.Key.Slot))
        {
            hasher.Add(id);
            hasher.Add(timer.Next);
            hasher.Add(timer.Until);
        }
    }
}
