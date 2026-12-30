using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Production;

namespace PersonalityQuirks;

internal static class Methodical
{
    private static readonly Type Cache = typeof(ProductionSystem).Assembly.GetType("Meitou.Simulation.Production.SmithViewCache", true)!;
    private static readonly ConditionalWeakTable<object, World> Worlds = new();
    private static readonly ConditionalWeakTable<World, Revision> Revisions = new();
    private sealed class Revision { public bool Dirty; }

    internal static void Install(Harmony harmony)
    {
        var patch = new HarmonyMethod(typeof(Methodical), nameof(Chance)) { priority = Priority.Last, after = ["craftcrit-meitou"] };
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ProductionSystem), "CraftStep"), transpiler: patch);
        harmony.Patch(AccessTools.DeclaredMethod(Cache, "Of"), prefix: new HarmonyMethod(typeof(Methodical), nameof(Bind)));
        harmony.Patch(AccessTools.DeclaredMethod(Cache, "Predictions"), transpiler: patch);
    }

    internal static void Invalidate(World world) => Revisions.GetOrCreateValue(world).Dirty = true;

    private static void Bind(object __instance, World __0)
    {
        Worlds.AddOrUpdate(__instance, __0);
        if (!Revisions.TryGetValue(__0, out var revision) || !revision.Dirty) return;
        ((IDictionary)AccessTools.Field(Cache, "_entries").GetValue(__instance)!).Clear();
        AccessTools.Field(Cache, "_published").SetValue(__instance, null);
        revision.Dirty = false;
    }

    internal static float Boost(float chance, object owner, Machine machine) =>
        IsSmart(owner, machine) ? Math.Min(1, chance * 1.2f) : chance;

    private static bool IsSmart(object owner, Machine machine)
    {
        var world = owner as World ?? (Worlds.TryGetValue(owner, out var w) ? w : null);
        return world != null && world.Characters.IsAlive(machine.Smith) &&
            world.Characters.Cold(machine.Smith.Slot) is { } smith && Ratings.Of(smith) == Tag.Smart;
    }

    // CraftCrit replaces the preview's entire integer conversion. Use its unrounded
    // probability so a small base chance receives the same multiplier as the real roll.
    private static IEnumerable<CodeInstruction> Chance(IEnumerable<CodeInstruction> instructions, MethodBase original, ILGenerator generator)
    {
        bool preview = original.DeclaringType == Cache;
        int calls = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode != OpCodes.Call || instruction.operand is not MethodInfo method ||
                method.Name is not ("CriticalChance" or "CriticalPercentage"))
            {
                yield return instruction;
                continue;
            }
            calls++;
            bool percent = method.Name == "CriticalPercentage";
            Label done = default;
            if (percent)
            {
                // Preserve CraftCrit's exact fixed-percentage display for other smiths.
                var smart = generator.DefineLabel();
                done = generator.DefineLabel();
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return CodeInstruction.Call(typeof(Methodical), nameof(IsSmart));
                yield return new CodeInstruction(OpCodes.Brtrue, smart);
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Br, done);
                yield return CodeInstruction.Call(method.DeclaringType, "CriticalChance").WithLabels(smart);
            }
            else yield return instruction;
            yield return new CodeInstruction(preview ? OpCodes.Ldarg_0 : OpCodes.Ldarg_1);
            yield return new CodeInstruction(preview ? OpCodes.Ldarg_1 : OpCodes.Ldarg_2);
            yield return CodeInstruction.Call(typeof(Methodical), nameof(Boost));
            if (!percent) continue;
            yield return new CodeInstruction(OpCodes.Ldc_R4, 100f);
            yield return new CodeInstruction(OpCodes.Mul);
            yield return new CodeInstruction(OpCodes.Conv_I4);
            yield return new CodeInstruction(OpCodes.Nop).WithLabels(done);
        }
        if (calls != (preview ? 2 : 1)) throw new InvalidOperationException($"Check crafting calls in {original.Name}.");
    }
}
