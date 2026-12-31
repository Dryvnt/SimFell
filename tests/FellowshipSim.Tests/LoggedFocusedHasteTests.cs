using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class LoggedFocusedHasteTests
{
    private const int FocusedHasteId = 1_002_141;
    private const double SameTick = 0.01;

    private static readonly Aeona Hero = (Aeona)StepFights.Of("Aeona").Hero;

    private static LoggedFocusedHaste Log(params LogAura[] events) => new(events, SameTick);

    private static LogAura Aura(double time, LogAuraType type, int? stack = null) =>
        new() { Time = time, Type = type, AbilityId = FocusedHasteId, AbilityName = "Trait : Focused Haste", Stack = stack };

    [Theory]
    [InlineData(10.0, false)]
    [InlineData(12.0, true)]
    public void A_Cast_With_No_Stack_In_The_Log_Is_Not_Committed(double castAt, bool missing) =>
        Assert.Equal(missing, Log(Aura(10.001, LogAuraType.RefreshBuff)).ShowsNoStackOf(Hero.TimeShard, castAt));

    [Fact]
    public void A_Log_Without_Hunters_Focus_And_An_Ability_It_Does_Not_Count_Say_Nothing()
    {
        Assert.False(Log().ShowsNoStackOf(Hero.TimeShard, 12.0));
        Assert.False(Log(Aura(10.0, LogAuraType.ApplyBuff)).ShowsNoStackOf(Hero.FleetingHour, 12.0));
    }

    [Fact]
    public void One_Stack_After_A_Removal_Is_A_Cast_On_Another_Enemy()
    {
        Assert.True(Log(Aura(10.0, LogAuraType.RemoveBuff), Aura(10.0, LogAuraType.ApplyBuff)).RestartsAt(10.0));
        Assert.False(Log(Aura(10.0, LogAuraType.ApplyBuff)).RestartsAt(10.0));
        Assert.False(Log(Aura(10.0, LogAuraType.RemoveBuff), Aura(10.0, LogAuraType.ApplyBuff), Aura(10.0, LogAuraType.ApplyBuffStack, 2)).RestartsAt(10.0));
    }
}
