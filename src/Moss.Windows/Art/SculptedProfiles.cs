using Moss.Core;
using System.Globalization;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    // Family is resolved once per frame. The depth and pigment passes
    // never have to look up a breed or interpret a color string per pixel.
    enum Family { Resident, Cat, Dog, Friend, Visitor, Tidepool, Assistant }
    Family family;
    bool guest;
    string? breed;
    float eyeScale, earScale;
    int earInk;

    static int Pigment(string? hex) =>
        hex is { Length: 7 } && hex[0] == '#' &&
        int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb)
            ? rgb : -1;

    // Use the same pigment selection for the editor and the model. Reading
    // these colors never starts a render or allocates the depth buffers.
    internal (int Fur, int Iris) BaseTones(Preferences options)
    {
        PrepareModel(options);
        return (dye.Fur, dye.Iris);
    }

    void PrepareModel(Preferences options)
    {
        pet = options.Pet;
        anime = options.Anime;
        guest = options.Guest;
        breed = guest ? options.Breed : null;
        family = breed switch
        {
            "clippy" or "dot" or "merlin" or "f1" => Family.Assistant,
            "hermit" or "frog" or "axolotl" => Family.Tidepool,
            "quire" or "vesper" or "nib" or "tamar" or "possum" or "otter" or "bao" => Family.Visitor,
            "hamster" or "capybara" => Family.Friend,
            _ when guest && pet == Species.Aviator => Family.Friend,
            _ when Feline => Family.Cat,
            _ when pet == Species.Dog || breed == "wolf" => Family.Dog,
            _ => Family.Resident
        };
        if (family == Family.Cat) PrepareCat();
        if (family == Family.Dog) PrepareDog();
        eyeScale = float.IsFinite(options.EyeSize) ? Math.Clamp(options.EyeSize, .75f, 1.25f) : 1;
        earScale = float.IsFinite(options.EarSize) ? Math.Clamp(options.EarSize, .75f, 1.25f) : 1;
        earInk = Pigment(options.EarColor);
        dye = options.Coat != Coat.Natural ? Dyes(pet, options.Coat) : family switch
        {
            Family.Cat => CatPalette(),
            Family.Dog => DogPalette(),
            Family.Visitor => VisitorPalette(),
            Family.Friend => FriendPalette(),
            Family.Tidepool => TidepoolPalette(),
            Family.Assistant => breed switch
            {
                "clippy" => new(0xb5c1db, 0x677394, 0xf5f9ff, 0x434d6b),
                "dot" => new(0xef1232, 0xae0b27, 0xff8b69, 0x241528),
                "merlin" => new(0x25488f, 0x172862, 0x537dd0, 0x101844),
                _ => new(0xc9d6ec, 0x455574, 0xf8fdff, 0x419bc5)
            },
            _ => Dyes(pet, Coat.Natural)
        };
        if (anime && !guest) dye = ComicPalette(pet, options.Coat, dye);
        // Keep the highlights, dark points and markings legible while
        // re-dyeing the coat. All inputs are colors, never material flags.
        var fur = Pigment(options.CoatColor);
        if (fur >= 0)
            dye = dye with
            {
                Fur = fur, Stripe = Blend(fur, 0x1c1027, .49f),
                Cream = Blend(fur, 0xfff5de, .82f)
            };
        int iris = Pigment(options.EyeColor);
        if (iris >= 0) dye = dye with { Iris = iris };
    }
}
