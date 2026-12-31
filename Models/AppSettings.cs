using System;
using System.IO;

namespace PhotoBoothPro.Models
{
    public class AppSettings
    {
        public string EventName { get; set; }
        public string CaptureFolder { get; set; }
        public string SelectedPrinter { get; set; }
        public int CountdownSeconds { get; set; }
        public string SelectedFrameOverlay { get; set; }
        public string WhatsAppMessageTemplate { get; set; }
        public bool AutoPrint { get; set; }
        public int PrintCopies { get; set; }
        public int ReviewDurationSeconds { get; set; }
        public bool FlashAnimation { get; set; }
        public string GuestScreenOrientation { get; set; }
        public string SelectedPreset { get; set; }
        public string PrintFormat { get; set; }
        public string PrintFitMode { get; set; }

        public AppSettings()
        {
            EventName = "Photo Booth Event";
            CaptureFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Captures");
            SelectedPrinter = string.Empty;
            CountdownSeconds = 3;
            SelectedFrameOverlay = string.Empty;
            WhatsAppMessageTemplate = "Hi {Name}! Here is your photo from {EventName} - We hope you had a blast!";
            AutoPrint = false;
            PrintCopies = 1;
            ReviewDurationSeconds = 5;
            FlashAnimation = true;
            GuestScreenOrientation = "Horizontal";
            SelectedPreset = "iPhone Natural Pop";
            PrintFormat = "4x6 (10x15 cm)";
            PrintFitMode = "Fill (Borderless)";
        }
    }
}
