import SwiftUI

/// The studio's colours as names and #rrggbb text, the form settings use.
enum HexColor {
    static let palette: [(name: String, hex: String)] = [
        ("Cream", "#ffe8bd"), ("Honey", "#efb248"), ("Ginger", "#ec8148"), ("Rose", "#ef8296"),
        ("Lilac", "#b29af1"), ("Sky", "#74c7e9"), ("Cocoa", "#83523c"), ("Chestnut", "#ad4c37"),
        ("Plum", "#773f80"), ("Ocean", "#287496"), ("Fern", "#489063"), ("Midnight", "#212134"),
    ]

    static func color(_ hex: String) -> Color {
        let value = UInt32(hex.dropFirst(), radix: 16) ?? 0
        return Color(
            .sRGB, red: Double(value >> 16 & 255) / 255, green: Double(value >> 8 & 255) / 255,
            blue: Double(value & 255) / 255)
    }

    /// Wide-gamut colours are brought into sRGB.
    static func hex(_ color: Color.Resolved) -> String {
        let parts = [color.red, color.green, color.blue].map { Int((min(max($0, 0), 1) * 255).rounded()) }
        return String(format: "#%02x%02x%02x", parts[0], parts[1], parts[2])
    }

    static func name(_ hex: String?) -> String {
        guard let hex else { return "Original" }
        return palette.first { $0.hex == hex }?.name ?? hex
    }

    /// True when a white tick reads better than a black one.
    static func isDark(_ hex: String) -> Bool {
        let value = UInt32(hex.dropFirst(), radix: 16) ?? 0
        let (red, green, blue) = (Double(value >> 16 & 255), Double(value >> 8 & 255), Double(value & 255))
        return 0.299 * red + 0.587 * green + 0.114 * blue < 150
    }
}
