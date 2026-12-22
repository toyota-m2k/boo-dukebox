# DukeBox

**English** | [日本語](README.ja.md)

DukeBox is a jukebox server app runs on Windows that serves the media files on your PC (videos, music, and photos) to your home LAN over HTTP / HTTPS.
Register a folder and DukeBox detects the files in it automatically, so client apps on phones and tablets can list and play them.

> [!WARNING]
> DukeBox has no authentication. Use it only on a trusted home LAN, and do not expose its ports to the internet.

## Features

- **Automatic registration by folder watching** — DukeBox scans the registered folders periodically (every minute by default) and picks up added, updated, and deleted files. Subfolders can be scanned recursively.
- **Channels** — Folders are grouped into "channels", and clients can filter by channel.
- **HTTP / HTTPS streaming** — Video and audio support Range requests, so clients can seek. HTTP and HTTPS can be enabled at the same time.
- **Self-signed certificate generation** — You can create the PFX file for HTTPS inside the app.
- **Server advertising over mDNS** — DukeBox advertises itself on the LAN as a `_booapi._tcp` service, so compatible clients can find the server without typing an IP address.
- **Pairing by QR code** — DukeBox shows a QR code containing the host, port, and certificate fingerprint. Scan it with a [client](#clients) such as BooDroid to register the server.
- **Optimization for streaming** — When a file is registered, MP4 / MP3 files are converted to Fast Start (metadata moved to the head of the file), and photos are converted to JPEGs of a size suited to streaming. The original files are not modified; the converted files are stored in the app's data folder.
- **Video re-encoding** — You can convert a video with a chosen resolution, frame rate, bitrate, and codec (H.264 / H.265). FFmpeg can be used as well as the encoder built into Windows.
- **Media management** — You can edit the name, rating (5 levels), and mark (Star / Flag / Heart), and filter by channel, type, rating, mark, date range, and text. Ratings and other attributes can also be changed from clients.

### Supported file formats

| Type | Extensions |
|---|---|
| Video | `.mp4` |
| Audio | `.mp3` |
| Photo | `.jpg` `.jpeg` `.png` |

## Requirements

- Windows 10 version 1809 (build 17763) or later / Windows 11
- x64 / x86 / ARM64

The .NET runtime and the Windows App SDK are bundled with the app, so you do not need to install them separately.

## Installation

Download one of the following from [Releases](https://github.com/toyota-m2k/boo-dukebox/releases) and install it.

| Format | File | Notes |
|---|---|---|
| MSI | `DukeBox-<version>-<arch>.msi` | Regular installer |
| MSIX | `DukeBox_<version>_<arch>.zip` | For sideloading. Extract it and run the bundled `Install.ps1` (installs the certificate and the package) |

If Windows Firewall asks for confirmation when you start the server for the first time, allow communication on private networks.

## Usage

### 1. Register media sources

The settings page opens when you start the app.

1. Add a channel with `+` under **Channel**.
2. Select the channel, then add the folders you want to serve with `+` under **Folder**, or drag them from File Explorer onto the folder list. Choose whether to scan subfolders for each folder.

Alternatively, drag folders onto the channel list to create a channel named after each folder and add the folder to it. Existing channel names cannot be reused this way.

### 2. Configure the server

| Item | Description | Default |
|---|---|---|
| HTTP / Port | Serve over HTTP, and its port number | 3030 |
| HTTPS / Port | Serve over HTTPS, and its port number | 3031 |
| mDNS Advertise | Advertise the server on the LAN over mDNS | - |
| Server Name | The server name shown to clients | DukeBox |
| Auto Start | Start the server automatically when the app starts | Off |

If you enable HTTPS, specify the certificate in **PFX File Path** and **PFX Password**.
If you do not have a certificate, you can create a self-signed one from **Generate...** (specify the CN, DNS names, IP addresses, and validity period).

### 3. Start the server

Press **Start Server** to start the server and switch to the media list page.

- The QR button at the top right shows the pairing QR code.
- Double-click a cell in the list, or choose **Properties** from the context menu, to edit the name, rating, mark, and other properties in a dialog.
- The context menu also lets you convert a video (Convert), play a file in its associated app (Play), and show it in Explorer (Open in Explorer).
- The server log is shown on the right side of the page.
- **Stop Server** returns to the settings page.

### Using FFmpeg (optional)

To use FFmpeg for video conversion, specify the location of `ffmpeg.exe` in **Setup FFMpeg Path** on the settings page (an FFmpeg on your PATH can also be used).
FFmpeg is not bundled with DukeBox.

## Clients

DukeBox provides a BooTube-compatible REST API. The following player apps can use it.

| App | Platform | Description |
|---|---|---|
| [ButlerDeck](https://github.com/toyota-m2k/boo-win) | Windows | Player app for Windows. Includes simple editing of DukeBox's source videos |
| [BooDroid](https://github.com/toyota-m2k/boodroid) | Android | Player app for Android |
| [BooTauri2](https://github.com/toyota-m2k/boo-tauri2) | Windows / Mac / iOS / Android | Cross-platform player (experimental) |

[BooTube](https://github.com/toyota-m2k/ytplayer) is another server app based on the same protocol. It shares videos obtained from YouTube on your home LAN (it is an experimental implementation, so it has no installer).

You can check that the server is reachable by opening `http://<IP address of the PC>:3030/nop` in a browser.

### API overview

| Method | Path | Description |
|---|---|---|
| GET | `/nop` | Connectivity check |
| GET | `/capability` | Server capability information |
| GET | `/categories` | List of channels |
| GET | `/marks` | List of marks |
| GET | `/ratings` | List of ratings |
| GET | `/list` | List of media |
| GET | `/check?date=<ms>` | Check for media registered after the given time |
| GET | `/video?id=<id>` `/audio?id=<id>` `/photo?id=<id>` `/item?id=<id>` | Get the media itself (video and audio support Range) |
| GET / PUT | `/chapter` | Get / update chapters |
| GET / PUT | `/reputation` | Get / update the rating and mark |
| PUT | `/props` | Update the name, label, rating, and mark |
| GET / PUT | `/current` | Get / set the item selected in the server window |

`/list` accepts the following query parameters for filtering.

| Parameter | Description |
|---|---|
| `c` | Channel name |
| `r` | Minimum rating |
| `m` | Marks (multiple values separated by `.`) |
| `f` | Types (a combination of `v`: video / `a`: audio / `p`: photo) |
| `t` | Search text for the name and label |

Responses are JSON.

## Where data is stored

The database (`DukeBox.db`) and the files converted for streaming (the `Conv` folder) are stored in the following location.

| Installation format | Location |
|---|---|
| MSI | `%LOCALAPPDATA%\DukeBox` |
| MSIX | The package's local data folder |

Settings, including the PFX password, are stored in this database in plain text.

## Building

### Prerequisites

- Visual Studio 2026 (with the "WinUI application development" workload)
- .NET 10 SDK

### Steps

DukeBox references the shared library [win-boo-lib](https://github.com/toyota-m2k/win-boo-lib) as a Git submodule, so clone the repository together with its submodules.

```powershell
git clone --recurse-submodules https://github.com/toyota-m2k/boo-dukebox.git
```

If you have already cloned it and the submodule is empty, run the following.

```powershell
git submodule update --init
```

Open `DukeBox.slnx` in Visual Studio, set `DukeBox` as the startup project, then build and run.

### Creating installers

The scripts in the `installer` folder create the distribution packages. The output goes to `installer\out`.

| Script | Description |
|---|---|
| `make-all.ps1` | Runs the version update, MSIX creation, and MSI creation in one go |
| `update-version.ps1` | Bumps the version in `Package.appxmanifest` and applies it to `DukeBox.csproj` |
| `make-package.ps1` | Creates the MSIX package for sideloading (ZIP) |
| `make-msi.ps1` | Creates the MSI installer (uses WiX Toolset v5, and installs it automatically if missing) |

```powershell
.\installer\make-all.ps1                # x64
.\installer\make-all.ps1 -Arch arm64    # ARM64
.\installer\make-all.ps1 -SyncOnly      # Build without bumping the version
```

Signing the MSIX package requires the certificate specified by `PackageCertificateThumbprint` in `DukeBox.csproj`. To build in your own environment, replace it with the thumbprint of your own certificate.

## Project structure

```plaintext
DukeBox/                The app (WinUI 3)
├─ DB/                  Database (SQLite / Entity Framework Core)
├─ DI/                  Services (HTTP server, DB, settings, scanning, etc.)
├─ model/               Model interfaces
├─ scanner/             Folder scanning and metadata retrieval
└─ view/                Pages, dialogs, and view models
UnitTests/              Unit tests
external/win-boo-lib/   Shared library (submodule)
installer/              MSI / MSIX build scripts
```

### Main libraries

- [Windows App SDK](https://github.com/microsoft/WindowsAppSDK) (WinUI 3)
- [Entity Framework Core](https://github.com/dotnet/efcore) (SQLite)
- [ReactiveProperty](https://github.com/runceel/ReactiveProperty)
- [WinUI.TableView](https://github.com/w-ahmad/WinUI.TableView)
- [QRCoder](https://github.com/Shane32/QRCoder)

## License

DukeBox is released under the [GNU General Public License v3.0](LICENSE).
