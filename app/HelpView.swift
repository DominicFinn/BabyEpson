import SwiftUI

struct HelpView: View {
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Image(nsImage: NSApplication.shared.applicationIconImage)
                    .resizable()
                    .frame(width: 64, height: 64)
                    .accessibilityHidden(true)
                VStack(alignment: .leading) {
                    Text("BabyEpson")
                        .font(.title)
                        .bold()
                    Text("Epson Scan without the awful bloatware.")
                }
            }

            Text("Part of the League Against Awful Printer Software (LAAPS).")

            Text("""
                Put a page on the glass, or a stack of pages in the document feeder, and press Scan. \
                BabyEpson saves the scan to your Downloads folder and opens it in Preview. \
                Feeder scans save one file per page.
                """)

            Text("It works with any printer that supports AirScan or Mopria Scan (eSCL), not just Epson ones.")

            Text("""
                If your printer isn't found, check it's switched on and on the same network as this Mac, \
                then press the refresh button next to the scanner list. If macOS asks whether BabyEpson \
                can find devices on your local network, say yes.
                """)

            if let repo = URL(string: "https://github.com/DominicFinn/BabyEpson") {
                Link("BabyEpson on GitHub", destination: repo)
            }
        }
        .fixedSize(horizontal: false, vertical: true)
        .padding()
        .frame(width: 420)
    }
}
