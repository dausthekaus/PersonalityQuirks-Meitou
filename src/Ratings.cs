using System.Reflection;
using Meitou.Data.Gameplay.Bodies;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Player;

namespace PersonalityQuirks;

internal static class Ratings
{
    // A read-only lookup during parallel combat. No character or world is kept alive by the patches.
    private sealed record Bonus(Tag Tag, bool Rally, bool Frenzy);
    private static readonly ConditionalWeakTable<CharacterCold, Bonus> Active = new();

    internal static void Set(CharacterCold actor, Tag tag, bool rally, bool frenzy)
    {
        Active.Remove(actor);
        if (tag != Tag.None || rally) Active.Add(actor, new Bonus(tag, rally, frenzy));
    }

    internal static bool Frenzied(CharacterCold actor) => Active.TryGetValue(actor, out var b) && b.Frenzy;
    internal static Tag Of(CharacterCold actor) => Active.TryGetValue(actor, out var bonus) ? bonus.Tag : Tag.None;

    internal static void Install(Harmony harmony)
    {
        void Postfix(Type type, string method, string patch) =>
            harmony.Patch(AccessTools.DeclaredMethod(type, method), postfix: new HarmonyMethod(typeof(Ratings), patch));

        Postfix(typeof(CombatSystem), "AttackRating", nameof(Attack));
        Postfix(typeof(CombatSystem), "DefenceRating", nameof(Defence));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatSystem), "TurretReload"),
            prefix: new HarmonyMethod(typeof(Ratings), nameof(Turret)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatSystem), "NewBolt"),
            transpiler: new HarmonyMethod(typeof(Ratings), nameof(Bolt)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatSystem), "ApplyFire"),
            transpiler: new HarmonyMethod(typeof(Ratings), nameof(Aim)));
        Postfix(typeof(Orders), nameof(Orders.Stealth), nameof(Stealth));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatSystem), "ChooseDefence"),
            transpiler: new HarmonyMethod(typeof(Ratings), nameof(BlockContest)));
    }

    // Keep the direction of bonuses even when weapon or armour penalties make a rating negative.
    internal static float Adjust(float value, float fraction) => value + MathF.Abs(value) * fraction;

    private static void Attack(CharacterCold __2, ref float __result) =>
        __result = Adjust(__result, Of(__2) switch { Tag.Maniacal or Tag.ColdCruel => .10f, Tag.Brave when Taunting(__2) => .10f, _ => 0 });

    private static void Defence(CharacterCold __2, ref float __result) => __result = Block(__result, __2);

    private static bool Taunting(CharacterCold c) => (c.Orders & CharacterOrders.Taunt) != 0;

    internal static float Block(float rating, CharacterCold defender)
    {
        if (!Active.TryGetValue(defender, out var b)) return rating;
        float change = b.Tag switch
        {
            Tag.Brave => Taunting(defender) ? .20f : .10f,
            Tag.Honorable => .15f, Tag.Maniacal => -.10f, Tag.ColdCruel => -.05f, _ => 0
        };
        return Adjust(rating, change + (b.Rally ? .05f : 0));
    }

    // The actual block contest computes its own defence instead of calling DefenceRating.
    private static IEnumerable<CodeInstruction> BlockContest(IEnumerable<CodeInstruction> instructions)
    {
        var defence = AccessTools.Method(typeof(DefenceFormulas), nameof(DefenceFormulas.Defence));
        int calls = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(defence)) continue;
            calls++;
            yield return new CodeInstruction(OpCodes.Ldarg_3); // instance, world, slot, defender
            yield return CodeInstruction.Call(typeof(Ratings), nameof(Block));
        }
        if (calls != 1) throw new InvalidOperationException("Meitou block contest changed. Check ChooseDefence.");
    }

    private static void Turret(CharacterCold __1, ref float __2)
    {
        if (Of(__1) == Tag.Fearful) __2 *= 1.05f;
    }

    // Relative changes to the final spread cone and avoidance probability.
    // Keep the trained skill, reload speed, XP and turret accuracy independent.
    internal static (int Spread, int Avoid) Crossbow(Tag tag) => tag switch
    {
        Tag.Traitorous => (-10, -10),
        Tag.Smart => (-5, 5),
        Tag.Dumb => (5, -5),
        Tag.Brave => (5, 5),
        Tag.ColdCruel => (-5, -5),
        _ => default
    };

    internal static float Deviation(float value, CharacterCold c) =>
        value * (1 + Crossbow(Of(c)).Spread / 100f);

    internal static float Avoidance(float value, CharacterCold c, StatsEnumerated skill)
    {
        if (Frenzied(c)) return value * .8f;
        if (skill != StatsEnumerated.Crossbows) return value;
        return Math.Clamp(value * (1 + Crossbow(Of(c)).Avoid / 100f), 0, 1);
    }

    private static IEnumerable<CodeInstruction> Aim(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var shooter = original.GetMethodBody()!.LocalVariables.Single(v => v.LocalType == typeof(CharacterCold));
        var deviation = AccessTools.Method(typeof(RangedFormulas), nameof(RangedFormulas.Deviation));
        int calls = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(deviation)) continue;
            calls++;
            yield return CodeInstruction.LoadLocal(shooter.LocalIndex);
            yield return CodeInstruction.Call(typeof(Ratings), nameof(Deviation));
        }
        if (calls != 1) throw new InvalidOperationException("Check ApplyFire deviation.");
    }

    private static IEnumerable<CodeInstruction> Bolt(IEnumerable<CodeInstruction> instructions)
    {
        var avoidance = AccessTools.Method(typeof(RangedFormulas), nameof(RangedFormulas.FriendlyAvoidance));
        int calls = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(avoidance)) continue;
            calls++;
            yield return new CodeInstruction(OpCodes.Ldarg_3);
            yield return CodeInstruction.LoadArgument(5); // NewBolt skill
            yield return CodeInstruction.Call(typeof(Ratings), nameof(Avoidance));
        }
        if (calls != 1) throw new InvalidOperationException("Check NewBolt avoidance.");
    }

    private static void Stealth(CharacterCold __0, ref float __result)
    {
        if (Of(__0) == Tag.Traitorous) __result = MathF.Min(1, Adjust(__result, .10f));
    }
}
