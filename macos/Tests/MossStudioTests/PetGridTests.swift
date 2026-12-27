import MossCore
import Testing
@testable import MossStudio

struct PetGridTests {
    private func ids(_ search: String) -> [String] {
        PetGrid(search: search, columns: 3).groups.flatMap { $0.pets.map(\.id) }
    }

    @Test func showsEveryPetOnce() {
        #expect(ids("") == PetCatalog.all.map(\.id))
        #expect(PetGrid(search: "  ", columns: 3).count == 40)
    }

    @Test func searchesNamesIdsAndGroups() {
        #expect(ids("BRITISH") == ["shorthair"])
        #expect(ids("golden") == ["retriever", "hamster"])
        #expect(ids("birds") == PetCatalog.groups[2].pets.map(\.id))
        #expect(ids("fold cat") == ["fold"])
        #expect(ids("zebra").isEmpty)
    }

    @Test func arrowsFollowTheRows() {
        // Eleven cats in threes, so the last row is short and dogs start below it.
        let grid = PetGrid(search: "", columns: 3)
        #expect(grid.move(.right, from: "midnight") == "snorlax")
        #expect(grid.move(.right, from: "soot") == "persian")
        #expect(grid.move(.down, from: "midnight") == "persian")
        #expect(grid.move(.down, from: "shorthair") == "fold")
        #expect(grid.move(.right, from: "fold") == "pip")
        #expect(grid.move(.left, from: "pip") == "fold")
        #expect(grid.move(.left, from: "midnight") == nil)
        #expect(grid.move(.up, from: "snorlax") == nil)
        #expect(grid.move(.down, from: "hamster") == nil)
    }

    @Test func arrowsReachEveryPet() {
        let grid = PetGrid(search: "", columns: 3)
        var seen = ["midnight"]
        while let next = grid.move(.right, from: seen.last!) { seen.append(next) }
        #expect(seen == PetCatalog.all.map(\.id))
    }

    @Test func startsAtTheFirstMatchWhenTheChosenPetIsFilteredOut() {
        let dogs = PetGrid(search: "dogs", columns: 3)
        #expect(!dogs.contains("midnight"))
        #expect(dogs.contains("pip"))
        #expect(dogs.move(.down, from: "midnight") == "pip")
        #expect(PetGrid(search: "zebra", columns: 3).move(.down, from: "midnight") == nil)
    }
}
