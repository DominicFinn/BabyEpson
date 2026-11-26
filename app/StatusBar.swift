import SwiftUI

/// What the scanner is doing, with the Scan and Cancel buttons.
struct StatusBar: View {
    @Environment(ScanModel.self) private var model
    let scan: () async -> Void

    var body: some View {
        HStack {
            if model.busy {
                ProgressView()
                    .controlSize(.small)
            }

            Group {
                if model.failed {
                    Label(model.status, systemImage: "exclamationmark.triangle.fill")
                        .foregroundStyle(.red)
                } else {
                    Text(model.status)
                        .foregroundStyle(.secondary)
                }
            }
            .fixedSize(horizontal: false, vertical: true)
            .textSelection(.enabled)

            Spacer()

            if model.scanning {
                Button("Cancel", action: model.cancel)
                    .keyboardShortcut(.cancelAction)
            }

            Button("Scan", action: startScan)
                .keyboardShortcut(.defaultAction)
                .disabled(!model.canScan)
        }
    }

    private func startScan() {
        Task { await scan() }
    }
}
