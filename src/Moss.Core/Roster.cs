namespace Moss.Core;

public static class Roster
{
    private static readonly (string Name, string Kind, string Voice)[] Residents =
    [
        ("Miso", "Cat", "Meow!"),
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
        ("Peach", "Axolotl", "Pop!")
    ];

    public static string Name(Species pet) => Residents[(int)pet].Name;
    public static string Kind(Species pet) => Residents[(int)pet].Kind;
    public static string Voice(Species pet) => Residents[(int)pet].Voice;
}
