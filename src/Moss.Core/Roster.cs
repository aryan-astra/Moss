namespace Moss.Core;

public enum CompanionGroup { Cats, Dogs, Birds, Wild, Small, Office }

// Guests have their own artwork and share a resident's movement and home.
public readonly record struct Companion(Species Pet, string Name, string Kind, string Trait,
    bool Guest = false, string? Breed = null)
{
    public bool Matches(Preferences options) =>
        Pet == options.Pet && Guest == options.Guest && Breed == options.Breed;

    public Preferences Select(Preferences options) => options with { Pet = Pet, Guest = Guest, Breed = Breed };

    public string Id => Breed ?? Name.ToLowerInvariant();

    public CompanionGroup Group => Pet switch
    {
        _ when Breed is "clippy" or "dot" or "merlin" or "rocky" or "f1" => CompanionGroup.Office,
        Species.Bird when Breed == "vesper" => CompanionGroup.Small,
        Species.Mouse when Breed == "possum" => CompanionGroup.Wild,
        Species.Cat or Species.BlackCat when Breed is not ("tiger" or "lion") => CompanionGroup.Cats,
        Species.Dog => CompanionGroup.Dogs,
        Species.Bird or Species.Duck or Species.Finch or Species.Aviator or Species.Penguin => CompanionGroup.Birds,
        Species.Fox or Species.Bear or Species.Panda or Species.BlackCat => CompanionGroup.Wild,
        _ => CompanionGroup.Small
    };
}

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

    public static IReadOnlyList<Companion> Companions { get; } =
    [
        .. Enum.GetValues<Species>().Select(pet => new Companion(pet, Name(pet), Kind(pet), Trait(pet))),
        new(Species.Aviator, "Ducky", "Duck", "Daring duelist", Guest: true),
        new(Species.BlackCat, "Midnight", "Black cat", "Golden-eyed prowler", Guest: true),
        new(Species.BlackCat, "Tiger", "Big cat", "Striped stalker", true, "tiger"),
        new(Species.BlackCat, "Lion", "Big cat", "Sunny mane", true, "lion"),
        new(Species.Fox, "Wolf", "Wild dog", "Quiet tracker", true, "wolf"),
        new(Species.Bear, "Capybara", "Cavy", "Lakeside lounger", true, "capybara"),
        new(Species.Cat, "Persian", "Cat", "Cloud-soft coat", true, "persian"),
        new(Species.Cat, "Sphynx", "Cat", "Warm lap seeker", true, "sphynx"),
        new(Species.Cat, "Bengal", "Cat", "Spotted sprinter", true, "bengal"),
        new(Species.Cat, "Ragdoll", "Cat", "Blue-eyed dreamer", true, "ragdoll"),
        new(Species.Cat, "Munchkin", "Cat", "Tiny steps", true, "munchkin"),
        new(Species.Cat, "British Shorthair", "Cat", "Round cheeks", true, "shorthair"),
        new(Species.Cat, "Japanese Bobtail", "Cat", "Pompom tail", true, "bobtail"),
        new(Species.Cat, "Scottish Fold", "Cat", "Folded ears", true, "fold"),
        new(Species.Dog, "Spitz", "Dog", "Fluffy lookout", true, "spitz"),
        new(Species.Dog, "Border Collie", "Dog", "Born herder", true, "collie"),
        new(Species.Dog, "Jack Russell", "Terrier", "Lively digger", true, "terrier"),
        new(Species.Octopus, "Hermit Crab", "Crustacean", "Shell collector", true, "hermit"),
        new(Species.Rabbit, "Frog", "Amphibian", "Lily pad leaper", true, "frog"),
        new(Species.Octopus, "Axolotl", "Salamander", "Feathery gills", true, "axolotl"),
        new(Species.Dog, "Pug", "Dog", "Curly tail", true, "pug"),
        new(Species.Dog, "Dachshund", "Dog", "Low to the ground", true, "dachshund"),
        new(Species.Dog, "Golden Retriever", "Dog", "Fetch champion", true, "retriever"),
        new(Species.Mouse, "Golden Hamster", "Rodent", "Cheeky forager", true, "hamster"),
        new(Species.Bird, "Quire", "Paper crane", "Careful letter carrier", true, "quire"),
        new(Species.Bird, "Vesper", "Garden moth", "Tends the evening stars", true, "vesper"),
        new(Species.Mouse, "Nib", "Harvest mouse", "Collector of oats", true, "nib"),
        new(Species.Fox, "Tamar", "Coati", "Curious jungle scout", true, "tamar"),
        new(Species.Mouse, "Possum", "Opossum", "Moonlit climber", true, "possum"),
        new(Species.Fox, "Otter", "River otter", "Shell collector", true, "otter"),
        new(Species.Bean, "Bao", "Sesame burger", "Bouncy little bun", true, "bao"),
        new(Species.Bean, "Clippy", "Paper clip", "Curious proofreader", true, "clippy"),
        new(Species.Bean, "The Dot", "Red ball", "Mischievous bouncer", true, "dot"),
        new(Species.Bear, "Merlin", "Wizard", "Keeper of stars", true, "merlin"),
        new(Species.Dog, "Rocky", "Puppy", "Faithful sidekick", true, "rocky"),
        new(Species.Bean, "F1", "Robot", "Tiny mechanic", true, "f1")
    ];

    // The renderer receives the numeric index on each frame. Settings always
    // store a stable identity, so reordering the gallery cannot change a pet.
    private static readonly Dictionary<(Species, bool, string?), int> Artwork =
        Companions.Select((pet, index) => (pet, index))
            .ToDictionary(item => (item.pet.Pet, item.pet.Guest, item.pet.Breed), item => item.index);

    public static int ArtIndex(Preferences options) =>
        Artwork.TryGetValue((options.Pet, options.Guest, options.Breed), out int index) ? index :
        Enum.IsDefined(options.Pet) ? (int)options.Pet : 0;

    public static Companion Current(Preferences options) => Companions[ArtIndex(options)];

    public static IReadOnlyList<IGrouping<CompanionGroup, Companion>> Groups { get; } =
        Companions.GroupBy(pet => pet.Group).OrderBy(group => group.Key).ToArray();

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
