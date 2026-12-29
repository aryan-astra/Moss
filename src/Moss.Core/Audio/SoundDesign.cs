namespace Moss.Core;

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
    private readonly Species species;
    private readonly Body body;
    private readonly string? guest;
    private readonly double register;
    private readonly double pitch;
    private readonly double time;

    private SoundDesign(Species pet, string? breed, int seed)
    {
        random = new Random(seed);
        species = pet;
        guest = breed;
        body = breed switch
        {
            "quire" => new(Foot.Leaf, 465, 1130, 2290, .04),
            "vesper" => new(Foot.Feather, 385, 786, 1680, .02),
            "nib" => new(Foot.Claw, 710, 1470, 3100, .04),
            "tamar" => new(Foot.Claw, 258, 330, 1200, .3),
            "possum" => new(Foot.Claw, 321, 327, 1320, .31),
            "otter" => new(Foot.Web, 246, 591, 1910, .14),
            "bao" => new(Foot.Pad, 206, 401, 1180, .03),
            "clippy" => new(Foot.Claw, 472, 685, 2260, .08),
            "dot" => new(Foot.Suction, 192, 294, 1080, .01),
            "merlin" => new(Foot.Pad, 157, 173, 674, .31),
            "rocky" => new(Foot.Claw, 211, 258, 1130, .42),
            "f1" => new(Foot.Claw, 276, 522, 1480, .02),
            "hermit" => new(Foot.Claw, 517, 358, 1620, .31),
            "frog" => new(Foot.Web, 219, 209, 944, .52),
            "capybara" => new(Foot.Web, 186, 271, 950, .13),
            "wolf" => new(Foot.Claw, 172, 242, 799, .49),
            "lion" => new(Foot.Pad, 148, 133, 599, .75),
            "tiger" => new(Foot.Pad, 163, 165, 670, .64),
            _ => Profile(pet)
        };
        // Give relatives their own register, independent of the small
        // change in delivery from one interaction to the next.
        register = breed switch
        {
            "lion" or "wolf" => .79,
            "tiger" or "retriever" => .86, "hamster" => .87, "ragdoll" => .89,
            "pug" => .91, "persian" => .92, "collie" => .94, "fold" => .95, "shorthair" => .97,
            "bobtail" => 1.02, "bengal" => 1.04, "dachshund" => 1.06,
            "sphynx" => 1.08, "spitz" => 1.1, "munchkin" or "terrier" => 1.14,
            "axolotl" => 1.16, "midnight" => .96, "ducky" => 1.13, "rocky" => 1.12,
            _ => 1
        };
        pitch = register * (.956 + .088 * random.NextDouble());
        time = .94 + .12 * random.NextDouble();
    }

    internal static float[] Render(SoundEvent sound, int seed)
    {
        if (sound.Cue == SoundCue.Chain) return Chain(sound.ReelSpeed, seed);
        if (sound.Cue is SoundCue.Rewind or SoundCue.Rail or SoundCue.Latch)
            return Mechanism(sound.Cue.Value, sound.ReelSpeed, seed);
        var design = new SoundDesign(sound.Pet, sound.Breed, seed);
        double level = sound.Cue is { } cue ? design.Activity(cue) : design.Action(sound.Action!.Value);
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

    // Roll off the sharp contact above 1.3 kHz only during travel. Step also
    // layers into taps and landings, which keep their original attack.
    private double SoftenFootfalls(double target)
    {
        float blend = (float)(1 - Math.Exp(-Math.Tau * 1300 / Rate));
        float low = 0;
        for (int i = 0; i < mix.Length; i++)
        {
            low += blend * (mix[i] - low);
            mix[i] = low;
        }
        return target; // Finish normalizes the filtered clip to this RMS.
    }

    private void Sniff(double at, double amount)
    {
        Brush(at, .105, body.Throat * 1.48, amount);
        Brush(at + .14, .136, body.Throat * 1.32, .83 * amount);
    }

    private bool Feline => species is Species.Cat or Species.BlackCat;

    private double Action(Act action)
    {
        double h = body.Throat, f = body.Pitch;
        switch (action)
        {
            case Act.Idle: Brush(0, .23, .62 * h, .4); return .007;
            case Act.Busy: Brush(0, .11, h, .65, 19); return .008;
            case Act.Walk: Step(0, .9); Step(.243, .7, .95); return SoftenFootfalls(.0072);
            case Act.Run: Step(0, .95); Step(.122, .85, .91); Step(.252, .68); return SoftenFootfalls(.010);
            case Act.Bound: Step(0, .8); Brush(.04, .17, h, .7); Step(.276, 1); return SoftenFootfalls(.013);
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
                Swat(action);
                return .036;
            case Act.Pat:
                Sample("Cushion", .92 + .17 * random.NextDouble(), amount: .94);
                Stroke(.01, .36);
                Murmur(.065);
                return .062;
            case Act.Dizzy:
                Wobble();
                Step(.61, .54, .84);
                Murmur(.706);
                return .055;
            case Act.Roll or Act.Tumble:
                Brush(0, .46, h, .92, 9);
                Step(.13, .44); Step(.36, .79, .85);
                if (guest == "otter") Sample("Shell", 1.09, .174, .39, .154, .245);
                if (action == Act.Tumble) { Step(.51, .61); Hit(.57, .12, .76 * body.Step, .67); }
                return .043;
            case Act.Purr:
                if (guest is "quire" or "vesper")
                {
                    // Two settling wing strokes, with the softer one last.
                    Stroke(0, .67);
                    Stroke(.35, .41);
                    Murmur(.218);
                    return .037;
                }
                if (Feline && Sample("Purr", species == Species.BlackCat ? .94 : 1.07))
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
                if (GuestGreeting()) return .082;
                bool black = species == Species.BlackCat;
                bool alternate = Feline && random.Next(2) == 0 && Sample(black ? "Mrow" : "Mew", black ? .91 : 1.04);
                if (!alternate && !Sample(species.ToString())) Voice(species);
                return species is Species.Bird or Species.Finch or Species.Penguin ? .088 : .111;
            case Act.Dance:
                // A little shuffle of feet with a scuff between changes of weight.
                Step(0, .72); Step(.128, .44, .88); Brush(.25, .17, h, .73);
                Step(.441, .82); Step(.74, .54, .9); return .04;
            case Act.Groom:
                Stroke(.039, .52);
                Brush(0, .21, h, .79, 34); Brush(.313, .224, 1.21 * h, .66, 29);
                Hit(.26, .055, 543, .13, .15, true); return .03;
            case Act.Sniff:
                if (guest == "tamar") Sample("Snuffle", .81);
                else if (guest == "possum") Sample("Snuffle", 1.09);
                else Sniff(0, 1);
                return .037;
            case Act.Wave:
                if (guest is "clippy" or "merlin")
                {
                    Stroke(0, .48);
                    if (guest == "merlin") Sparkles(.083);
                    else Murmur(.12);
                    return .032;
                }
                if (guest == "bao")
                {
                    Stroke(0, .51);
                    Hit(.15, .138, 275, .26, .06, true);
                    return .032;
                }
                if (Feline)
                {
                    Chirrup(.068);
                    Brush(0, .163, h, .23);
                    return .041;
                }
                Brush(0, .13, 1.54 * h, .88); Brush(.15, .17, h, .72); return .032;
            case Act.Pounce:
                Step(0, .86); Brush(.035, .274, h, .83); Step(.327, 1); Step(.38, .89); return .05;
            case Act.Yawn:
                Brush(0, .86, .87 * h, .9);
                Call(.055, .74, f * .49, f * .38, f * .47, .32, 7); return .049;
            case Act.Shake:
                Brush(0, .48, h, 1, 14); Brush(.061, .405, h * 1.45, .84, 17); return .038;
            case Act.Build:
                // The outing supplies the material impact at actual contact.
                Brush(0, .26, 1257, .54, 34); Step(.13, .48); return .035;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private double Activity(SoundCue cue)
    {
        double h = body.Throat;
        switch (cue)
        {
            case SoundCue.Rub:
                Stroke(0, .42);
                if (Feline)
                    Sample("Purr", species == Species.Cat ? 1.09 : .94, .005, .72, .86 * random.NextDouble(), .42);
                else if (guest is not ("quire" or "vesper" or "nib" or "tamar"))
                    Call(.019, .322, .44 * body.Pitch, .39 * body.Pitch, 24, .073, 19);
                return .033;
            case SoundCue.Toss: Step(0, .45); Swoosh(.015, .25, 1); return .046;
            case SoundCue.Bounce:
                Hit(0, .129, 209, .87, .31);
                Sample("Cushion", 1.16, .003, .63); return .052;
            case SoundCue.Kick: Step(0, .8); Hit(.014, .18, 118, 1.2, .44); Brush(.016, .19, 902, 1); return .077;
            case SoundCue.Goal: Brush(0, .41, 1860, 1, 28); Hit(.064, .2, 151, .9); Sparkles(.15); return .07;
            case SoundCue.Victory:
                // One last bounce, the winner's two feet, then a quiet reply.
                Hit(0, .134, 194, .66, .31);
                Step(.092, .59); Step(.155, .38, .95);
                Murmur(.204); return .059;
            case SoundCue.BubbleBlow:
                Brush(0, .31, 544, .73);
                Sample("Bubble", .86, .09, .69);
                Hit(.217, .149, 428, .24, .05, true); return .045;
            case SoundCue.Pop:
                Sample("Bubble", 1.17 + .26 * random.NextDouble(), amount: .95);
                Hit(.012, .069, 639, .52, .08, true); Brush(0, .072, 2740, .41); return .055;
            case SoundCue.Flutter:
                if (guest is "quire" or "vesper") Stroke(0, .58);
                else Sample("Wings", 1.2, amount: .8, start: .12 * random.NextDouble(), length: .283);
                Brush(.035, .212, 1490, .29, 19); return .022;
            case SoundCue.ButterflyCatch:
                Sample("Wings", .94, amount: .56, length: .153);
                Sample("Cushion", 1.18, .052, .76);
                Hit(.051, .087, 459, .21, .16, true); return .049;
            case SoundCue.ButterflyRelease:
                Sample("Wings", 1.24, .016, .86);
                Swoosh(.017, .247, .53);
                Brush(.225, .25, 2420, .34, 26); return .039;
            case SoundCue.YarnGrab:
                Sample("Cushion", .83, amount: .84);
                Sample("Wool", 1.05, .017, .62);
                Hit(.033, .078, 308, .29, .28); return .05;
            case SoundCue.YarnRoll:
                Sample("Wool", .77, amount: .44);
                for (int i = 0; i < 5; i++)
                    Hit(.068 * i + .006 * i * i, .064, 139 + 21 * random.NextDouble(), .42 - i * .066);
                Brush(.007, .427, 327, .57, 12); return .031;
            case SoundCue.YarnToss:
                Sample("Cushion", 1.2, amount: .6);
                Sample("Wool", 1.15, .014, .39);
                Swoosh(.016, .308, .77); return .045;
            case SoundCue.Jump: Step(0, .68); Swoosh(.013, .196, .79); return .043;
            case SoundCue.Land:
                if (guest == "possum") Brush(.067, .176, 843, .42);
                else if (guest == "otter") Sample("Bubble", 1.25, .026, .42);
                else if (guest == "bao") Hit(.115, .104, 232, .31, .08);
                else if (body.Foot == Foot.Pad) Sample("PawBrush", .87, amount: .82);
                Step(0, .81); Step(.046, .64, .91); Hit(.018, .134, .73 * body.Step, .63); return .053;
            case SoundCue.Wood:
                Sample("Timber", .88 + .21 * random.NextDouble());
                Hit(.027, .119, 327, .49, .78); Brush(.022, .033, 1580, .87); return .056;
            case SoundCue.Complete or SoundCue.Enter or SoundCue.Exit: return Home(cue);
            case SoundCue.Sparkle: Sparkles(0); return .035;
            case SoundCue.Drag:
                Sample("Wool", .91, amount: .47); Brush(0, .278, h * .49, .74, 33); return .028;
            case SoundCue.Grab:
                Step(0, .57); Stroke(.015, .43); Hit(.044, .082, 331, .31, .12, true); return .044;
            case SoundCue.Drop:
                Step(0, .86); Hit(.012, .146, .81 * body.Step, .84);
                Sample("Cushion", .96, .013, .73); return .052;
            case SoundCue.Step: Step(0, .76); return SoftenFootfalls(.0064);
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
