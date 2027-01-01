import Foundation
import MossCore

/// The places the studio links to. The app decides how to open them.
public enum StudioLink: String, CaseIterable, Sendable {
    case github = "https://github.com/aryan-astra/Moss"
    case web = "https://getmoss.pages.dev/"
    case donate = "https://buymeacoffee.com/ryanlovescaffeine"

    public var url: URL { URL(string: rawValue)! }
}

/// What the studio asks of the app. Everything else goes through SettingsStore.
@MainActor
public struct StudioActions {
    /// Plays an action on the desktop pet.
    public var play: (PetAction) -> Void
    /// Ends a nap or any other lasting action.
    public var follow: () -> Void
    /// Brings the desktop pet and its yarn back.
    public var home: () -> Void
    /// Tosses the desktop yarn.
    public var toss: () -> Void
    public var open: (StudioLink) -> Void
    public var launchAtLogin: () -> Bool
    public var setLaunchAtLogin: (Bool) throws -> Void
    /// The desktop pet can be enabled but suspended, for example in full screen.
    public var desktopCanPlaySound: () -> Bool
    public let insights: Insights?

    public init(
        play: @escaping (PetAction) -> Void,
        follow: @escaping () -> Void,
        home: @escaping () -> Void,
        toss: @escaping () -> Void,
        open: @escaping (StudioLink) -> Void,
        launchAtLogin: @escaping () -> Bool,
        setLaunchAtLogin: @escaping (Bool) throws -> Void,
        desktopCanPlaySound: @escaping () -> Bool = { true },
        insights: Insights? = nil
    ) {
        self.play = play
        self.follow = follow
        self.home = home
        self.toss = toss
        self.open = open
        self.launchAtLogin = launchAtLogin
        self.setLaunchAtLogin = setLaunchAtLogin
        self.desktopCanPlaySound = desktopCanPlaySound
        self.insights = insights
    }
}
