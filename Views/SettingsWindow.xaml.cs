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
        public SettingsWindow()
        {
            InitializeComponent();
            LoadCurrentSettings();
        }

        private void LoadCurrentSettings()
        {
            var s = ConfigManager.Current;
            txtEventName.Text = s.EventName;
            txtCaptureFolder.Text = s.CaptureFolder;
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
        }

        private void BtnBrowseOverlay_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "PNG Image (*.png)|*.png|All Files (*.*)|*.*",
                Title = "Select Frame Overlay"
            };
            if (ofd.ShowDialog() == true)
            {
                txtOverlayPath.Text = ofd.FileName;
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

            ConfigManager.Save();
            DialogResult = true;
            Close();
        }
    }
}
