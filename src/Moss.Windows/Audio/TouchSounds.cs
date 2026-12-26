using Moss.Core;

namespace Moss.Windows;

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
        Sample(brushed ? "PawBrush" : "Paw", side, contact - .014, .94);
        Step(contact, body.Foot == Foot.Pad ? .48 : .82, side);
        if (action != Act.Both) return;

        double second = contact + .064 + .018 * random.NextDouble();
        Sample(brushed ? "Paw" : "PawBrush", .91, second - .014, .68);
        Step(second, .44, .89);
    }

    private void Chirrup(double at) =>
        Sample(random.Next(2) == 0 ? "Chirp" : "Trill", species == Species.BlackCat ? .92 : 1.06, at, .45);

    // Muffle the initial contact, then let the texture of each coat emerge.
    private void Stroke(double at, double amount)
    {
        double speed = .92 + .3 * random.NextDouble();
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
        if (guestVoice != null && Sample(guestVoice, 1.08, at, .46, length: .318)) return;
        switch (species)
        {
            case Species.Cat or Species.BlackCat:
                Sample("Purr", species == Species.Cat ? 1.1 : .93, at, .89, random.NextDouble() * .71, .647);
                // Let some strokes settle directly into purring.
                if (random.Next(3) != 0) Chirrup(at + .035);
                break;
            case Species.Bird or Species.Finch:
                Sample(species.ToString(), .93, at, .37, .02, .186);
                break;
            case Species.Mouse or Species.Dog or Species.Hedgehog or Species.Octopus or Species.Bean:
                Sample(species.ToString(), 1.03, at, .48, length: .241);
                break;
            case Species.Rabbit:
                Sample("Hedgehog", 1.27, at, .45, .54, .292);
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
