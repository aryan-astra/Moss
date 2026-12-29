namespace Moss.Core;

// Speed is relative to the pointer response slider. Leap is a height in
// unscaled model units, independent of monitor DPI and the size setting.
// FullStrideSpeed is how fast the body travels (model units per second)
// before the legs use their full reach. Short legs take more steps.
public readonly record struct Personality(
    float Speed, float Leap, TravelMode Travel, Activity Favorite, Act Habit, float FullStrideSpeed = 368)
{
    // Phase and the drawing must use exactly the same stride. Vary the
    // cadence by changing how quickly each animal lengthens its step.
    public float LiveStride(float speed) =>
        24 + 24 * Choreography.Ease((speed - 112) / (FullStrideSpeed - 112));

    public static Personality For(Preferences options)
    {
        if (!options.Guest) return For(options.Pet);
        // Resolve by stable identity. The resident remains the fallback
        // for unknown or mismatched breed IDs in an older settings file.
        return (options.Pet, options.Breed) switch
        {
            (Species.Aviator, null) => new(1.16f, 49, TravelMode.Fly, Activity.Football, Act.Wave, 410),
            (Species.BlackCat, null) => new(1.17f, 116, TravelMode.Climb, Activity.Yarn, Act.Groom, 338),
            (Species.BlackCat, "tiger") => new(1.08f, 102, TravelMode.Climb, Activity.Butterfly, Act.Stretch, 312),
            (Species.BlackCat, "lion") => new(.96f, 83, TravelMode.Climb, Activity.Football, Act.Yawn, 320),
            (Species.Fox, "wolf") => new(1.17f, 88, TravelMode.Scramble, Activity.Football, Act.Sniff, 306),
            (Species.Bear, "capybara") => new(.76f, 30, TravelMode.Scramble, Activity.Bubble, Act.Yawn, 401),
            (Species.Cat, "persian") => new(.90f, 82, TravelMode.Climb, Activity.Yarn, Act.Groom, 394),
            (Species.Cat, "sphynx") => new(1.13f, 102, TravelMode.Climb, Activity.Butterfly, Act.Stretch, 340),
            (Species.Cat, "bengal") => new(1.29f, 122, TravelMode.Climb, Activity.Butterfly, Act.Sniff, 308),
            (Species.Cat, "ragdoll") => new(.87f, 76, TravelMode.Climb, Activity.Bubble, Act.Yawn, 356),
            (Species.Cat, "munchkin") => new(1.01f, 64, TravelMode.Climb, Activity.Yarn, Act.Sniff, 474),
            (Species.Cat, "shorthair") => new(.97f, 89, TravelMode.Climb, Activity.Yarn, Act.Stretch, 388),
            (Species.Cat, "bobtail") => new(1.21f, 111, TravelMode.Climb, Activity.Butterfly, Act.Wave, 350),
            (Species.Cat, "fold") => new(.93f, 81, TravelMode.Climb, Activity.Bubble, Act.Groom, 402),
            (Species.Dog, "spitz") => new(1.10f, 65, TravelMode.Scramble, Activity.Butterfly, Act.Speak, 398),
            (Species.Dog, "collie") => new(1.31f, 98, TravelMode.Scramble, Activity.Football, Act.Wave, 324),
            (Species.Dog, "terrier") => new(1.24f, 86, TravelMode.Scramble, Activity.Yarn, Act.Sniff, 435),
            (Species.Octopus, "hermit") => new(.79f, 19, TravelMode.Scramble, Activity.Bubble, Act.Wave, 470),
            (Species.Rabbit, "frog") => new(1.05f, 117, TravelMode.Hop, Activity.Bubble, Act.Speak, 316),
            (Species.Octopus, "axolotl") => new(.83f, 23, TravelMode.Scramble, Activity.Butterfly, Act.Sniff, 447),
            (Species.Dog, "pug") => new(.96f, 41, TravelMode.Scramble, Activity.Bubble, Act.Shake, 450),
            (Species.Dog, "dachshund") => new(1.04f, 48, TravelMode.Scramble, Activity.Yarn, Act.Sniff, 482),
            (Species.Dog, "retriever") => new(1.18f, 79, TravelMode.Scramble, Activity.Football, Act.Shake, 333),
            (Species.Mouse, "hamster") => new(1.02f, 34, TravelMode.Scramble, Activity.Yarn, Act.Groom, 460),
            (Species.Bird, "quire") => new(1.18f, 54, TravelMode.Fly, Activity.Butterfly, Act.Speak, 374),
            (Species.Bird, "vesper") => new(1.06f, 64, TravelMode.Fly, Activity.Bubble, Act.Stretch, 326),
            (Species.Mouse, "nib") => new(1.32f, 47, TravelMode.Climb, Activity.Butterfly, Act.Wave, 467),
            (Species.Fox, "tamar") => new(1.14f, 89, TravelMode.Scramble, Activity.Yarn, Act.Groom, 347),
            (Species.Mouse, "possum") => new(.95f, 64, TravelMode.Climb, Activity.Butterfly, Act.Sniff, 425),
            (Species.Fox, "otter") => new(1.16f, 72, TravelMode.Scramble, Activity.Football, Act.Tumble, 364),
            (Species.Bean, "bao") => new(.91f, 96, TravelMode.Hop, Activity.Bubble, Act.Wave, 354),
            (Species.Bean, "clippy") => new(.99f, 115, TravelMode.Hop, Activity.Butterfly, Act.Wave, 312),
            (Species.Bean, "dot") => new(1.22f, 115, TravelMode.Hop, Activity.Football, Act.Tumble, 409),
            (Species.Bear, "merlin") => new(.81f, 98, TravelMode.Hop, Activity.Bubble, Act.Wave, 304),
            (Species.Dog, "rocky") => new(1.13f, 108, TravelMode.Hop, Activity.Football, Act.Sniff, 398),
            (Species.Bean, "f1") => new(1.07f, 115, TravelMode.Hop, Activity.Yarn, Act.Dance, 355),
            _ => For(options.Pet)
        };
    }

    public static Personality For(Species pet) => pet switch
    {
        Species.Cat => new(1.09f, 107, TravelMode.Climb, Activity.Yarn, Act.Groom),
        Species.Bean => new(.94f, 115, TravelMode.Hop, Activity.Butterfly, Act.Wave, 328),
        Species.Dog => new(1.19f, 77, TravelMode.Scramble, Activity.Football, Act.Sniff, 344),
        Species.Bird => new(1.23f, 48, TravelMode.Fly, Activity.Butterfly, Act.Groom, 392),
        Species.Octopus => new(.78f, 25, TravelMode.Grip, Activity.Bubble, Act.Wave, 320),
        Species.Rabbit => new(1.14f, 91, TravelMode.Hop, Activity.Butterfly, Act.Sniff, 334),
        Species.Penguin => new(.87f, 38, TravelMode.Ground, Activity.Football, Act.Shake, 445),
        Species.Duck => new(.93f, 40, TravelMode.Fly, Activity.Bubble, Act.Groom, 426),
        Species.Bear => new(.84f, 43, TravelMode.Climb, Activity.Football, Act.Yawn, 354),
        Species.Fox => new(1.28f, 94, TravelMode.Scramble, Activity.Butterfly, Act.Sniff, 321),
        Species.Panda => new(.72f, 34, TravelMode.Climb, Activity.Bubble, Act.Stretch, 391),
        Species.BlackCat => new(1.12f, 112, TravelMode.Climb, Activity.Yarn, Act.Stretch, 340),
        Species.Aviator => new(1.03f, 55, TravelMode.Fly, Activity.Bubble, Act.Shake, 408),
        Species.Finch => new(1.33f, 43, TravelMode.Fly, Activity.Butterfly, Act.Speak, 457),
        Species.Mouse => new(1.25f, 53, TravelMode.Climb, Activity.Yarn, Act.Sniff, 440),
        Species.Hedgehog => new(.81f, 28, TravelMode.Scramble, Activity.Butterfly, Act.Tumble, 476),
        _ => throw new ArgumentOutOfRangeException(nameof(pet))
    };
}
