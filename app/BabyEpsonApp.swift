import SwiftUI

@main
struct BabyEpsonApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate

    var body: some Scene {
        Window("BabyEpson", id: "main") {
            ContentView()
                .environment(appDelegate.model)
        }
        .windowResizability(.contentSize)
        .commands {
            CommandGroup(replacing: .newItem) {}
            CommandGroup(replacing: .help) {
                HelpButton()
            }
        }

        Window("BabyEpson Help", id: "help") {
            HelpView()
        }
        .windowResizability(.contentSize)
    }
}
