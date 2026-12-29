using Moss.Core;

namespace Moss.Windows;

// Explorer owns the drag. Moss only offers a stationary target at the
// visible pet and requests local file references on an actual OLE drop.
internal sealed class DesktopPocket : IDisposable
{
    readonly FilePocket files = new();
    readonly PocketMotion motion = new();
    readonly PocketInvite invite = new();
    readonly FileDropTarget drop;
    readonly Action<SoundCue> cue;
    readonly Action<string> notice;
    readonly Func<Point, bool> fromShell;
    PocketSticker? sticker;
    PocketPanel? panel;
    ScreenshotCollector? screenshots;
    bool hovering, transferring, disposed;
    Rectangle? dragBox;
    double releasedAt = -1;
    float wait;
    float revealScale = 1;

    internal int Count => files.Count;
    internal IFileDropTarget Target => drop;
    internal bool Registered => drop.Registered;
    internal bool Receiving { get; private set; }
    internal bool TrackingDrag => dragBox.HasValue || Receiving;
    internal bool InMenu => panel is { Visible: true } || transferring;
    internal Rectangle PanelBounds => panel is { Visible: true } ? panel.Bounds : Rectangle.Empty;
    internal bool HandlingInput => transferring || panel is { Visible: true, ContainsFocus: true };
    public bool Holding => TrackingDrag || invite.Holding || wait > 0;
    public bool Active => motion.Active || Receiving || invite.Visible && revealScale < 1;
    internal Rectangle Badge => sticker?.Badge ?? Rectangle.Empty;
    public PocketPose Pose { get; private set; } = new(1, 0, 0, 0, 0);

    public DesktopPocket(nint face, Action<SoundCue> sound, Action<string> notify,
        Func<Point, bool>? origin = null)
    {
        cue = sound;
        notice = notify;
        fromShell = origin ?? ExplorerDrag.MayStartAt;
        drop = new FileDropTarget(face, Hover, Receive, () => !InMenu && !disposed);
    }

    internal void SetScreenshots(bool enabled)
    {
        if (!disposed) (screenshots ??= new(AddScreenshot)).SetEnabled(enabled);
    }

    internal void AddScreenshot(string path)
    {
        if (disposed || files.Add([path]) == 0) return;
        if (panel is { Visible: true }) panel.RefreshItems(files.Paths, revealLast: true);
        else invite.Announce();
    }

    void Hover(bool over)
    {
        hovering = over;
        if (over)
        {
            dragBox = null;
            Receiving = true;
        }
        motion.Hover(over);
    }

    void Receive(string[] paths)
    {
        if (disposed || InMenu) return;
        files.Add(paths);
        Receiving = false;
        releasedAt = -1;
        motion.Catch();
        invite.Announce();
        wait = .37f;
        cue(SoundCue.Sparkle);
    }

    public void Read(PointerSample sample, bool eligible, bool tapped, Rectangle pet,
        Rectangle area, float dpi, bool reduced, double now, float dt,
        bool reveal = false, bool interacting = false, bool canInvite = true)
    {
        wait = Math.Max(0, wait - dt);
        bool left = (sample.Held & Buttons.Left) != 0;
        bool other = ((sample.Held | sample.Pressed) & ~Buttons.Left) != 0;
        if (tapped && !other && !sample.Busy && !sample.Volume && !sample.Toy && sample.Wheel == 0)
            Open(pet, area, dpi, reduced);

        // Use the real button edge so a cancelled hold can't restart mid-drag.
        bool pressed = (sample.Pressed & Buttons.Left) != 0;
        if (TrackingDrag && (other || InMenu || pressed)) CancelDrag();
        if (left && !other && !InMenu)
        {
            var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
            if (pressed && eligible && drop.Registered && fromShell(point))
            {
                // Hold still from the initial Explorer press, but keep the body
                // click-through until the pointer leaves the system drag box.
                // Both the cursor and DragSize are already in screen pixels.
                var size = SystemInformation.DragSize;
                dragBox = new Rectangle(point.X - size.Width / 2, point.Y - size.Height / 2,
                    size.Width, size.Height);
            }
            else if (dragBox is Rectangle box && !box.Contains(point))
            {
                dragBox = null;
                Receiving = true;
            }
        }
        else if (TrackingDrag)
        {
            // Only a confirmed file hover can have a synchronous OLE Drop
            // still in flight when the mouse poll observes button-up.
            if (!hovering || releasedAt >= 0 && now - releasedAt >= .25) CancelDrag();
            else if (releasedAt < 0) releasedAt = now;
        }
        if (Count > 0 && !TrackingDrag)
        {
            var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
            bool pressing = (left || pressed) && !ToyAreas.Inside(Badge, point);
            invite.Step(now, point, pet, Badge, dpi,
                canInvite && !InMenu, reveal, interacting || pressing || other || sample.Wheel != 0 || sample.Toy);
        }
        Pose = motion.Step(dt, reduced);
        revealScale = reduced || Pose.Welcome > 0 || Pose.Catch > 0 ? 1 : invite.ScaleAt(now);
    }

    public PocketHit Show(CompanionView view, Rectangle work, float dpi, bool reduced, bool enabled)
    {
        Rectangle body = view.Silhouette;
        if (!enabled || body.IsEmpty || work.IsEmpty || InMenu)
        {
            sticker?.Hide();
            return default;
        }
        if (invite.Visible && Count > 0 || Pose.Welcome > 0)
            (sticker ??= new()).ShowBeside(body, work, dpi, Count, Pose, reduced, invite.Holding, revealScale);
        else sticker?.Hide();
        Rectangle badge = sticker?.Badge ?? default;
        // Only a loaded pocket needs the painted silhouette for clicks.
        // Don't rebuild it for motion between renders of the same pose.
        if (!Receiving) return Count == 0 ? default : new(view, view.Revision, badge, badge, default, false);
        var bounds = badge.IsEmpty ? body : Rectangle.Union(body, badge);
        Rectangle entry = default;
        if (hovering)
        {
            // Keep a stationary pointer just inside the changing outline
            // through the bounce, even at an ear or a paw.
            int pad = (int)MathF.Ceiling(4 * dpi);
            if (Rectangle.Inflate(bounds, pad * 3, pad * 3).Contains(drop.Entry))
            {
                entry = new(drop.Entry.X - pad, drop.Entry.Y - pad, 2 * pad + 1, 2 * pad + 1);
                bounds = Rectangle.Union(bounds, entry);
            }
        }
        return new(view, view.Revision, bounds, badge, entry, Receiving);
    }

    public FollowerFrame React(FollowerFrame frame, float time, bool reduced)
    {
        if (InMenu || !Receiving && wait <= 0 && !invite.Holding) return frame;
        var pose = frame.Pose;
        // Looking at the envelope is not a wake-up gesture. Keep the original
        // floor, shoulder height and breathing while the click target is held.
        if (!Receiving && wait <= 0 && pose.Action is Act.Idle or Act.Sit or Act.Lie or Act.Sleep)
            return frame with { Pose = pose with { Time = time } };
        var action = Pose.Catch > 0 ? Act.Purr : Pose.Send > 0 ? Act.Wave : Act.Idle;
        float progress = action == Act.Purr ? 1 - Pose.Catch : action == Act.Wave ? 1 - Pose.Send : 0;
        return frame with
        {
            Contact = 0,
            Pose = new Pose(action, time, progress, pose.Heading * (1 - Pose.Welcome),
                Direction: pose.Direction, Gaze: Pose.Welcome * -.26f, ReducedMotion: reduced)
        };
    }

    public void Open(Rectangle pet, Rectangle work, float dpi, bool reduced)
    {
        if (disposed || files.Count == 0 || InMenu || Receiving || pet.IsEmpty || work.IsEmpty) return;
        invite.Dismiss();
        wait = 0;
        sticker?.Hide();
        if (panel == null || panel.IsDisposed)
        {
            panel = new PocketPanel();
            panel.Requested += Request;
            panel.Added += paths =>
            {
                if (disposed || transferring || files.Add(paths) == 0) return;
                panel.RefreshItems(files.Paths, revealLast: true);
                motion.Catch();
                cue(SoundCue.Sparkle);
            };
            panel.Sent += Sent;
            panel.Failed += notice;
        }
        panel.Present(files.Paths, pet, work, dpi, reduced);
    }

    void Sent()
    {
        if (disposed) return;
        motion.Send();
        cue(SoundCue.Complete);
    }

    async void Request(PocketAction action, string[] paths)
    {
        if (disposed || transferring || panel == null) return;
        transferring = true;
        bool close = false;
        try
        {
            string? error = null;
            switch (action)
            {
                case PocketAction.Remove:
                    // ListBox returns rows in display order. Remove from the
                    // end so clearing a full pocket doesn't shift every tail.
                    for (int i = paths.Length - 1; i >= 0; i--)
                        if (files.Remove(paths[i])) screenshots?.Release(paths[i]);
                    break;
                default:
                    PocketTransfer.Result result;
                    if (action == PocketAction.SendToFolder)
                    {
                        using var picker = new FolderBrowserDialog
                        {
                            Description = "Copy the selected items to a folder",
                            UseDescriptionForTitle = true, ShowNewFolderButton = true
                        };
                        if (picker.ShowDialog(panel) != DialogResult.OK || disposed) return;
                        result = await PocketTransfer.CopyToFolderAsync(paths, picker.SelectedPath, panel.Handle);
                    }
                    else result = await PocketTransfer.CopyToClipboardAsync(paths);
                    if (!result.Success) error = result.Message;
                    break;
            }
            if (disposed) return;
            if (error != null) { notice(error); return; }
            close = action != PocketAction.Remove || files.Count == 0;
            Sent();
            if (close) wait = .5f;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (!disposed) notice("Moss couldn’t finish that action. Your items are still in the pocket.");
        }
        finally
        {
            transferring = false;
            if (!disposed && !panel.IsDisposed)
            {
                panel.Finish();
                if (close) panel.Hide();
                else panel.RefreshItems(files.Paths);
            }
        }
    }

    public void CancelDrag()
    {
        drop.Cancel();
        dragBox = null;
        Receiving = false;
        releasedAt = -1;
    }

    public void Hide(bool keepPanel = false)
    {
        CancelDrag();
        invite.Dismiss();
        wait = 0;
        sticker?.Hide();
        if (!transferring && panel is { Visible: true } &&
            (!keepPanel || !Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(panel.Bounds))))
            panel.Hide();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        screenshots?.Dispose();
        drop.Dispose();
        panel?.Dispose();
        sticker?.Dispose();
        files.Clear();
    }
}
