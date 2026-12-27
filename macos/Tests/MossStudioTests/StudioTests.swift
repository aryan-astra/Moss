import MossCore
import SwiftUI
import Testing
@testable import MossStudio

@MainActor
struct StudioTests {
    @Test func colorsSurviveTheTripThroughSwiftUI() {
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
