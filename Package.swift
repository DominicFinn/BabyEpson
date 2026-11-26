// swift-tools-version: 6.0
// The Mac app. build.sh compiles it with `swift build` and wraps it, and the babyepson
// command line tool from cli/, into BabyEpson.app.

import PackageDescription

let package = Package(
    name: "BabyEpson",
    platforms: [.macOS(.v14)],
    targets: [
        .executableTarget(
            name: "BabyEpson",
            path: "app",
            exclude: ["Info.plist", "icon"]
        ),
    ]
)
