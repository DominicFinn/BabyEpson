import SwiftUI

/// The scanner list, with a button to look for scanners again.
struct ScannerRow: View {
    @Environment(ScanModel.self) private var model

    var body: some View {
        @Bindable var model = model

        LabeledContent("Scanner:") {
            HStack {
                Picker("Scanner", selection: $model.selectedScannerID) {
                    if model.scanners.isEmpty {
                        Text(model.searching ? "Looking..." : "None found").tag(nil as FoundScanner.ID?)
                    }
                    ForEach(model.scanners) { Text($0.name).tag(Optional($0.id)) }
                }
                .labelsHidden()

                Button("Look for scanners again", systemImage: "arrow.clockwise", action: refresh)
                    .labelStyle(.iconOnly)
                    .help("Look for scanners again")
                    .disabled(model.busy)
            }
        }
    }

    private func refresh() {
        Task { await model.findScanners() }
    }
}
