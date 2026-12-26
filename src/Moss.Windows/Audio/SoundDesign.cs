using Moss.Core;

namespace Moss.Windows;

// Times in seconds, frequencies in Hz. Movement uses each resident's own
// contact material, body resonance and breath, even with a sampled voice.
internal sealed partial class SoundDesign
{
    private enum Foot { Pad, Leaf, Claw, Feather, Suction, Web, Bristle }
    private readonly record struct Body(Foot Foot, double Step, double Pitch, double Throat, double Rasp);

    private static Body Profile(Species pet) => pet switch
    {
        Species.Cat      => new(Foot.Pad,     237, 365, 1260, .19),
        Species.BlackCat => new(Foot.Pad,     189, 269,  877, .34),
        Species.Bean     => new(Foot.Leaf,    384, 612, 1940, .05),
        Species.Dog      => new(Foot.Claw,    169, 219,  914, .57),
        Species.Bird     => new(Foot.Feather, 490, 1470,2800, .03),
        Species.Octopus  => new(Foot.Suction, 248, 193,  506, .01),
        Species.Rabbit   => new(Foot.Pad,     316, 481, 1800, .12),
        Species.Penguin  => new(Foot.Web,     186, 283, 1150, .52),
        Species.Duck     => new(Foot.Web,     220, 318,  953, .72),
        Species.Bear     => new(Foot.Pad,     123, 102,  521, .82),
        Species.Fox      => new(Foot.Claw,    294, 483, 1680, .36),
        Species.Panda    => new(Foot.Pad,     141, 166,  700, .46),
        Species.Aviator  => new(Foot.Web,     201, 244, 1100, .67),
        Species.Finch    => new(Foot.Feather, 550, 1780,3590, .02),
        Species.Mouse    => new(Foot.Claw,    625, 1130,2620, .07),
        Species.Hedgehog => new(Foot.Bristle, 340, 354, 1570, .29),
        _ => throw new ArgumentOutOfRangeException(nameof(pet))
    };

    private readonly Random random;
    private readonly Body body;
    private readonly double pitch;
    private readonly double time;

    private SoundDesign(Species pet, int seed)
    {
        random = new Random(seed);
        body = Profile(pet);
        pitch = .956 + .088 * random.NextDouble();
        time = .94 + .12 * random.NextDouble();
    }

    internal static float[] Render(SoundEvent sound, int seed)
    {
        var design = new SoundDesign(sound.Pet, seed);
        double level = sound.Cue is { } cue ? design.Activity(cue) : design.Action(sound.Pet, sound.Action!.Value);
        return design.Finish(level);
    }

    private void Step(double at, double amount, double side = 1)
    {
        double hz = body.Step * side;
        // A padded foot excites a small patch of floor. Keep the low body
        // impact much shorter than a hollow toy or a drop of water.
        Hit(at, .061, 71 + .42 * hz, .72 * amount, .43);
        switch (body.Foot)
        {
            case Foot.Pad: Brush(at, .059, 642, amount * .43); break;
            case Foot.Leaf: Brush(at, .098, 2110, amount * .42, 34); break;
            case Foot.Claw: Hit(at + .012, .026, 2.7 * hz, amount * .26, .81); break;
            case Foot.Feather: Brush(at + .006, .103, 1630, amount * .45, 19); break;
            case Foot.Suction: Hit(at + .031, .051, 1.4 * hz, amount * .63, .08, true); break;
            case Foot.Web: Hit(at + .026, .041, 1.32 * hz, amount * .66, .63); break;
            case Foot.Bristle: Brush(at + .004, .097, 3530, amount * .65, 46); break;
        }
    }

    private void Sniff(double at, double amount)
    {
        Brush(at, .105, body.Throat * 1.48, amount);
        Brush(at + .14, .136, body.Throat * 1.32, .83 * amount);
    }

    private double Action(Species pet, Act action)
    {
        double h = body.Throat, f = body.Pitch;
        switch (action)
        {
            case Act.Idle: Brush(0, .23, .81 * h, .4); return .009;
            case Act.Busy: Brush(0, .11, h, .65, 19); return .011;
            case Act.Walk: Step(0, .9); Step(.243, .7, .95); return .024;
            case Act.Run: Step(0, .95); Step(.122, .85, .91); Step(.252, .68); return .028;
            case Act.Bound: Step(0, .8); Brush(.04, .17, h, .7); Step(.276, 1); return .031;
            case Act.Sit: Brush(0, .16, h, .7); Step(.093, .66); return .021;
            case Act.Lie: Brush(0, .34, .8 * h, .73); Hit(.15, .15, body.Step * .69, .49); return .021;
            case Act.Sleep:
                Brush(0, .44, .67 * h, .72, 17);
                Brush(.57, .56, .49 * h, .47, 11);
                Call(.55, .49, f * .42, f * .26, f * .13, .087, 19);
                return .023;
            case Act.Wake:
                Brush(0, .32, h, .65); Call(.085, .36, .62 * f, .84 * f, .24 * f, .31);
                return .034;
            case Act.Stretch:
                Brush(0, .45, h, .52); Call(.06, .52, .52 * f, .4 * f, .36 * f, .26);
                Step(.55, .32); return .034;
            case Act.Left or Act.Right or Act.Both:
                Brush(0, .078, 1.23 * h, .43);
                Step(.031, .87, action == Act.Right ? .93 : 1.04);
                if (action == Act.Both) Step(.092, .65, .89);
                return .044;
            case Act.Roll or Act.Tumble:
                Brush(0, .46, h, .92, 9);
                Step(.13, .44); Step(.36, .79, .85);
                if (action == Act.Tumble) { Step(.51, .61); Hit(.57, .12, .76 * body.Step, .67); }
                return .043;
            case Act.Purr:
                if (pet is Species.Cat or Species.BlackCat && RecordedVoice("Purr", pet == Species.BlackCat ? .94 : 1.07))
                {
                    // A soft chest vibration sits beneath the natural breath cycle.
                    Call(0, 1.35, 78, 69, 6, .089, 24);
                    return .065;
                }
                double rumble = 58 + body.Step * .12;
                Call(0, .63, rumble, .87 * rumble, 7, .28, 24);
                Call(.54, .68, .91 * rumble, rumble, -5, .24, 21);
                Brush(0, 1.21, .23 * h, .48, 23);
                return .056;
            case Act.Speak:
                if (!RecordedVoice(pet.ToString())) Voice(pet);
                return pet is Species.Bird or Species.Finch or Species.Penguin ? .088 : .111;
            case Act.Dance:
                // A little shuffle of feet with a scuff between changes of weight.
                Step(0, .72); Step(.128, .44, .88); Brush(.25, .17, h, .73);
                Step(.441, .82); Step(.74, .54, .9); return .04;
            case Act.Groom:
                Brush(0, .21, h, .79, 34); Brush(.313, .224, 1.21 * h, .66, 29);
                Hit(.26, .055, 543, .13, .15, true); return .03;
            case Act.Sniff: Sniff(0, 1); return .037;
            case Act.Wave:
                Brush(0, .13, 1.54 * h, .88); Brush(.15, .17, h, .72); return .032;
            case Act.Pounce:
                Step(0, .86); Brush(.035, .274, h, .83); Step(.327, 1); Step(.38, .89); return .05;
            case Act.Yawn:
                Brush(0, .86, .87 * h, .9);
                Call(.055, .74, f * .49, f * .38, f * .47, .32, 7); return .049;
            case Act.Shake:
                Brush(0, .48, h, 1, 14); Brush(.061, .405, h * 1.45, .84, 17); return .038;
            case Act.Build: Brush(0, .26, 1257, .7, 34); Step(.13, .53); return .033;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private double Activity(SoundCue cue)
    {
        double h = body.Throat;
        switch (cue)
        {
            case SoundCue.Toss: Step(0, .45); Brush(.021, .276, .48 * h, .92); return .046;
            case SoundCue.Bounce: Hit(0, .129, 209, .87, .31); Brush(0, .073, 985, .7); return .056;
            case SoundCue.Kick: Step(0, .8); Hit(.014, .18, 118, 1.2, .44); Brush(.016, .19, 902, 1); return .077;
            case SoundCue.Goal: Brush(0, .41, 1860, 1, 28); Hit(.064, .2, 151, .9); Sparkles(.15); return .07;
            case SoundCue.Pop: Hit(0, .094, 605, 1, .12, true); Brush(0, .073, 2740, .8); return .057;
            case SoundCue.Flutter: Brush(0, .243, 3170, .7, 22); Brush(.105, .163, 1540, .63, 19); return .024;
            case SoundCue.Jump: Step(0, .68); Brush(.013, .183, h, .92); return .045;
            case SoundCue.Land: Step(0, .81); Step(.046, .64, .91); Hit(.018, .134, .73 * body.Step, .63); return .053;
            case SoundCue.Wood:
                Hit(0, .123, 374, .81, .91); Hit(.003, .086, 1087, .46, .85);
                Brush(0, .026, 1420, 1.4); Hit(.049, .063, 489, .18, .77); return .06;
            case SoundCue.Complete: Hit(0, .199, 364, .91, .75); Brush(.036, .24, 1260, .8); Sparkles(.135); return .061;
            case SoundCue.Sparkle: Sparkles(0); return .035;
            case SoundCue.Drag: Brush(0, .278, h * .68, .92, 33); return .031;
            case SoundCue.Grab: Step(0, .57); Brush(0, .126, h, .94); return .043;
            case SoundCue.Drop: Step(0, .86); Hit(.012, .146, .81 * body.Step, .84); Brush(.015, .179, h, .56); return .052;
            case SoundCue.Step: Step(0, .76); return .024;
            default: throw new ArgumentOutOfRangeException(nameof(cue));
        }
    }

    private void Sparkles(double at)
    {
        Brush(at, .33, 4370, .49);
        for (int i = 0; i < 9; i++)
            Hit(at + .26 * random.NextDouble(), .097, 1100 + 2600 * random.NextDouble(), .18, .54);
    }

    private void Voice(Species pet)
    {
        switch (pet)
        {
            case Species.Cat: Call(0, .52, 355, 262, 226, .81); break;
            case Species.BlackCat: Call(0, .59, 217, 173, 137, .84, 14); break;
            case Species.Bean: Call(0, .168, 508, 727, 193, .65); Brush(.012, .18, 3150, .28); break;
            case Species.Dog: Call(0, .198, 242, 129, 76, .96); Brush(.093, .175, 781, .87); break;
            case Species.Bird: Call(0, .098, 1150, 1810, 325, .6); Call(.129, .167, 1690, 919, 315, .47); break;
            case Species.Octopus: Hit(0, .21, 237, .91, .08, true); Hit(.158, .113, 395, .37, .11, true); break;
            case Species.Rabbit: Sniff(0, 1); Brush(.34, .108, 1760, .47); break;
            case Species.Penguin: Call(0, .385, 227, 266, 114, .82, 13); break;
            case Species.Duck: Call(0, .206, 324, 179, 61, .91, 36); Brush(.038, .215, 968, .51); break;
            case Species.Bear: Call(0, .475, 89, 77, 38, .92, 31); Brush(.018, .49, 480, .77, 26); break;
            case Species.Fox: Call(0, .172, 445, 375, 372, .83); Brush(.08, .13, 1710, .47); break;
            case Species.Panda: Call(0, .327, 140, 306, -47, .86, 19); break;
            case Species.Aviator: Call(0, .17, 221, 144, 94, .91, 31); Call(.215, .135, 251, 169, 49, .58, 28); break;
            case Species.Finch:
                for (int i = 0; i < 3; i++) Call(.086 * i, .075, 1610, 2370, 336, .65, 26);
                Call(.267, .118, 2110, 1460, 58, .46); break;
            case Species.Mouse: Call(0, .092, 977, 1698, 296, .74); Call(.135, .073, 1421, 956, 121, .61); break;
            case Species.Hedgehog: Sniff(0, 1); Call(.165, .156, 218, 118, 41, .26, 34); break;
            default: throw new ArgumentOutOfRangeException(nameof(pet));
        }
    }
}
