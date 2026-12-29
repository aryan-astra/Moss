using Moss.Windows;

internal static class PocketInviteChecks
{
    internal static void Run()
    {
        foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f, 3f })
        foreach (int hz in new[] { 22, 60, 144, 240 })
        {
            var invite = new PocketInvite();
            var pet = new Rectangle(-400, -200, 80, 90);
            var badge = new Rectangle(-340, -130, 26, 26);
            var cheek = new Point(-370, -171);
            var letter = new Point(-327, -117);
            var away = new Point(500, 600);
            double now = 0;
            void Step(Point point, double duration, bool petting = false)
            {
                for (int i = 0; i < (int)Math.Ceiling(hz * duration); i++)
                    invite.Step(now += 1d / hz, point, pet, invite.Visible ? badge : default, dpi,
                        true, false, petting);
            }
            void Reveal() => invite.Step(now, cheek, pet, invite.Visible ? badge : default, dpi,
                available: true, reveal: true, interacting: false);

            Step(cheek, 2);
            Check(!invite.Visible && !invite.Holding, "hovering revealed the pocket or stopped the pet");
            Step(cheek, .5, true);
            Step(cheek, 1.8);
            Check(!invite.Visible && !invite.Holding, "a pat turned into a hover");
            Reveal();
            Check(invite.Visible && invite.Holding, "a secondary click did not hold the pet immediately");
            Check(invite.ScaleAt(now) is > .57f and < 1f, "envelope popped in without an entrance");
            Step(away, 1.1);
            Check(invite.Visible && invite.Holding, "moving across the desktop cancelled a click");
            Check(invite.ScaleAt(now) == 1, "envelope never settled");
            invite.Announce();
            Step(letter, 4.25);
            Check(invite.Visible && invite.Holding, "lost the envelope before the click");
            Step(letter, .2);
            Check(!invite.Visible && !invite.Holding, "missed the end of the click window");
            Step(cheek, 3);
            Check(!invite.Visible, "the same hover triggered a second time");
            Reveal();
            Step(away, 5);
            Reveal();
            Step(away, 5);
            Check(invite.Visible && invite.Holding, "a second click failed to refresh the offer");
            Step(cheek, .1, true);
            Check(!invite.Visible && !invite.Holding, "a pat failed to dismiss the envelope");

            invite.Announce();
            invite.Step(now, away, pet, default, dpi, available: false, reveal: true, interacting: false);
            Check(!invite.Visible && !invite.Holding, "an unavailable pet showed a letter");
            Step(away, 1.55);
            Check(invite.Visible && !invite.Holding, "screenshot announcement blocked movement");
            Step(away, .55);
            Check(!invite.Visible && !invite.Holding, "announcement stayed too long");
            invite.Announce();
            Step(away, 1.6);
            Step(letter, .45);
            Step(away, .22);
            Check(invite.Holding && invite.Visible, "briefly missing the envelope broke the target");
            Step(away, .5);
            Check(!invite.Visible && !invite.Holding, "deliberately leaving blocked following");
            invite.Announce();
            Step(letter, .2);
            Step(cheek, .15, true);
            Check(!invite.Visible && !invite.Holding, "avatar did not yield to direct gestures");
        }
    }

    static void Check(bool condition, string problem)
    {
        if (!condition) throw new InvalidOperationException(problem);
    }
}
