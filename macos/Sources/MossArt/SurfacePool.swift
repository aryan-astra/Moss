import CoreGraphics
import Foundation
import IOSurface

/// Keep the last submitted frame and any surfaces still used by the window
/// server untouched. Under load the caller can show the previous picture again.
@MainActor
final class SurfacePool {
    private struct Page {
        let surface: IOSurface
        let context: CGContext
    }

    private var pages: [Page] = []
    private var latest: IOSurface?

    func purge() {
        pages.removeAll()
        latest = nil
    }

    func draw(
        width: Int, height: Int, paint: (IOSurface, CGContext) throws -> Void
    ) rethrows -> IOSurface? {
        guard let page = next(width, height) else { return nil }
        let surface = page.surface
        guard surface.lock(options: [], seed: nil) == 0 else {
            pages.removeAll { $0.surface === surface }
            return nil
        }
        var released = false
        do {
            defer {
                page.context.flush()
                released = surface.unlock(options: [], seed: nil) == 0
                if !released { pages.removeAll { $0.surface === surface } }
            }
            try paint(surface, page.context)
        }
        guard released else { return nil }
        latest = surface
        return surface
    }

    private func next(_ width: Int, _ height: Int) -> Page? {
        if let first = pages.first, first.surface.width != width || first.surface.height != height { purge() }
        if let free = pages.first(where: { $0.surface !== latest && !$0.surface.isInUse }) { return free }
        guard pages.count < 4, let surface = IOSurface(properties: [
            .width: width, .height: height, .bytesPerElement: 4, .pixelFormat: 0x4247_5241 as UInt32, // BGRA
        ]), let context = CGContext(
            data: surface.baseAddress, width: width, height: height, bitsPerComponent: 8,
            bytesPerRow: surface.bytesPerRow, space: artColorSpace, bitmapInfo: artBitmapInfo)
        else { return nil }
        if let profile = artColorSpace.copyPropertyList() {
            IOSurfaceSetValue(surface as IOSurfaceRef, kIOSurfaceColorSpace, profile)
        }
        let page = Page(surface: surface, context: context)
        pages.append(page)
        return page
    }
}
