# TPFanCtrl2 & FanControl.ThinkPad <img src="fancontrol/res/app.ico" alt="App Icon" width="30"/>

A complete suite for **Lenovo ThinkPad** fan speed control and hardware temperature monitoring on **Windows 10 & 11** (Single-Fan and Dual-Fan systems).

---

## 🌟 Choose Your Tool

This repository provides two complementary solutions for ThinkPad fan control:

| Feature | 🚀 [FanControl.ThinkPad Plugin](#-fancontrolthinkpad-plugin-recommended) | 🎛️ [TPFanControl 2 Standalone](#%EF%B8%8F-tpfancontrol-2-standalone-c) |
|---|---|---|
| **Interface** | Modern UI inside [Rem0o/FanControl](https://github.com/Rem0o/FanControl.Releases) | Classic standalone Windows tray application |
| **Fan Curves** | Advanced custom curves, graphs, sensor mixing | INI-based step thresholds & smart mode profiles |
| **Driver System** | Built-in signed **PawnIO** (Zero driver install needed) | TVicPort driver |
| **Windows 11 Compatibility** | 100% Crash-Free (HVCI & Kernel-Mode Heap Protection safe) | Compatible with TVicPort installed |
| **Framework** | .NET 10.0 / .NET 8.0 / .NET Framework 4.8 | Native C++ (Win32) |
| **Dual-Fan Support** | Independent CPU & GPU fan control + Master mode | Automatic dual-fan sync & manual levels |

---

## 🚀 FanControl.ThinkPad Plugin (Recommended)

A high-performance, crash-free plugin for **[Rem0o/FanControl](https://github.com/Rem0o/FanControl.Releases)**.

### ✨ Features
- **Direct Embedded Controller Monitoring**:
  - Live temperature readings: **CPU, GPU, APS, CRD, Battery, BUS, PCI, and Power**.
- **Dual-Fan RPM Tachometers**:
  - Real-time Fan 1 (CPU) and Fan 2 (GPU) speed monitoring.
- **Hardware-Level Fan Control**:
  - Control Master Fan, Fan 1, or Fan 2 directly from FanControl's curve editor (0%–100%).
  - Automatically maps percentages to ThinkPad EC Levels (Level 0 Off, Levels 1–7 Hardware Max).
  - Safe Reset / Fallback: automatically returns control to ThinkPad BIOS mode (`0x80`) on exit.
- **Windows 11 Kernel-Mode Safe**:
  - Native integration with **PawnIO** (`LpcACPIEC`), eliminating legacy driver BSODs (Kernel-Mode Heap Corruption) and fully compatible with Core Isolation / Memory Integrity (HVCI).
- **Multi-Targeting**:
  - **.NET 10.0** (`net10.0-windows` for FanControl v270+)
  - **.NET 8.0** (`net8.0-windows`)
  - **.NET Framework 4.8** (`net48`)

### 📦 Installation
1. Download the latest release from the [Releases](https://github.com/scorpion421/TPFanCtrl2---Fan-Control-Plugin/releases) page:
   - `FanControl.ThinkPad-net10.zip` (for latest FanControl v270+)
   - `FanControl.ThinkPad-net8.zip` (for FanControl .NET 8)
   - `FanControl.ThinkPad-net48.zip` (for legacy .NET 4.8)
2. Extract and copy `FanControl.ThinkPad.dll` into your FanControl plugins directory:
   ```
   C:\Program Files (x86)\FanControl\Plugins\
   ```
3. Start FanControl as Administrator.
4. All ThinkPad sensors and control cards will appear automatically on your dashboard!

### 🛠️ Building the Plugin
```powershell
cd FanControl.ThinkPad
dotnet build -c Release
```

---

## 🎛️ TPFanControl 2 Standalone (C++)

A standalone dual-fan fork of the classic [TPFanControl](https://github.com/ThinkPad-Forum/TPFanControl), based on [byrnes' dual-fan mod](https://github.com/byrnes/TPFanControl).

<p align="center">
  <img src="fancontrol/res/TPFC2.png" alt="TPFanControl2 Interface" width="700"/>
</p>

### Requirements
- **Administrator privileges** are required to read/write Embedded Controller ports.
- **TVicPort driver** or original TPFanControl driver installation.
- Windows 10 or Windows 11.

### Configuration (`TPFanControl.ini`)
The behavior of the application is controlled via `TPFanControl.ini` placed in the same folder as `fancontrol.exe`:
- **Cycle**: Temperature polling interval (in seconds).
- **IconCycle**: Tray icon update interval.
- **Level / Level2**: Temperature thresholds for Smart Mode fan speeds.
- **ManFanDef**: Default manual fan level.
- **Active**: Initial operation mode (0 = Bios, 1 = Smart, 2 = Manual).

### Manual Fan Speed Levels

| Level | Normal Mode | Advanced / Hex Mode |
|---|---|---|
| **0** | Fan Off | 0 - Off |
| **1** | ~30% RPM | 50 - 40% |
| **2** | ~40% RPM | 60 - 60% |
| **3** | ~45% RPM | 70 - 100% |
| **4** | ~50% RPM | 80 - 100% |
| **5** | ~60% RPM | |
| **6** | ~65% RPM | |
| **7** | ~65%–100% RPM (Max BIOS Level) | |
| **64 / 0x40** | Disengaged / Ultra-High RPM | |
| **128 / 0x80**| BIOS Automatic Control | |

### 🛠️ Building Standalone TPFanControl 2
- Requires **Microsoft Visual Studio 2022** (C++ Desktop Development).
- Open `fancontrol.sln`.
- Build with configuration: `Release` `Win32`.

---

## 💻 Tested & Confirmed Devices

- **ThinkPad P-Series**: P15 Gen 1, P53, P50, P16 Gen 1 AMD, P1 Gen 7
- **ThinkPad T-Series**: T16 Gen 1 AMD, T14, T480/T490
- **ThinkPad X-Series**: X1 Carbon Gen 12, X230T
- **ThinkPad Z-Series**: Z13, Z16 Gen 1, Z16 Gen 2

---

## 📄 License & Disclaimer

This project is released into the public domain under the [Unlicense](http://unlicense.org/).

> The software is provided "as is", without warranty of any kind, express or implied. Use at your own risk.
