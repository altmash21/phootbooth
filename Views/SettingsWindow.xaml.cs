using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PhotoBoothPro.Core;
using PhotoBoothPro.Models;

namespace PhotoBoothPro.Views
{
    public partial class SettingsWindow : Window
    {
        private System.Collections.ObjectModel.ObservableCollection<LogoEntry> _logos = new System.Collections.ObjectModel.ObservableCollection<LogoEntry>();

        public SettingsWindow()
        {
            InitializeComponent();
            lstLogos.ItemsSource = _logos;
            LoadCurrentSettings();
        }

        private void LoadCurrentSettings()
        {
            var s = ConfigManager.Current;
            txtEventName.Text = s.EventName;
            txtCaptureFolder.Text = s.CaptureFolder;
            _logos.Clear();
            if (s.Logos != null)
            {
                foreach (var entry in s.Logos)
                {
                    _logos.Add(new LogoEntry
                    {
                        Name = entry.Name,
                        WhiteLogoPath = entry.WhiteLogoPath,
                        BlackLogoPath = entry.BlackLogoPath
                    });
                }
            }
            txtOverlayPath.Text = s.SelectedFrameOverlay;
            txtWhatsAppTemplate.Text = s.WhatsAppMessageTemplate;
            chkAutoPrint.IsChecked = s.AutoPrint;
            txtCopies.Text = s.PrintCopies.ToString();

            // Printers
            var printers = PrintManager.GetInstalledPrinters();
            cmbPrinters.ItemsSource = printers;
            if (!string.IsNullOrEmpty(s.SelectedPrinter) && printers.Contains(s.SelectedPrinter))
            {
                cmbPrinters.SelectedItem = s.SelectedPrinter;
            }
            else if (printers.Count > 0)
            {
                cmbPrinters.SelectedIndex = 0;
            }

            // Print Format & Fit Mode
            cmbPrintFormat.ItemsSource = PrintManager.AvailablePrintFormats;
            cmbPrintFormat.SelectedItem = !string.IsNullOrEmpty(s.PrintFormat) ? s.PrintFormat : "4x6 (10x15 cm)";
            if (cmbPrintFormat.SelectedItem == null) cmbPrintFormat.SelectedIndex = 0;

            cmbPrintFit.ItemsSource = PrintManager.AvailableFitModes;
            cmbPrintFit.SelectedItem = !string.IsNullOrEmpty(s.PrintFitMode) ? s.PrintFitMode : "Fill (Borderless)";
            if (cmbPrintFit.SelectedItem == null) cmbPrintFit.SelectedIndex = 0;

            // Countdown
            foreach (ComboBoxItem item in cmbCountdown.Items)
            {
                if (item.Content.ToString() == s.CountdownSeconds.ToString())
                {
                    item.IsSelected = true;
                    break;
                }
            }

            // Review
            foreach (ComboBoxItem item in cmbReviewTime.Items)
            {
                if (item.Content.ToString() == s.ReviewDurationSeconds.ToString())
                {
                    item.IsSelected = true;
                    break;
                }
            }

            // Guest Screen Orientation
            string orientation = string.IsNullOrEmpty(s.GuestScreenOrientation) ? "Horizontal" : s.GuestScreenOrientation;
            foreach (ComboBoxItem item in cmbGuestOrientation.Items)
            {
                if (string.Equals(item.Content.ToString(), orientation, StringComparison.OrdinalIgnoreCase))
                {
                    item.IsSelected = true;
                    break;
                }
            }

            // Saved Photo Framing
            string cropMode = string.IsNullOrEmpty(s.PhotoCropMode) ? "Full Frame (Original)" : s.PhotoCropMode;
            foreach (ComboBoxItem item in cmbPhotoCropMode.Items)
            {
                if (string.Equals(item.Content.ToString(), cropMode, StringComparison.OrdinalIgnoreCase))
                {
                    item.IsSelected = true;
                    break;
                }
            }

            // Guest Screen View Mode
            string viewMode = string.IsNullOrEmpty(s.GuestScreenViewMode) ? "Fill Screen (Cropped)" : s.GuestScreenViewMode;
            foreach (ComboBoxItem item in cmbGuestViewMode.Items)
            {
                if (string.Equals(item.Content.ToString(), viewMode, StringComparison.OrdinalIgnoreCase))
                {
                    item.IsSelected = true;
                    break;
                }
            }
        }

        private string PickAndCopyLogo(string title)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "Image Files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|All Files (*.*)|*.*",
                Title = title
            };
            if (ofd.ShowDialog() == true)
            {
                try
                {
                    string logosDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logos");
                    if (!Directory.Exists(logosDir)) Directory.CreateDirectory(logosDir);
                    string destPath = Path.Combine(logosDir, Path.GetFileName(ofd.FileName));
                    if (!string.Equals(Path.GetFullPath(ofd.FileName), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(ofd.FileName, destPath, true);
                    }
                    return destPath;
                }
                catch
                {
                    return ofd.FileName;
                }
            }
            return null;
        }

        private void BtnBrowseLogo_Click(object sender, RoutedEventArgs e)
        {
            string path = PickAndCopyLogo("Upload White / Light Logo");
            if (!string.IsNullOrEmpty(path)) txtLogoPath.Text = path;
        }

        private void BtnBrowseDarkLogo_Click(object sender, RoutedEventArgs e)
        {
            string path = PickAndCopyLogo("Upload Black / Dark Logo");
            if (!string.IsNullOrEmpty(path)) txtDarkLogoPath.Text = path;
        }

        private void BtnAddLogo_Click(object sender, RoutedEventArgs e)
        {
            string white = txtLogoPath.Text.Trim();
            string black = txtDarkLogoPath.Text.Trim();
            if (string.IsNullOrEmpty(white) && string.IsNullOrEmpty(black))
                return;

            _logos.Add(new LogoEntry
            {
                Name = string.Format("Logo {0}", _logos.Count + 1),
                WhiteLogoPath = white,
                BlackLogoPath = black
            });
            txtLogoPath.Text = string.Empty;
            txtDarkLogoPath.Text = string.Empty;
        }

        private void BtnRemoveLogo_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var entry = btn != null ? btn.Tag as LogoEntry : null;
            if (entry != null)
            {
                _logos.Remove(entry);
            }
        }

        private void BtnBrowseOverlay_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                Title = "Select PNG Frame Overlay"
            };
            if (ofd.ShowDialog() == true)
            {
                if (!string.Equals(Path.GetExtension(ofd.FileName), ".png", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Please select a transparent .png frame file.", "PNG Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                try
                {
                    string overlaysDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Overlays");
                    if (!Directory.Exists(overlaysDir)) Directory.CreateDirectory(overlaysDir);
                    string destPath = Path.Combine(overlaysDir, Path.GetFileName(ofd.FileName));
                    if (!string.Equals(Path.GetFullPath(ofd.FileName), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(ofd.FileName, destPath, true);
                    }
                    txtOverlayPath.Text = destPath;
                }
                catch
                {
                    txtOverlayPath.Text = ofd.FileName;
                }
            }
        }

        private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            string folder = txtCaptureFolder.Text;
            if (!Directory.Exists(folder))
            {
                try { Directory.CreateDirectory(folder); } catch { }
            }
            if (Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = ConfigManager.Current;
            s.EventName = txtEventName.Text.Trim();
            s.CaptureFolder = txtCaptureFolder.Text.Trim();
            // If user picked paths in the input boxes and clicked Save without clicking + Add Logo, include them too
            if (!string.IsNullOrWhiteSpace(txtLogoPath.Text) || !string.IsNullOrWhiteSpace(txtDarkLogoPath.Text))
            {
                BtnAddLogo_Click(null, null);
            }

            s.Logos = new System.Collections.Generic.List<LogoEntry>(_logos);
            s.LogoPath = s.Logos.Count > 0 ? s.Logos[0].WhiteLogoPath : string.Empty;
            s.DarkLogoPath = s.Logos.Count > 0 ? s.Logos[0].BlackLogoPath : string.Empty;
            s.SelectedFrameOverlay = txtOverlayPath.Text.Trim();
            s.WhatsAppMessageTemplate = txtWhatsAppTemplate.Text.Trim();
            s.AutoPrint = chkAutoPrint.IsChecked == true;

            int copies;
            if (int.TryParse(txtCopies.Text, out copies))
            {
                s.PrintCopies = Math.Max(1, copies);
            }

            if (cmbPrinters.SelectedItem != null)
            {
                s.SelectedPrinter = cmbPrinters.SelectedItem.ToString();
            }

            if (cmbPrintFormat.SelectedItem != null)
            {
                s.PrintFormat = cmbPrintFormat.SelectedItem.ToString();
            }

            if (cmbPrintFit.SelectedItem != null)
            {
                s.PrintFitMode = cmbPrintFit.SelectedItem.ToString();
            }

            ComboBoxItem cItem = cmbCountdown.SelectedItem as ComboBoxItem;
            int cd;
            if (cItem != null && int.TryParse(cItem.Content.ToString(), out cd))
            {
                s.CountdownSeconds = cd;
            }

            ComboBoxItem rItem = cmbReviewTime.SelectedItem as ComboBoxItem;
            int rd;
            if (rItem != null && int.TryParse(rItem.Content.ToString(), out rd))
            {
                s.ReviewDurationSeconds = rd;
            }

            ComboBoxItem oItem = cmbGuestOrientation.SelectedItem as ComboBoxItem;
            if (oItem != null)
            {
                s.GuestScreenOrientation = oItem.Content.ToString();
            }

            ComboBoxItem cropItem = cmbPhotoCropMode.SelectedItem as ComboBoxItem;
            if (cropItem != null)
            {
                s.PhotoCropMode = cropItem.Content.ToString();
            }

            ComboBoxItem viewItem = cmbGuestViewMode.SelectedItem as ComboBoxItem;
            if (viewItem != null)
            {
                s.GuestScreenViewMode = viewItem.Content.ToString();
            }

            ConfigManager.Save();
            DialogResult = true;
            Close();
        }
    }
}
