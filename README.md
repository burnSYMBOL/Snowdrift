<div align="center">

<img src="docs/banner.svg" alt="Snowdrift: real snow, Christmas lights and little visitors for your screen" width="100%">

<br>

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2F7CC4?style=for-the-badge)
![macOS](https://img.shields.io/badge/macOS-Apple%20silicon%20%7C%20Intel-5B6B82?style=for-the-badge)
![Ubuntu](https://img.shields.io/badge/Ubuntu-x64%20%7C%20ARM64-D9531E?style=for-the-badge)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![MIT license](https://img.shields.io/badge/License-MIT-34A853?style=for-the-badge)

### [⬇️ Download](../../releases/latest) &nbsp;·&nbsp; [✨ Features](#-features) &nbsp;·&nbsp; [🎛️ Customize](#%EF%B8%8F-make-it-yours) &nbsp;·&nbsp; [❓ Help](#-help)

</div>

<br>

<div align="center">
<img src="docs/snow.webp" alt="Realistic snow falling over two windows with Christmas lights, settled snow and characters on top" width="92%">
<br>
<sub>Realistic mode: near flakes are brighter and faster, far ones faint and slow, and they blur as they move.</sub>
</div>

<br>

Snowdrift lets it snow over your wallpaper, your programs, your taskbar or Dock, or any mix of them. You keep working as usual: every click goes straight through.

<img src="docs/lights.svg" alt="" width="100%">

## ✨ Features

| | |
|:--|:--|
| ❄️ **Realistic snow** | Loose, uneven flakes that drift on the same air, with depth, light and motion blur |
| 🍁 **More than snow** | Autumn leaves that tumble and settle, glowing fireflies, and rain |
| 🌦️ **Match my weather** | Falls what's falling outside, as heavily and as windy |
| 🎄 **Christmas lights** | A string along the top of every window, in six color sets and four patterns |
| ☃️ **Visitors** | A snowman, a reindeer and Santa pop up behind your windows and wave |
| 🏔️ **Settling snow** | Piles up on your windows, on the taskbar, or both. Drag a window to shake it off |
| 🖥️ **You choose where** | Wallpaper, programs and taskbar, each on its own, on every screen or just one |
| 💾 **Your own presets** | Save any look under a name and bring it back with one click |
| 🎮 **Out of the way** | Hides during full-screen games and videos, and can stay out of screenshots |

<div align="center">
<table>
<tr>
<td width="50%"><img src="docs/leaves.webp" alt="Autumn leaves falling over two windows"></td>
<td width="50%"><img src="docs/fireflies.webp" alt="Fireflies glowing in the evening over two windows"></td>
</tr>
<tr>
<td align="center"><b>🍁 Autumn leaves</b></td>
<td align="center"><b>✨ Fireflies</b></td>
</tr>
</table>
</div>

<img src="docs/lights.svg" alt="" width="100%">

## 📦 Get it

Go to the **[latest release](../../releases/latest)** and pick yours:

| | File |
|:--|:--|
| 🪟 **Windows 10 and 11** | `Snowdrift-Windows-Setup-x64.exe` |
| 🪟 Windows on Snapdragon | `Snowdrift-Windows-Setup-ARM64.exe` |
| 🎒 Windows, nothing installed | `Snowdrift-Windows-Portable-x64.zip` or `-ARM64.zip` |
| 🍎 **Mac with Apple silicon** (M1 and later) | `Snowdrift-Mac-Apple-Silicon.dmg` |
| 🍎 **Mac with Intel** | `Snowdrift-Mac-Intel.dmg` |
| 🐧 **Ubuntu** | `Snowdrift-Ubuntu-amd64.deb`, or `-arm64.deb` |
| 🎒 Linux, nothing installed | `Snowdrift-Ubuntu-Portable-amd64.tar.gz`, or `-arm64` |

<details>
<summary><b>The first start</b></summary>
<br>

Snowdrift isn't signed, so your computer asks first.

- **Windows:** choose **More info**, then **Run anyway**.
- **Mac:** drag Snowdrift to Applications and open it once. Then go to **System Settings > Privacy & Security** and choose **Open Anyway**.
- **Ubuntu:** `sudo apt install ./Snowdrift-Ubuntu-amd64.deb`

</details>

<details>
<summary><b>What works where</b></summary>
<br>

| | Windows | Mac | Ubuntu |
|:--|:-:|:-:|:-:|
| Snow, leaves, fireflies, rain, weather | ✅ | ✅ | ✅ |
| Lights, snow and visitors on windows | ✅ | ✅ | ✅ on X11, one extra step on Wayland |
| Snow over the taskbar or Dock | ✅ | ✅ | ✅ |
| Pause shortcut | ✅ | ✅ | |
| Stay out of screenshots | ✅ | | |

On Ubuntu with Wayland, programs can't see each other's windows. Snowdrift offers a small GNOME helper for that, under **Windows** in its settings.

</details>

> [!TIP]
> <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd> (<kbd>Control</kbd> + <kbd>Option</kbd> + <kbd>F9</kbd> on a Mac) pauses everything from any program. The snowflake by the clock opens the settings.

## 🪶 Light on your computer

A whole frame of snow, lights and characters goes to the graphics card in one small batch, using Direct3D on Windows, Metal on a Mac and OpenGL on Linux. Between frames Snowdrift sleeps, and its settings window only takes up memory while it's open.

## 🎛️ Make it yours

<details>
<summary><b>What falls</b></summary>
<br>

- Snow in 15 designs, or your own picture
- Smallest and largest size, colors, visibility, a soft outline, twinkle
- Realistic mode with adjustable motion blur
- Snow, leaves, fireflies and rain each remember their own look

</details>

<details>
<summary><b>Movement</b></summary>
<br>

Amount, speed, wind, gusts, sway and spin. Flakes can also move away from the mouse.

</details>

<details>
<summary><b>Windows: lights, settling and visitors</b></summary>
<br>

- Lights: colors, pattern, glow, above the window or over its title bar
- Bulbs: size, height, the space between them, how far the wire dips, and the gap above the window
- Settling: on windows, on the taskbar or bottom of the screen, and how high
- Visitors: who comes, where, how often and how big

</details>

<details>
<summary><b>Quick looks and your own presets</b></summary>
<br>

`Real snow` `Classic` `Gentle` `Blizzard` `Big crystals` `Golden night` `Color party`

**Save this look…** keeps your own under a name.

</details>

## ❓ Help

<details>
<summary><b>I see nothing, or a black screen</b></summary>
<br>

On Windows, pause with <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd>, open the settings, and switch on **Program > Compatible drawing**. On every system, the bottom of the **Program** page says where the log is.

</details>

<details>
<summary><b>Snow goes behind the Start menu</b></summary>
<br>

Windows keeps the Start menu and notifications above every normal program.

</details>

<details>
<summary><b>What does it send to the internet?</b></summary>
<br>

Nothing, unless you use **Match my weather**. Then the name of the town you search for, and its position, go to [Open-Meteo](https://open-meteo.com/).

</details>

<details>
<summary><b>How do I remove it?</b></summary>
<br>

Windows: **Settings > Apps > Snowdrift > Uninstall**. Mac: quit it and move it to the Trash. Ubuntu: `sudo apt remove snowdrift`. Portable: quit it and delete its folder.

</details>

## 🛠️ Build it

```bash
bash check.sh   # tests, and pictures in dist/checks
bash build.sh   # everything for Windows and Linux, and on a Mac the Mac apps too, in dist/
```

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Python 3, on Windows, macOS or Linux.

```mermaid
flowchart LR
    A[Settings window<br>Avalonia] --> B[Snow engine]
    W[Weather<br>Open-Meteo] --> B
    B --> C[Falling snow, leaves,<br>fireflies, rain]
    B --> D[Lights, piles<br>and visitors]
    C --> E[Click-through windows<br>Direct3D, Metal or OpenGL]
    D --> E
```

## 🙏 Thanks

[Avalonia](https://avaloniaui.net/), [SkiaSharp](https://github.com/mono/SkiaSharp) and [Vortice](https://github.com/amerkoleci/Vortice.Windows) (MIT), the [Inter](https://rsms.me/inter/) font (OFL), and weather data by [Open-Meteo](https://open-meteo.com/) (CC BY 4.0). Snowdrift itself is under the [MIT license](LICENSE).

<div align="center">
<br>
<img src="docs/lights.svg" alt="" width="70%">
<br>
<sub>Made for cold evenings and warm desks.</sub>
</div>
