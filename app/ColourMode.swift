import Foundation

/// Raw values are the babyepson tool's --colour values.
enum ColourMode: String, CaseIterable, Identifiable {
    case colour, grey, bw

    var id: Self { self }

    var title: LocalizedStringResource {
        switch self {
        case .colour: "Colour"
        case .grey: "Greyscale"
        case .bw: "Black and white"
        }
    }
}
