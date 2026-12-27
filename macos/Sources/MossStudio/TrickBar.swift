import MossCore
import SwiftUI

extension PetAction {
    var title: String {
        switch self {
        case .pat: "Pat"
        case .dizzy: "Dizzy"
        case .wave: "Wave"
        case .dance: "Dance"
        case .jump: "Jump"
        case .speak: "Speak"
        case .roll: "Roll"
        case .sleep: "Nap"
        case .busy: "Busy"
        case .idle: "Rest"
        }
    }

    var symbol: String {
        switch self {
        case .pat: "heart"
        case .dizzy: "sparkles"
        case .wave: "hand.wave"
        case .dance: "music.note"
        case .jump: "arrow.up"
        case .speak: "bubble.left"
        case .roll: "arrow.clockwise"
        case .sleep: "moon.zzz"
        case .busy: "hourglass"
        case .idle: "leaf"
        }
    }
}

/// One press plays on the meadow and, if it is out, on the desktop pet.
struct TrickBar: View {
    let store: SettingsStore
    let preview: MeadowPet
    let actions: StudioActions
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    static let tricks: [PetAction] = [.pat, .wave, .jump, .dance, .roll, .speak, .dizzy, .busy, .idle, .sleep]

    var body: some View {
        VStack(spacing: 8) {
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 6), count: 5), spacing: 6) {
                ForEach(Self.tricks, id: \.self) { action in
                    TrickButton(action: action, on: preview.lasting == action) { play(action) }
                }
            }
            ViewThatFits(in: .horizontal) {
                commands.labelStyle(.titleAndIcon)
                commands.labelStyle(.titleOnly).controlSize(.small)
            }
        }
    }

    private var commands: some View {
        HStack(spacing: 6) {
            command("Follow", "cursorarrow", help: "End a nap or rest and follow the pointer again") {
                preview.brain.follow()
                if onDesktop { actions.follow() }
            }
            command("Bring Back", "arrow.uturn.backward", help: "Bring your pet and its yarn back to the middle") {
                preview.brain.home()
                if onDesktop { actions.home() }
            }
            command("Toss Yarn", "circle.dotted", help: "Throw the ball of yarn") {
                store.settings.yarn = true
                preview.update(store.settings, reduceMotion: reduceMotion)
                preview.toss(quietly: desktopWillPlaySound)
                if onDesktop { actions.toss() }
            }
            .disabled(store.settings.reducedMotion || reduceMotion)
        }
    }

    private var onDesktop: Bool { store.settings.visible && !store.settings.paused }
    private var desktopWillPlaySound: Bool { onDesktop && actions.desktopCanPlaySound() }

    private func play(_ action: PetAction) {
        // A second press ends a nap.
        if preview.lasting == action {
            preview.brain.follow()
            if onDesktop { actions.follow() }
        } else {
            preview.play(action, quietly: desktopWillPlaySound)
            if onDesktop { actions.play(action) }
        }
    }

    private func command(_ title: String, _ symbol: String, help: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Label(title, systemImage: symbol).lineLimit(1).fixedSize().frame(maxWidth: .infinity)
        }
        .help(help)
    }
}

private struct TrickButton: View {
    let action: PetAction
    let on: Bool
    let press: () -> Void

    var body: some View {
        Button(action: press) {
            VStack(spacing: 3) {
                Image(systemName: on && action == .sleep ? "sun.max" : action.symbol)
                    .font(.system(size: 15))
                    .frame(height: 18)
                Text(on && action == .sleep ? "Wake" : action.title)
                    .font(.caption)
                    .lineLimit(1)
                    .fixedSize()
            }
            .foregroundStyle(on ? AnyShapeStyle(.tint) : AnyShapeStyle(.primary))
            // Borrow the button's own margin when the window is narrow.
            .padding(.horizontal, -6)
            .frame(maxWidth: .infinity)
            .padding(.vertical, 4)
        }
        .accessibilityLabel(on && action == .sleep ? "Wake" : action.title)
        .accessibilityAddTraits(on ? .isSelected : [])
    }
}
