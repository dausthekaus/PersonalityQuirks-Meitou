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
    private sealed record Bonus(Tag Tag);
    private static readonly ConditionalWeakTable<CharacterCold, Bonus> Active = new();

    internal static void Set(CharacterCold actor, Tag tag)
    {
        Active.Remove(actor);
        if (tag is Tag.Honorable or Tag.Brave or Tag.Maniacal or Tag.ColdCruel or Tag.Traitorous or Tag.Fearful)
            Active.Add(actor, new Bonus(tag));
    }

    private static Tag Of(CharacterCold actor) => Active.TryGetValue(actor, out var bonus) ? bonus.Tag : Tag.None;

    internal static void Install(Harmony harmony)
    {
        void Postfix(Type type, string method, string patch) =>
            harmony.Patch(AccessTools.DeclaredMethod(type, method), postfix: new HarmonyMethod(typeof(Ratings), patch));

        Postfix(typeof(CombatSystem), "AttackRating", nameof(Attack));
        Postfix(typeof(CombatSystem), "DefenceRating", nameof(Defence));
        Postfix(typeof(CombatSystem), "DodgeRating", nameof(Dodge));
        Postfix(typeof(Orders), nameof(Orders.Stealth), nameof(Stealth));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatSystem), "ChooseDefence"),
            transpiler: new HarmonyMethod(typeof(Ratings), nameof(BlockContest)));
    }

    // Keep the direction of bonuses even when weapon or armour penalties make a rating negative.
    internal static float Adjust(float value, float fraction) => value + MathF.Abs(value) * fraction;

    private static void Attack(CharacterCold __2, ref float __result) =>
        __result = Adjust(__result, Of(__2) switch { Tag.Maniacal => .10f, Tag.ColdCruel => .05f, _ => 0 });

    private static void Defence(CharacterCold __2, ref float __result) => __result = Block(__result, __2);

    internal static float Block(float rating, CharacterCold defender) => Adjust(rating, Of(defender) switch
    {
        Tag.Brave => .10f, Tag.Honorable => .05f, Tag.Maniacal => -.10f, _ => 0
    });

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

    private static void Dodge(CharacterCold __0, bool __2, ref float __result)
    {
        if (!__2 && Of(__0) == Tag.Fearful) __result = Adjust(__result, .10f);
    }

    private static void Stealth(CharacterCold __0, ref float __result)
    {
        if (Of(__0) == Tag.Traitorous) __result = MathF.Min(1, Adjust(__result, .10f));
    }
}
