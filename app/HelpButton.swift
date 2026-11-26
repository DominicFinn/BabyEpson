import SwiftUI

/// The Help menu item. It's a view so it can reach openWindow from the environment.
struct HelpButton: View {
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        Button("BabyEpson Help", action: showHelp)
    }

    private func showHelp() {
        openWindow(id: "help")
    }
}
