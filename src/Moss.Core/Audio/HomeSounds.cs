namespace Moss.Core;

internal sealed partial class SoundDesign
{
    // The threshold follows the actual home, which guests share with their
    // resident. The two contacts recede on the way in and approach on exit.
    private double Home(SoundCue cue)
    {
        bool complete = cue == SoundCue.Complete, leaving = cue == SoundCue.Exit;
        double at = complete ? 0 : leaving ? .035 : .121;
        if (complete)
        {
            Hit(.006, .139, body.Step * .83, .39);
            Brush(.128, .213, 1430, .29);
        }
        else
        {
            Step(0, leaving ? .35 : .76, .98);
            Step(.21, leaving ? .81 : .39, .86);
        }

        switch (species)
        {
            case Species.Cat: // Cushion and tassels
                Sample("Cushion", .87, at, .87);
                Sample("Wool", .84, at + .042, .46); break;
            case Species.BlackCat: // Wicker bends under weight
                Sample("Paper", .69, at, .38);
                Sample("Hinge", 1.48, at + .018, .49, .117, .18); break;
            case Species.Bean:
                Hit(at, .093, 431, .27, .18, true);
                Sample("Silk", .73, at + .054, .37); break;
            case Species.Dog:
                Sample(complete ? "Timber" : "Hinge", 1.26, at, .78);
                Sample("Latch", leaving ? 1.21 : .91, leaving ? 0 : at + .21, .58); break;
            case Species.Bird:
                Sample("Timber", 1.31, at, .68);
                Sample("Wings", 1.05, at + .033, .58, .106, .277); break;
            case Species.Octopus:
                Sample("Bubble", .79, at, .79);
                Hit(at + .16, .109, 385, .33, .09, true); break;
            case Species.Rabbit:
                Brush(at, .317, 555, .63, 18);
                Sample("Wool", 1.11, at + .092, .56); break;
            case Species.Penguin:
                // A short skate over granular snow and a brittle ice tick.
                Brush(at, .253, 1930, .73, 41);
                Hit(at + .061, .124, 730, .24, .89); break;
            case Species.Duck:
                Sample("Bubble", .93, at, .56);
                Sample("Paper", .85, at + .091, .37); break;
            case Species.Bear:
                Hit(at, .219, 188, .44, .7); Hit(at + .088, .138, 267, .25, .82);
                Brush(at, .341, 448, .29); break;
            case Species.Fox:
                Brush(at, .232, 762, .6, 27);
                Sample("Paper", .72, at + .043, .48); break;
            case Species.Panda:
                Hit(at, .118, 340, .45, .49); Hit(at + .073, .142, 475, .34, .41);
                Sample("Silk", .66, at + .081, .24); break;
            case Species.Aviator:
                Sample("Timber", .84, at, .63);
                Sample("Bubble", .72, at + .114, .38); break;
            case Species.Finch:
                Sample("Silk", .93, at, .33);
                Sample("Wings", 1.23, at + .037, .75, .142, .312); break;
            case Species.Mouse:
                Sample("Timber", 1.22, at, .43);
                Hit(at + .045, .153, 319, .38, .36); break;
            case Species.Hedgehog:
                Sample("Paper", .77, at, .63);
                Brush(at + .069, .287, 2304, .53, 31); break;
        }
        return complete ? .05 : .038;
    }
}
