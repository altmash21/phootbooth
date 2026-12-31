using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;

namespace PhotoBoothPro.Core
{
    public static class PrintManager
    {
        public static readonly string[] AvailablePrintFormats = new string[]
        {
            "4x6 (10x15 cm)",
            "5x7 (13x18 cm)",
            "6x8 (15x20 cm)",
            "2x6 Photo Strip (2-up on 4x6)",
            "A4 (21x29.7 cm)",
            "Printer Default"
        };

        public static readonly string[] AvailableFitModes = new string[]
        {
            "Fill (Borderless)",
            "Fit (No Crop)"
        };

        public static List<string> GetInstalledPrinters()
        {
            var list = new List<string>();
            foreach (string printer in PrinterSettings.InstalledPrinters)
            {
                list.Add(printer);
            }
            return list;
        }

        public static bool PrintPhoto(string imagePath, string printerName = null, int copies = 1, string printFormat = null, string fitMode = null)
        {
            if (!File.Exists(imagePath)) return false;

            if (string.IsNullOrEmpty(printFormat))
            {
                printFormat = ConfigManager.Current != null && !string.IsNullOrEmpty(ConfigManager.Current.PrintFormat)
                    ? ConfigManager.Current.PrintFormat
                    : "4x6 (10x15 cm)";
            }

            if (string.IsNullOrEmpty(fitMode))
            {
                fitMode = ConfigManager.Current != null && !string.IsNullOrEmpty(ConfigManager.Current.PrintFitMode)
                    ? ConfigManager.Current.PrintFitMode
                    : "Fill (Borderless)";
            }

            try
            {
                using (var doc = new PrintDocument())
                {
                    if (!string.IsNullOrWhiteSpace(printerName))
                    {
                        doc.PrinterSettings.PrinterName = printerName;
                    }
                    doc.PrinterSettings.Copies = (short)Math.Max(1, copies);
                    doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

                    Image imgToPrint = Image.FromFile(imagePath);

                    bool is2x6Strip = printFormat.StartsWith("2x6");
                    ConfigurePaperSize(doc, printFormat, is2x6Strip ? false : (imgToPrint.Width > imgToPrint.Height));

                    doc.PrintPage += (sender, e) =>
                    {
                        RectangleF pageBounds = new RectangleF(0, 0, e.PageBounds.Width, e.PageBounds.Height);
                        if (e.PageSettings.PrintableArea.Width > 0 && e.PageSettings.PrintableArea.Height > 0)
                        {
                            pageBounds = new RectangleF(0, 0, e.PageSettings.PrintableArea.Width, e.PageSettings.PrintableArea.Height);
                        }

                        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
                        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                        bool fill = fitMode.StartsWith("Fill");

                        if (is2x6Strip)
                        {
                            float halfW = pageBounds.Width / 2f;
                            DrawImageInRect(e.Graphics, imgToPrint, new RectangleF(pageBounds.X, pageBounds.Y, halfW, pageBounds.Height), fill);
                            DrawImageInRect(e.Graphics, imgToPrint, new RectangleF(pageBounds.X + halfW, pageBounds.Y, halfW, pageBounds.Height), fill);
                        }
                        else
                        {
                            DrawImageInRect(e.Graphics, imgToPrint, pageBounds, fill);
                        }

                        e.HasMorePages = false;
                    };

                    doc.EndPrint += (sender, e) =>
                    {
                        if (imgToPrint != null) imgToPrint.Dispose();
                    };

                    doc.Print();
                    return true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Print error: " + ex.Message);
                return false;
            }
        }

        private static void ConfigurePaperSize(PrintDocument doc, string printFormat, bool landscape)
        {
            doc.DefaultPageSettings.Landscape = landscape;

            int targetW = 0;
            int targetH = 0;
            string customName = null;

            if (printFormat.StartsWith("4x6") || printFormat.StartsWith("2x6"))
            {
                targetW = 400; targetH = 600; customName = "4x6";
            }
            else if (printFormat.StartsWith("5x7"))
            {
                targetW = 500; targetH = 700; customName = "5x7";
            }
            else if (printFormat.StartsWith("6x8"))
            {
                targetW = 600; targetH = 800; customName = "6x8";
            }
            else if (printFormat.StartsWith("A4"))
            {
                targetW = 827; targetH = 1169; customName = "A4";
            }
            else
            {
                return; // Printer Default
            }

            // Try matching an installed driver paper size within 15 hundredths of an inch
            foreach (PaperSize ps in doc.PrinterSettings.PaperSizes)
            {
                bool directMatch = Math.Abs(ps.Width - targetW) <= 15 && Math.Abs(ps.Height - targetH) <= 15;
                bool swappedMatch = Math.Abs(ps.Width - targetH) <= 15 && Math.Abs(ps.Height - targetW) <= 15;
                if (directMatch || swappedMatch)
                {
                    doc.DefaultPageSettings.PaperSize = ps;
                    return;
                }
            }

            doc.DefaultPageSettings.PaperSize = new PaperSize(customName, targetW, targetH);
        }

        private static void DrawImageInRect(Graphics g, Image img, RectangleF target, bool fill)
        {
            float ratioX = target.Width / img.Width;
            float ratioY = target.Height / img.Height;
            float ratio = fill ? Math.Max(ratioX, ratioY) : Math.Min(ratioX, ratioY);

            float newW = img.Width * ratio;
            float newH = img.Height * ratio;
            float posX = target.X + (target.Width - newW) / 2f;
            float posY = target.Y + (target.Height - newH) / 2f;

            var oldClip = g.Clip;
            g.SetClip(target);
            g.DrawImage(img, posX, posY, newW, newH);
            g.Clip = oldClip;
        }
    }
}
