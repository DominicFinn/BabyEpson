import AppKit

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    let model = ScanModel()

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { true }

    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        model.stopThenQuit()
    }
}
