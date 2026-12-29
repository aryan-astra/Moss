namespace Moss.Core;

internal sealed partial class SoundDesign
{
    // A light sweep leads into pad contact. Stagger the two paws so the
    // middle button makes a quiet double tap instead of a louder single hit.
    private void Swat(Act action)
    {
        double side = action == Act.Right ? .93 : 1.04;
        double contact = .028 + .009 * random.NextDouble();
        bool brushed = random.Next(2) == 0;
        Brush(0, .068, .83 * body.Throat, .24);
        Tap(contact, brushed, side, .94);
        Step(contact, body.Foot == Foot.Pad ? .48 : .82, side);
        if (action != Act.Both) return;

        double second = contact + .064 + .018 * random.NextDouble();
        Tap(second, !brushed, .91, .68);
        Step(second, .44, .89);
    }

    private void Tap(double at, bool brushed, double speed, double amount)
    {
        string layer = guest switch
        {
            "quire" => "Fold",
            "vesper" => "Silk",
            "nib" => brushed ? "Paper" : "Paw",
            "bao" => "Cushion",
            "clippy" => brushed ? "Paper" : "Magnet",
            "dot" => "Cushion",
            "merlin" => "Silk",
            "f1" => "Latch",
            "hermit" => "Shell",
            _ => body.Foot switch
            {
                Foot.Feather or Foot.Leaf => "Silk",
                Foot.Suction => "Bubble",
                Foot.Bristle => "Paper",
                _ => brushed ? "PawBrush" : "Paw"
            }
        };
        Sample(layer, speed, at - .014, amount, length: .184);
    }

    private void Chirrup(double at) =>
        Sample(random.Next(2) == 0 ? "Chirp" : "Trill", species == Species.BlackCat ? .92 : 1.06, at, .45);

    // Muffle the initial contact, then let the texture of each coat emerge.
    private void Stroke(double at, double amount)
    {
        double speed = .92 + .3 * random.NextDouble();
        switch (guest)
        {
            case "quire": Sample("Paper", .85 * speed, at, amount); return;
            case "vesper":
                Sample("Silk", .62 * speed, at, amount * .62);
                Sample("Wings", speed, at + .016, amount, .104, .279);
                return;
            case "nib": Sample("Paper", speed, at, amount * .21); break;
            case "tamar": Sample("Wool", .77 * speed, at, amount * .5); break;
            case "possum":
                Sample("Wool", .92 * speed, at, amount * .46);
                Brush(at + .112, .195, 843, amount * .63);
                return;
            case "otter":
                Sample("Wool", 1.18 * speed, at, amount * .48);
                Hit(at + .134, .107, 368, amount * .31, .06, true);
                return;
            case "bao":
                Sample("Silk", .79 * speed, at, amount * .57);
                Brush(at + .032, .211, 2160, amount * .42, 42);
                return;
            case "clippy": Sample("Paper", 1.18 * speed, at, amount * .63); return;
            case "dot":
                Brush(at, .196, 989, amount * .54);
                Hit(at + .086, .119, 212, amount * .22, .04, true);
                return;
            case "merlin": Sample("Silk", .58 * speed, at, amount); return;
            case "f1": Sample("Rail", .83 * speed, at, amount * .65, .149, .213); return;
        }
        switch (body.Foot)
        {
            case Foot.Feather or Foot.Web:
                Sample("Wings", speed, at, amount * .39, .15 * random.NextDouble(), .254);
                Brush(at, .252, .64 * body.Throat, amount * .47, 13);
                break;
            case Foot.Suction:
                Sample("Bubble", speed, at, amount * .68);
                Hit(at + .091, .097, 290, amount * .46, .08, true);
                break;
            case Foot.Bristle or Foot.Leaf:
                Sample("Wool", speed, at, amount * .41);
                Brush(at + .021, .216, 1950, amount * .51, 36);
                break;
            default:
                Sample("Wool", speed * .81, at, amount * .27);
                Brush(at, .302, .34 * body.Throat, amount * .58, 8);
                break;
        }
    }

    // Each touch gets a short inflection of the resident's greeting.
    private void Murmur(double at)
    {
        switch (guest)
        {
            case "quire": Sample("Peep", .93, at, .42); return;
            case "vesper": Sample("Hoot", .71, at, .34); return;
            case "nib": Sample("Peep", 1.31, at, .43); return;
            case "tamar": Sample("Snuffle", .93, at, .59); return;
            case "possum": Call(at, .195, 327, 236, 63, .23, 24); return;
            case "otter": Call(at, .177, 691, 458, 137, .21, 16); return;
            case "bao":
                Hit(at, .152, 249, .23, .06, true);
                Sample("Bean", .74, at, .46, .038, .196);
                return;
            case "clippy":
                Sample("Magnet", 1.27, at, .36, .034);
                Hit(at + .024, .224, 681, .19, .65);
                return;
            case "dot": Hit(at, .206, 201, .32, .04, true); return;
            case "merlin": Call(at, .312, 162, 138, 59, .31, 11); return;
            case "rocky": Bark(at, true, .45); return;
            case "f1": Call(at, .168, 494, 748, -91, .19, 34); return;
            case "hermit": Sample("Shell", 1, at, .57, .418, .306); return;
            case "frog": Sample("Frog", 1.08, at, .46, .21, .266); return;
            case "capybara": Sample("Capybara", 1.05, at, .43, .319, .221); return;
            case "wolf": Call(at, .22, 257, 175, 76, .17); return;
            case "lion" or "tiger":
                Sample("Purr", .83, at, .68, .85, .385);
                Call(at, .28, body.Pitch, .75 * body.Pitch, 12, .17, 24); return;
            case "pug" or "retriever":
                Sample("Snuffle", 1.14, at, .53); return;
        }
        // Choose a whole syllable at a quiet boundary, not a fixed-length
        // prefix. The second squeak or final snuffle is often the soft reply.
        bool alternate = random.Next(2) != 0;
        switch (species)
        {
            case Species.Cat or Species.BlackCat:
                Sample("Purr", species == Species.Cat ? 1.1 : .93, at, .89, random.NextDouble() * .71, .647);
                // Let some strokes settle directly into purring.
                if (random.Next(3) != 0) Chirrup(at + .035);
                break;
            case Species.Bird: Sample("Bird", .93, at, .37, alternate ? .54 : .018, .154); break;
            case Species.Finch: Sample("Finch", .95, at, .37, alternate ? .62 : .031, .167); break;
            case Species.Mouse: Sample("Mouse", 1.03, at, .48, alternate ? .292 : .022, .17); break;
            case Species.Dog: Bark(at, alternate, .45); break;
            case Species.Hedgehog: Sample("Hedgehog", 1, at, .55, alternate ? .531 : 0, .298); break;
            case Species.Octopus or Species.Bean:
                Sample(species.ToString(), 1.03, at, .48, length: .241);
                break;
            case Species.Rabbit:
                Sample("Snuffle", 1.27, at, .45);
                Brush(at + .162, .1, 1650, .24); break;
            case Species.Panda or Species.Bear:
                Call(at, .261, body.Pitch, 1.39 * body.Pitch, -27, .19, 22);
                Brush(at + .013, .247, .58 * body.Throat, .36, 17);
                break;
            case Species.Aviator or Species.Duck or Species.Penguin:
                Call(at, .149, body.Pitch, .75 * body.Pitch, 63, .12, 21);
                break;
            case Species.Fox:
                Call(at, .126, 412, 557, 184, .11);
                Brush(at + .093, .123, 1353, .12);
                break;
        }
    }

    // A pitched air rush follows the throw. The bright edge arrives before
    // the softer wake, and the wake moves down in frequency as it recedes.
    private void Swoosh(double at, double length, double amount)
    {
        Brush(at, length * .61, 960 * pitch, amount * .48);
        Brush(at + length * .16, length * .84, 425 * pitch, amount * .91);
    }

    private void Wobble()
    {
        var layer = Layer(0, .663);
        double phase = 0;
        for (int i = 0; i < layer.Length; i++)
        {
            double u = (double)i / layer.Length;
            double orbit = Math.Sin(Math.Tau * (4.7 * u - 1.42 * u * u));
            double hz = (255 + .36 * body.Step) * (1.13 - .58 * u + .33 * orbit * (1 - u));
            phase += Math.Tau * hz * pitch / Rate;
            double fade = Math.Min(1, 19 * u) * (1 - u) * (1 - u);
            layer[i] = (float)(.16 * fade * (Math.Sin(phase) + .2 * Math.Sin(phase * 2.43)));
        }
        Swoosh(.014, .185, .6);
        Swoosh(.203, .234, .47);
        Swoosh(.409, .196, .34);
    }
}
