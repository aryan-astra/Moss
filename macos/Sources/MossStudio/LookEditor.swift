import MossCore
import SwiftUI

/// Colours and proportions. The look follows you from pet to pet.
struct LookEditor: View {
    enum Feature: String, CaseIterable, Identifiable {
        case coat = "Coat", eyes = "Eyes", ears = "Ears"

        var id: Self { self }
        var path: WritableKeyPath<PetLook, String?> {
            switch self {
            case .coat: \.coatColor
            case .eyes: \.eyeColor
            case .ears: \.earColor
            }
        }
    }

    @Bindable var store: SettingsStore
    @State private var feature = Feature.coat
    @Environment(\.self) private var environment

    var body: some View {
        let current = store.settings.look[keyPath: feature.path]
        Form {
            Section("Colors") {
                Picker("Part to color", selection: $feature) {
                    ForEach(Feature.allCases) { Text($0.rawValue).tag($0) }
                }
                .pickerStyle(.segmented)
                .labelsHidden()
                swatches(current)
                ColorPicker("Custom", selection: custom(current), supportsOpacity: false)
                    .accessibilityLabel("Custom \(feature.rawValue.lowercased()) color")
                    .accessibilityValue(HexColor.name(current))
                LabeledContent(HexColor.name(current)) {
                    Button("Use Original") { set(nil) }
                        .disabled(current == nil)
                }
            }
            Section("Wardrobe") {
                Picker("Outfit", selection: $store.settings.look.outfit) {
                    Text("None").tag(Outfit.none)
                    Text("Sweater").tag(Outfit.sweater)
                    Text("Striped tee").tag(Outfit.tee)
                    Text("Scarf").tag(Outfit.scarf)
                }
                Toggle("Mittens", isOn: $store.settings.look.mittens)
                threadColors
                    .disabled(store.settings.look.outfit == .none && !store.settings.look.mittens)
            }
            Section {
                PercentSlider(title: "Eye size", value: $store.settings.look.eyeSize)
                PercentSlider(title: "Ear size", value: $store.settings.look.earSize)
            } header: {
                Text("Proportions")
            } footer: {
                Text("Ears can be a crest, tufts or gills. Pets without them keep their shape.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.leading)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            Section {
                Button("Reset Look") { store.settings.look = PetLook() }
                    .disabled(store.settings.look == PetLook())
                    .frame(maxWidth: .infinity)
            }
        }
        .formStyle(.grouped)
    }

    private var threadColors: some View {
        HStack {
            ForEach(Self.threads, id: \.color) { item in
                Button { store.settings.look.thread = item.color } label: {
                    swatch(item.hex, selected: store.settings.look.thread == item.color)
                        .frame(maxWidth: .infinity)
                }
                .buttonStyle(.plain)
                .help(item.name)
                .accessibilityLabel(item.name)
                .accessibilityAddTraits(store.settings.look.thread == item.color ? .isSelected : [])
            }
        }
        .accessibilityElement(children: .contain)
        .accessibilityLabel("Thread color")
    }

    // The wool colour from each of the shared wardrobe palettes.
    static let threads: [(color: ThreadColor, name: String, hex: String)] = [
        (.pine, "Pine", "#278772"), (.berry, "Berry", "#de4a68"), (.honey, "Honey", "#ee912a"),
        (.sky, "Sky", "#488eda"), (.plum, "Plum", "#9861bf"),
    ]

    private func swatch(_ hex: String, selected: Bool) -> some View {
        Circle()
            .fill(HexColor.color(hex))
            .strokeBorder(.primary.opacity(0.25), lineWidth: 1)
            .frame(width: 24, height: 24)
            .overlay {
                if selected {
                    Image(systemName: "checkmark")
                        .font(.system(size: 11, weight: .bold))
                        .foregroundStyle(HexColor.isDark(hex) ? .white : .black)
                }
            }
            .contentShape(Circle())
    }

    private func swatches(_ current: String?) -> some View {
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 6), count: 6), spacing: 8) {
            ForEach(HexColor.palette, id: \.hex) { item in
                Button { set(item.hex) } label: {
                    swatch(item.hex, selected: item.hex == current)
                }
                .buttonStyle(.plain)
                .help(item.name)
                .accessibilityLabel(item.name)
                .accessibilityAddTraits(item.hex == current ? .isSelected : [])
            }
        }
        .accessibilityElement(children: .contain)
        .accessibilityLabel("\(feature.rawValue) colors")
    }

    private func custom(_ current: String?) -> Binding<Color> {
        Binding {
            current.map(HexColor.color) ?? .white
        } set: { color in
            set(HexColor.hex(color.resolve(in: environment)))
        }
    }

    private func set(_ hex: String?) { store.settings.look[keyPath: feature.path] = hex }
}

/// A labelled slider that says its value as people would.
struct PercentSlider: View {
    let title: String
    @Binding var value: Double

    var body: some View {
        ValueSlider(
            title: title, value: $value, range: PetLook.sizes, step: 0.01,
            text: value.formatted(.percent.precision(.fractionLength(0))))
    }
}

struct ValueSlider: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let text: String

    var body: some View {
        VStack(spacing: 2) {
            HStack {
                Text(title)
                Spacer()
                Text(text).foregroundStyle(.secondary).monospacedDigit()
            }
            .font(.body)
            .accessibilityHidden(true)
            // Rounding here avoids the row of tick marks a stepped slider draws.
            Slider(value: Binding { value } set: { value = ($0 / step).rounded() * step }, in: range)
                .labelsHidden()
                .accessibilityLabel(title)
                .accessibilityValue(text)
        }
    }
}
