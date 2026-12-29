using Moss.Windows;

internal static class PocketInviteChecks
{
    internal static void Run()
    {
        foreach (float dpi in new[] { 1f, 1.5f, 2f })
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
                        true, pet.Contains(point), petting);
            }

            Step(cheek, .32);
            Check(!invite.Visible, "a short visit revealed the pocket");
            Step(cheek, .5, true);
            Step(cheek, 1.8);
            Check(!invite.Visible && !invite.Holding, "a pat turned into a hover");
            Step(away, .3);
            Step(cheek, .64);
            Check(!invite.Visible && invite.Holding, "pet ran away before the dwell completed");
            Step(new(cheek.X + 2, cheek.Y), .2);
            Check(invite.ScaleAt(now) is > .57f and < 1f, "envelope popped in without an entrance");
            Step(cheek, .14);
            Check(invite.Visible && invite.Holding, "failed to reveal after a deliberate pause");
            Check(invite.ScaleAt(now) == 1, "envelope never settled");
            invite.Announce();
            Step(letter, 4.8);
            Check(invite.Visible && invite.Holding, "lost the envelope before the click");
            Step(letter, .9);
            Check(!invite.Visible && !invite.Holding, "missed the end of the click window");
            Step(cheek, 3);
            Check(!invite.Visible, "the same hover triggered a second time");

            invite.Announce();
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
