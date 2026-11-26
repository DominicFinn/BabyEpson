// Draws the app icon: a small flatbed scanner with a page in its feeder.
// Usage: swift app/icon/make-icon.swift <output.iconset>, then iconutil -c icns <output.iconset>

import AppKit

let output = URL(fileURLWithPath: CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "AppIcon.iconset")
try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)

func colour(_ hex: UInt32) -> NSColor {
    NSColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255, green: CGFloat((hex >> 8) & 0xFF) / 255,
            blue: CGFloat(hex & 0xFF) / 255, alpha: 1)
}

func roundedRect(_ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ r: CGFloat) -> NSBezierPath {
    NSBezierPath(roundedRect: NSRect(x: x, y: y, width: w, height: h), xRadius: r, yRadius: r)
}

// Drawn on a 1024 grid, origin bottom left, with the standard macOS icon margin.
func draw() {
    let tile = roundedRect(100, 100, 824, 824, 185)
    NSGradient(starting: colour(0xA6D8FF), ending: colour(0xD9C4FF))!.draw(in: tile, angle: -90)

    // Page in the feeder, behind the lid.
    NSGraphicsContext.saveGraphicsState()
    let shadow = NSShadow()
    shadow.shadowColor = NSColor.black.withAlphaComponent(0.18)
    shadow.shadowBlurRadius = 24
    shadow.shadowOffset = NSSize(width: 0, height: -8)
    shadow.set()
    NSColor.white.setFill()
    roundedRect(338, 500, 348, 310, 18).fill()
    NSGraphicsContext.restoreGraphicsState()

    colour(0xC9D3E6).setFill()
    for (i, width) in [260.0, 220, 260, 160].enumerated() {
        roundedRect(382, 740 - CGFloat(i) * 48, width, 18, 9).fill()
    }

    // Scanner body.
    NSGraphicsContext.saveGraphicsState()
    shadow.shadowBlurRadius = 36
    shadow.shadowOffset = NSSize(width: 0, height: -14)
    shadow.set()
    NSColor.white.setFill()
    roundedRect(190, 230, 644, 300, 64).fill()
    NSGraphicsContext.restoreGraphicsState()

    // Lid.
    colour(0x3B4668).setFill()
    roundedRect(178, 488, 668, 72, 36).fill()

    // Scan light, with a glow.
    NSGraphicsContext.saveGraphicsState()
    let glow = NSShadow()
    glow.shadowColor = colour(0x4FF0D8)
    glow.shadowBlurRadius = 40
    glow.set()
    colour(0x4FF0D8).setFill()
    roundedRect(262, 372, 500, 34, 17).fill()
    NSGraphicsContext.restoreGraphicsState()

    // Power light.
    colour(0x7BD88F).setFill()
    NSBezierPath(ovalIn: NSRect(x: 732, y: 286, width: 34, height: 34)).fill()
}

let sizes: [(name: String, pixels: Int)] = [
    ("icon_16x16", 16), ("icon_16x16@2x", 32), ("icon_32x32", 32), ("icon_32x32@2x", 64),
    ("icon_128x128", 128), ("icon_128x128@2x", 256), ("icon_256x256", 256), ("icon_256x256@2x", 512),
    ("icon_512x512", 512), ("icon_512x512@2x", 1024),
]

for (name, pixels) in sizes {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels,
                               bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                               colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    let scale = CGFloat(pixels) / 1024
    NSGraphicsContext.current!.cgContext.scaleBy(x: scale, y: scale)
    draw()
    NSGraphicsContext.restoreGraphicsState()
    try rep.representation(using: .png, properties: [:])!.write(to: output.appending(path: "\(name).png"))
}
