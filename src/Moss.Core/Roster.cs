namespace Moss.Core;

public static class Roster
{
    private static readonly (string Name, string Kind, string Voice)[] Residents =
    [
        ("Snorlax", "Cat", "Meow!"),
        ("Moss", "Woodland bean", "Pip!"),
        ("Pip", "Dog", "Woof!"),
        ("Lark", "Bird", "Chirp!"),
        ("Inky", "Octopus", "Bloop!"),
        ("Clover", "Rabbit", "Sniff!"),
        ("Puck", "Penguin", "Honk!"),
        ("Waffle", "Duck", "Quack!"),
        ("Maple", "Bear", "Grr!"),
        ("Ember", "Fox", "Yip!"),
        ("Boba", "Panda", "Mrrp!"),
        ("Soot", "Black cat", "Mrrrow!"),
        ("Skipper", "Pilot duck", "Quack!"),
        ("Sunny", "Finch", "Tweet!"),
        ("Pipkin", "Field mouse", "Squeak!"),
        ("Bramble", "Hedgehog", "Snuffle!")
    ];

    public static string Name(Species pet) => Residents[(int)pet].Name;
    public static string Kind(Species pet) => Residents[(int)pet].Kind;
    public static string Voice(Species pet) => Residents[(int)pet].Voice;

    public static string Label(Activity activity) => activity switch
    {
        Activity.Follow => "Follow pointer",
        Activity.Roam => "Explore desktop",
        Activity.Perch => "Jump to a window",
        Activity.TopLeft => "Top left",
        Activity.TopRight => "Top right",
        Activity.BottomLeft => "Bottom left",
        Activity.BottomRight => "Bottom right",
        Activity.Build => "Build a cottage",
        Activity.Home => "Go home",
        Activity.ClearHouse => "Pack up cottage",
        Activity.Yarn => "Toss yarn",
        Activity.Football => "Play football",
        Activity.Bubble => "Blow a bubble",
        Activity.Butterfly => "Chase a butterfly",
        _ => throw new ArgumentOutOfRangeException(nameof(activity))
    };
}
