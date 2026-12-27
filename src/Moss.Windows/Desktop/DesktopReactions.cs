using Moss.Core;

namespace Moss.Windows;

// Driven by the existing desktop tick. The follower retains its own clock,
// posture and hit targets even while an expression is on screen.
internal sealed class DesktopReactions(Func<ResourceCounters>? sample = null)
{
    readonly Func<ResourceCounters> read = sample ?? ResourceCounters.Read;
    ProcessorTimes? baseline;
    LoadBand cpu, memory;
    double lastSample = double.NegativeInfinity;
    double lastTick, started, nextWait, nextWeary, lastBusy;
    double? waitingSince, asleepSince;
    bool noticed, showLoad;
    ReactionKind current;

    public bool Pressure => cpu.High || memory.High;

    public void Reset()
    {
        baseline = null;
        cpu = memory = default;
        showLoad = false;
        lastSample = double.NegativeInfinity;
        asleepSince = null;
        ClearExpression();
        // Keep the cooldowns across brief menu openings and display changes.
    }

    void ClearExpression()
    {
        current = ReactionKind.None;
        waitingSince = null;
        noticed = false;
    }

    public DesktopReaction Update(double now, PointerSample input, Pose pose, Preferences options,
        bool typing, bool blocked)
    {
        if (!options.Reactions || options.ReducedMotion || pose.ReducedMotion || !double.IsFinite(now))
        {
            Reset();
            return default;
        }
        if (now < lastTick) nextWait = nextWeary = 0;
        if (now < lastTick || now - lastTick > 6) Reset();
        else if (now - lastTick > .5) ClearExpression();
        lastTick = now;

        if (now - lastSample >= 2)
        {
            bool wasHigh = Pressure;
            var counters = read();
            cpu.Update(now, counters.Processor?.UsageSince(baseline), 88, 72);
            memory.Update(now, counters.Memory, 92, 86);
            baseline = counters.Processor;
            lastSample = now;
            // If a paw is busy at the threshold, wait for a settled pose.
            // Never replay missed reactions once the readings have eased.
            if (!wasHigh) showLoad = Pressure && now >= nextWeary;
            if (!cpu.Elevated && !memory.Elevated) showLoad = false;
        }

        // A gentle nudge after a real nap already produces Wake. Never
        // manufacture a wake-up, or delay a deliberate sweep into a chase.
        bool welcome = pose.Action == Act.Wake && asleepSince is double nap && now - nap >= 6;
        if (pose.Action == Act.Sleep && !blocked && !typing) asleepSince ??= now;
        else asleepSince = null;
        bool waking = pose.Action == Act.Wake;
        if (blocked || typing || input.Toy || input.Volume || input.Wheel != 0 ||
            (input.Held | input.Pressed) != Buttons.None || pose.Listening ||
            pose.Action is not (Act.Idle or Act.Sit or Act.Wake) ||
            !waking && (pose.Speed > 6 || pose.TravelWeight > .05f || pose.Resting > .05f))
        {
            ClearExpression();
            return default;
        }

        if (waking)
        {
            if (welcome) Begin(ReactionKind.Welcome, now);
            else if (current != ReactionKind.Welcome) ClearExpression();
        }
        else
        {
            if (current == ReactionKind.Welcome) current = ReactionKind.None;
            if (input.Busy)
            {
                waitingSince ??= now;
                lastBusy = now;
                if (!noticed && now - waitingSince >= .45 && waitingSince >= nextWait)
                {
                    Begin(ReactionKind.Waiting, now);
                    noticed = true;
                    nextWait = now + 12;
                }
            }
            else if (waitingSince is double start && (!noticed || now - lastBusy >= .25))
            {
                // A short break in an application's wait cursor is common.
                // A sigh belongs only to a long wait that Moss actually saw.
                if (noticed && lastBusy - start >= 2 && !Pressure) Begin(ReactionKind.Relieved, now);
                else if (current == ReactionKind.Waiting) current = ReactionKind.None;
                waitingSince = null;
                noticed = false;
            }
            if (showLoad && !waitingSince.HasValue)
            {
                Begin(ReactionKind.Weary, now);
                showLoad = false;
                nextWeary = now + 90;
            }
        }

        if (current == ReactionKind.None) return default;
        double duration = current switch
        {
            ReactionKind.Waiting => 1.6,
            ReactionKind.Weary => 2,
            ReactionKind.Relieved => 1.2,
            _ => .55
        };
        double progress = (now - started) / duration;
        if (progress < 1) return new(current, (float)progress);
        current = ReactionKind.None;
        return default;
    }

    void Begin(ReactionKind reaction, double now)
    {
        current = reaction;
        started = now;
    }

    // Independent clocks prevent alternating CPU and RAM spikes from adding
    // up to sustained load. Only distinct, valid readings advance each band.
    struct LoadBand
    {
        double? since;
        public bool High { get; private set; }
        public bool Elevated { get; private set; }

        public void Update(double now, double? value, double enter, double exit)
        {
            if (value is not (>= 0 and <= 100))
            {
                this = default;
                return;
            }
            Elevated = value >= enter;
            if (High ? value >= exit : !Elevated)
            {
                since = null;
                return;
            }
            since ??= now;
            if (now - since < 6) return;
            High = !High;
            since = null;
        }
    }
}
