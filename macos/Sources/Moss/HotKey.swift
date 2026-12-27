import Carbon.HIToolbox

/// Control + Option + Shift + M. Carbon hot keys need no permission, unlike
/// watching the keyboard.
@MainActor
final class HotKey {
    private static let signature: OSType = 0x4D6F_7373 // "Moss"
    private let action: () -> Void
    private var key: EventHotKeyRef?
    private var handler: EventHandlerRef?

    /// Nil if another app already owns the shortcut.
    init?(action: @escaping () -> Void) {
        self.action = action
        var pressed = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        let installed = InstallEventHandler(GetEventDispatcherTarget(), { _, _, context in
            guard let context else { return OSStatus(eventNotHandledErr) }
            let address = UInt(bitPattern: context)
            MainActor.assumeIsolated {
                let pointer = UnsafeRawPointer(bitPattern: address)!
                Unmanaged<HotKey>.fromOpaque(pointer).takeUnretainedValue().action()
            }
            return noErr
        }, 1, &pressed, Unmanaged.passUnretained(self).toOpaque(), &handler)
        let registered = RegisterEventHotKey(
            UInt32(kVK_ANSI_M), UInt32(controlKey | optionKey | shiftKey),
            EventHotKeyID(signature: Self.signature, id: 1), GetEventDispatcherTarget(), 0, &key)
        guard installed == noErr, registered == noErr else {
            unregister()
            return nil
        }
    }

    isolated deinit { unregister() }

    func unregister() {
        if let key { UnregisterEventHotKey(key) }
        if let handler { RemoveEventHandler(handler) }
        key = nil
        handler = nil
    }
}
