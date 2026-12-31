using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class HasteningDoom : Talent
{
    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Internal(TalentName, 0,
        modifiers: StatModifier.Add(StatType.Haste, t.Of<Tuning>().InstigatorBuffAdditionalHaste)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var buff = hero.Tunings.Aura(Buff);
        aeona.UnfoldingDoom.Doomed += (ctx, _) =>
            aeona.Auras.Apply(buff.WithDuration(aeona.UnfoldingDoom.DebuffDurationSeconds), ctx.CurrentTime);
        aeona.OnDied += ctx => aeona.Auras.Remove(Buff, ctx.CurrentTime);
        aeona.FightBegun += fight => fight.EnemyDemising += (ctx, leaving) =>
        {
            var now = ctx.CurrentTime;
            if (!leaving.Auras.HasAura(UnfoldingDoom.Debuff, now)) return;
            var lastEnd = now;
            foreach (var enemy in ctx.ActiveEnemies)
            {
                if (enemy != leaving && enemy.Auras.Get(UnfoldingDoom.Debuff, now) is { } doom && doom.ExpiresAt > lastEnd) lastEnd = doom.ExpiresAt;
            }
            aeona.Auras.Remove(Buff, now);
            if (lastEnd > now) aeona.Auras.Apply(buff.WithDuration((lastEnd - now).TotalSeconds), now);
        };
    }
}
