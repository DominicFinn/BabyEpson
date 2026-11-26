import Foundation

/// Where to scan from. Raw values are the babyepson tool's --source values.
enum ScanSource: String, CaseIterable, Identifiable {
    case auto, flatbed, feeder, duplex

    var id: Self { self }

    var title: LocalizedStringResource {
        switch self {
        case .auto: "Feeder if it has paper, otherwise glass"
        case .flatbed: "Glass"
        case .feeder: "Feeder"
        case .duplex: "Feeder, both sides"
        }
    }
}
