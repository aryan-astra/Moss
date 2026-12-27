import CoreGraphics
import Testing
@testable import MossCore

struct ScreenGeometryTests {
    // A laptop, a taller display to its left, and one below.
    let screens = ScreenGeometry(frames: [
        CGRect(x: 0, y: 0, width: 1512, height: 982),
        CGRect(x: -1440, y: -900, width: 1440, height: 2560),
        CGRect(x: 0, y: -1080, width: 1920, height: 1080),
    ])

    @Test func flipsAroundThePrimaryDisplay() {
        #expect(screens.flip(CGPoint(x: 10, y: 982)) == CGPoint(x: 10, y: 0))
        #expect(screens.flip(screens.frames[0]) == CGRect(x: 0, y: 0, width: 1512, height: 982))
        #expect(screens.flip(screens.frames[1]) == CGRect(x: -1440, y: -678, width: 1440, height: 2560))
        #expect(screens.flip(screens.frames[2]) == CGRect(x: 0, y: 982, width: 1920, height: 1080))
        #expect(screens.flip(screens.flip(screens.frames[1])) == screens.frames[1])
    }

    @Test func picksTheDisplayUnderThePointer() {
        #expect(screens.index(at: CGPoint(x: 0, y: 982)) == 0)
        #expect(screens.index(at: CGPoint(x: -0.5, y: 500)) == 1)
        #expect(screens.index(at: CGPoint(x: 5, y: 0)) == 2)
        #expect(screens.index(at: CGPoint(x: 5, y: 1)) == 0)
        #expect(screens.index(at: CGPoint(x: 1900, y: 400)) == 0)
        #expect(ScreenGeometry(frames: []).index(at: .zero) == nil)
    }
}
