using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class ChannelBeginTests
{
    private sealed class HastedBeam : Ability
    {
        public const int BeamId = 999_100;

        public HastedBeam(Hero owner) : base(owner, BeamId, "Hasted Beam") => SetChannel(2.0, 0.5);

        public List<string> Order { get; } = [];

        public override void Execute(SimulationContext ctx, EnemyTarget target) => Order.Add("execute");

        public override void OnChannelBegin(SimulationContext ctx)
        {
            Order.Add("begin");
            ChannelDuration = SimTime.FromSeconds(2.0 / (1.0 + Owner.GetHaste(ctx.CurrentTime)));
        }

        public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction) => Order.Add("tick");

        public override void OnChannelEnd(SimulationContext ctx, EnemyTarget target, bool clipped) => Order.Add("end");
    }

    [Fact]
    public void A_Channel_Begins_After_Its_Casts_Own_Effects_With_The_Duration_Set_There()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Rime", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero);
        var enemy = ctx.AddEnemy(1, 1, "Enemy", maxHealth: 100_000_000);
        hero.CurrentTarget = enemy;
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var beam = new HastedBeam(hero);
        var castHaste = AuraDef.Internal("cast haste", 0, 1, StatModifier.Add(StatType.Haste, 0.6));
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability != beam) return;
            beam.Order.Add("cast completed");
            hero.Auras.Apply(castHaste, now);
        };

        ctx.BeginCast(hero, beam, enemy);

        Assert.Equal(["execute", "cast completed", "begin"], beam.Order);
        Assert.Equal(1.25, (hero.CurrentChannel!.Ticks.End - hero.CurrentChannel.Ticks.Start).TotalSeconds, 6);
        ctx.Schedule(SimTime.FromSeconds(3), _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(3));
        Assert.Equal(["execute", "cast completed", "begin", "tick", "tick", "tick", "tick", "end"], beam.Order);
    }
}
