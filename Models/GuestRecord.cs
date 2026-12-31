using System;

namespace PhotoBoothPro.Models
{
    public class GuestRecord
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string WhatsAppNumber { get; set; }
        public DateTime CaptureTime { get; set; }
        public string RawPhotoPath { get; set; }
        public string FramedPhotoPath { get; set; }
        public string ThumbnailPath { get; set; }
        public bool IsSentWhatsApp { get; set; }
        public DateTime? SentTimestamp { get; set; }
        public int PrintCount { get; set; }
        public string Notes { get; set; }

        public GuestRecord()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = string.Empty;
            WhatsAppNumber = string.Empty;
            CaptureTime = DateTime.Now;
            RawPhotoPath = string.Empty;
            FramedPhotoPath = string.Empty;
            ThumbnailPath = string.Empty;
            IsSentWhatsApp = false;
            PrintCount = 0;
            Notes = string.Empty;
        }

        public string FormattedPhone
        {
            get
            {
                if (string.IsNullOrWhiteSpace(WhatsAppNumber)) return "N/A";
                string clean = WhatsAppNumber.Replace(" ", "").Replace("-", "");
                if (!clean.StartsWith("+")) clean = "+" + clean;
                return clean;
            }
        }

        public string StatusDisplay
        {
            get
            {
                return IsSentWhatsApp ? "Sent OK" : "Pending";
            }
        }
    }
}
