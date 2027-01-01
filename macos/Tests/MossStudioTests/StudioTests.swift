import AppKit
import MossArt
import MossCore
import SwiftUI
import Testing
@testable import MossStudio

@MainActor
struct StudioTests {
    @Test func colorsSurviveTheTripThroughSwiftUI() {
        #expect(LookEditor.threads.map(\.color) == ThreadColor.allCases)
        for item in LookEditor.threads {
            #expect(HexColor.hex(HexColor.color(item.hex).resolve(in: EnvironmentValues())) == item.hex)
        }
        for item in HexColor.palette {
            #expect(HexColor.hex(HexColor.color(item.hex).resolve(in: EnvironmentValues())) == item.hex)
            #expect(PetLook(coatColor: item.hex).validated().coatColor == item.hex)
        }
    }

    @Test func wideColorsAreBroughtIntoRange() {
        let red = Color(.displayP3, red: 1, green: 0, blue: 0).resolve(in: EnvironmentValues())
        #expect(PetLook(eyeColor: HexColor.hex(red)).validated().eyeColor == "#ff0000")
    }

    @Test func colorsHaveNames() {
        #expect(HexColor.name(nil) == "Original")
        #expect(HexColor.name("#ef8296") == "Rose")
        #expect(HexColor.name("#123456") == "#123456")
    }

    @Test func theMeadowPlaysOnWhileTheDesktopPetIsAway() {
        var settings = PetSettings()
        settings.visible = false
        settings.paused = true
        let local = MeadowPet.local(settings, reduceMotion: true)
        #expect(local.visible && !local.paused && local.reducedMotion)
        #expect(!MeadowPet.local(settings, reduceMotion: false).reducedMotion)
    }

    @Test func naturalAndExplicitNapsHaveDifferentKeyboardControls() {
        let brain = PetBrain(settings: PetSettings(), bounds: CGRect(x: 0, y: 0, width: 400, height: 300))
        _ = brain.advance(to: 0)
        let nap = MeadowActivity(brain: brain, frame: brain.advance(to: 16))
        #expect(nap.description(for: "Pip") == "Pip is napping")
        #expect(nap.lasting == nil && nap.acceptsMovement)
        brain.play(.sleep)
        let explicit = MeadowActivity(brain: brain, frame: brain.advance(to: 17))
        #expect(explicit.lasting == .sleep && !explicit.acceptsMovement)
    }

    @Test func movementControlsMatchTheBrain() {
        var settings = PetSettings()
        settings.sound = false
        settings.yarn = true
        let brain = PetBrain(settings: settings, bounds: CGRect(x: 0, y: 0, width: 400, height: 300))
        #expect(MeadowActivity(brain: brain).acceptsMovement)
        brain.toss()
        let playing = MeadowActivity(brain: brain, frame: brain.advance(to: 0))
        #expect(!playing.acceptsMovement)
        #expect(playing.description(for: "Pip") == "Pip is playing with yarn")
        brain.home()
        brain.update(settings: MeadowPet.local(settings, reduceMotion: true))
        let still = MeadowActivity(brain: brain, frame: brain.advance(to: 1))
        #expect(!still.acceptsMovement)
        #expect(still.description(for: "Pip") == "Pip is still")
    }

    @Test(.enabled(if: !NSScreen.screens.isEmpty))
    func reparentingTheStageDoesNotKeepItAliveAfterRemoval() throws {
        _ = NSApplication.shared
        let preview = MeadowPet(engine: try ArtEngine.load(), settings: PetSettings())
        autoreleasepool {
            let rect = NSRect(x: 0, y: 0, width: 400, height: 300)
            let window = NSWindow(contentRect: rect, styleMask: .borderless, backing: .buffered, defer: true)
            window.isReleasedWhenClosed = false
            defer { window.close() }
            let root = NSView(frame: rect), group = NSView(frame: rect)
            window.contentView = root
            root.addSubview(group)
            let stage = MeadowStage(preview: preview)
            root.addSubview(stage)
            group.addSubview(stage)
            let layers = stage.layer?.sublayers ?? []
            #expect(!layers.isEmpty)
            let image = MeadowPainter.image(width: 264, height: 380, scale: 1, night: false)
            for layer in layers { layer.contents = image }
            stage.removeFromSuperview()
            #expect(!stage.isRunning)
            #expect(preview.brain.suspended)
            #expect(layers.allSatisfy { $0.contents == nil })
        }
        #expect(preview.stage == nil)
    }

    @Test func theMeadowDrawsAtAnySize() {
        for night in [false, true] {
            let image = MeadowPainter.image(width: 264, height: 380, scale: 2, night: night)
            #expect(image?.width == 528 && image?.height == 760)
        }
        #expect(MeadowPainter.image(width: 0, height: 100, scale: 2, night: false) == nil)
    }

    @Test func linksAreTheOnesInTheReadme() {
        #expect(StudioLink.allCases.map(\.url.absoluteString) == [
            "https://github.com/aryan-astra/Moss", "https://getmoss.pages.dev/", "https://buymeacoffee.com/ryanlovescaffeine",
        ])
    }

    @Test func everyActionHasAButton() {
        #expect(Set(TrickBar.tricks) == Set(PetAction.allCases))
    }
}
