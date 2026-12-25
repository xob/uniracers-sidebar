# Uniracers Sidebar

Watch P1's inputs, speed, boost and stunt payouts in a resizable window beside BizHawk. Play normally or step through a movie one frame at a time. The sidebar reads the emulator's current state. It never sends input, writes memory, changes movie data or loads states.

[**Download the latest release**](https://github.com/xob/uniracers-sidebar/releases/latest) for BizHawk 2.11.1 on Windows.

| Dragster · race | Bowl · stunt |
| --- | --- |
| ![Speed, boost and drain on Dragster](https://raw.githubusercontent.com/xob/uniracers-sidebar/main/race.png) | ![Delayed point payments on Bowl](https://raw.githubusercontent.com/xob/uniracers-sidebar/main/stunt.png) |

## Install

1. Download **UniracersSidebar-BizHawk-2.11.1.zip** from the release assets. Close BizHawk, extract the ZIP and copy **UniracersSidebar.dll** into the **ExternalTools** folder next to `EmuHawk.exe`. The DLL contains everything the sidebar needs beyond BizHawk.
2. Open **Uniracers (USA)** in BizHawk **2.11.1** for Windows. Use the **BSNESv115+** SNES core. Supply your own game.
3. Choose **Tools → External Tools → Uniracers Sidebar**. Check the source of the DLL before accepting BizHawk's first-run trust prompt.
4. Move or resize the sidebar as desired. Give the emulator or TAStudio focus for input and hotkeys. Close the sidebar to stop it.

The sidebar opens only for the US release (SHA-1 `CB249CF7301BDD985E6FE4BC4C942BF4F86D7D83`). Closing the game or switching to a different ROM closes the sidebar. Reopen it from **External Tools** after loading Uniracers again.

The sidebar reads the title logo, menu lettering and palettes from the loaded cartridge through BizHawk's `CARTROM` memory domain. It keeps the artwork in memory, so you can open it mid-race without visiting the title screen. The controller and logo appear on menus. The full panel appears at the countdown and keeps its 4:9 proportions as you resize it.

## Reading the panel

- **Red marks** show P1 buttons during live play and movie playback.
- **Movie frame** and its divider appear only when a TAStudio or BK2 movie is active. The number is the zero-based input row that produced the picture. At TAStudio state 101, for example, the panel shows row 100. Before the first input it shows a dash.
- **Speed** is horizontal speed in either direction. The white tick marks the camera's 512 limit. **Screen X** measures position relative to the camera. Yellow warns of fast boost drain. An orange arrow points to a rider beyond an edge.
- **Boost** shows stored boost in cyan. Purple shows the nominal boost still queued. The bar fills at 6,144, while the numbers keep counting. Races show measured drain per frame. Stunt tracks show the waiting message count.
- **Current** follows the jump in progress. **Last stunt** flashes when the game queues an award. Read `Tt2FR4TZ` as Tabletop, two Flips, Roll, four Twists and Z-Flip. `H` is a separate Headbounce.
- **Boost paid** or **Points** follows the landing currently being paid, which can precede the latest landing. Cyan highlights the active component. Purple entries are waiting. Points reflect actual score changes after decay.

## Pausing and seeking

Pause or frame advance as usual. Repainting the same frame keeps the readings and flash timing fixed. During playback the sidebar remembers up to 2,048 consecutive frames for backward steps. Opening it mid-run or seeking outside that history still shows the current gauges and queue. Drain needs two consecutive readings. Earlier landing groups and payments cannot be recovered from a single state. To inspect a particular payout, start playback before the landing.

## Build from source

The source folder is self-contained. Use a .NET SDK and the .NET Framework 4.8 targeting pack. From this folder, point `BizHawkDir` at the directory containing `EmuHawk.exe`.

```powershell
dotnet build UniracersSidebar.csproj -c Release -p:BizHawkDir="C:\BizHawk"
dotnet run --project tests -c Release -p:BizHawkDir="C:\BizHawk"
```

The plugin is `bin\Release\net48\UniracersSidebar.dll`. To share a build, include this guide and `NintendoSpy-LICENSE.txt` alongside the DLL.

The controller artwork is the [NintendoSpy default SNES skin](https://github.com/jaburns/NintendoSpy/tree/eaa649e9ba9029fa9451585d53dd73c0170bf816/skins/snes-default) by Jeremy Burns, distributed under the [MIT license](NintendoSpy-LICENSE.txt). The plugin and release ZIP contain no game graphics, ROM, movies or emulator files.
