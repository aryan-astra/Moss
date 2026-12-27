using System.Collections.Immutable;
using Moss.Core;

namespace Moss.Windows;

// Resolve a look when settings change. Rendering only reads the same flat
// preferences it always has, even during a gallery preview or a desktop drag.
internal static class PersonalLooks
{
    internal static SavedAppearance Capture(Preferences value) => new()
    {
        Coat = value.Coat, CoatColor = value.CoatColor,
        EyeColor = value.EyeColor, EarColor = value.EarColor,
        EyeSize = value.EyeSize, EarSize = value.EarSize,
        Outfit = value.Outfit, Thread = value.Thread, Mittens = value.Mittens, Decor = value.Decor
    };

    internal static Preferences Apply(Preferences value, SavedAppearance look, SavedAppearance? shared = null)
        => value with
        {
            SharedLook = shared, Coat = look.Coat, CoatColor = look.CoatColor,
            EyeColor = look.EyeColor, EarColor = look.EarColor,
            EyeSize = look.EyeSize, EarSize = look.EarSize,
            Outfit = look.Outfit, Thread = look.Thread, Mittens = look.Mittens, Decor = look.Decor
        };

    internal static Preferences SetPersonal(Preferences value, bool enabled)
    {
        if (enabled == (value.SharedLook != null)) return value;
        string id = Roster.Current(value).Id;
        var looks = value.PetLooks ?? ImmutableDictionary<string, SavedAppearance>.Empty;
        var look = enabled && looks.TryGetValue(id, out var previous) ? previous : Capture(value);
        return Resolve(value with { PetLooks = looks.SetItem(id, look with { Enabled = enabled }) });
    }

    internal static Preferences Select(Preferences value, Companion pet) =>
        Resolve(pet.Select(Remember(value)));

    // Studio and the tray may both receive a selection change. Resolve from
    // the shared base each time, without applying one pet's colors to another.
    internal static Preferences Update(Preferences before, Preferences next)
    {
        if (next.PetLooks == null) return next;
        if (Roster.Current(next).Matches(before)) return Remember(next);
        return Resolve(next);
    }

    private static Preferences Remember(Preferences value)
    {
        if (value.SharedLook == null || value.PetLooks == null) return value;
        var looks = value.PetLooks.SetItem(Roster.Current(value).Id, Capture(value));
        return looks == value.PetLooks ? value : value with { PetLooks = looks };
    }

    internal static Preferences Resolve(Preferences value)
    {
        if (value.PetLooks == null) return value;
        if (value.PetLooks.TryGetValue(Roster.Current(value).Id, out var look) && look.Enabled)
            return Apply(value, look, value.SharedLook ?? Capture(value));
        return value.SharedLook is { } shared ? Apply(value, shared) : value;
    }

    internal static Preferences ForStorage(Preferences value) =>
        value.SharedLook is { } shared ? Apply(Remember(value), shared) : value;
}
