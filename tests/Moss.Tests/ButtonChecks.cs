using Moss.Core;
using Moss.Windows;

public static class ButtonChecks
{
    public static void Run()
    {
        const Buttons none = Buttons.None, left = Buttons.Left, right = Buttons.Right, middle = Buttons.Middle;
        foreach (bool swapped in new[] { false, true })
        {
            Buttons primary = swapped ? right : left;
            Buttons secondary = swapped ? left : right;

            Check(primary, none, primary, left, left, "native primary press with raw and poll edges");
            Check(primary, primary, none, left, none, "continued grab");
            Check(none, primary, none, none, none, "release outside the target");
            Check(none, none, primary, none, left, "complete primary click between polls");
            Check(secondary, none, none, right, right, "secondary press without raw input");
            Check(none, none, secondary, none, right, "complete secondary click between polls");
            Check(middle, none, middle, middle, middle, "middle button");
            Check(primary | middle, middle, primary, left | middle, left, "primary while holding middle");
            Check(left | right, primary, secondary, left | right, right, "secondary during a grab");
            Check(left | right | middle, none, left | right, left | right | middle, left | right | middle,
                "simultaneous buttons");

            void Check(Buttons held, Buttons previous, Buttons raw, Buttons expectedHeld,
                Buttons expectedPressed, string scenario)
            {
                var actual = DesktopInput.LogicalButtons(held, previous, raw, swapped);
                if (actual != (expectedHeld, expectedPressed))
                    throw new InvalidOperationException($"Swapped={swapped}, {scenario}: got {actual}");
            }
        }
    }
}
