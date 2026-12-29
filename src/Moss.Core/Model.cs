using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Moss.Core;

public enum Species
{
    Cat, Bean, Dog, Bird, Octopus, Rabbit, Penguin, Duck, Bear, Fox, Panda,
    BlackCat, Aviator, Finch, Mouse, Hedgehog
}
public enum Coat { Natural, Midnight, Ginger, Snow, Cocoa, Mist }
public enum Outfit { None, Sweater, Tee, Scarf }
public enum ThreadColor { Pine, Berry, Honey, Sky, Plum }
public enum HomeDecor { Natural, Wildflowers, Lanterns, Moonlight }
public enum TravelMode { Ground, Climb, Fly, Grip, Hop, Scramble }
public enum Act
{
    Idle, Walk, Run, Bound, Sit, Busy, Lie, Sleep, Wake, Stretch,
    Left, Right, Both, Drag, Roll, Purr, Tumble, Speak, Dance,
    Groom, Sniff, Wave, Pounce, Yawn, Shake, Build, Jump, Land, Kick, Pat, Dizzy
}

public enum Activity
{
    Follow, Roam, Perch, TopLeft, TopRight, BottomLeft, BottomRight, Build, Home,
    ClearHouse, Yarn, Football, Bubble, Butterfly
}

public enum SoundCue
{
    Toss, Bounce, Kick, Goal, Pop, Flutter, Jump, Land, Wood, Complete, Sparkle, Drag, Grab, Drop, Step,
    ButterflyCatch, ButterflyRelease, YarnGrab, YarnRoll, YarnToss, BubbleBlow, Enter, Exit, Rub,
    Victory, Chain, Rewind, Rail, Latch
}

// Only the appearance fields travel with a companion. A disabled entry
// keeps its previous colors and clothing for the next time it is enabled.
public sealed record SavedAppearance
{
    public bool Enabled { get; init; } = true;
    public Coat Coat { get; init; }
    public Outfit Outfit { get; init; }
    public ThreadColor Thread { get; init; }
    public bool Mittens { get; init; }
    public HomeDecor Decor { get; init; }
    public string? CoatColor { get; init; }
    public string? EyeColor { get; init; }
    public string? EarColor { get; init; }
    public float EyeSize { get; init; } = 1f;
    public float EarSize { get; init; } = 1f;
}

public sealed record Preferences
{
    public Species Pet { get; init; } = Species.Cat;
    public bool Guest { get; init; }
    // Stable web identifier for alternate companions sharing a resident's
    // home and skeleton. The first two guests predate this field.
    public string? Breed { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableDictionary<string, SavedAppearance>? PetLooks { get; init; }
    // The normal fields hold the appearance being rendered. On disk those
    // fields always hold the shared original, even for an individual look.
    [JsonIgnore]
    public SavedAppearance? SharedLook { get; init; }
    public Coat Coat { get; init; }
    public Outfit Outfit { get; init; }
    public ThreadColor Thread { get; init; }
    public bool Mittens { get; init; }
    public HomeDecor Decor { get; init; }
    public string? CoatColor { get; init; }
    public string? EyeColor { get; init; }
    public string? EarColor { get; init; }
    public float EyeSize { get; init; } = 1f;
    public float EarSize { get; init; } = 1f;
    public bool Anime { get; init; }
    public bool Sculpted { get; init; }
    public int Softness { get; init; } = 55;
    public int Size { get; init; } = 56;     // logical pixels per 100 model units
    public int Gap { get; init; } = 18;      // logical pixels beyond the silhouette
    public int Speed { get; init; } = 100;   // response percentage
    public bool Outline { get; init; } = true;
    public bool Effects { get; init; } = true;
    public bool ReducedMotion { get; init; }
    public bool Sound { get; init; } = true;
    public bool Media { get; init; } = true;
    public bool HideFullscreen { get; init; } = true;
    public bool ShowNightBulb { get; init; } = true;
    public float NightBulbPosition { get; init; }
    public bool Explore { get; init; } = true;
    public bool Reactions { get; init; } = true;
    public bool WorkAlong { get; init; } = true;
    public bool PocketScreenshots { get; init; } = true;
    public bool MicReactions { get; init; } = true;
    public int Tempo { get; init; } = 80;
    public int Volume { get; init; } = 45;
}

// World axes are right, up and towards the viewer. Heading zero faces the
// viewer, positive angles rotate towards screen right. All angles are radians.
// Phase advances one turn per stride. Progress is normalized per action.
// A positive StrideDistance is in Live drawing units before depth projection.
// Push is signed acceleration (-1 braking to 1 driving). Negative blend
// weights leave static poses and previews to the renderer.
public readonly record struct Pose(
    Act Action = Act.Idle, float Time = 0, float Progress = 0,
    float Heading = 0, float Phase = 0, float Speed = 0, float Turn = 0,
    float Gaze = 0, float Blink = 0, float Twitch = 0, float Direction = 1,
    bool ReducedMotion = false, float Lift = 0, TravelMode Travel = TravelMode.Ground,
    bool Listening = false, float Beat = 0, float AimX = 0, float AimY = 0,
    float StrideDistance = 0, float Push = 0, float TravelWeight = -1,
    float Seated = -1, float Resting = -1)
{
    // The live follower supplies a projected origin in drawing units.
    // Studio previews have no persistent ground and can seek freely.
    public Vector2? Floor { get; init; }

    // A held click starts with the striking paw. A signed unit value means
    // that paw is still working alone. Zero means both share the weight.
    public float SupportPaw { get; init; }

    // Live voice level from silent (0) to full (1), independent of the paws.
    public float Speech { get; init; }

    // Raise the grip away from the floor when the object meets the ceiling.
    internal float Overhead { get; init; }

    // A seated companion can nod off without yawning. Keep this gradual
    // change in posture independent of the occasional blink.
    public float? Drowsiness { get; init; }

    internal float Doze => Math.Clamp(Action switch
    {
        Act.Sleep => 1,
        // The follower can also wake from a partly closed, interrupted nod.
        Act.Wake => Drowsiness ?? (1 - Choreography.Ease(Progress / .43f)),
        _ => Drowsiness ?? 0
    }, 0, 1);

    // Delayed steering for the tail tip. A scrubbed pose has no history
    // and uses its own Turn value throughout the chain.
    public float? TailTurn { get; init; }
}

[Flags]
public enum Buttons { None = 0, Left = 1, Right = 2, Middle = 4 }

public readonly record struct PointerSample(
    Vector2 Position, Buttons Held = Buttons.None, Buttons Pressed = Buttons.None,
    int Wheel = 0, bool Busy = false, bool Volume = false, bool Toy = false)
{
    public bool Speaking { get; init; }
}

public readonly record struct FollowerFrame(Vector2 Origin, Pose Pose, float Contact, float StepScale = 1);
