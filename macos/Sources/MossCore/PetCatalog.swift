public struct PetInfo: Identifiable, Hashable, Sendable {
    public let id: String
    public let label: String
    public let kind: String
}

/// The same pets, groups and labels as getmoss. Settings always store the id.
public enum PetCatalog {
    public typealias Group = (id: String, title: String, pets: [PetInfo])

    public static let defaultPet = "moss"

    private static let originals: [Group] = [
        ("cats", "Cats", pets("midnight snorlax soot persian sphynx bengal ragdoll munchkin shorthair bobtail fold")),
        ("dogs", "Dogs", pets("pip spitz collie terrier pug dachshund retriever")),
        ("birds", "Birds", pets("ducky ayush puck waffle skipper lark")),
        ("wild", "Wild", pets("tiger lion wolf capybara maple ember boba")),
        ("small", "Small", pets("moss clover inky pipkin bramble hermit frog axolotl hamster")),
    ]

    // Preserve the original roster order while keeping related pets together in Studio.
    private static let visitors: [(group: String, pet: PetInfo)] = [
        ("birds", PetInfo(id: "quire", label: "Quire", kind: "Paper crane")),
        ("small", PetInfo(id: "vesper", label: "Vesper", kind: "Garden moth")),
        ("small", PetInfo(id: "nib", label: "Nib", kind: "Harvest mouse")),
        ("wild", PetInfo(id: "tamar", label: "Tamar", kind: "Coati")),
        ("wild", PetInfo(id: "possum", label: "Possum", kind: "Possum")),
        ("wild", PetInfo(id: "otter", label: "Otter", kind: "Otter")),
        ("small", PetInfo(id: "bao", label: "Bao", kind: "Sesame burger bun")),
        ("small", PetInfo(id: "clippy", label: "Clippy", kind: "Paper clip")),
        ("small", PetInfo(id: "dot", label: "The Dot", kind: "Red ball")),
        ("small", PetInfo(id: "merlin", label: "Merlin", kind: "Wizard")),
        ("dogs", PetInfo(id: "rocky", label: "Rocky", kind: "Puppy")),
        ("small", PetInfo(id: "f1", label: "F1", kind: "Robot")),
    ]

    public static let all = originals.flatMap(\.pets) + visitors.map(\.pet)
    public static let groups: [Group] = originals.map { group in
        (group.id, group.title, group.pets + visitors.filter { $0.group == group.id }.map(\.pet))
    }

    private static let byID = Dictionary(uniqueKeysWithValues: all.map { ($0.id, $0) })

    public static func info(_ id: String) -> PetInfo? { byID[id] }

    private static let labels = [
        "shorthair": "British Shorthair", "bobtail": "Japanese Bobtail", "fold": "Scottish Fold",
        "collie": "Border Collie", "terrier": "Jack Russell", "hermit": "Hermit Crab",
        "retriever": "Golden Retriever", "hamster": "Golden Hamster",
    ]

    private static let kinds = [
        "midnight": "Black cat", "soot": "Black cat", "moss": "Woodland bean", "inky": "Octopus",
        "clover": "Rabbit", "puck": "Penguin", "waffle": "Duck", "skipper": "Pilot duck",
        "maple": "Bear", "ember": "Fox", "boba": "Panda", "ayush": "Canary",
        "pipkin": "Field mouse", "bramble": "Hedgehog",
    ]

    private static func pets(_ ids: String) -> [PetInfo] {
        ids.split(separator: " ").map(String.init).map {
            let label = labels[$0] ?? $0.prefix(1).uppercased() + $0.dropFirst()
            return PetInfo(id: $0, label: label, kind: kinds[$0] ?? label)
        }
    }
}
