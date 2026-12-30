using Meitou.Simulation.Combat;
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

    [Setting("NPC panic", Hint = "Only badly injured Fearful characters can panic in combat.")]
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
        Methodical.Install(context.Harmony);
        context.AddSystem("personality", ctx => new QuirkSystem(context.Data, context.Population.FactionId,
            ctx.Find<FleeSystem>(), ctx.Find<CombatSystem>(), context.Population.Relations, context.RngPurpose, options), SystemAnchor.End);
        new QuirksUi(options, context.Tr).Install(context);
        context.Log("Personality Quirks loaded. Nine personality quirks.");
    }
}

// FCS PersonalityTags. The four unused indices and unknown tags have no effects.
internal enum Tag
{
    None = 0, Honorable = 1, Traitorous = 2, Smart = 5, Dumb = 6,
    Brave = 9, Fearful = 10, WarmKind = 11, ColdCruel = 12, Normal = 13, Maniacal = 14
}

internal readonly record struct Trait(Tag Tag, bool Player, string Phase = "")
{
    public string Name => Tag switch
    {
        Tag.WarmKind => "Warm / Kind",
        Tag.ColdCruel => "Cold / Cruel",
        _ => Enum.IsDefined(Tag) ? Tag.ToString() : "Unknown"
    };

    public string Quirk => Tag switch
    {
        Tag.Honorable => "Rallying",
        Tag.Traitorous => "Dirty Tactics",
        Tag.Smart => "Methodical",
        Tag.Dumb => "Dumb Luck",
        Tag.Brave => "Daring",
        Tag.Fearful => "Panic",
        Tag.WarmKind => "Cheerful",
        Tag.ColdCruel => "Sadistic",
        Tag.Maniacal => "Frenzy",
        _ => "Quirk"
    };

    public string Effect => Tag switch
    {
        Tag.Honorable => "Melee defence +15%, Precision shooting +5%",
        Tag.Traitorous => "Stealth +10%",
        Tag.Smart => "Science +10%, Labouring -5%, Farming -5%",
        Tag.Dumb => "Labouring +10%",
        Tag.Brave => "Melee defence +10%, Enemy attention +5%",
        Tag.Fearful => "Athletics +10%, Ranged reload +5%",
        Tag.WarmKind => "Medic +10%, Precision shooting +5%, Assassination -5%",
        Tag.ColdCruel => "Melee attack +10%, Defence -5%",
        Tag.Maniacal => "Melee attack +10%, Defence -10%",
        _ => "No passive effect"
    };

    public string Description => Tag switch
    {
        Tag.Honorable => "While fighting, grants allies within 10 m +5% melee defence. Multiple rallies do not stack.",
        Tag.Traitorous => "Deals 10% more melee damage to enemies targeting someone else. No bonus in a duel.",
        Tag.Smart => "Multiplies crafting critical chance by 1.2. A 5% chance becomes 6%.",
        Tag.Dumb => "Each melee hit on an enemy has a 5% chance to deal double damage. Cooldown lasts 90 seconds.",
        Tag.Brave => "With Taunt on, enemy attention rises to +30%. Gains +10% melee attack and another +10% melee defence. You control Taunt.",
        Tag.Fearful => "Severe wounds in combat can trigger 4 seconds of flight unless legs are badly hurt. Cooldown lasts 60 seconds.",
        Tag.WarmKind => "Allies within 10 m gain 5% in labouring, science, engineering, robotics, weapon, armour and crossbow smithing, farming and cooking. Does not stack.",
        Tag.ColdCruel => "Deals 10% more cut, blunt and pierce damage in melee against enemies below 75% overall health.",
        Tag.Maniacal => "The first damaging hit triggers 10 s of Frenzy. Ignores light flinches, reloads personal crossbows 20% faster and avoids friendly fire 20% less. After 80 s, another hit can trigger Frenzy.",
        _ => "This personality has no special effect."
    };

    public string Passive(Options options) => options.Stats(Player) ? Effect : "Stat effects disabled";

    public string Detail(Options options, Func<string,string> tr)
    {
        if (Tag == Tag.Fearful)
            return options.Panic(Player) ? tr(Description) + " " + tr(Player ? "25% every 30 s." : "33% every 10 s.") : tr("Panic disabled");
        if (!options.Stats(Player)) return tr("Stat effects disabled");
        var (spread, avoid) = Ratings.Crossbow(Tag);
        if (spread == 0 && avoid == 0) return tr(Description);
        return tr(Description) + "\n" + string.Format(tr("Crossbow spread {0:+0;-0}%, friendly-fire avoidance {1:+0;-0}%."), spread, avoid);
    }
}
