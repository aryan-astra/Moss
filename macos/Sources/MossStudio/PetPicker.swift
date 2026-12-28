import MossCore
import SwiftUI

/// The sidebar: style, search and all the pets. The grid is one Tab stop, and
/// the arrow keys choose within it.
struct PetPicker: View {
    static let columns = 3

    @Bindable var store: SettingsStore
    let thumbnails: Thumbnails
    @State private var search = ""
    @FocusState private var focused: Bool

    var body: some View {
        let grid = PetGrid(search: search, columns: Self.columns)
        VStack(spacing: 0) {
            VStack(spacing: 10) {
                SearchField(text: $search) { if grid.count > 0 { focused = true } }
                Picker("Style", selection: $store.settings.variant) {
                    Text("Original").tag(Variant.original)
                    Text("Anime").tag(Variant.anime)
                }
                .pickerStyle(.segmented)
                .labelsHidden()
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
            Divider()
            if grid.count == 0 {
                empty
            } else {
                results(grid)
            }
        }
    }

    private var empty: some View {
        ContentUnavailableView {
            Label("No Pets Found", systemImage: "magnifyingglass")
        } description: {
            Text("Nobody here is called “\(search)”.")
        } actions: {
            Button("Show All Pets") { search = "" }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private func results(_ grid: PetGrid) -> some View {
        let selected = grid.contains(store.settings.pet) ? store.settings.pet : nil
        return ScrollViewReader { proxy in
            ScrollView {
                LazyVGrid(
                    columns: Array(repeating: GridItem(.flexible(), spacing: 4), count: Self.columns),
                    alignment: .leading, spacing: 4
                ) {
                    ForEach(grid.groups) { group in
                        Section {
                            ForEach(group.pets) { pet in
                                PetCell(
                                    pet: pet, group: group.title, variant: store.settings.variant, look: store.settings.look,
                                    selected: pet.id == store.settings.pet,
                                    focused: focused && pet.id == store.settings.pet,
                                    store: store, thumbnails: thumbnails)
                            }
                        } header: {
                            Text(group.title)
                                .font(.subheadline.weight(.semibold))
                                .foregroundStyle(.secondary)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .padding(.leading, 6)
                                .padding(.top, 8)
                                .accessibilityAddTraits(.isHeader)
                        }
                    }
                }
                .padding(.horizontal, 8)
                .padding(.bottom, 10)
            }
            .focusable()
            .focused($focused)
            // Keep the system ring when the chosen pet has been filtered out.
            .focusEffectDisabled(selected != nil)
            .onKeyPress(keys: [.leftArrow, .rightArrow, .upArrow, .downArrow]) { key in
                guard key.modifiers.isDisjoint(with: [.command, .control, .option]) else { return .ignored }
                let move: PetGrid.Move = switch key.key {
                case .leftArrow: .left
                case .rightArrow: .right
                case .upArrow: .up
                default: .down
                }
                if let next = grid.move(move, from: store.settings.pet) {
                    store.settings.pet = next
                }
                return .handled
            }
            .onChange(of: selected, initial: true) {
                if let selected { proxy.scrollTo(selected) }
            }
            .onChange(of: focused) {
                if focused, let selected { proxy.scrollTo(selected) }
            }
            .accessibilityLabel("Pets")
        }
    }
}

private struct PetCell: View {
    let pet: PetInfo
    let group: String
    let variant: Variant
    let look: PetLook
    let selected: Bool
    let focused: Bool
    let store: SettingsStore
    let thumbnails: Thumbnails
    /// The drawing has a wide margin for jumps and stretches. It overlaps the
    /// cell's edges so the pet itself can be bigger.
    private static let artboard = 80.0
    @State private var image: CGImage?
    @State private var hovering = false
    @Environment(\.displayScale) private var displayScale

    var body: some View {
        let key = Thumbnails.Key(pet: pet.id, variant: variant, look: look, pixels: Int(Self.artboard * displayScale))
        let shape = RoundedRectangle(cornerRadius: 8)
        Button {
            store.settings.pet = pet.id
        } label: {
            VStack(spacing: 1) {
                still(thumbnails.cached(key) ?? image)
                    .frame(width: Self.artboard, height: Self.artboard)
                    .frame(width: 62, height: 58)
                Text(pet.label)
                    .font(.caption)
                    .lineLimit(2)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: .infinity, minHeight: 28, alignment: .top)
            }
            .padding(.horizontal, 2)
            .padding(.top, 4)
            .background { shape.fill(.tint.opacity(selected ? 0.22 : 0)) }
            .background { shape.fill(.quaternary.opacity(hovering && !selected ? 0.6 : 0)) }
            .overlay { shape.strokeBorder(.tint, lineWidth: selected && !focused ? 1.5 : 0) }
            .overlay {
                if focused { shape.stroke(Color(nsColor: .keyboardFocusIndicatorColor), lineWidth: 4) }
            }
            .contentShape(shape)
        }
        .buttonStyle(.plain)
        .focusable(false)
        .onHover { hovering = $0 }
        .task(id: key) {
            if let next = await thumbnails.image(key) { image = next }
        }
        .accessibilityLabel(pet.label)
        .accessibilityValue(pet.kind == pet.label ? group : "\(pet.kind), \(group)")
        .help(pet.kind == pet.label ? pet.label : "\(pet.label) · \(pet.kind)")
        .accessibilityAddTraits(selected ? .isSelected : [])
        .id(pet.id)
    }

    @ViewBuilder
    private func still(_ image: CGImage?) -> some View {
        if let image {
            Image(decorative: image, scale: displayScale).resizable().scaledToFit()
        } else {
            Image(systemName: "pawprint").font(.title2).foregroundStyle(.tertiary)
        }
    }
}
