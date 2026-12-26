using System.Reflection;

internal static class StudioKey
{
    // PreProcessMessage combines a synthetic WM_KEYDOWN with modifiers held
    // on the real keyboard. Give the actual control's command handler the
    // complete test chord so user input cannot change a hidden Studio check.
    public static void Press(Control target, Keys chord)
    {
        var message = Message.Create(target.Handle, 0x100, (nint)(chord & Keys.KeyCode), 0);
        var command = target.GetType().GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<KeyHandler>(target);
        if (!command(ref message, chord))
            throw new InvalidOperationException($"{target.AccessibleName} ignored {chord}");
    }

    private delegate bool KeyHandler(ref Message message, Keys chord);
}
