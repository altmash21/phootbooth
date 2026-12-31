using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PhotoBoothPro.Core;
using PhotoBoothPro.Models;

namespace PhotoBoothPro.Views
{
    public partial class EndOfEventWindow : Window
    {
        public EndOfEventWindow()
        {
            InitializeComponent();
            RefreshList();
        }

        private void RefreshList()
        {
            var guests = SessionManager.Instance.Guests.ToList();
            string query = "";
            if (txtSearch != null && txtSearch.Text != null)
            {
                query = txtSearch.Text.Trim().ToLower();
            }

            if (!string.IsNullOrEmpty(query))
            {
                guests = guests.Where(g =>
                    (!string.IsNullOrEmpty(g.Name) && g.Name.ToLower().Contains(query)) ||
                    (!string.IsNullOrEmpty(g.WhatsAppNumber) && g.WhatsAppNumber.Contains(query))
                ).ToList();
            }

            gridGuests.ItemsSource = guests;

            txtTotalGuests.Text = SessionManager.Instance.Guests.Count.ToString();
            txtSentCount.Text = SessionManager.Instance.Guests.Count(g => g.IsSentWhatsApp).ToString();
            txtPendingCount.Text = SessionManager.Instance.Guests.Count(g => !g.IsSentWhatsApp).ToString();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshList();
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshList();
        }

        private void BtnSendWhatsApp_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null)
            {
                GuestRecord guest = btn.DataContext as GuestRecord;
                if (guest != null)
                {
                    if (string.IsNullOrWhiteSpace(guest.WhatsAppNumber))
                    {
                        MessageBox.Show("This guest does not have a WhatsApp number provided.", "Missing Number", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    // Copy photo to Windows clipboard so operator can easily Ctrl+V into WhatsApp
                    string photoToSend = File.Exists(guest.FramedPhotoPath) ? guest.FramedPhotoPath : guest.RawPhotoPath;
                    if (File.Exists(photoToSend))
                    {
                        try
                        {
                            var dropList = new StringCollection();
                            dropList.Add(photoToSend);
                            Clipboard.SetFileDropList(dropList);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("Clipboard error: " + ex.Message);
                        }
                    }

                    // Format phone number
                    string cleanPhone = guest.WhatsAppNumber.Replace("+", "").Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");

                    // Build message
                    string rawMsg = ConfigManager.Current.WhatsAppMessageTemplate
                        .Replace("{Name}", guest.Name)
                        .Replace("{EventName}", ConfigManager.Current.EventName);

                    string encodedMsg = Uri.EscapeDataString(rawMsg);
                    string url = string.Format("https://wa.me/{0}?text={1}", cleanPhone, encodedMsg);

                    try
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = url,
                            UseShellExecute = true
                        });

                        // Mark as sent
                        SessionManager.Instance.MarkWhatsAppSent(guest.Id);
                        RefreshList();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Could not launch WhatsApp link: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null)
            {
                GuestRecord guest = btn.DataContext as GuestRecord;
                if (guest != null)
                {
                    string photoToPrint = File.Exists(guest.FramedPhotoPath) ? guest.FramedPhotoPath : guest.RawPhotoPath;
                    if (!File.Exists(photoToPrint))
                    {
                        MessageBox.Show("Photo file not found.", "File Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    bool success = PrintManager.PrintPhoto(photoToPrint, ConfigManager.Current.SelectedPrinter, ConfigManager.Current.PrintCopies);
                    if (success)
                    {
                        SessionManager.Instance.IncrementPrintCount(guest.Id);
                        RefreshList();
                        MessageBox.Show(string.Format("Photo sent to printer: {0}", ConfigManager.Current.SelectedPrinter), "Printing", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("Printing failed. Please check printer settings.", "Printer Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void BtnOpenPhoto_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null)
            {
                GuestRecord guest = btn.DataContext as GuestRecord;
                if (guest != null)
                {
                    string photoPath = File.Exists(guest.FramedPhotoPath) ? guest.FramedPhotoPath : guest.RawPhotoPath;
                    if (File.Exists(photoPath))
                    {
                        Process.Start(new ProcessStartInfo { FileName = photoPath, UseShellExecute = true });
                    }
                }
            }
        }

        private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new SaveFileDialog();
                sfd.Filter = "CSV File (*.csv)|*.csv";
                sfd.FileName = string.Format("PhotoBooth_Guests_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);

                if (sfd.ShowDialog() == true)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("ID,Name,WhatsAppNumber,CaptureTime,SentStatus,SentTime,PrintCount,PhotoPath");

                    foreach (var g in SessionManager.Instance.Guests)
                    {
                        sb.AppendLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3:yyyy-MM-dd HH:mm:ss}\",\"{4}\",\"{5:yyyy-MM-dd HH:mm:ss}\",{6},\"{7}\"",
                            g.Id, g.Name, g.FormattedPhone, g.CaptureTime, g.StatusDisplay, g.SentTimestamp, g.PrintCount, g.FramedPhotoPath));
                    }

                    File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show("Guest directory exported successfully!", "Exported", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Export error: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
