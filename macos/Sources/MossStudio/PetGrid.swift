import MossCore

/// Which pets the picker shows, and where the arrow keys go.
struct PetGrid: Equatable {
    struct Group: Equatable, Identifiable {
        let id: String
        let title: String
        let pets: [PetInfo]
    }

    enum Move { case left, right, up, down }

    let groups: [Group]
    let columns: Int

    init(search: String, columns: Int) {
        let words = search.split(whereSeparator: \.isWhitespace)
        groups = PetCatalog.groups.compactMap { group in
            // Every word has to match the name, the id or the group, in any order.
            let pets = group.pets.filter { pet in
                words.allSatisfy { word in
                    [pet.label, pet.id, group.title].contains { $0.localizedStandardContains(word) }
                }
            }
            return pets.isEmpty ? nil : Group(id: group.id, title: group.title, pets: pets)
        }
        self.columns = max(1, columns)
    }

    var count: Int { groups.reduce(0) { $0 + $1.pets.count } }

    func contains(_ pet: String) -> Bool {
        groups.contains { group in group.pets.contains { $0.id == pet } }
    }

    /// Nil at an edge. With no pet to start from, the first one.
    func move(_ move: Move, from pet: String) -> String? {
        let rows = groups.flatMap { group in
            stride(from: 0, to: group.pets.count, by: columns).map { start in
                group.pets[start..<min(start + columns, group.pets.count)].map(\.id)
            }
        }
        guard let row = rows.firstIndex(where: { $0.contains(pet) }), let column = rows[row].firstIndex(of: pet) else {
            return rows.first?.first
        }
        switch move {
        case .left: return column > 0 ? rows[row][column - 1] : row > 0 ? rows[row - 1].last : nil
        case .right: return column + 1 < rows[row].count ? rows[row][column + 1] : row + 1 < rows.count ? rows[row + 1][0] : nil
        case .up: return row > 0 ? rows[row - 1][min(column, rows[row - 1].count - 1)] : nil
        case .down: return row + 1 < rows.count ? rows[row + 1][min(column, rows[row + 1].count - 1)] : nil
        }
    }
}
