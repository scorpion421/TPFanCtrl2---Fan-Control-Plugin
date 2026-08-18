# FanControl.ThinkPad

A high-performance, crash-free Rem0o/FanControl plugin for Lenovo ThinkPad laptops (Single-Fan and Dual-Fan models, including ThinkPad P15 Gen 1, P53, Z13, Z16, X1, T14/T16, etc.).

## Features

- **Full ThinkPad EC Temperature Monitoring**:
  - Live CPU, GPU, APS, CRD, Battery, PCI, Power, and BUS sensor readings directly from the Embedded Controller.
- **Dual-Fan & Single-Fan RPM Tachometers**:
  - Live Fan 1 RPM (CPU) and Fan 2 RPM (GPU) sensors.
- **Precision Fan Control**:
  - Control Master Dual-Fan or individual Fan 1 and Fan 2 directly from FanControl's curve editor (0%–100%).
  - Automatically maps percentages to ThinkPad EC Levels (Level 0 Off, Levels 1–7 Hardware Max).
  - Safe Reset / Fallback: automatically returns control to ThinkPad BIOS mode (0x80) on exit or disable.
- **Modern .NET Multi-Targeting**:
  - Supports .NET 10.0 (`net10.0-windows`) for FanControl v270+, .NET 8.0 (`net8.0-windows`), and .NET Framework 4.8 (`net48`).
- **Windows 11 Kernel-Mode Safe**:
  - Native integration with PawnIO (LpcACPIEC), eliminating legacy driver crashes (BSODs) and fully compatible with Windows 11 Kernel Mode Heap Protection & HVCI.
- **Safe Fallback**:
  - Virtual simulation / mock mode when running on non-ThinkPad devices or testing without drivers.

## Installation

1. Copy `FanControl.ThinkPad.dll` into the `Plugins/` folder inside your [FanControl](https://github.com/Rem0o/FanControl.Releases) directory (`C:\Program Files (x86)\FanControl\Plugins\`).
2. Launch FanControl as Administrator.
3. The ThinkPad temperature, RPM, and Control cards will automatically appear in your FanControl dashboard.

## Dual-Fan Setup and Unhiding Cards in FanControl

On dual-fan ThinkPads (such as P15, P53, Z16, etc.), the plugin provides three separate control cards:
- **ThinkPad Fan Control (Master)**: Synchronously controls both CPU and GPU fans.
- **ThinkPad Fan 1 (CPU)**: Controls the CPU fan individually.
- **ThinkPad Fan 2 (GPU)**: Controls the GPU fan individually.

**Note on Hidden Cards**: By default, FanControl may place newly detected individual fan cards (`Fan 1` and `Fan 2`) into the hidden cards view. To display them:
1. Click the three-dots menu (`...`) in the top-right corner of FanControl.
2. Select **"Show hidden cards"**.
3. Click the eye / unhide icon on **ThinkPad Fan 1 (CPU)** and **ThinkPad Fan 2 (GPU)** to keep them permanently visible on your dashboard.
