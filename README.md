# BabyEpson

Epson Scan without the awful bloatware.

BabyEpson is part of the League Against Awful Printer Software (LAAPS).

![The BabyEpson window, with an Epson WF-2950 selected and ready to scan](docs/screenshot.png)

BabyEpson is a small Mac app for scanning from a network printer. Choose where to scan from, press Scan, and the scan lands in your Downloads folder and opens in Preview. There's no driver to install, no account, no background service and no updater.

It talks to the printer directly over eSCL, the protocol behind AirScan and Mopria Scan, so it should work with most network printers from the last ten years, not just Epson ones. It's built and tested against an Epson WF-2950.

## Install

You need macOS 14 or later, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Xcode or its command line tools (`xcode-select --install`).

```
git clone https://github.com/DominicFinn/BabyEpson.git
cd BabyEpson
./build.sh --install
```

That builds `BabyEpson.app` and copies it to Applications. The first time you open it, macOS asks whether BabyEpson can find devices on your local network, and the first time you scan, whether it can use your Downloads folder. Say yes to both.

If you have an Apple Development certificate, `build.sh` signs the app with it so macOS remembers those answers when you rebuild. Otherwise it signs it ad hoc, and macOS may ask again after each build.

## Scanning

Put a page on the glass, or a stack of pages in the document feeder, and press Scan. With "Feeder if it has paper, otherwise glass" selected, BabyEpson works out which one you mean.

- A scan from the glass saves as one file, named like `scan-20261126-211500.pdf`.
- A scan from the feeder saves one file per page: `scan-20261126-211500-001.pdf`, `-002.pdf` and so on.
- Cancel stops the scan and tells the printer, so it's ready for the next one.

Help > BabyEpson Help covers the same in the app.

## Ending scan jobs properly

Each scan is a job on the printer, and the job has to be deleted when you're done with it. The WF-2950 keeps a glass scan's job open after handing over the page, and turns away every new scan until the job is deleted. Software that doesn't delete it leaves the printer stuck, and switching it off and on is the quickest way out.

BabyEpson deletes the job after every scan, when a scan fails, and when you cancel or quit part way through. If it finds a job that something else left open, it clears that before starting a new one.

## The command line tool

The app is a window over `babyepson`, a command line tool that does the scanning. It's inside the app, and works on its own too:

```
ln -s /Applications/BabyEpson.app/Contents/Helpers/babyepson ~/.local/bin/babyepson

babyepson                              # scan: from the feeder if it has paper, otherwise the glass
babyepson --caps                       # show what the scanner supports
babyepson --colour grey --dpi 200 --format jpeg
babyepson -o ~/Desktop/receipt --no-open
```

Use any folder on your `PATH` in place of `~/.local/bin`.

With no address it looks for a scanner on the network, and uses it if there's only one. To skip that, give the printer's address: `babyepson EPSON0E31D7.local` or `babyepson --host 192.168.1.50`.

| Option | Values |
|---|---|
| `--source` | `auto` (default), `flatbed`, `feeder`, `duplex` |
| `--dpi` | default 300, rounded to the nearest the scanner offers |
| `--colour` | `colour` (default), `grey`, `bw` |
| `--format` | `pdf` (default), `jpeg` |
| `--size` | `a4` (default), `letter`, `max` |
| `-o`, `--out` | file name, default `~/Downloads/scan-<date>-<time>` |
| `--no-open` | don't open the scan in Preview |
| `--discover` | list scanners on the network |
| `--caps` | show what the scanner supports |
| `--debug` | show the XML going back and forth |

`babyepson --help` lists the rest.

## How it works

1. An mDNS query for `_uscan._tcp` and `_uscans._tcp` finds the printer.
2. `GET /eSCL/ScannerCapabilities` gets the sizes, resolutions, colour modes and formats it supports.
3. `GET /eSCL/ScannerStatus` shows whether the feeder has paper in it.
4. `POST /eSCL/ScanJobs` with the scan settings starts the job. The printer replies with the job's address.
5. `GET {job}/NextDocument` collects each page, until it returns 404. The glass only has one.
6. `DELETE {job}` ends the job.

Printers use self-signed certificates, so the tool accepts whatever certificate the printer's address presents. It only ever talks to that one address.

The app (`app/`) is SwiftUI. The command line tool (`cli/`) is C# with no packages, compiled to a native binary with .NET's Native AOT, so you don't need .NET installed to run either of them.

## Building and testing

```
dotnet test tests                      # unit tests for the eSCL parsing, discovery and options
dotnet run --project cli -- --caps     # run the tool from source
swift build                            # build the app on its own
./build.sh                             # build BabyEpson.app into build/
```

## Licence

MIT. See [LICENSE](LICENSE).
