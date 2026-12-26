namespace Moss.Core;

public static class Roster
{
    private static readonly (string Name, string Kind, string Voice, string Home, string Trait)[] Residents =
    [
        ("Snorlax", "Cat", "Meow!", "Tasselled cushion", "Gentle napper"),
        ("Moss", "Woodland bean", "Pip!", "Toadstool garden", "Springy explorer"),
        ("Pip", "Dog", "Woof!", "Doghouse", "Eager retriever"),
        ("Lark", "Bird", "Chirp!", "Hanging birdhouse", "Curious flier"),
        ("Inky", "Octopus", "Bloop!", "Coral reef", "Patient climber"),
        ("Clover", "Rabbit", "Sniff!", "Clover burrow", "Alert hopper"),
        ("Puck", "Penguin", "Honk!", "Ice floe", "Playful waddler"),
        ("Waffle", "Duck", "Quack!", "Reed pond", "Easygoing paddler"),
        ("Maple", "Bear", "Grr!", "Stone cave", "Sleepy forager"),
        ("Ember", "Fox", "Yip!", "Woodland den", "Agile scout"),
        ("Boba", "Panda", "Mrrp!", "Bamboo grove", "Laid-back climber"),
        ("Soot", "Black cat", "Mrrrow!", "Wicker basket", "Nimble hunter"),
        ("Skipper", "Pilot duck", "Quack!", "Floating dock", "Daring pilot"),
        ("Ayush", "Canary", "Tweet!", "Blossom nest", "Cheerful singer"),
        ("Pipkin", "Field mouse", "Squeak!", "Tree hollow", "Quick forager"),
        ("Bramble", "Hedgehog", "Snuffle!", "Leaf nest", "Shy tumbler")
    ];

    public static string Name(Species pet) => Residents[(int)pet].Name;
    public static string Kind(Species pet) => Residents[(int)pet].Kind;
    public static string Voice(Species pet) => Residents[(int)pet].Voice;

    public static string Home(Species pet) => Residents[(int)pet].Home;
    public static string Trait(Species pet) => Residents[(int)pet].Trait;

    public static string Label(Activity activity) => activity switch
    {
        Activity.Follow => "Follow pointer",
        Activity.Roam => "Explore desktop",
        Activity.Perch => "Visit a window",
        Activity.TopLeft => "Top left",
        Activity.TopRight => "Top right",
        Activity.BottomLeft => "Bottom left",
        Activity.BottomRight => "Bottom right",
        Activity.Build => "Build a home",
        Activity.Home => "Go home",
        Activity.ClearHouse => "Pack up home",
        Activity.Yarn => "Toss yarn",
        Activity.Football => "Play football",
        Activity.Bubble => "Blow a bubble",
        Activity.Butterfly => "Chase a butterfly",
        _ => throw new ArgumentOutOfRangeException(nameof(activity))
    };
}
