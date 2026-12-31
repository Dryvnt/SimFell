using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Engine.Replay;

public sealed class LoggedFocusedHaste(IEnumerable<LogAura> playerAuras, double frameSeconds)
{
    private readonly List<LogAura> _events = [.. playerAuras.Where(a => a.AbilityId == LogIds.Effect(HuntersFocus.BuffEffectId))];

    public bool ShowsNoStackOf(Ability ability, double castAt) =>
        _events.Count > 0 && ability.TargetedOffensive && !At(castAt).Any(a => a.IsGain);

    public bool RestartsAt(double castAt) =>
        At(castAt).Any(a => a.Type == LogAuraType.RemoveBuff) && At(castAt).LastOrDefault(a => a.IsGain) is { Type: LogAuraType.ApplyBuff };

    private IEnumerable<LogAura> At(double time) =>
        _events.Where(a => a.Time >= time - frameSeconds && a.Time <= time + PeriodicEffect.ServerFrameSeconds);
}
