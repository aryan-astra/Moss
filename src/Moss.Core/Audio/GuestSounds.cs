namespace Moss.Core;

internal sealed partial class SoundDesign
{
    // The family voice supplies the vowels. Change the phrasing as well as
    // the register so relatives keep their character across random takes.
    private bool GuestGreeting()
    {
        switch (guest)
        {
            case "quire":
                Sample("Fold", amount: .74);
                Sample("Paper", .87, .062, .34);
                Sample("Peep", 1.02, .145, .68);
                break;
            case "vesper":
                // A pair of wing beats opening into a soft, breathy hoot.
                Sample("Silk", .74, amount: .49);
                Sample("Silk", .61, .145, .31);
                Sample("Hoot", .68, .192, .47);
                break;
            case "nib":
                Sample("Paper", 1.03, amount: .27, length: .146);
                Sample("Mouse", 1.11, .036, .61, .03, .16);
                Sample("Peep", 1.39, .217, .49);
                break;
            case "tamar":
                Sample("Snuffle", .87, amount: .86);
                Sample("Hoot", .75, .399, .57);
                break;
            case "possum":
                // A nose twitch, a low chatter and a trailing curl of the tail.
                Sample("Snuffle", 1.09, amount: .59, length: .17);
                Murmur(.14);
                Brush(.272, .158, 843, .32);
                break;
            case "otter":
                // Two quick chirrups followed by a tap on the shell.
                Call(0, .123, 471, 698, 213, .25);
                Murmur(.143);
                Sample("Shell", .92, .298, .37, .425, .145);
                break;
            case "bao":
                // The bun compresses, squeaks and settles on the rebound.
                Sample("Cushion", .81, amount: .55);
                Murmur(.06);
                Hit(.312, .127, 182, .21, .07);
                break;
            case "clippy":
                // A page slides free and the wire springs shut.
                Sample("Paper", 1.14, amount: .58);
                Murmur(.135);
                break;
            case "dot":
                // The hollow rubber shell rebounds twice, losing height.
                Murmur(0);
                Hit(.214, .138, 224, .18, .04, true);
                Hit(.341, .082, 239, .09, .04, true);
                break;
            case "merlin":
                Sample("Silk", .68, amount: .53);
                Murmur(.063);
                Sparkles(.247);
                break;
            case "rocky":
                Sample("Snuffle", 1.23, amount: .62, length: .178);
                Bark(.139, false, .83);
                Murmur(.391);
                break;
            case "f1":
                // A servo spins up, chirps and clicks into place.
                Sample("Wind", 1.25, amount: .51, start: .136, length: .242);
                Murmur(.143);
                Sample("Magnet", 1.21, .326, .43, .034);
                break;
            case "ducky":
                Sample("Aviator", 1.05, length: .31);
                Sample("Wings", .89, .148, .38, .091, .238);
                break;
            case "midnight":
                Sample("Trill", .83, amount: .64);
                Sample("Purr", .94, .105, .62, .76, .448);
                break;
            case "tiger":
                // A tiger chuffs in two short exhalations.
                Sample("Snuffle", .65, amount: .53);
                Call(.037, .19, 128, 98, 22, .23, 29);
                Call(.314, .25, 142, 91, 16, .18, 24);
                break;
            case "lion":
                Sample("Bear", 1.1, amount: .46, length: .55);
                Call(.018, .63, 121, 94, 47, .41, 23);
                Brush(.42, .29, 608, .32, 17);
                break;
            case "wolf":
                Brush(0, .166, 738, .31);
                Call(.056, .659, 354, 390, 179, .43);
                Brush(.572, .216, 617, .21);
                break;
            case "capybara": return Sample("Capybara");
            case "frog": return Sample("Frog");
            case "hermit": return Sample("Shell");
            case "axolotl":
                Sample("Bubble", .88, amount: .64);
                Sample("Octopus", .83, .141, .72);
                break;
            case "hamster":
                Sample("Snuffle", .98, amount: .55, length: .164);
                Sample("Mouse", .94, .115, .73, .295, .17);
                break;
            case "persian":
                Sample("Purr", .95, amount: .6, start: .106, length: .54);
                Sample("Mew", 1.11, .078, .73);
                break;
            case "sphynx":
                Sample("Trill", 1.09);
                Sample("Chirp", .98, .318, .51);
                break;
            case "bengal":
                Sample("Chirp", 1.12, amount: .65);
                Sample("Cat", 1.12, .246, .85);
                break;
            case "ragdoll":
                Sample("Cat", .93);
                Sample("Purr", 1.06, .287, .72, .81, .427);
                break;
            case "munchkin":
                Sample("Chirp", 1.09);
                Sample("Chirp", .96, .255, .6);
                break;
            case "shorthair":
                Sample("BlackCat", 1.13);
                Sample("Purr", .94, .17, .48, .145, .38);
                break;
            case "bobtail":
                Sample("Cat", 1.17);
                Sample("Trill", 1.11, .417, .57);
                break;
            case "fold":
                Sample("Trill", .95, amount: .53);
                Sample("Mew", 1.17, .254, .81);
                break;
            case "pug":
                Sample("Snuffle", .91, amount: .9);
                Bark(.339, true, .73);
                break;
            case "terrier":
                Bark(0, false, 1);
                Bark(.219, false, .68);
                break;
            case "spitz":
                Bark(0, true, .94);
                Brush(.187, .18, 1650, .33);
                break;
            case "collie":
                Bark(0, false, .83);
                Bark(.328, true, 1);
                break;
            case "dachshund":
                Bark(0, true, .74);
                Bark(.246, false, .92);
                break;
            case "retriever":
                Bark(0, false, .79);
                Sample("Snuffle", 1.18, .229, .72);
                break;
            default: return false;
        }
        return true;
    }

    // Two whole barks separated by the natural dip in Dog.pcm at 235 ms.
    private void Bark(double at, bool second, double amount) =>
        Sample("Dog", 1, at, amount, second ? .235 : .013, second ? .29 : .227);
}
