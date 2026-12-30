using System.Numerics;
using HarmonyLib;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;

namespace PersonalityQuirks;

internal sealed class Panic(FleeSystem flee, RngPurpose purpose, Options options) : IOrderOwner
{
    // The public Give would replace the player's queue. Use the engine's interrupt path instead.
    private static readonly Action<World, int, OrderEntry> GiveFront =
        AccessTools.Method(typeof(PlayerOrders), "GiveFront").CreateDelegate<Action<World, int, OrderEntry>>();
    private static readonly Action<OrderEntry, bool> Force =
        AccessTools.PropertySetter(typeof(OrderEntry), "Forced").CreateDelegate<Action<OrderEntry, bool>>();
    private static readonly Func<FleeSystem, World, int, Vector2> RunPoint =
        AccessTools.Method(typeof(FleeSystem), "EnemyRunPoint").CreateDelegate<Func<FleeSystem, World, int, Vector2>>();

    private readonly record struct Timer(long Next, long Until);
    private readonly Dictionary<CharacterId, Timer> _timers = [];
    private long _nextStep;

    internal void Step(World world)
    {
        long now = world.Tick;
        if (now < _nextStep) return;
        int second = Math.Max(1, (int)MathF.Round(1 / world.TickSeconds));
        _nextStep = now + second;
        var table = world.Characters;
        foreach (var (id, timer) in _timers)
        {
            if (timer.Next <= now || !table.TryResolveNext(id, out int slot))
            {
                _timers.Remove(id);
                continue;
            }
            var c = table.Cold(slot)!;
            if (timer.Until > now && CanPanic(c))
            {
                if (!Running(c)) Insert(world, slot, timer.Until);
            }
            else if (c.OrderQueue.Front is { } front && front.Owner == this)
            {
                // A long walk need not trigger another AI decision when the timer elapses.
                // End only our own task, leaving the interrupted queue for the next decision.
                if (PlayerOrders.Runs(world, slot, front)) TaskStart.End(world, slot, TaskEnd.Done);
                else DecisionSystem.Request(c);
            }
        }

        if (!options.PlayerPanic && !options.NpcPanic) return;
        for (int i = 0; i < table.HighWater; i++)
        {
            ref readonly var hot = ref table.Next[i];
            if (!hot.Alive || table.Cold(i) is not { InCombat: true } c || !CanPanic(c) || Running(c)) continue;
            var id = new CharacterId(i, hot.Generation);
            if (_timers.ContainsKey(id)) continue;

            bool panic = BadlyInjured(c) && Rng.Float(Rng.Hash(world.Seed, Rng.Key(id), purpose, (ulong)now))
                < (c.IsPlayer ? .25f : 1f / 3);
            var timer = new Timer(now + (panic ? 60 : c.IsPlayer ? 30 : 10) * second, panic ? now + 4 * second : 0);
            _timers.Add(id, timer);
            if (panic) Insert(world, i, timer.Until);
        }
    }

    private bool CanPanic(CharacterCold c) =>
        c.Personality == (int)Tag.Fearful && options.Panic(c.IsPlayer) && !c.Departed &&
        !c.IsImprisoned && c.CarriedBy.IsNone && c.Medical is { Incapacitated: false, LegsMessedUp: false, Crawling: false } body &&
        !body.Parts.Any(p => p.Template.Type == BodyPartType.Leg &&
            (p.Limb is LimbState.Stump or LimbState.Crushed || p.Fraction < .25f));

    private static bool Running(CharacterCold c) => c.Fleeing ||
        c.Running?.Row is TaskType.RunAway or TaskType.RunAwayForced ||
        c.OrderQueue.Any(o => o.Row is TaskType.RunAway or TaskType.RunAwayForced);

    internal static bool BadlyInjured(CharacterCold c)
    {
        if (c.Medical is not { } body || c.Race is not { } race || c.Stats is not { } stats) return false;
        if (body.BloodKo) return true;
        float capacity = MedicalState.BloodCapacity(race, stats.Strength, body.HasStatsObject, body.ScaleK, body.ScaleZ);
        if (capacity > 0 && body.Blood < .4f * capacity) return true;
        foreach (var part in body.Parts)
            if (part.Template.Type is BodyPartType.Head or BodyPartType.Torso or BodyPartType.Leg
                && !part.IsRobotic(race) && part.MaxHp > 0 && part.Flesh < .5f * part.MaxHp) return true;
        return false;
    }

    private void Insert(World world, int slot, long until)
    {
        var order = new OrderEntry(TaskType.RunAwayForced, this) { Detail = until };
        Force(order, true);
        GiveFront(world, slot, order);
    }

    public OrderCheck CanRun(World world, int slot, OrderEntry order) =>
        StillHolds(world, slot, order) ? OrderCheck.Run : OrderCheck.Gone;

    public bool StillHolds(World world, int slot, OrderEntry order) =>
        order.Detail is long until && world.Tick < until && CanPanic(world.Characters.Cold(slot)!);

    public void Start(World world, int slot, OrderEntry order) =>
        TaskStart.Walk(world, slot, RunPoint(flee, world, slot), SpeedMode.Free, TaskType.RunAway, TaskSource.Order);

    internal void Hash(ref StateHasher hash)
    {
        hash.Add(_nextStep);
        foreach (var (id, timer) in _timers.OrderBy(p => p.Key.Slot))
        {
            hash.Add(id);
            hash.Add(timer.Next);
            hash.Add(timer.Until);
        }
    }
}
