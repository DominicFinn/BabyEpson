/// A scanner the babyepson tool found on the network. The URL is what it takes as --host.
struct FoundScanner: Identifiable, Hashable {
    let name: String
    let url: String

    var id: String { url }

    /// Reads one line of `babyepson --discover` output: the model name, a tab, then the URL.
    init?(discoverLine line: String) {
        let parts = line.split(separator: "\t", maxSplits: 1)
        guard parts.count == 2 else { return nil }
        name = String(parts[0])
        url = String(parts[1])
    }
}
