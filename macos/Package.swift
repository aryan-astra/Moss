// swift-tools-version: 6.2
import PackageDescription

let package = Package(
    name: "Moss",
    platforms: [.macOS(.v14)],
    products: [.executable(name: "Moss", targets: ["Moss"])],
    targets: [
        .target(name: "MossCore"),
        .target(name: "MossArt", dependencies: ["MossCore"]),
        .target(name: "MossStudio", dependencies: ["MossCore", "MossArt"]),
        .executableTarget(name: "Moss", dependencies: ["MossCore", "MossArt", "MossStudio"]),
        .testTarget(name: "MossCoreTests", dependencies: ["MossCore"]),
        .testTarget(name: "MossArtTests", dependencies: ["MossArt", "MossCore"]),
        .testTarget(name: "MossStudioTests", dependencies: ["MossStudio", "MossArt", "MossCore"]),
        .testTarget(name: "MossAppTests", dependencies: ["Moss", "MossCore"]),
    ],
    swiftLanguageModes: [.v6]
)
