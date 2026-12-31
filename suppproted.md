# 📷 Supported Cameras Reference Guide — PhotoBooth Pro

PhotoBooth Pro connects directly to DSLR and Mirrorless cameras via high-speed USB tethering using native vendor SDKs and PTP/MTP protocols (`CameraControl.Devices` and Canon `EDSDK`).

---

## 🔴 Canon EOS Cameras (Native EDSDK Driver)

All Canon EOS cameras are supported natively with full Live View (30 FPS), exposure adjustment (ISO, Aperture, Shutter Speed, White Balance), autofocus triggering, and instant high-res photo transfer.

### 🌟 EOS Rebel / Consumer DSLRs (Most Popular for Photo Booths)
| Series | Supported Models |
|---|---|
| **Rebel T8 / T7 / T6 Series** | Rebel T8i (850D, Kiss X10i), Rebel T7i (800D, Kiss X9i), Rebel T7 (2000D, 1500D, Kiss X90), Rebel T6i (750D, Kiss X8i), Rebel T6s (760D, 8000D), Rebel T6 (1300D, Kiss X80) |
| **Rebel T5 / T4 / T3 Series** | Rebel T5i (700D, Kiss X7i), Rebel T5 (1200D, Kiss X70), Rebel T4i (650D, Kiss X6i), Rebel T3i (600D, Kiss X5), Rebel T3 (1100D, Kiss X50), Rebel T2i (550D, Kiss X4), Rebel T1i (500D, Kiss X3) |
| **Rebel SL Compact Series** | Rebel SL3 (250D, 200D II, Kiss X10), Rebel SL2 (200D, Kiss X9), Rebel SL1 (100D, Kiss X7) |
| **Budget / 4-Digit Series** | EOS 4000D, EOS 3000D, EOS 1000D (Rebel XS), EOS 450D (Rebel XSi), EOS 400D (Rebel XTi) |

### 🏆 EOS Pro & Mid-Range DSLRs
| Series | Supported Models |
|---|---|
| **Full-Frame 5D / 6D** | EOS 5D Mark IV, EOS 5D Mark III, EOS 5D Mark II, EOS 5DS, EOS 5DS R, EOS 6D Mark II, EOS 6D |
| **APS-C 7D / XXD Series** | EOS 7D Mark II, EOS 7D, EOS 90D, EOS 80D, EOS 77D, EOS 70D, EOS 60D, EOS 50D, EOS 40D |
| **Flagship 1D Series** | EOS-1D X Mark III, EOS-1D X Mark II, EOS-1D X, EOS-1D Mark IV, EOS-1D Mark III, EOS-1Ds Mark III |

### ⚡ EOS R & M Mirrorless Series
| Series | Supported Models |
|---|---|
| **EOS R Full-Frame & APS-C** | EOS R3, EOS R5, EOS R5 C, EOS R6, EOS R6 Mark II, EOS R7, EOS R8, EOS R10, EOS R50, EOS R100, EOS R, EOS RP |
| **EOS M Series** | EOS M6 Mark II, EOS M50 Mark II, EOS M50, EOS M200 |

### 📸 PowerShot Series (with Remote Capture)
- Canon PowerShot G7 X Mark III, PowerShot G5 X Mark II, PowerShot SX70 HS

---

## 🟡 Nikon Cameras (Native MTP / PTP Driver)

PhotoBooth Pro interfaces directly with Nikon firmware over USB MTP. Supports exposure readout, full Live View preview, auto-focus triggering, and rapid capture download.

### ⚡ Nikon Z Mirrorless Series
| Series | Supported Models |
|---|---|
| **Pro Full-Frame Z** | Nikon Z 9, Nikon Z 8, Nikon Z 7 II, Nikon Z 7, Nikon Z 6 II, Nikon Z 6, Nikon Z 5 |
| **DX / Creator Z** | Nikon Z 50, Nikon Z 30, Nikon Z fc |

### 🏆 Nikon Pro & Full-Frame DSLRs (FX)
| Series | Supported Models |
|---|---|
| **D800 / D700 Series** | Nikon D850, Nikon D810, Nikon D810A, Nikon D800, Nikon D800E, Nikon D780, Nikon D750, Nikon D700, Nikon D610, Nikon D600, Nikon Df |
| **Single-Digit Flagships** | Nikon D6, Nikon D5, Nikon D4S, Nikon D4, Nikon D3X, Nikon D3S, Nikon D3 |

### 🎯 Nikon Enthusiast & Consumer DSLRs (DX)
| Series | Supported Models |
|---|---|
| **D7000 / D500 Series** | Nikon D500, Nikon D7500, Nikon D7200, Nikon D7100, Nikon D7000, Nikon D300S, Nikon D300 |
| **D5000 Series** | Nikon D5600, Nikon D5500, Nikon D5300, Nikon D5200, Nikon D5100, Nikon D5000 |
| **D3000 Series** | Nikon D3500, Nikon D3400, Nikon D3300, Nikon D3200 |
| **Classic Series** | Nikon D90, Nikon D80, Nikon D70s, Nikon D70, Nikon D60, Nikon D50, Nikon D40X, Nikon D40, Nikon D200 |
| **Nikon 1 & Coolpix** | Nikon 1 V1, V2, V3, J1, J2, J3, J4, J5; Coolpix L830, L840, P7700, P7800, S9900 |

---

## 🔵 Sony Alpha & Mirrorless Cameras (PC Remote / USB MTP / WiFi)

Supported via Sony Remote Protocol and USB tethering:
- **Full-Frame Alpha (a7 / a9 / a1)**:
  - Sony Alpha 1, Alpha 9 II, Alpha 9
  - Sony Alpha 7R V, 7R IV, 7R III, 7R II, 7R
  - Sony Alpha 7 IV, 7 III, 7 II, 7
  - Sony Alpha 7S III, 7S II, 7S
  - Sony Alpha 7C, 7C II, 7CR
- **APS-C Alpha (a6000 Series)**:
  - Sony Alpha 6700, 6600, 6500, 6400, 6300, 6100, 6000, 5100, 5000
  - Sony ZV-E10, ZV-1, RX100 IV / V / VI / VII

---

## 🟣 Other Supported Brands & Protocols
- **Pentax**: K-5, K-5 II, K-3, K-50, K-70 (in PTP connection mode)
- **Olympus**: OM-D E-M1, E-M5 (models supporting USB tethering)
- **Generic PTP / MTP**: Standard digital still cameras supporting the USB Still Image Capture / PTP Class.

---

## ⚙️ Recommended Camera Setup for Photo Booth Operators

To achieve maximum reliability and zero lag during live events:

1. **Camera Mode Dial**: Set to **Manual (`M`)**. This locks consistent exposure between shots without unwanted automatic exposure shifts caused by flash units or guest clothing.
2. **Auto Power Off / Sleep Timer**: Set to **Disable / OFF** in your camera menu so the camera never goes into sleep mode between sessions.
3. **USB Mode**:
   - For **Canon**: Set to standard PC Connect / EOS Utility mode (default on almost all EOS bodies).
   - For **Nikon**: Connect via USB directly (MTP is enabled automatically).
   - For **Sony**: Set USB Connection in settings to **PC Remote**.
4. **Lens Focus**:
   - Set the lens switch to **AF** (Autofocus) if you want the app's *🎯 AF* button to trigger focus.
   - For stationary booths with backdrop lighting, set to **MF** (Manual Focus) pre-focused on the sweet spot at `f/5.6 - f/8` for instantaneous zero-delay shutter response.
5. **Image Quality**:
   - Select **JPEG Fine** or **JPEG Normal** (or **RAW + Small JPEG**) for fast transfer over USB (under 1 second transfer time).
