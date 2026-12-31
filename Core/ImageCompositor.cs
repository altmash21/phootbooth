using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using PhotoBoothPro.Models;

namespace PhotoBoothPro.Core
{
    public static class ImageCompositor
    {
        public static readonly string[] AvailablePresets = new string[]
        {
            "None (Original)",
            "iPhone Natural Pop",
            "Warm Golden Glow",
            "Crisp Editorial",
            "Soft Pastel",
            "Film Kodak Portra",
            "Vintage Matte",
            "B&W Classic",
            "B&W Soft Portrait"
        };

        public static string ProcessPhoto(string rawPhotoPath, string overlayPath, string outputFolder, string guestId, string presetName = null, double targetAspect = 0, string logoPath = null, string darkLogoPath = null, IList<LogoEntry> logos = null, int wbWarmth = 0)
        {
            if (!File.Exists(rawPhotoPath)) return rawPhotoPath;

            string framedFileName = string.Format("photo_{0}_framed.jpg", guestId);
            string framedFilePath = Path.Combine(outputFolder, framedFileName);

            try
            {
                using (var rawImage = Image.FromFile(rawPhotoPath))
                {
                    int srcX = 0;
                    int srcY = 0;
                    int srcW = rawImage.Width;
                    int srcH = rawImage.Height;

                    if (targetAspect > 0.05)
                    {
                        double srcAspect = (double)rawImage.Width / rawImage.Height;
                        if (srcAspect > targetAspect)
                        {
                            srcH = rawImage.Height;
                            srcW = Math.Max(1, (int)Math.Round(srcH * targetAspect));
                            srcX = (rawImage.Width - srcW) / 2;
                            srcY = 0;
                        }
                        else if (srcAspect < targetAspect)
                        {
                            srcW = rawImage.Width;
                            srcH = Math.Max(1, (int)Math.Round(srcW / targetAspect));
                            srcX = 0;
                            srcY = (rawImage.Height - srcH) / 2;
                        }
                    }

                    // Create canvas with final (full or cropped) dimensions
                    using (var bitmap = new Bitmap(srcW, srcH, PixelFormat.Format24bppRgb))
                    {
                        using (var graphics = Graphics.FromImage(bitmap))
                        {
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.SmoothingMode = SmoothingMode.HighQuality;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.CompositingQuality = CompositingQuality.HighQuality;

                            // Draw original (or center-cropped) photo
                            graphics.DrawImage(
                                rawImage,
                                new Rectangle(0, 0, srcW, srcH),
                                new Rectangle(srcX, srcY, srcW, srcH),
                                GraphicsUnit.Pixel);
                        }

                        // Apply color/tone preset & WB warmth before overlay so frame/logo stays color-accurate
                        if ((!string.IsNullOrEmpty(presetName) && presetName != "None (Original)") || wbWarmth != 0)
                        {
                            ApplyPreset(bitmap, presetName, wbWarmth);
                        }

                        // Draw overlay frame if provided and exists, and measure its border thickness so logos stay inside
                        bool hasFrame = !string.IsNullOrWhiteSpace(overlayPath) && File.Exists(overlayPath);
                        double frameBottomPct = 0;
                        double frameRightPct = 0;

                        if (hasFrame)
                        {
                            using (var graphics = Graphics.FromImage(bitmap))
                            using (var overlayImage = Image.FromFile(overlayPath))
                            {
                                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                graphics.SmoothingMode = SmoothingMode.HighQuality;
                                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                graphics.CompositingQuality = CompositingQuality.HighQuality;
                                graphics.DrawImage(overlayImage, 0, 0, srcW, srcH);

                                MeasureFrameBorder(overlayImage, out frameBottomPct, out frameRightPct);
                            }
                        }

                        // Stamp brand/event logos in bottom-right row (leaving space for frame if present)
                        var logoList = new List<LogoEntry>();
                        if (logos != null && logos.Count > 0)
                        {
                            logoList.AddRange(logos);
                        }
                        else if (!string.IsNullOrWhiteSpace(logoPath) || !string.IsNullOrWhiteSpace(darkLogoPath))
                        {
                            logoList.Add(new LogoEntry { WhiteLogoPath = logoPath, BlackLogoPath = darkLogoPath });
                        }

                        if (logoList.Count > 0)
                        {
                            int baseMargin = Math.Max(20, (int)(Math.Min(srcW, srcH) * 0.03));
                            int marginRight = baseMargin;
                            int marginBottom = baseMargin;

                            if (hasFrame)
                            {
                                int detectedRight = (int)(srcW * (frameRightPct > 0 ? frameRightPct : 0.05));
                                int detectedBottom = (int)(srcH * (frameBottomPct > 0 ? frameBottomPct : 0.06));
                                marginRight = Math.Max((int)(srcW * 0.05), detectedRight + baseMargin);
                                marginBottom = Math.Max((int)(srcH * 0.06), detectedBottom + baseMargin);
                            }

                            int gap = Math.Max(14, (int)(srcW * 0.02));
                            int maxLogoW = Math.Max(40, (int)(srcW * 0.16));
                            int maxLogoH = Math.Max(40, (int)(srcH * 0.11));
                            int cursorRight = srcW - marginRight;

                            using (var graphics = Graphics.FromImage(bitmap))
                            {
                                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                graphics.SmoothingMode = SmoothingMode.HighQuality;
                                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                graphics.CompositingQuality = CompositingQuality.HighQuality;

                                for (int i = logoList.Count - 1; i >= 0; i--)
                                {
                                    var entry = logoList[i];
                                    bool hasWhite = !string.IsNullOrWhiteSpace(entry.WhiteLogoPath) && File.Exists(entry.WhiteLogoPath);
                                    bool hasBlack = !string.IsNullOrWhiteSpace(entry.BlackLogoPath) && File.Exists(entry.BlackLogoPath);
                                    if (!hasWhite && !hasBlack) continue;

                                    string measurePath = hasWhite ? entry.WhiteLogoPath : entry.BlackLogoPath;
                                    int logoW, logoH;
                                    using (var sizeProbe = Image.FromFile(measurePath))
                                    {
                                        float ratio = Math.Min((float)maxLogoW / sizeProbe.Width, (float)maxLogoH / sizeProbe.Height);
                                        logoW = Math.Max(1, (int)(sizeProbe.Width * ratio));
                                        logoH = Math.Max(1, (int)(sizeProbe.Height * ratio));
                                    }

                                    int posX = cursorRight - logoW;
                                    int posY = srcH - logoH - marginBottom;
                                    if (posX < marginRight) break;

                                    string chosenLogo = measurePath;
                                    if (hasWhite && hasBlack)
                                    {
                                        double avgLuma = SampleRegionBrightness(bitmap, posX, posY, logoW, logoH);
                                        chosenLogo = avgLuma >= 135.0 ? entry.BlackLogoPath : entry.WhiteLogoPath;
                                    }

                                    using (var logoImage = Image.FromFile(chosenLogo))
                                    {
                                        graphics.DrawImage(logoImage, posX, posY, logoW, logoH);
                                    }

                                    cursorRight = posX - gap;
                                }
                            }
                        }

                        // Save as high-quality JPEG
                        var encoder = GetEncoder(ImageFormat.Jpeg);
                        var encoderParams = new EncoderParameters(1);
                        encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 95L);
                        bitmap.Save(framedFilePath, encoder, encoderParams);
                    }
                }

                // Also generate small thumbnail
                GenerateThumbnail(framedFilePath, outputFolder, guestId);

                return framedFilePath;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Compositing error: " + ex.Message);
                return rawPhotoPath;
            }
        }

        private static readonly object _lutLock = new object();
        private static string _cachedPresetName;
        private static int _cachedWbWarmth;
        private static byte[] _cachedLutR;
        private static byte[] _cachedLutG;
        private static byte[] _cachedLutB;
        private static int _cachedSatFixed;
        private static bool _cachedMono;

        private static bool TryGetPresetParams(string presetName, int wbWarmth, out byte[] lutR, out byte[] lutG, out byte[] lutB, out int satFixed, out bool monochrome)
        {
            lutR = null; lutG = null; lutB = null;
            satFixed = 256;
            monochrome = false;

            bool hasPreset = !string.IsNullOrEmpty(presetName) && presetName != "None (Original)";
            if (!hasPreset && wbWarmth == 0)
                return false;

            lock (_lutLock)
            {
                if (_cachedPresetName == (presetName ?? "") && _cachedWbWarmth == wbWarmth && _cachedLutR != null)
                {
                    lutR = _cachedLutR;
                    lutG = _cachedLutG;
                    lutB = _cachedLutB;
                    satFixed = _cachedSatFixed;
                    monochrome = _cachedMono;
                    return true;
                }

                double contrast = 1.0;
                double shadowLift = 0.0;
                double highlightRolloff = 0.0;
                double warmthR = 1.0, warmthG = 1.0, warmthB = 1.0;
                double saturation = 1.0;

                switch (presetName)
                {
                    case "iPhone Natural Pop":
                        contrast = 1.12; shadowLift = 12.0; highlightRolloff = 6.0;
                        warmthR = 1.03; warmthG = 1.01; warmthB = 0.97; saturation = 1.16;
                        break;
                    case "Warm Golden Glow":
                        contrast = 1.06; shadowLift = 16.0; highlightRolloff = 8.0;
                        warmthR = 1.07; warmthG = 1.02; warmthB = 0.92; saturation = 1.12;
                        break;
                    case "Crisp Editorial":
                        contrast = 1.20; shadowLift = 4.0; highlightRolloff = 4.0;
                        warmthR = 0.99; warmthG = 1.00; warmthB = 1.03; saturation = 1.10;
                        break;
                    case "Soft Pastel":
                        contrast = 0.94; shadowLift = 22.0; highlightRolloff = 10.0;
                        warmthR = 1.02; warmthG = 1.01; warmthB = 1.01; saturation = 0.88;
                        break;
                    case "Film Kodak Portra":
                        contrast = 1.08; shadowLift = 14.0; highlightRolloff = 10.0;
                        warmthR = 1.05; warmthG = 1.02; warmthB = 0.95; saturation = 1.10;
                        break;
                    case "Vintage Matte":
                        contrast = 0.96; shadowLift = 24.0; highlightRolloff = 12.0;
                        warmthR = 1.06; warmthG = 1.01; warmthB = 0.90; saturation = 0.85;
                        break;
                    case "B&W Classic":
                        contrast = 1.22; shadowLift = 8.0; highlightRolloff = 5.0;
                        monochrome = true;
                        break;
                    case "B&W Soft Portrait":
                        contrast = 1.06; shadowLift = 16.0; highlightRolloff = 8.0;
                        monochrome = true;
                        break;
                }

                if (wbWarmth != 0)
                {
                    warmthR *= (1.0 + wbWarmth * 0.006);
                    warmthB *= (1.0 - wbWarmth * 0.006);
                }

                lutR = BuildToneLut(contrast, shadowLift, highlightRolloff, warmthR);
                lutG = BuildToneLut(contrast, shadowLift, highlightRolloff, warmthG);
                lutB = BuildToneLut(contrast, shadowLift, highlightRolloff, warmthB);
                satFixed = (int)(saturation * 256.0);

                _cachedPresetName = presetName ?? "";
                _cachedWbWarmth = wbWarmth;
                _cachedLutR = lutR;
                _cachedLutG = lutG;
                _cachedLutB = lutB;
                _cachedSatFixed = satFixed;
                _cachedMono = monochrome;
                return true;
            }
        }

        public static void ApplyPresetToBuffer(byte[] pixels, int width, int height, int stride, int bytesPerPixel, string presetName, int wbWarmth = 0)
        {
            byte[] lutR, lutG, lutB;
            int satFixed;
            bool monochrome;
            if (!TryGetPresetParams(presetName, wbWarmth, out lutR, out lutG, out lutB, out satFixed, out monochrome))
                return;

            for (int y = 0; y < height; y++)
            {
                int rowStart = y * stride;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowStart + x * bytesPerPixel;
                    int b = lutB[pixels[idx]];
                    int g = lutG[pixels[idx + 1]];
                    int r = lutR[pixels[idx + 2]];

                    if (monochrome)
                    {
                        int luma = (r * 77 + g * 150 + b * 29) >> 8;
                        byte gray = ClampByte(luma);
                        pixels[idx] = gray;
                        pixels[idx + 1] = gray;
                        pixels[idx + 2] = gray;
                    }
                    else if (satFixed != 256)
                    {
                        int luma = (r * 77 + g * 150 + b * 29) >> 8;
                        pixels[idx] = ClampByte(luma + (((b - luma) * satFixed) >> 8));
                        pixels[idx + 1] = ClampByte(luma + (((g - luma) * satFixed) >> 8));
                        pixels[idx + 2] = ClampByte(luma + (((r - luma) * satFixed) >> 8));
                    }
                    else
                    {
                        pixels[idx] = (byte)b;
                        pixels[idx + 1] = (byte)g;
                        pixels[idx + 2] = (byte)r;
                    }
                }
            }
        }

        private static void MeasureFrameBorder(Image overlayImage, out double bottomPct, out double rightPct)
        {
            bottomPct = 0;
            rightPct = 0;
            try
            {
                var bmp = overlayImage as Bitmap;
                if (bmp == null) return;

                int w = bmp.Width;
                int h = bmp.Height;
                if (w <= 0 || h <= 0) return;

                int midX = w / 2;
                int maxScanY = Math.Max(1, h / 4);
                int bottomPx = 0;
                for (int dy = 0; dy < maxScanY; dy++)
                {
                    if (bmp.GetPixel(midX, h - 1 - dy).A > 25)
                        bottomPx = dy + 1;
                    else
                        break;
                }

                int midY = h / 2;
                int maxScanX = Math.Max(1, w / 4);
                int rightPx = 0;
                for (int dx = 0; dx < maxScanX; dx++)
                {
                    if (bmp.GetPixel(w - 1 - dx, midY).A > 25)
                        rightPx = dx + 1;
                    else
                        break;
                }

                bottomPct = (double)bottomPx / h;
                rightPct = (double)rightPx / w;
            }
            catch { }
        }

        private static double SampleRegionBrightness(Bitmap bitmap, int startX, int startY, int boxW, int boxH)
        {
            startX = Math.Max(0, startX);
            startY = Math.Max(0, startY);
            int endX = Math.Min(bitmap.Width - 1, startX + boxW);
            int endY = Math.Min(bitmap.Height - 1, startY + boxH);

            int stepX = Math.Max(1, (endX - startX) / 10);
            int stepY = Math.Max(1, (endY - startY) / 10);

            double sum = 0;
            int count = 0;
            for (int y = startY; y <= endY; y += stepY)
            {
                for (int x = startX; x <= endX; x += stepX)
                {
                    Color c = bitmap.GetPixel(x, y);
                    sum += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                    count++;
                }
            }
            return count > 0 ? (sum / count) : 0;
        }

        private static void ApplyPreset(Bitmap bitmap, string presetName, int wbWarmth = 0)
        {
            byte[] lutR, lutG, lutB;
            int satFixed;
            bool monochrome;
            if (!TryGetPresetParams(presetName, wbWarmth, out lutR, out lutG, out lutB, out satFixed, out monochrome))
                return;

            var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            BitmapData data = bitmap.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                int height = bitmap.Height;
                int width = bitmap.Width;
                int totalBytes = Math.Abs(stride) * height;
                byte[] pixels = new byte[totalBytes];
                Marshal.Copy(data.Scan0, pixels, 0, totalBytes);

                ApplyPresetToBuffer(pixels, width, height, stride, 3, presetName);

                Marshal.Copy(pixels, 0, data.Scan0, totalBytes);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        private static byte[] BuildToneLut(double contrast, double shadowLift, double highlightRolloff, double channelGain)
        {
            byte[] lut = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                double x = i / 255.0;
                // Lift shadows smoothly (strongest in darks) & roll off harsh highlights
                double lift = (shadowLift / 255.0) * Math.Pow(1.0 - x, 2.2);
                double roll = (highlightRolloff / 255.0) * Math.Pow(x, 2.5);
                double v = x + lift - roll;

                // S-curve contrast around midpoint 0.5
                v = ((v - 0.5) * contrast) + 0.5;
                v *= channelGain;

                lut[i] = ClampByte((int)(v * 255.0 + 0.5));
            }
            return lut;
        }

        private static byte ClampByte(int value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return (byte)value;
        }

        public static string GenerateThumbnail(string sourcePath, string outputFolder, string guestId)
        {
            try
            {
                string thumbPath = Path.Combine(outputFolder, string.Format("thumb_{0}.jpg", guestId));
                using (var src = Image.FromFile(sourcePath))
                {
                    int thumbWidth = 240;
                    int thumbHeight = (int)((float)src.Height / src.Width * thumbWidth);
                    using (var thumb = new Bitmap(thumbWidth, thumbHeight))
                    {
                        using (var g = Graphics.FromImage(thumb))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.DrawImage(src, 0, 0, thumbWidth, thumbHeight);
                        }
                        thumb.Save(thumbPath, ImageFormat.Jpeg);
                    }
                }
                return thumbPath;
            }
            catch
            {
                return sourcePath;
            }
        }

        private static ImageCodecInfo GetEncoder(ImageFormat format)
        {
            var codecs = ImageCodecInfo.GetImageDecoders();
            foreach (var codec in codecs)
            {
                if (codec.FormatID == format.Guid)
                {
                    return codec;
                }
            }
            return null;
        }
    }
}
