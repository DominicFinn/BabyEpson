# escl-scan

Scan from a network printer over eSCL (the protocol behind AirScan and Mopria Scan). No Epson software needed. Plain .NET, no packages.

Built and tested against the capabilities of an Epson WF-2950.

## Run

```
dotnet run -- --caps                 # find the scanner and show what it supports
dotnet run                           # scan: feeder if it has paper in it, otherwise the glass
dotnet run -- -o ~/Desktop/receipt   # choose the file name
dotnet run -- --colour grey --dpi 200 --format jpeg
```

Skip discovery by giving the address: `dotnet run -- EPSON0E31D7.local`

To use it as a normal command:

```
dotnet publish -c Release -o ~/.local/escl-scan
alias scan="~/.local/escl-scan/escl-scan"
```

## Options

| Option | Values |
|---|---|
| `--source` | `auto` (default), `flatbed`, `feeder`, `duplex` |
| `--dpi` | default 300; snaps to the nearest one the scanner offers |
| `--colour` | `colour` (default), `grey`, `bw` |
| `--format` | `pdf` (default), `jpeg` |
| `--size` | `a4` (default), `letter`, `max` |
| `-o`, `--out` | file name, default `scan-<date>-<time>` |
| `--discover` | list scanners on the network |
| `--debug` | show the XML going back and forth |

Feeder jobs save one file per page (`name-001.pdf`, `name-002.pdf`, ...).

## How it works

1. mDNS query for `_uscan._tcp` / `_uscans._tcp` to find the printer.
2. `GET /eSCL/ScannerCapabilities` for sizes, resolutions, colour modes and formats.
3. `GET /eSCL/ScannerStatus` to see if the feeder has paper.
4. `POST /eSCL/ScanJobs` with the scan settings XML; the printer returns the job URL in `Location`.
5. `GET {job}/NextDocument` until it returns 404, saving each page.

The printer uses a self-signed certificate, so the client accepts whatever certificate the scanner address presents.
