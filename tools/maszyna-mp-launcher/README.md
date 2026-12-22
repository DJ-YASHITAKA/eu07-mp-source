# MaSzyna MP Launcher

A small cross-platform desktop launcher for the MaSzyna multiplayer client, written in C# with Avalonia (.NET 8).

It is a separate tool and does not change the game. It only:

- validates the login against an `eu07-mp-srv` server over the same WebSocket protocol the game uses, and
- starts the game with the command line options the multiplayer build already accepts:
  `--host`, `--port`, `--login`, `--pass` (optionally `-s <scenery>`).

The UI starts in English. It can be switched between **中文 / English / Polski** from the menu in the top-right corner.

## Requirements

- Windows 10/11 or Linux
- .NET 8 runtime (or publish a self-contained build)
- A MaSzyna multiplayer build of maszyna that accepts `--host / --port / --login / --pass`
- A running `eu07-mp-srv` server and a player account on it

## Build and run

```bash
dotnet restore
dotnet build -c Release
dotnet run -c Release
```

Publishing (example for Windows; use `-r linux-x64` for Linux):

```bash
dotnet publish -c Release -r win-x64 --self-contained true
```

## Usage

1. Start the server: `cd eu07-mp-srv`, then `node src/index.js` (WebSocket 42400, admin panel 5000 by default).
2. Run `MaszynaMpLauncher` and choose your MaSzyna folder (the one containing the game executable).
3. Enter the server address, port, account and password.
   - **Test login** checks the account against the server over WebSocket (then disconnects).
   - **Launch game and log in** verifies the login, then starts the newest `eu07*.exe` (or `eu07` on Linux) in the game folder with the `--host ... --port ... --login ... --pass ...` arguments.
4. In the game: `F1` shows the multiplayer Driving Aid panel, `Ctrl+T` opens room chat, `Tab` opens the map (dispatchers can operate switches/signals there).

Other options:

- **Scenery (optional)**: passed as `-s <scenery>`. Leave it blank to use `sceneryfile` from `eu07.ini` (also used for the login test).
- **Remember password**: stores the password in `maszyna-mp-launcher.json`. On Windows it is encrypted with DPAPI for the current user; on other systems it is only base64-encoded.
- **Verify login before launch**: run the WebSocket login test before starting the game.
- **Minimize launcher after launch**: the launcher stays open, minimized.
- **Start local server**: starts `eu07-mp-srv` (`node src/index.js`). Needs `ServerDir` in `maszyna-mp-launcher.json`; `NodePath` is optional and otherwise found from `PATH`. On Windows this opens a console window; elsewhere the server output goes to the launcher log.
- **Open admin panel**: opens `http://127.0.0.1:5000/` in the browser.

The launcher picks the newest `eu07*` executable in the chosen game folder. The launcher does not have to live in the game folder — the game is started with the game folder as its working directory.

## Settings

`maszyna-mp-launcher.json` is read from and written to the launcher executable's folder. It stores the connection fields, the chosen game folder, the language and the remembered password. Do not commit it.

## Files

- `MaszynaMpLauncher.csproj` — project file (Avalonia 11, .NET 8)
- `MainWindow.cs` — UI and launcher logic
- `ServerProbe.cs` — WebSocket login probe
- `LauncherSettings.cs` — settings, argument quoting, file lookup helpers
- `I18n.cs` — 中文 / English / Polski translation table
- `Program.cs`, `App.cs` — entry point and Avalonia application
- `LICENSE` — MPL-2.0

## Notes

- This is a separate launcher, not a patch to the game; it uses only the command line interface the multiplayer build already has.
- It does not install anything and does not edit `eu07.ini`.
- The game installation still needs its data, DLLs and matching shaders; the launcher does not ship any game files.
