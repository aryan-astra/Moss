import ServiceManagement

/// The system owns this setting. Moss only reads it and asks for changes.
@MainActor
enum LoginItem {
    static var isEnabled: Bool { SMAppService.mainApp.status == .enabled }

    static func set(_ enabled: Bool) throws {
        guard enabled != isEnabled else { return }
        // Someone who switched Moss off in System Settings has to allow it there.
        if enabled, SMAppService.mainApp.status == .requiresApproval {
            return SMAppService.openSystemSettingsLoginItems()
        }
        if enabled {
            try SMAppService.mainApp.register()
        } else {
            try SMAppService.mainApp.unregister()
        }
    }
}
