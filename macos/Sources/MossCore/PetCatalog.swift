public struct PetInfo: Identifiable, Hashable, Sendable {
    public let id: String
    public let label: String
}

/// The same pets, groups and labels as getmoss. Settings always store the id.
public enum PetCatalog {
    public typealias Group = (id: String, title: String, pets: [PetInfo])

    public static let groups: [Group] = [
        ("cats", "Cats", pets("midnight snorlax soot persian sphynx bengal ragdoll munchkin shorthair bobtail fold")),
        ("dogs", "Dogs", pets("pip spitz collie terrier pug dachshund retriever")),
        ("birds", "Birds", pets("ducky ayush puck waffle skipper lark")),
        ("wild", "Wild", pets("tiger lion wolf capybara maple ember boba")),
        ("small", "Small", pets("moss clover inky pipkin bramble hermit frog axolotl hamster")),
    ]

    public static let all = groups.flatMap(\.pets)

    private static let byID = Dictionary(uniqueKeysWithValues: all.map { ($0.id, $0) })

    public static func info(_ id: String) -> PetInfo? { byID[id] }

    private static let labels = [
        "shorthair": "British Shorthair", "bobtail": "Japanese Bobtail", "fold": "Scottish Fold",
        "collie": "Border Collie", "terrier": "Jack Russell", "hermit": "Hermit Crab",
        "retriever": "Golden Retriever", "hamster": "Golden Hamster",
    ]

    private static func pets(_ ids: String) -> [PetInfo] {
        ids.split(separator: " ").map(String.init).map {
            PetInfo(id: $0, label: labels[$0] ?? $0.prefix(1).uppercased() + $0.dropFirst())
        }
    }
}
