# HD2 Offline Ticket Reader (Zero Network)

Open-source, 100% offline Windows utility that obtains a temporary one-time **Helldivers 2 (`AppID 553850`)** Steamworks `AppTicket` (`ISteamUser::GetAuthSessionTicket`) and copies it to your clipboard.

* **Zero network code:** `System.Net`, `HttpClient`, sockets, and any outbound connections are completely absent from this repository.
* **No Steam credentials:** never accesses your Steam login, password, email, or Steam Guard tokens.
* **Transparent builds:** compiled via GitHub Actions on `windows-latest` directly from [`Program.cs`](Program.cs) with published `SHA-256` checksums on the [Releases](https://github.com/wembl3/hd2-ticket-offline/releases) page.

## How It Works
1. Locates `Helldivers 2\bin\steam_api64.dll` via Steam registry (`HKCU\Software\Valve\Steam`) and `libraryfolders.vdf`.
2. Calls `SteamAPI_InitFlat` / `SteamAPI_Init` and `SteamAPI_ISteamUser_GetAuthSessionTicket` (`AppID 553850`).
3. Displays the hex ticket and copies it to the clipboard so you can paste it into your order page.
4. Keep the window open while delivery starts, then click **Close & Free Steam** (`SteamAPI_Shutdown`).

## Build Locally (Windows .NET Framework 4.x)
```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /platform:x64 /target:winexe /optimize+ /out:HD2_Ticket_Offline.exe Program.cs
```
