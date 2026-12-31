# 📸 PhotoBooth Pro — Dual-Screen DSLR Operator Suite

**PhotoBooth Pro** is a fast, standalone Windows WPF application built specifically for professional photo booth operators using DSLR cameras (Nikon, Canon, Sony, and more via `CameraControl.Devices`).

---

## ✨ Features Built

1. **Dual-Screen Architecture**:
   - **Screen 1 (Operator Console)**: Primary monitor control center with live preview, camera exposure settings (ISO, Shutter, Aperture, White Balance), guest registration inputs, instant/countdown triggers, and printer controls.
   - **Screen 2 (Guest Screen)**: Fullscreen guest-facing screen on the secondary monitor (or windowed on single-monitor setups) featuring real-time 30fps live preview, event/sponsor branding banner, giant countdown numbers (3-2-1-SMILE! 📸), shutter flash effect, and post-capture review.

2. **DSLR Hardware Control**:
   - Direct USB/PTP driver communication with Nikon, Canon (EDSDK), Sony, etc.
   - Real-time controls for **ISO**, **Shutter Speed**, **Aperture (f-stop)**, **White Balance**, and **Autofocus (AF)**.
   - Shutter triggers with configurable delay (1s, 2s, 3s, 5s, 10s) or instant capture.

3. **Guest Registration & End-of-Event WhatsApp Dispatch**:
   - Captures **Guest Name** and **WhatsApp Number** before each session.
   - Saves all records and photo paths to `Captures/session_guests.json`.
   - **End of Event Window**: Displays a clean table of all attendees with photo thumbnails, capture timestamps, and sent status.
   - **One-Click WhatsApp Send**: Clicking *"Send on WhatsApp"* automatically copies the high-resolution framed photo to the Windows Clipboard and opens the pre-filled `https://wa.me/{number}?text={message}` link. The operator simply pastes (`Ctrl+V`) and hits send!
   - **Export to CSV**: Export attendee phone lists and timestamps for event organizers.

4. **Frame Overlay Compositor**:
   - Automatically composites the captured photo with transparent PNG overlays / sponsor frames from the `Overlays/` folder.
   - Saves both original raw photo (`raw_*.jpg`) and finished framed photo (`photo_*_framed.jpg`).
   - Generates fast thumbnails (`thumb_*.jpg`).

5. **Instant Photo Printing**:
   - Direct Windows printing using `System.Drawing.Printing.PrintDocument`.
   - Compatible with dye-sublimation photo printers (DNP, Citizen, HiTi, Canon Selphy) and standard desktop photo printers.
   - Supports auto-print upon capture or manual print button.

---

## 🚀 How to Run

1. Connect your DSLR to your PC via USB and power it on.
2. Double-click `D:\pb\PhotoBoothPro\start.bat` (or run `D:\pb\PhotoBoothPro\bin\Release\PhotoBoothPro.exe`).
3. If two monitors are connected, the Guest Window will automatically position itself full-screen on the secondary display.

## 🛠️ Recompilation

To recompile at any time:
```cmd
D:\pb\PhotoBoothPro\build.bat
```
Uses the native Windows .NET Framework MSBuild engine (`v4.0.30319`) without needing full Visual Studio installations.
