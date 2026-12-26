namespace Moss.Core;

// Speed is relative to the pointer response slider. Leap is a height in
// unscaled model units, independent of monitor DPI and the size setting.
public readonly record struct Personality(
    float Speed, float Leap, TravelMode Travel, Activity Favorite, Act Habit)
{
    public static Personality For(Species pet) => pet switch
    {
        Species.Cat => new(1.09f, 107, TravelMode.Climb, Activity.Yarn, Act.Groom),
        Species.Bean => new(.94f, 115, TravelMode.Hop, Activity.Butterfly, Act.Wave),
        Species.Dog => new(1.19f, 77, TravelMode.Scramble, Activity.Football, Act.Sniff),
        Species.Bird => new(1.23f, 48, TravelMode.Fly, Activity.Butterfly, Act.Groom),
        Species.Octopus => new(.78f, 25, TravelMode.Grip, Activity.Bubble, Act.Wave),
        Species.Rabbit => new(1.14f, 91, TravelMode.Hop, Activity.Butterfly, Act.Sniff),
        Species.Penguin => new(.87f, 38, TravelMode.Scramble, Activity.Football, Act.Shake),
        Species.Duck => new(.93f, 40, TravelMode.Scramble, Activity.Bubble, Act.Groom),
        Species.Bear => new(.84f, 43, TravelMode.Climb, Activity.Football, Act.Yawn),
        Species.Fox => new(1.28f, 94, TravelMode.Scramble, Activity.Butterfly, Act.Sniff),
        Species.Panda => new(.72f, 34, TravelMode.Climb, Activity.Bubble, Act.Stretch),
        Species.BlackCat => new(1.12f, 112, TravelMode.Climb, Activity.Yarn, Act.Stretch),
        Species.Aviator => new(1.03f, 55, TravelMode.Fly, Activity.Bubble, Act.Shake),
        Species.Finch => new(1.33f, 43, TravelMode.Fly, Activity.Butterfly, Act.Speak),
        Species.Mouse => new(1.25f, 53, TravelMode.Climb, Activity.Yarn, Act.Sniff),
        Species.Hedgehog => new(.81f, 28, TravelMode.Scramble, Activity.Butterfly, Act.Tumble),
        _ => throw new ArgumentOutOfRangeException(nameof(pet))
    };
}
