namespace Moss.Windows;

internal readonly record struct EditFocus(nint Foreground, Rectangle Bounds, Rectangle Caret,
    long Epoch, long Serial, bool Recent)
{
    public bool Confirmed => Foreground != 0;
    public Rectangle Anchor => Caret.IsEmpty ? Bounds : Caret;
}

internal readonly record struct EditReport(long Token, Rectangle Bounds, long ChangedAt);

// Correlate each anonymous change at most once with a separate non-mouse
// input. Either observation can arrive first. All times use TickCount64.
internal sealed class EditActivity
{
    long token, epoch, serial, input, consumed, accepted;

    public void Reset() => token = input = consumed = accepted = 0;

    public EditFocus Update(long now, bool pulse, bool interrupted, EditWindow window,
        Rectangle caret, EditReport report, long sampledAt)
    {
        if (window == default || report.Token == 0 || now - sampledAt is < 0 or > 350)
        {
            Reset();
            return default;
        }
        if (report.Token != token)
        {
            Reset();
            token = report.Token;
            epoch++;
        }
        if (interrupted)
        {
            input = accepted = 0;
            consumed = now;
        }
        else if (pulse) input = now;
        long change = report.ChangedAt;
        if (input != 0 && change > consumed && change <= now && now - change <= 300 &&
            Math.Abs(input - change) <= 180)
        {
            serial++;
            accepted = consumed = change;
            input = 0;
        }
        if (!report.Bounds.IntersectsWith(caret)) caret = Rectangle.Empty;
        return new(window.Foreground, report.Bounds, caret, epoch, serial, accepted != 0 && now - accepted < 850);
    }
}

internal interface IEditProbe : IDisposable
{
    EditReport Read(EditWindow target);
    void Reset();
}

// One MTA and one replaceable request. Never wait for another application's
// accessibility provider in the message loop, even during shutdown.
internal sealed class EditMonitor : IDisposable
{
    readonly object gate = new();
    readonly EditActivity activity = new();
    readonly Func<IEditProbe> create;
    EditWindow target;
    long until, nextPoll;
    long generation, sampledAt;
    bool pending, started, closed;
    EditReport latest;

    public EditMonitor(Func<IEditProbe>? create = null) => this.create = create ?? (() => new EditAutomation());

    public EditFocus Read(long now, bool pulse, bool interrupted)
    {
        if ((!pulse || interrupted) && now >= until)
        {
            Reset();
            return default;
        }
        var window = EditWindow.Current(out Rectangle caret);
        return Update(now, pulse, interrupted, window, caret);
    }

    internal EditFocus Update(long now, bool pulse, bool interrupted, EditWindow window, Rectangle caret)
    {
        if (target != window) Reset();
        if (window == default || (target == default && (!pulse || interrupted))) return default;
        if (pulse && !interrupted) until = now + 5000;
        lock (gate)
        {
            if (closed) return default;
            target = window;
            if (now >= nextPoll && (pulse || latest.Token != 0))
            {
                if (!started)
                {
                    var thread = new Thread(Run) { IsBackground = true, Name = "Moss edit focus" };
                    thread.SetApartmentState(ApartmentState.MTA);
                    thread.Start();
                    started = true;
                }
                pending = true;
                Monitor.Pulse(gate);
                nextPoll = now + (latest.Token == 0 ? 360 : 100);
            }
            return activity.Update(now, pulse, interrupted, window, caret, latest, sampledAt);
        }
    }

    public void Reset()
    {
        if (target == default) return;
        lock (gate)
        {
            generation++;
            target = default;
            latest = default;
            nextPoll = until = 0;
            pending = true;
            Monitor.Pulse(gate);
        }
        activity.Reset();
    }

    void Run()
    {
        using var probe = create();
        long active = -1;
        while (true)
        {
            EditWindow window;
            long request;
            lock (gate)
            {
                while (!pending && !closed) Monitor.Wait(gate);
                if (closed) return;
                window = target;
                request = generation;
                pending = false;
            }
            if (active != request)
            {
                probe.Reset();
                active = request;
            }
            if (window == default) continue;
            long before = Environment.TickCount64;
            EditReport report = probe.Read(window);
            lock (gate)
            {
                if (closed || request != generation) continue;
                sampledAt = before;
                latest = report;
                if (report.Token != 0) nextPoll = Math.Min(nextPoll, before + 100);
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            closed = true;
            Monitor.Pulse(gate);
        }
    }
}
