import Foundation
import JavaScriptCore
import MossCore

public enum ArtError: Error, CustomStringConvertible {
    case missing(String)
    case script(String)
    case damaged(String)

    public var description: String {
        switch self {
        case .missing(let file): "Missing artwork: \(file)"
        case .script(let message): "Artwork script failed: \(message)"
        case .damaged(let detail): "Invalid drawing: \(detail)"
        }
    }
}

/// Runs the shared drawing functions. The script sees no files, network or
/// callbacks. It writes one flat list of paths into memory that Swift owns,
/// so nothing is copied or bridged on the way to the painter.
@MainActor
public final class ArtEngine {
    /// Room for one drawing, as on Windows, and for the reaction above it.
    private static let capacity = 65536, extraCapacity = 2048, inputCount = 64

    /// The latest drawing. The next `record` overwrites it.
    struct Drawing {
        let main: UnsafeBufferPointer<Double>
        let extra: UnsafeBufferPointer<Double>
    }

    private let context: JSGlobalContextRef
    private let input: UnsafeMutablePointer<Double>
    private let buffer: UnsafeMutablePointer<Double>
    private let extra: UnsafeMutablePointer<Double>
    private var render: JSObjectRef!
    private var artists: [String: Double] = [:]
    private var freeSlots: [Int] = []
    private var slots = 0

    /// Loads commands.js, companions.js and frame.js from the app's resources.
    public static func load() throws -> ArtEngine {
        guard let directory = ResourceLocator.artDirectory else { throw ArtError.missing("art") }
        return try ArtEngine(scripts: ["commands.js", "companions.js", "frame.js"].map {
            directory.appending(path: $0, directoryHint: .notDirectory)
        })
    }

    public init(scripts: [URL]) throws {
        let sources = try scripts.map { url in
            guard let text = try? String(contentsOf: url, encoding: .utf8) else {
                throw ArtError.missing(url.lastPathComponent)
            }
            return (url.lastPathComponent, text)
        }
        context = JSGlobalContextCreate(nil)
        input = Self.memory(Self.inputCount)
        buffer = Self.memory(Self.capacity)
        extra = Self.memory(Self.extraCapacity)
        try share(input, Self.inputCount, as: "mossInput")
        try share(buffer, Self.capacity, as: "mossBuffer")
        try share(extra, Self.extraCapacity, as: "mossExtra")
        for (name, text) in sources { _ = try run(text, name: name) }
        let function = try run("mossFrame", name: "lookup.js")
        guard let object = JSValueToObject(context, function, nil), JSObjectIsFunction(context, object) else {
            throw ArtError.script("mossFrame is missing")
        }
        JSValueProtect(context, object)
        render = object
        // Match stable names once, so a reordered gallery never swaps two pets.
        for (index, name) in string(try run("mossArt.petNames.join()", name: "lookup.js")).split(separator: ",").enumerated() {
            artists[String(name)] = Double(index)
        }
        if let pet = PetCatalog.all.first(where: { artists[$0.id] == nil }) { throw ArtError.missing(pet.id) }
    }

    isolated deinit {
        // The arrays borrow this memory, so the context has to go first.
        if let render { JSValueUnprotect(context, render) }
        JSGlobalContextRelease(context)
        input.deallocate()
        buffer.deallocate()
        extra.deallocate()
    }

    private static func memory(_ count: Int) -> UnsafeMutablePointer<Double> {
        let pointer = UnsafeMutablePointer<Double>.allocate(capacity: count)
        pointer.initialize(repeating: 0, count: count)
        return pointer
    }

    private func share(_ memory: UnsafeMutablePointer<Double>, _ count: Int, as name: String) throws {
        var failure: JSValueRef?
        let array = JSObjectMakeTypedArrayWithBytesNoCopy(
            context, kJSTypedArrayTypeFloat64Array, memory, count * MemoryLayout<Double>.stride, nil, nil, &failure)
        try check(failure)
        let key = JSStringCreateWithUTF8CString(name)
        defer { JSStringRelease(key) }
        JSObjectSetProperty(
            context, JSContextGetGlobalObject(context), key, array, JSPropertyAttributes(kJSPropertyAttributeNone), &failure)
        try check(failure)
    }

    private func run(_ source: String, name: String) throws -> JSValueRef? {
        let script = JSStringCreateWithUTF8CString(source), url = JSStringCreateWithUTF8CString(name)
        defer {
            JSStringRelease(script)
            JSStringRelease(url)
        }
        var failure: JSValueRef?
        let result = JSEvaluateScript(context, script, nil, url, 1, &failure)
        try check(failure)
        return result
    }

    private func check(_ failure: JSValueRef?) throws {
        if let failure { throw ArtError.script(string(failure)) }
    }

    private func string(_ value: JSValueRef?) -> String {
        guard let text = JSValueToStringCopy(context, value, nil) else { return "unknown error" }
        defer { JSStringRelease(text) }
        return JSStringCopyCFString(nil, text) as String? ?? "unknown error"
    }

    // MARK: Planted paws

    func claimSlot() -> Int {
        if let slot = freeSlots.popLast() { return slot }
        slots += 1
        return slots - 1
    }

    func releaseSlot(_ slot: Int) { freeSlots.append(slot) }

    // MARK: Drawing

    /// Draw one pose. `slot` keeps the paws of a live pet planted at `plant`,
    /// and `fresh` forgets where they were.
    func record(
        pet: String, variant: Variant, look: PetLook, pose: PetPose,
        plant: CGPoint = .zero, slot: Int = -1, fresh: Bool = false
    ) throws -> Drawing {
        guard let artist = artists[pet] else { throw ArtError.missing(pet) }
        let action = pose.action.flatMap { PetAction.allCases.firstIndex(of: $0) } ?? -1
        let reach = pose.reach.flatMap { PetPose.Reach.allCases.firstIndex(of: $0) }
        input[0] = artist
        input[1] = variant == .anime ? 1 : 0
        input[2] = Double(reach.map { PetAction.allCases.count + $0 } ?? action)
        input[3] = Double(slot)
        input[4] = fresh ? 1 : 0
        input[5] = plant.x
        input[6] = plant.y
        input[7] = look == PetLook() ? 0 : 1
        input[8] = Self.pigment(look.coatColor)
        input[9] = Self.pigment(look.eyeColor)
        input[10] = Self.pigment(look.earColor)
        input[11] = look.eyeSize
        input[12] = look.earSize
        // The order of `fields` in frame.js.
        write(13, pose.time, pose.facing, pose.stride, pose.strideDistance, pose.travel, pose.sprint, pose.push)
        write(20, pose.turn, pose.jump, pose.squash, pose.gazeX, pose.gazeY, pose.sleep, pose.blink)
        write(27, pose.tilt, pose.paw, pose.side, pose.sit, pose.stretch, pose.curl, pose.spin)
        write(34, pose.purr, pose.dizzy, pose.drag, pose.attack, pose.aimX, pose.aimY, pose.lift)
        input[41] = pose.sweep
        input[42] = pose.supportPaw
        input[43] = Double(look.outfit.rawValue)
        input[44] = look.mittens ? 1 : 0
        input[45] = Double(look.thread.rawValue)

        var failure: JSValueRef?
        let result = JSObjectCallAsFunction(context, render, nil, 0, nil, &failure)
        try check(failure)
        let length = JSValueToNumber(context, result, nil)
        guard length >= 1, length <= Double(Self.capacity), buffer[Int(length) - 1] == 0 else {
            throw ArtError.damaged("length \(length)")
        }
        return Drawing(
            main: UnsafeBufferPointer(start: buffer, count: Int(length)),
            extra: UnsafeBufferPointer(start: extra, count: Self.extraCapacity))
    }

    private func write(
        _ at: Int, _ a: Double, _ b: Double, _ c: Double, _ d: Double, _ e: Double, _ f: Double, _ g: Double
    ) {
        let out = input + at
        (out[0], out[1], out[2], out[3], out[4], out[5], out[6]) = (a, b, c, d, e, f, g)
    }

    /// Black is a valid choice, so a negative number means the pet's own colour.
    private static func pigment(_ color: String?) -> Double {
        guard let color, color.utf8.count == 7, let rgb = UInt32(color.dropFirst(), radix: 16) else { return -1 }
        return Double(rgb)
    }
}
