using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;

namespace PersonalityQuirks;

public sealed class Options
{
    [Setting("Player stat effects")]
    public bool PlayerStats { get => Volatile.Read(ref field); set => Volatile.Write(ref field, value); } = true;

    [Setting("NPC stat effects")]
    public bool NpcStats { get => Volatile.Read(ref field); set => Volatile.Write(ref field, value); }

    [Setting("Player panic", Hint = "Only badly injured Fearful characters can panic in combat.")]
    public bool PlayerPanic { get => Volatile.Read(ref field); set => Volatile.Write(ref field, value); } = true;

    [Setting("NPC panic", Hint = "Fearful NPCs can panic in combat regardless of injury.")]
    public bool NpcPanic { get => Volatile.Read(ref field); set => Volatile.Write(ref field, value); } = true;

    internal bool Stats(bool player) => player ? PlayerStats : NpcStats;
    internal bool Panic(bool player) => player ? PlayerPanic : NpcPanic;
}

public sealed class QuirksMod : IMod
{
    public void Initialize(ModContext context)
    {
        var options = new Options();
        Spanish.Register(context);
        context.AddSettings(options);
        Ratings.Install(context.Harmony);
        context.AddSystem("personality", ctx => new QuirkSystem(context.Data, context.Population.FactionId,
            ctx.Find<FleeSystem>(), context.RngPurpose, options), SystemAnchor.End);
        new QuirksUi(options, context.Tr).Install(context);
        context.Log("Personality Quirks loaded. Passive effects and Fearful panic.");
    }
}

// FCS PersonalityTags. The four unused indices and unknown tags have no effects.
internal enum Tag
{
    None = 0, Honorable = 1, Traitorous = 2, Smart = 5, Dumb = 6,
    Brave = 9, Fearful = 10, WarmKind = 11, ColdCruel = 12, Normal = 13, Maniacal = 14
}

internal readonly record struct Trait(Tag Tag, bool Player)
{
    public string Name => Tag switch
    {
        Tag.WarmKind => "Warm / Kind",
        Tag.ColdCruel => "Cold / Cruel",
        _ => Enum.IsDefined(Tag) ? Tag.ToString() : "Unknown"
    };

    public string Effect => Tag switch
    {
        Tag.Honorable => "Melee defence +5%",
        Tag.Traitorous => "Stealth +10%",
        Tag.Smart => "Science +10%",
        Tag.Dumb => "Labouring +10%",
        Tag.Brave => "Melee defence +10%",
        Tag.Fearful => "Dodge +10%",
        Tag.WarmKind => "Medic +10%, assassination -5%",
        Tag.ColdCruel => "Melee attack +5%",
        Tag.Maniacal => "Melee attack +10%, defence -10%",
        _ => "No passive effect"
    };

    public string Description => Tag switch
    {
        Tag.Honorable => "A steady guard makes incoming blows easier to block.",
        Tag.Traitorous => "Moves quietly and is harder to detect while sneaking.",
        Tag.Smart => "Solves research problems more quickly.",
        Tag.Dumb => "Excels at physical work such as mining stone or iron.",
        Tag.Brave => "Holds a firm guard in close combat, making it easier to block attacks.",
        Tag.Fearful => "Every 5 seconds in combat, there is a 25% chance to flee for 10 seconds. After panic begins, another episode cannot start for 25 seconds.",
        Tag.WarmKind => "Skilled at treating wounds but less effective at knocking someone out.",
        Tag.ColdCruel => "Strikes with precision, making melee attacks harder to block.",
        Tag.Maniacal => "Goes on the offensive and leaves gaps in the guard. Hits are easier to land, but incoming blows are harder to block.",
        _ => "This personality has no special effect.",
    };

    public string Passive(Options options) => options.Stats(Player) ? Effect : "Stat effects disabled";

    public string Behaviour(Options options)
    {
        if (Tag != Tag.Fearful) return "";
        if (!options.Panic(Player)) return "Panic disabled";
        return Player ? "May flee in combat when badly injured." : "May flee in combat.";
    }
}
