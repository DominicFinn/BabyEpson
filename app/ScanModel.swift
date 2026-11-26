import AppKit
import Observation

/// Runs the bundled babyepson command line tool, which does the actual scanning, and keeps
/// track of what it's up to for the window. The tool runs as its own process, so nothing
/// here waits on the network or the printer on the main thread.
@MainActor
@Observable
final class ScanModel {
    private static let helperURL = Bundle.main.bundleURL.appending(path: "Contents/Helpers/babyepson")
    private static let lastScannerKey = "scanner"

    private(set) var scanners: [FoundScanner] = []
    var selectedScannerID: FoundScanner.ID?
    private(set) var searching = false
    private(set) var scanning = false
    private(set) var status = ""
    private(set) var failed = false

    @ObservationIgnored private var helper: Process?
    @ObservationIgnored private var quitWhenDone = false

    var busy: Bool { searching || scanning }
    var canScan: Bool { !busy && selectedScanner != nil }

    private var selectedScanner: FoundScanner? {
        scanners.first { $0.id == selectedScannerID }
    }

    func findScanners() async {
        guard !busy else { return }
        searching = true
        defer { searching = false }
        failed = false
        status = "Looking for scanners..."

        var found: [FoundScanner] = []
        var error: String?
        await runHelper(["--discover"]) { line in
            if let scanner = FoundScanner(discoverLine: line) {
                found.append(scanner)
            } else if line.hasPrefix("error: ") {
                error = String(line.dropFirst(7))
            }
        }

        scanners = found
        let last = UserDefaults.standard.string(forKey: Self.lastScannerKey)
        selectedScannerID = (found.first { $0.name == last } ?? found.first)?.id

        if found.isEmpty {
            failed = true
            status = error.map(sentence)
                ?? "No scanner found. Check the printer is switched on and on the same network as this Mac, then look again."
        } else {
            status = found.count == 1 ? "Ready" : "Found \(found.count) scanners"
        }
    }

    func scan(source: ScanSource, colour: ColourMode, dpi: Int, format: FileFormat) async {
        guard !busy, let scanner = selectedScanner else { return }
        scanning = true
        defer { scanning = false }
        failed = false
        status = "Starting..."
        UserDefaults.standard.set(scanner.name, forKey: Self.lastScannerKey)

        let arguments = [
            "--host", scanner.url,
            "--source", source.rawValue,
            "--colour", colour.rawValue,
            "--dpi", String(dpi),
            "--format", format.rawValue,
        ]
        var error: String?
        let code = await runHelper(arguments) { line in
            let text = line.trimmingCharacters(in: .whitespaces)
            if text.hasPrefix("error: ") {
                error = String(text.dropFirst(7))
            } else if !text.isEmpty {
                status = sentence(text)
            }
        }

        if code == 0 { return }
        failed = true
        status = code == 130 ? "Cancelled" : sentence(error ?? "The scan didn't finish")
    }

    /// The tool treats SIGTERM like Ctrl+C: it stops and deletes the job on the printer before exiting.
    func cancel() {
        guard let helper, helper.isRunning else { return }
        status = "Stopping..."
        helper.terminate()
    }

    /// Quitting mid-scan: stop the tool first, so it can end the job on the printer. The quit
    /// carries on when the tool exits, or after a few seconds if it's stuck.
    func stopThenQuit() -> NSApplication.TerminateReply {
        guard let helper, helper.isRunning else { return .terminateNow }
        quitWhenDone = true
        helper.terminate()
        Task {
            try? await Task.sleep(for: .seconds(8))
            NSApp.reply(toApplicationShouldTerminate: true)
        }
        return .terminateLater
    }

    /// Runs the tool and hands each line it prints (stdout and stderr) to onLine as it arrives.
    /// Returns the tool's exit code, or -1 if it couldn't be started.
    @discardableResult
    private func runHelper(_ arguments: [String], onLine: (String) -> Void) async -> Int32 {
        let process = Process()
        process.executableURL = Self.helperURL
        process.arguments = arguments
        let pipe = Pipe()
        process.standardOutput = pipe
        process.standardError = pipe

        let (exit, exitContinuation) = AsyncStream.makeStream(of: Int32.self)
        process.terminationHandler = { finished in
            exitContinuation.yield(finished.terminationStatus)
            exitContinuation.finish()
        }

        do {
            try process.run()
        } catch {
            onLine("error: couldn't start the scanner tool (\(error.localizedDescription))")
            return -1
        }
        helper = process
        defer {
            helper = nil
            if quitWhenDone { NSApp.reply(toApplicationShouldTerminate: true) }
        }

        do {
            for try await line in pipe.fileHandleForReading.bytes.lines {
                onLine(line)
            }
        } catch {
            // Reading stopped early. The exit code below still says how the tool got on.
        }

        for await code in exit {
            return code
        }
        return process.terminationStatus
    }

    private func sentence(_ text: String) -> String {
        text.prefix(1).uppercased() + text.dropFirst()
    }
}
