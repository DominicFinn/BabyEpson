import Foundation

/// Raw values are the babyepson tool's --format values.
enum FileFormat: String, CaseIterable, Identifiable {
    case pdf, jpeg

    var id: Self { self }

    var title: LocalizedStringResource {
        switch self {
        case .pdf: "PDF"
        case .jpeg: "JPEG"
        }
    }
}
