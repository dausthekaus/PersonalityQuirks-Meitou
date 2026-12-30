using System.Runtime.CompilerServices;
using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;

namespace PersonalityQuirks;

internal sealed record TraitView(IReadOnlyDictionary<CharacterId, Trait> Traits);

internal sealed class QuirkSystem(GameDatabase db, Func<int, string?> factionId, FleeSystem? flee,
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
        _nextRefresh = world.Tick + Math.Max(1, (int)MathF.Round(1 / world.TickSeconds));
        bool changed = false;
        int count = 0;
        for (int i = 0; i < table.HighWater; i++)
        {
            ref readonly var hot = ref table.Next[i];
            if (!hot.Alive || table.Cold(i) is not { Departed: false, Stats: { } stats } c) continue;
            var id = new CharacterId(i, hot.Generation);
            var tag = (Tag)Personality.Of(world, db, id, c, factionId(c.Faction));
            var trait = new Trait(tag, c.IsPlayer);
            count++;
            if (!_view.Traits.TryGetValue(id, out var previous) || previous != trait) changed = true;
            Apply(world, id, c, stats, options.Stats(c.IsPlayer) ? tag : Tag.None);
        }

        if (!changed && count == _view.Traits.Count) return;
        var traits = new Dictionary<CharacterId, Trait>(count);
        for (int i = 0; i < table.HighWater; i++)
        {
            ref readonly var hot = ref table.Next[i];
            if (hot.Alive && table.Cold(i) is { Departed: false, Stats: not null } c)
                traits.Add(new(i, hot.Generation), new((Tag)c.Personality, c.IsPlayer));
        }
        _view = new(traits);
    }

    private void Apply(World world, CharacterId id, CharacterCold c, CharacterStats stats, Tag tag)
    {
        if (tag == Tag.None && !_applied.TryGetValue(c, out _)) return;
        var previous = _applied.GetOrCreateValue(c);
        int signs = tag switch
        {
            Tag.Smart => Sign(StatsEnumerated.Science),
            Tag.Dumb => Sign(StatsEnumerated.Labouring),
            Tag.WarmKind => Sign(StatsEnumerated.Medic) + 2 * Sign(StatsEnumerated.Assassination),
            _ => 0
        };
        if (previous.Stats == stats && previous.Tag == tag && previous.Signs == signs) return;

        previous.Set?.RemoveAll(Key);
        previous.Set = null;
        previous.Tag = tag;
        previous.Stats = stats;
        previous.Signs = signs;
        Ratings.Set(c, tag);
        switch (tag)
        {
            case Tag.Smart: Scale(StatsEnumerated.Science, .10f); break;
            case Tag.Dumb: Scale(StatsEnumerated.Labouring, .10f); break;
            case Tag.WarmKind:
                Scale(StatsEnumerated.Medic, .10f);
                Scale(StatsEnumerated.Assassination, -.05f);
                break;
        }

        int Sign(StatsEnumerated stat) => stats.Stored(stat) < 0 ? -1 : 1;

        void Scale(StatsEnumerated stat, float fraction)
        {
            previous.Set ??= world.Modifiers.ForCharacter(id);
            previous.Set.Set(Key, ModifierTarget.Of(stat), ModifierOp.Multiply, 1 + Sign(stat) * fraction);
        }
    }

    public void SlowWorld(World world) => _panic?.Step(world);
    public object Publish(World world) => _view;
    public void Hash(ref StateHasher hasher) => _panic?.Hash(ref hasher);
}
