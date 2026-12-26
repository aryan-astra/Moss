using System.Numerics;

namespace Moss.Core;

public enum Species { Cat, Bean, Dog, Bird, Octopus, Rabbit, Penguin, Duck, Bear, Fox, Panda, Axolotl }
public enum Coat { Natural, Midnight, Ginger, Snow, Cocoa, Mist }
public enum Act
{
    Idle, Walk, Run, Bound, Sit, Busy, Lie, Sleep, Wake, Stretch,
    Left, Right, Both, Drag, Roll, Purr, Tumble, Speak, Dance
}

public sealed record Preferences
{
    public Species Pet { get; init; } = Species.Cat;
    public Coat Coat { get; init; }
    public int Size { get; init; } = 96;     // logical pixels per 100 model units
    public int Gap { get; init; } = 26;      // logical pixels beyond the silhouette
    public int Speed { get; init; } = 100;   // response percentage
    public bool Outline { get; init; } = true;
    public bool Effects { get; init; } = true;
    public bool ReducedMotion { get; init; }
    public bool Sound { get; init; }
    public bool HideFullscreen { get; init; } = true;
    public bool FadeTyping { get; init; } = true;
}

// World axes are right, up and towards the viewer. Heading zero faces the
// viewer, positive angles rotate towards screen right. All angles are radians.
// Phase advances one turn per stride. Progress is normalized per action.
public readonly record struct Pose(
    Act Action = Act.Idle, float Time = 0, float Progress = 0,
    float Heading = 0, float Phase = 0, float Speed = 0, float Turn = 0,
    float Gaze = 0, float Blink = 0, float Twitch = 0, float Direction = 1,
    bool ReducedMotion = false);

[Flags]
public enum Buttons { None = 0, Left = 1, Right = 2, Middle = 4 }

public readonly record struct PointerSample(
    Vector2 Position, Buttons Held = Buttons.None, Buttons Pressed = Buttons.None,
    int Wheel = 0, bool Busy = false, bool Volume = false);

public readonly record struct FollowerFrame(Vector2 Origin, Pose Pose, float Contact);
