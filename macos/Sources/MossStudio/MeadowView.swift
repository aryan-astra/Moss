import MossCore
import SwiftUI

/// The meadow with its pointer, keyboard and VoiceOver controls.
struct MeadowView: View {
    let store: SettingsStore
    let preview: MeadowPet
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @GestureState private var pressing = false
    @FocusState private var focused: Bool
    /// The ring is for people using the keyboard, so a click puts it away.
    @State private var clicked = false

    var body: some View {
        Color.clear
            .contentShape(Rectangle())
            .gesture(
                DragGesture(minimumDistance: 0)
                    .updating($pressing) { _, state, _ in state = true }
                    .onChanged {
                        if !clicked { clicked = true }
                        preview.press($0.location)
                    }
                    .onEnded { preview.release($0.location) }
            )
            .onContinuousHover { phase in
                switch phase {
                case .active(let point): preview.hover(point)
                case .ended: preview.hoverEnded()
                }
            }
            .background { Stage(preview: preview) }
            .modifier(YarnPointer(over: preview.overYarn, holding: pressing))
            .focusable()
            .focused($focused)
            .focusEffectDisabled()
            .overlay {
                if focused && !clicked {
                    Rectangle()
                        .strokeBorder(Color(nsColor: .keyboardFocusIndicatorColor), lineWidth: 3)
                        .allowsHitTesting(false)
                }
            }
            .onKeyPress(keys: [.leftArrow, .rightArrow, .upArrow, .downArrow, .space, .return], action: press)
            .onChange(of: focused) { if !focused { clicked = false } }
            .onChange(of: pressing) { if !pressing { preview.cancelPress() } }
            .onChange(of: store.settings, initial: true) { preview.update(store.settings, reduceMotion: reduceMotion) }
            .onChange(of: reduceMotion) { preview.update(store.settings, reduceMotion: reduceMotion) }
            .accessibilityElement()
            .accessibilityLabel("Meadow preview")
            .accessibilityValue(status)
            .accessibilityHint(preview.activity.acceptsMovement
                ? "Pats your pet. Use the arrow keys to lead it, or Space to swat."
                : "Pats your pet.")
            .accessibilityAddTraits(.isButton)
            .accessibilityAction { preview.play(.pat) }
            .accessibilityActions {
                if preview.activity.acceptsMovement {
                    Button("Swat") { preview.pounce() }
                }
            }
            .accessibilityIdentifier("meadow")
    }

    private var status: String {
        let name = PetCatalog.info(store.settings.pet)?.label ?? ""
        return preview.activity.description(for: name)
    }

    private func press(_ key: KeyPress) -> KeyPress.Result {
        clicked = false
        guard key.modifiers.isDisjoint(with: [.command, .control, .option]) else { return .ignored }
        guard key.key == .return || preview.activity.acceptsMovement else { return .ignored }
        switch key.key {
        case .leftArrow: preview.lead(dx: -1, dy: 0)
        case .rightArrow: preview.lead(dx: 1, dy: 0)
        case .upArrow: preview.lead(dx: 0, dy: -1)
        case .downArrow: preview.lead(dx: 0, dy: 1)
        case .space: preview.pounce()
        case .return: preview.play(.pat)
        default: return .ignored
        }
        return .handled
    }
}

private struct Stage: NSViewRepresentable {
    let preview: MeadowPet

    func makeNSView(context: Context) -> MeadowStage { MeadowStage(preview: preview) }
    func updateNSView(_ view: MeadowStage, context: Context) {}
}

/// An open hand over the ball, on the systems that let SwiftUI set the pointer.
private struct YarnPointer: ViewModifier {
    let over: Bool
    let holding: Bool

    func body(content: Content) -> some View {
        if #available(macOS 15, *) {
            content.pointerStyle(over ? (holding ? .grabActive : .grabIdle) : nil)
        } else {
            content
        }
    }
}
