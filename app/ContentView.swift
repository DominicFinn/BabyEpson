import SwiftUI

struct ContentView: View {
    private static let resolutions = [100, 200, 300, 600]

    @Environment(ScanModel.self) private var model
    @AppStorage("source") private var source = ScanSource.auto
    @AppStorage("colour") private var colour = ColourMode.colour
    @AppStorage("dpi") private var dpi = 300
    @AppStorage("format") private var format = FileFormat.pdf

    var body: some View {
        VStack(alignment: .leading) {
            Form {
                ScannerRow()

                Picker("Scan from:", selection: $source) {
                    ForEach(ScanSource.allCases) { Text($0.title).tag($0) }
                }

                Picker("Colour:", selection: $colour) {
                    ForEach(ColourMode.allCases) { Text($0.title).tag($0) }
                }

                Picker("Resolution:", selection: $dpi) {
                    ForEach(Self.resolutions, id: \.self) { Text("\($0) dpi").tag($0) }
                }

                Picker("Format:", selection: $format) {
                    ForEach(FileFormat.allCases) { Text($0.title).tag($0) }
                }
                .pickerStyle(.segmented)
                .fixedSize()
            }
            .disabled(model.scanning)

            StatusBar(scan: scan)
                .padding(.top)

            Text("Scans are saved to your Downloads folder and opened in Preview.")
                .font(.caption)
                .foregroundStyle(.secondary)
                .padding(.top, 4)
        }
        .padding()
        .frame(width: 440)
        .task { await model.findScanners() }
    }

    private func scan() async {
        await model.scan(source: source, colour: colour, dpi: dpi, format: format)
    }
}
