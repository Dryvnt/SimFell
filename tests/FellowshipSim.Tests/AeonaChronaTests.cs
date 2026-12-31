using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class AeonaChronaTests
{
    private static readonly ProcKey[] ChronaCrits = [TimeShard.ChronaCritKey, TemporalBarrage.ChronaCritKey, EchoesOfRuin.ChronaCritKey];

    private static double Gained(string ability, bool chronaCrit, bool hitCrit, double seconds = 0.0)
    {
        var fight = StepFights.Of("Aeona");
        fight.ForceProcs(key => ChronaCrits.Contains(key) ? chronaCrit : key == Hero.SpiritRefundProc ? false : null);
        fight.Cast(ability, crit: hitCrit);
        fight.Wait(seconds);
        return ((Aeona)fight.Hero).ChronaHeld;
    }

    [Theory]
    [InlineData("Time Shard", 6, 9)]
    [InlineData("Echoes of Ruin", 6, 9)]
    public void LisaUtils_GainResourcesRollCrit_Rolls_The_Chrona_Apart_From_The_Hit(string ability, double normal, double crit)
    {
        Assert.Equal(normal, Gained(ability, chronaCrit: false, hitCrit: true));
        Assert.Equal(crit, Gained(ability, chronaCrit: true, hitCrit: false));
    }

    [Fact]
    public void Each_Of_Temporal_Barrages_5_Bolts_Rolls_Its_Chrona()
    {
        Assert.Equal(20, Gained("Temporal Barrage", chronaCrit: false, hitCrit: true, seconds: 3.0));
        Assert.Equal(30, Gained("Temporal Barrage", chronaCrit: true, hitCrit: false, seconds: 3.0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Entropys_Claim_Tick_Gives_6_Chrona_In_Logs_With_Or_Without_A_Crit(bool hitCrit) =>
        Assert.Equal(6, Gained("Entropy's Claim", chronaCrit: false, hitCrit: hitCrit));
}
