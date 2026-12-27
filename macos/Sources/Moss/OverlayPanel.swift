import AppKit
import MossCore

/// A transparent window that floats above other apps and never takes focus.
final class OverlayPanel: NSPanel {
    init(content: NSView) {
        super.init(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: true)
        contentView = content
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        hidesOnDeactivate = false
        isReleasedWhenClosed = false
        animationBehavior = .none
        level = .statusBar
        isExcludedFromWindowsMenu = true
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    // The pet may stand under the menu bar or partly off the edge.
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }

    func show(overFullScreen: Bool) {
        let behavior: NSWindow.CollectionBehavior = [
            .canJoinAllSpaces, .stationary, .ignoresCycle,
            overFullScreen ? .fullScreenAuxiliary : .fullScreenNone,
        ]
        if collectionBehavior != behavior { collectionBehavior = behavior }
        if !isVisible { orderFrontRegardless() }
    }

    /// Put a layer at a rectangle on the y-down desktop. Moving a window costs
    /// much more than moving a layer, so `room` lets the layer travel a little
    /// before the window follows. AppKit shows both changes in the same frame.
    func place(_ layer: CALayer, at rect: CGRect, room: Double = 0, within area: CGRect, screens: ScreenGeometry) {
        let target = screens.flip(rect), area = screens.flip(area)
        let size = CGSize(
            width: rect.width.rounded(.up) + 1 + 2 * room, height: rect.height.rounded(.up) + 1 + 2 * room)
        if frame.size != size || !frame.contains(target) {
            // Lean the spare room inwards. A window mostly over another display
            // would disappear from this one.
            let x = min(max(target.midX - size.width / 2, area.minX), area.maxX - size.width)
            let y = min(max(target.midY - size.height / 2, area.minY), area.maxY - size.height)
            let origin = CGPoint(
                x: min(max(x.rounded(.down), (target.maxX - size.width).rounded(.up)), target.minX.rounded(.down)),
                y: min(max(y.rounded(.down), (target.maxY - size.height).rounded(.up)), target.minY.rounded(.down)))
            if frame.size != size {
                setFrame(CGRect(origin: origin, size: size), display: false)
            } else {
                setFrameOrigin(origin)
            }
        }
        if layer.bounds.size != rect.size { layer.bounds = CGRect(origin: .zero, size: rect.size) }
        layer.position = CGPoint(x: target.minX - frame.minX, y: target.minY - frame.minY)
    }
}

/// A view whose one layer is replaced or moved many times a second. The window
/// sits on whole points and the layer carries the fraction, for smooth travel.
class SpriteView: NSView {
    let sprite = CALayer()

    init() {
        super.init(frame: .zero)
        let root = CALayer()
        layer = root
        wantsLayer = true
        sprite.anchorPoint = .zero
        sprite.contentsGravity = .resize
        // Every change is already a frame of animation.
        sprite.actions = ["contents": NSNull(), "position": NSNull(), "bounds": NSNull(), "contentsScale": NSNull()]
        root.addSublayer(sprite)
        setAccessibilityElement(false)
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) { fatalError("Not used") }
}
