using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace PersonalityQuirks;

internal sealed partial class QuirkSystem : ICombatHitObserver, ICombatHitFilter, ICombatSpeedFilter, ITargetScoreFilter, IBlowReactionFilter
{
    private readonly Dictionary<CharacterId, long> _luck = [];
    private readonly Dictionary<CharacterId, Frenzy> _frenzy = [];
    private readonly record struct Frenzy(long Next, long Until);

    private static int Second(World world) => Math.Max(1, (int)MathF.Round(1 / world.TickSeconds));

    // Resolved hits exclude dodges, cancelled blows and blocks. The opening
    // strike can arrive before the victim has entered the combat state.
    public void HitResolved(World world, in CombatHit hit)
    {
        var damage = hit.Damage;
        if (hit.Source == CombatHitSource.Execution || hit.Attacker == hit.Victim ||
            !hit.VictimWasAlive || hit.VictimWasIncapacitated ||
            damage.Scale <= 0 || damage.Cut + damage.Blunt + damage.Pierce + damage.ExtraStun <= 0 ||
            !world.Characters.TryResolveNext(hit.Victim, out int slot) ||
            world.Characters.Cold(slot) is not { Medical.Incapacitated: false } victim ||
            Ratings.Of(victim) != Tag.Maniacal ||
            (_frenzy.TryGetValue(hit.Victim, out var timer) && hit.Tick < timer.Next)) return;

        int second = Second(world);
        _frenzy[hit.Victim] = new(hit.Tick + 80 * second, hit.Tick + 10 * second);
        // Combat observers run serially. Publish the bonus for subsequent hits
        // this tick and refresh the Stats snapshot on the next tick.
        var applied = _applied.GetOrCreateValue(victim);
        applied.Frenzy = true;
        Ratings.Set(victim, Tag.Maniacal, (applied.Aura & Aura.Rally) != 0, true);
        _nextRefresh = Math.Min(_nextRefresh, hit.Tick + 1);
    }

    public void HitLanding(World world, ref PendingHit hit)
    {
        var table = world.Characters;
        if (hit.Cancelled || hit.Source != CombatHitSource.Melee ||
            !table.TryResolveNext(hit.Attacker, out int a) || !table.TryResolveNext(hit.Victim, out int d) ||
            table.Cold(a) is not { } attacker || table.Cold(d) is not { } victim) return;
        var tag = Ratings.Of(attacker);
        if (tag is not (Tag.Traitorous or Tag.ColdCruel or Tag.Dumb) ||
            !CharacterFacts.RegardsEnemy(world, combat?.Memory, combat?.Relations ?? relations, a, attacker, d, victim, disguise: true)) return;
        float factor = 1.1f;
        switch (tag)
        {
            case Tag.Traitorous:
                var (slot, generation) = combat?.TargetOf(d, hit.Victim.Generation) ?? (-1, 0);
                if (slot < 0 || slot == a || slot == d ||
                    !table.TryResolveNext(new(slot, generation), out _)) return;
                break;
            case Tag.ColdCruel:
                if (victim.Medical is not { } body) return;
                float hp = 0, max = 0;
                foreach (var part in body.Parts)
                {
                    if (part.MaxHp <= 0) continue;
                    hp += Math.Clamp(part.Flesh, 0, part.MaxHp);
                    max += part.MaxHp;
                }
                if (hp >= max * .75f) return;
                break;
            case Tag.Dumb:
                if (hit.Packet.Sum <= 0 || _luck.GetValueOrDefault(hit.Attacker) > hit.Tick) return;
                ulong roll = (ulong)hit.Tick ^ ((ulong)(uint)hit.Sequence << 32) ^ Rng.Key(hit.Victim);
                if (Rng.Float(Rng.Hash(world.Seed, Rng.Key(hit.Attacker), purpose, roll)) >= .05f) return;
                _luck[hit.Attacker] = hit.Tick + 90 * Second(world);
                factor = 2;
                break;
        }
        var p = hit.Packet;
        hit.Packet = p with
        {
            Cut = p.Cut * factor, Blunt = p.Blunt * factor, Pierce = p.Pierce * factor,
            Stun = tag == Tag.Dumb ? p.Stun * factor : p.Stun
        };
    }

    public float Score(World world, in TargetScoreAsk ask) =>
        world.Characters.Cold(ask.Target.Slot) is { } c && Ratings.Of(c) == Tag.Brave
            ? Ratings.Adjust(ask.Score, ask.Candidate.Taunt ? .30f : .05f) : ask.Score;

    public float Rate(World world, in CombatSpeedAsk ask)
    {
        if (ask.Kind != CombatSpeedKind.Reload || world.Characters.Cold(ask.Character.Slot) is not { } c) return ask.Rate;
        return ask.Rate * (Ratings.Frenzied(c) ? 1.2f : Ratings.Of(c) == Tag.Fearful ? 1.05f : 1);
    }

    public BlowReactionKind Reaction(World world, in BlowReactionAsk ask) =>
        ask.Kind == BlowReactionKind.Light && world.Characters.Cold(ask.Victim.Slot) is { } c && Ratings.Frenzied(c)
            ? BlowReactionKind.None : ask.Kind;
}
