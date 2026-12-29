using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class AeonaChronaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Entropys_Claim_Tick_Gives_6_Chrona_In_Logs_With_Or_Without_A_Crit(bool hitCrit)
    {
        var fight = StepFights.Of("Aeona");
        fight.Cast("Entropy's Claim", crit: hitCrit);
        Assert.Equal(6, ((Aeona)fight.Hero).ChronaHeld);
    }
}