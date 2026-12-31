namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class TemporalBarrage : AeonaAbility
{
    public static readonly ProcKey ChronaCritKey = ProcKey.Of("aeona_temporal_barrage_chrona_crit");

    public event Action<SimulationContext>? Bolted;

    public Func<SimTime, double> PrimaryMultiplier { get; set; } = _ => 1.0;

    public Func<SimTime, int> CleaveTargets { get; set; } = _ => 0;

    public double CleaveMultiplier { get; set; }

    public double CleaveChrona { get; set; }

    public TemporalBarrage(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.DamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
        ManaCost = tuned.AbilityCost;
        HealsAnAlly = true;
        Dealt += (ctx, target, dealt, _) =>
        {
            Aeona.Relay(ctx, this, dealt);
            if (target != _boltTarget) Aeona.GainChrona(ctx, CleaveChrona, target);
        };
    }

    private EnemyTarget? _boltTarget;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
        HealedAlly = Owner.CastMember;
        StruckEnemy = HealedAlly == null ? EnemyStruck(ctx, target) : null;
        OnChannelTick(ctx, target, 1.0);
    }

    public override void OnChannelBegin(SimulationContext ctx)
    {
        var milliseconds = Tuned.AbilityChannelTime * SimTime.MillisecondsPerSecond / (1.0 + Owner.GetHaste(ctx.CurrentTime));
        ChannelDuration = SimTime.FromMilliseconds((long)Math.Ceiling(milliseconds));
    }

    private EnemyTarget EnemyStruck(SimulationContext ctx, EnemyTarget target) =>
        ctx.Outcomes.ChooseTarget(DamageLogId, ctx.ActiveEnemies, ctx, preferred: target) is { IsSleeping: false } struck ? struck : target;

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        var now = ctx.CurrentTime;
        Bolted?.Invoke(ctx);
        if (StruckEnemy is { IsSleeping: false } primary)
        {
            _boltTarget = primary;
            GainChronaRollingCrit(ctx, ChronaCritKey, Tuned.ResourceGain, Tuned.ResourceGainCrit, primary);
            DealReported(ctx, primary, fraction * PrimaryMultiplier(now));
            var cleave = CleaveTargets(now);
            if (cleave > 0)
            {
                var struck = 0;
                foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(primary), ctx))
                {
                    if (enemy == primary) continue;
                    if (struck++ >= cleave) break;
                    DealReported(ctx, enemy, fraction * CleaveMultiplier);
                }
            }
            return;
        }
        var member = HealedMember(ctx);
        if (member == null) return;
        GainChronaRollingCrit(ctx, ChronaCritKey, Tuned.ResourceGain, Tuned.ResourceGainCrit);
        Heal(ctx, member, Tuned.HealIntellectCoefficient * fraction);
        HealedBolt?.Invoke(ctx, member);
    }

    public event Action<SimulationContext, PartyMember>? HealedBolt;

    private PartyMember? HealedMember(SimulationContext ctx)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return Owner.CastMember ?? PartyTargets.LeastHealth(ctx);
    }
}
