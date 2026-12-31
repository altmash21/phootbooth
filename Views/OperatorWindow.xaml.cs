using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CameraControl.Devices;
using PhotoBoothPro.Core;
using PhotoBoothPro.Models;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace PhotoBoothPro.Views
{
    public partial class OperatorWindow : Window
    {
        private GuestWindow _guestWindow;
        private GuestRecord _currentGuest;
        private string _lastCapturedPhotoPath;
        private string _lastFramedPhotoPath;
        private bool _isUpdatingControls = false;
        private System.Windows.Threading.DispatcherTimer _batteryTimer;

        public OperatorWindow()
        {
            InitializeComponent();

            ConfigManager.Load();
            SessionManager.Instance.LoadSession();

            Loaded += OperatorWindow_Loaded;
            Closed += OperatorWindow_Closed;
        }

        private void OperatorWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Subscribe to CameraManager
            CameraManager.Instance.FrameAvailable += CameraManager_FrameAvailable;
            CameraManager.Instance.CameraStatusChanged += CameraManager_CameraStatusChanged;
            CameraManager.Instance.PhotoCapturedAndTransferred += CameraManager_PhotoCapturedAndTransferred;
            CameraManager.Instance.CaptureError += CameraManager_CaptureError;
            CameraManager.Instance.SettingError += CameraManager_SettingError;

            if (CameraManager.Instance.LiveViewBitmap != null)
            {
                CameraManager_FrameAvailable(CameraManager.Instance.LiveViewBitmap);
            }

            // Initialize Camera
            CameraManager.Instance.Initialize();

            // Load Overlays & Presets
            LoadOverlaysList();
            LoadPresetsList();

            // Open Guest Window on 2nd monitor
            OpenGuestWindow();

            UpdateGuestCountDisplay();
            UpdateCameraStatusUI();
            UpdateLivePreviewAspect();
            RefreshBrandingUI();

            _batteryTimer = new System.Windows.Threading.DispatcherTimer();
            _batteryTimer.Interval = TimeSpan.FromSeconds(15);
            _batteryTimer.Tick += (s, args) => UpdateBatteryUI();
            _batteryTimer.Start();
            if (CameraManager.Instance.IsConnected)
            {
                PopulateCameraExposureControls();
            }
        }

        private void OperatorWindow_Closed(object sender, EventArgs e)
        {
            try
            {
                CameraManager.Instance.StopLiveView();
                if (_guestWindow != null) _guestWindow.Close();
            }
            catch { }
        }

        private void LoadOverlaysList()
        {
            cmbOverlays.Items.Clear();
            cmbOverlays.Items.Add("None (Raw Photo)");

            string overlaysDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Overlays");
            if (!Directory.Exists(overlaysDir))
            {
                try { Directory.CreateDirectory(overlaysDir); } catch { }
            }

            if (Directory.Exists(overlaysDir))
            {
                var files = Directory.GetFiles(overlaysDir, "*.png");
                foreach (var f in files)
                {
                    cmbOverlays.Items.Add(Path.GetFileName(f));
                }
            }

            if (!string.IsNullOrEmpty(ConfigManager.Current.SelectedFrameOverlay) &&
                File.Exists(ConfigManager.Current.SelectedFrameOverlay))
            {
                string fn = Path.GetFileName(ConfigManager.Current.SelectedFrameOverlay);
                if (!cmbOverlays.Items.Contains(fn)) cmbOverlays.Items.Add(fn);
                cmbOverlays.SelectedItem = fn;
            }
            else
            {
                cmbOverlays.SelectedIndex = 0;
            }
            UpdateLiveOverlayPreview();
        }

        private void UpdateLiveOverlayPreview()
        {
            string overlayPath = ConfigManager.Current.SelectedFrameOverlay;
            try
            {
                if (!string.IsNullOrWhiteSpace(overlayPath) && File.Exists(overlayPath))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(overlayPath);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    imgLiveOverlay.Source = bmp;
                    imgLiveOverlay.Visibility = Visibility.Visible;
                }
                else
                {
                    imgLiveOverlay.Source = null;
                    imgLiveOverlay.Visibility = Visibility.Collapsed;
                }
            }
            catch
            {
                imgLiveOverlay.Source = null;
                imgLiveOverlay.Visibility = Visibility.Collapsed;
            }

            if (_guestWindow != null && _guestWindow.IsLoaded)
            {
                _guestWindow.SetOverlay(overlayPath);
            }
        }

        private void OpenGuestWindow()
        {
            if (_guestWindow == null || !_guestWindow.IsLoaded)
            {
                _guestWindow = new GuestWindow();

                // Check for secondary screen
                var screens = Screen.AllScreens;
                if (screens.Length > 1)
                {
                    // Put guest window on secondary screen
                    var secondary = screens.FirstOrDefault(s => !s.Primary);
                    if (secondary == null) secondary = screens[1];

                    _guestWindow.Left = secondary.WorkingArea.Left;
                    _guestWindow.Top = secondary.WorkingArea.Top;
                    _guestWindow.Width = secondary.WorkingArea.Width;
                    _guestWindow.Height = secondary.WorkingArea.Height;
                    _guestWindow.WindowState = WindowState.Maximized;
                    _guestWindow.WindowStyle = WindowStyle.None;
                }
                else
                {
                    // On single monitor, show normal window
                    _guestWindow.Left = 50;
                    _guestWindow.Top = 50;
                }

                _guestWindow.ApplyOrientation(ConfigManager.Current.GuestScreenOrientation, screens.Length <= 1);
                _guestWindow.ApplyViewMode(ConfigManager.Current.GuestScreenViewMode);
                _guestWindow.Show();
            }
        }

        private void CameraManager_FrameAvailable(BitmapSource frame)
        {
            if (imgLivePreview.Source != frame)
            {
                imgLivePreview.Source = frame;
            }
            if (txtLivePlaceholder.Visibility == Visibility.Visible)
            {
                txtLivePlaceholder.Visibility = Visibility.Collapsed;
            }
        }

        private void CameraManager_CameraStatusChanged()
        {
            Dispatcher.Invoke(new Action(() =>
            {
                UpdateCameraStatusUI();
                PopulateCameraExposureControls();
            }));
        }

        private void UpdateCameraStatusUI()
        {
            _isUpdatingControls = true;
            try
            {
                var cameras = CameraManager.Instance.GetConnectedCameras().ToList();
                cmbCameras.ItemsSource = cameras;
                if (CameraManager.Instance.CurrentCamera != null && cameras.Contains(CameraManager.Instance.CurrentCamera))
                {
                    cmbCameras.SelectedItem = CameraManager.Instance.CurrentCamera;
                }
            }
            catch { }
            finally
            {
                _isUpdatingControls = false;
            }

            bool connected = CameraManager.Instance.IsConnected;
            if (connected)
            {
                borderCamStatus.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#064E3B"));
                borderCamStatus.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#059669"));
                dotCamStatus.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                txtCamName.Text = CameraManager.Instance.CameraName;
                txtLivePlaceholder.Text = "Live View Active";
            }
            else
            {
                borderCamStatus.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#7F1D1D"));
                borderCamStatus.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DC2626"));
                dotCamStatus.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444"));
                txtCamName.Text = "No Camera Connected";
                txtLivePlaceholder.Text = "No Camera Connected. Connect DSLR/Webcam & click Reconnect.";
                txtLivePlaceholder.Visibility = Visibility.Visible;
            }
            UpdateBatteryUI();
        }

        private void UpdateBatteryUI()
        {
            if (!CameraManager.Instance.IsConnected)
            {
                txtCamBattery.Visibility = Visibility.Collapsed;
                return;
            }

            int pct = CameraManager.Instance.BatteryPercentage;
            if (pct >= 0 && pct <= 100)
            {
                txtCamBattery.Text = string.Format("• 🔋 {0}%", pct);
                txtCamBattery.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
                    pct <= 15 ? "#FCA5A5" : (pct <= 30 ? "#FCD34D" : "#A7F3D0")));
                txtCamBattery.Visibility = Visibility.Visible;
            }
            else
            {
                txtCamBattery.Visibility = Visibility.Collapsed;
            }
        }

        private void CmbCameras_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbCameras.SelectedItem is ICameraDevice)
            {
                CameraManager.Instance.SelectCamera((ICameraDevice)cmbCameras.SelectedItem);
            }
        }

        private void PopulateCameraExposureControls()
        {
            _isUpdatingControls = true;
            try
            {
                // ISO
                cmbIso.ItemsSource = CameraManager.Instance.GetIsoValues();
                cmbIso.SelectedItem = CameraManager.Instance.GetCurrentIso();
                cmbIso.IsEnabled = CameraManager.Instance.IsIsoEnabled();

                // Exposure Compensation
                cmbExposure.ItemsSource = CameraManager.Instance.GetExposureCompValues();
                cmbExposure.SelectedItem = CameraManager.Instance.GetCurrentExposureComp();
                cmbExposure.IsEnabled = CameraManager.Instance.IsExposureCompEnabled();

                // Shutter
                cmbShutter.ItemsSource = CameraManager.Instance.GetShutterSpeedValues();
                cmbShutter.SelectedItem = CameraManager.Instance.GetCurrentShutterSpeed();
                cmbShutter.IsEnabled = CameraManager.Instance.IsShutterEnabled();

                // Aperture
                cmbAperture.ItemsSource = CameraManager.Instance.GetApertureValues();
                cmbAperture.SelectedItem = CameraManager.Instance.GetCurrentAperture();
                cmbAperture.IsEnabled = CameraManager.Instance.IsApertureEnabled();

                // White Balance
                cmbWhiteBalance.ItemsSource = CameraManager.Instance.GetWhiteBalanceValues();
                cmbWhiteBalance.SelectedItem = CameraManager.Instance.GetCurrentWhiteBalance();
                cmbWhiteBalance.IsEnabled = CameraManager.Instance.IsWhiteBalanceEnabled();

                // Kelvin Color Temp
                cmbKelvin.ItemsSource = CameraManager.Instance.GetKelvinValues();
                cmbKelvin.SelectedItem = CameraManager.Instance.GetCurrentKelvin();
                cmbKelvin.IsEnabled = CameraManager.Instance.IsKelvinEnabled();

                // Flash
                cmbFlash.ItemsSource = CameraManager.Instance.GetFlashValues();
                cmbFlash.SelectedItem = CameraManager.Instance.GetCurrentFlash();
                cmbFlash.IsEnabled = CameraManager.Instance.IsFlashEnabled();
            }
            catch { }
            finally
            {
                _isUpdatingControls = false;
            }
        }

        private void BtnReconnect_Click(object sender, RoutedEventArgs e)
        {
            CameraManager.Instance.Initialize();
            if (CameraManager.Instance.IsConnected)
            {
                CameraManager.Instance.StartLiveView();
            }
            UpdateCameraStatusUI();
            PopulateCameraExposureControls();
        }

        private void BtnToggleGuestScreen_Click(object sender, RoutedEventArgs e)
        {
            OpenGuestWindow();
            _guestWindow.Activate();
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var win = new SettingsWindow();
            win.Owner = this;
            if (win.ShowDialog() == true)
            {
                LoadOverlaysList();
                if (_guestWindow != null && _guestWindow.IsLoaded)
                {
                    _guestWindow.ApplyOrientation(ConfigManager.Current.GuestScreenOrientation, Screen.AllScreens.Length <= 1);
                    _guestWindow.ApplyViewMode(ConfigManager.Current.GuestScreenViewMode);
                    _guestWindow.RefreshBranding();
                }
                RefreshBrandingUI();
                UpdateLivePreviewAspect();
            }
        }

        private void RefreshBrandingUI()
        {
            if (!string.IsNullOrWhiteSpace(ConfigManager.Current.EventName))
            {
                txtAdminBrandName.Text = ConfigManager.Current.EventName;
            }

            string logoPath = ConfigManager.Current.LogoPath;
            try
            {
                if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(logoPath);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    imgAdminLogo.Source = bmp;
                    imgAdminLogo.Visibility = Visibility.Visible;
                    txtAdminLogoFallback.Visibility = Visibility.Collapsed;
                }
                else
                {
                    imgAdminLogo.Source = null;
                    imgAdminLogo.Visibility = Visibility.Collapsed;
                    txtAdminLogoFallback.Visibility = Visibility.Visible;
                }
            }
            catch
            {
                imgAdminLogo.Source = null;
                imgAdminLogo.Visibility = Visibility.Collapsed;
                txtAdminLogoFallback.Visibility = Visibility.Visible;
            }
        }

        private void LivePreviewContainer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateLivePreviewAspect();
        }

        private double GetGuestScreenTargetAspect()
        {
            bool isVertical = string.Equals(ConfigManager.Current.GuestScreenOrientation, "Vertical", StringComparison.OrdinalIgnoreCase);
            double targetAspect = isVertical ? (9.0 / 16.0) : (16.0 / 9.0);

            var screens = Screen.AllScreens;
            if (screens.Length > 1)
            {
                var secondary = screens.FirstOrDefault(s => !s.Primary) ?? screens[1];
                if (secondary.WorkingArea.Width > 0 && secondary.WorkingArea.Height > 0)
                {
                    double screenAspect = (double)secondary.WorkingArea.Width / secondary.WorkingArea.Height;
                    if ((isVertical && screenAspect < 1.0) || (!isVertical && screenAspect > 1.0))
                    {
                        targetAspect = screenAspect;
                    }
                }
            }
            return targetAspect;
        }

        private void UpdateLivePreviewAspect()
        {
            double availW = livePreviewContainer.ActualWidth;
            double availH = livePreviewContainer.ActualHeight;
            if (availW <= 0 || availH <= 0) return;

            bool isFullFrame = string.Equals(ConfigManager.Current.GuestScreenViewMode, "Full Frame (Uncropped)", StringComparison.OrdinalIgnoreCase);
            imgLivePreview.Stretch = isFullFrame ? Stretch.Uniform : Stretch.UniformToFill;

            double targetAspect = GetGuestScreenTargetAspect();

            double w = availW;
            double h = w / targetAspect;
            if (h > availH)
            {
                h = availH;
                w = h * targetAspect;
            }

            livePreviewFrame.Width = Math.Max(1, w);
            livePreviewFrame.Height = Math.Max(1, h);
        }

        private void TxtGuestName_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_guestWindow != null)
            {
                _guestWindow.SetGuestGreeting(txtGuestName.Text.Trim());
            }
        }

        private void CmbIso_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbIso.SelectedItem is string)
            {
                CameraManager.Instance.SetIso((string)cmbIso.SelectedItem);
            }
        }

        private void CmbExposure_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbExposure.SelectedItem is string)
            {
                CameraManager.Instance.SetExposureComp((string)cmbExposure.SelectedItem);
            }
        }

        private void CmbShutter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbShutter.SelectedItem is string)
            {
                CameraManager.Instance.SetShutterSpeed((string)cmbShutter.SelectedItem);
            }
        }

        private void CmbAperture_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbAperture.SelectedItem is string)
            {
                CameraManager.Instance.SetAperture((string)cmbAperture.SelectedItem);
            }
        }

        private void CmbWhiteBalance_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbWhiteBalance.SelectedItem is string)
            {
                CameraManager.Instance.SetWhiteBalance((string)cmbWhiteBalance.SelectedItem);
            }
        }

        private void CmbKelvin_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbKelvin.SelectedItem is string)
            {
                CameraManager.Instance.SetKelvin((string)cmbKelvin.SelectedItem);
            }
        }

        private void CmbFlash_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingControls && cmbFlash.SelectedItem is string)
            {
                CameraManager.Instance.SetFlash((string)cmbFlash.SelectedItem);
            }
        }

        private void BtnAutoFocus_Click(object sender, RoutedEventArgs e)
        {
            CameraManager.Instance.AutoFocus();
        }

        private void LoadPresetsList()
        {
            cmbPresets.Items.Clear();
            foreach (var p in ImageCompositor.AvailablePresets)
            {
                cmbPresets.Items.Add(p);
            }

            string current = string.IsNullOrEmpty(ConfigManager.Current.SelectedPreset)
                ? "iPhone Natural Pop"
                : ConfigManager.Current.SelectedPreset;

            if (cmbPresets.Items.Contains(current))
            {
                cmbPresets.SelectedItem = current;
            }
            else if (cmbPresets.Items.Count > 0)
            {
                cmbPresets.SelectedIndex = 0;
            }

            _isUpdatingControls = true;
            try
            {
                sldWbWarmth.Value = ConfigManager.Current.WhiteBalanceWarmth;
                UpdateWbWarmthLabel(ConfigManager.Current.WhiteBalanceWarmth);
            }
            finally
            {
                _isUpdatingControls = false;
            }
        }

        private void SldWbWarmth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int val = (int)Math.Round(e.NewValue);
            UpdateWbWarmthLabel(val);
            if (!_isUpdatingControls)
            {
                ConfigManager.Current.WhiteBalanceWarmth = val;
                ConfigManager.Save();
            }
        }

        private void UpdateWbWarmthLabel(int val)
        {
            if (txtWbWarmthVal == null) return;
            if (val > 0) txtWbWarmthVal.Text = string.Format("+{0} Warm", val);
            else if (val < 0) txtWbWarmthVal.Text = string.Format("{0} Cool", val);
            else txtWbWarmthVal.Text = "0 (Neutral)";
        }

        private void CmbPresets_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string selected = cmbPresets.SelectedItem as string;
            if (!string.IsNullOrEmpty(selected))
            {
                ConfigManager.Current.SelectedPreset = selected;
                ConfigManager.Save();
            }
        }

        private void BtnAddFrame_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "PNG Frame Overlay (*.png)|*.png",
                Title = "Add PNG Frame / Sponsor Overlay"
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

                    string fileName = Path.GetFileName(ofd.FileName);
                    string destPath = Path.Combine(overlaysDir, fileName);
                    if (!string.Equals(Path.GetFullPath(ofd.FileName), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(ofd.FileName, destPath, true);
                    }

                    ConfigManager.Current.SelectedFrameOverlay = destPath;
                    ConfigManager.Save();
                    LoadOverlaysList();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not add frame: " + ex.Message, "Add Frame", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void CmbOverlays_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string selected = cmbOverlays.SelectedItem as string;
            if (!string.IsNullOrEmpty(selected))
            {
                if (selected.StartsWith("None"))
                {
                    ConfigManager.Current.SelectedFrameOverlay = "";
                }
                else
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Overlays", selected);
                    ConfigManager.Current.SelectedFrameOverlay = path;
                }
                UpdateLiveOverlayPreview();
            }
        }

        private void BtnCaptureCountdown_Click(object sender, RoutedEventArgs e)
        {
            PrepareGuestRecord();
            int countdown = ConfigManager.Current.CountdownSeconds;

            bannerCountdown.Visibility = Visibility.Visible;
            txtOperatorCountdown.Text = string.Format("CAPTURING IN {0}...", countdown);

            if (_guestWindow != null)
            {
                _guestWindow.StartCountdown(countdown, new Action(() =>
                {
                    Dispatcher.Invoke(new Action(() =>
                    {
                        bannerCountdown.Visibility = Visibility.Collapsed;
                        TriggerHardwareShutter();
                    }));
                }));
            }
            else
            {
                bannerCountdown.Visibility = Visibility.Collapsed;
                TriggerHardwareShutter();
            }
        }

        private void BtnCaptureInstant_Click(object sender, RoutedEventArgs e)
        {
            PrepareGuestRecord();
            if (_guestWindow != null) _guestWindow.TriggerFlashAnimation();
            TriggerHardwareShutter();
        }

        private void PrepareGuestRecord()
        {
            _currentGuest = new GuestRecord();
            _currentGuest.Name = txtGuestName.Text.Trim();
            _currentGuest.WhatsAppNumber = txtGuestWhatsApp.Text.Trim();
            _currentGuest.CaptureTime = DateTime.Now;
        }

        private void TriggerHardwareShutter()
        {
            string folder = ConfigManager.Current.CaptureFolder;
            string dest = Path.Combine(folder, string.Format("raw_{0}.jpg", _currentGuest.Id));
            CameraManager.Instance.TriggerCapture(dest);
        }

        private void CameraManager_PhotoCapturedAndTransferred(string rawPhotoPath)
        {
            _lastCapturedPhotoPath = rawPhotoPath;

            // Apply frame overlay composite
            string overlay = ConfigManager.Current.SelectedFrameOverlay;
            string outputFolder = ConfigManager.Current.CaptureFolder;

            double cropAspect = string.Equals(ConfigManager.Current.PhotoCropMode, "Cropped (Match Guest Screen)", StringComparison.OrdinalIgnoreCase)
                ? GetGuestScreenTargetAspect()
                : 0;

            string framedPhoto = ImageCompositor.ProcessPhoto(
                rawPhotoPath,
                overlay,
                outputFolder,
                _currentGuest.Id,
                ConfigManager.Current.SelectedPreset,
                cropAspect,
                ConfigManager.Current.LogoPath,
                ConfigManager.Current.DarkLogoPath,
                ConfigManager.Current.Logos,
                ConfigManager.Current.WhiteBalanceWarmth);
            _lastFramedPhotoPath = framedPhoto;

            // Update guest record
            _currentGuest.RawPhotoPath = rawPhotoPath;
            _currentGuest.FramedPhotoPath = framedPhoto;
            _currentGuest.ThumbnailPath = Path.Combine(outputFolder, string.Format("thumb_{0}.jpg", _currentGuest.Id));

            // Save to session
            SessionManager.Instance.AddOrUpdateGuest(_currentGuest);
            UpdateGuestCountDisplay();

            // Display on Operator review card
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(framedPhoto);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                imgCapturedPreview.Source = bmp;
                cardReview.Visibility = Visibility.Visible;
            }
            catch { }

            // Display on Guest Screen until Done & Next Guest (or Retake / Live View) is pressed
            if (_guestWindow != null)
            {
                _guestWindow.ShowReviewPhoto(framedPhoto, 0);
            }

            // Auto-print if enabled
            if (ConfigManager.Current.AutoPrint)
            {
                PrintCurrentPhoto();
            }

            // Restart live view
            CameraManager.Instance.StartLiveView();
        }

        private void CameraManager_CaptureError(string error)
        {
            bannerCountdown.Visibility = Visibility.Collapsed;
            MessageBox.Show(error, "Camera Capture Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            CameraManager.Instance.StartLiveView();
        }

        private void CameraManager_SettingError(string error)
        {
            txtLastCaptureTime.Text = "Camera setting error: " + error;
            PopulateCameraExposureControls();
        }

        private void BtnPrintCurrent_Click(object sender, RoutedEventArgs e)
        {
            PrintCurrentPhoto();
        }

        private void PrintCurrentPhoto()
        {
            string photo = !string.IsNullOrEmpty(_lastFramedPhotoPath) ? _lastFramedPhotoPath : _lastCapturedPhotoPath;
            if (File.Exists(photo))
            {
                bool printed = PrintManager.PrintPhoto(photo, ConfigManager.Current.SelectedPrinter, ConfigManager.Current.PrintCopies);
                if (printed && _currentGuest != null)
                {
                    SessionManager.Instance.IncrementPrintCount(_currentGuest.Id);
                }
            }
        }

        private void ImgCapturedPreview_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            ShowCurrentPhotoOnBigScreen();
        }

        private void BtnPreviewBigScreen_Click(object sender, RoutedEventArgs e)
        {
            ShowCurrentPhotoOnBigScreen();
        }

        private void BtnHideBigScreenPreview_Click(object sender, RoutedEventArgs e)
        {
            if (_guestWindow != null)
            {
                _guestWindow.HideReviewPhoto();
            }
        }

        private void ShowCurrentPhotoOnBigScreen()
        {
            string photo = !string.IsNullOrEmpty(_lastFramedPhotoPath) ? _lastFramedPhotoPath : _lastCapturedPhotoPath;
            if (!string.IsNullOrEmpty(photo) && File.Exists(photo))
            {
                OpenGuestWindow();
                _guestWindow.ShowReviewPhoto(photo, 0);
            }
        }

        private void BtnRetake_Click(object sender, RoutedEventArgs e)
        {
            cardReview.Visibility = Visibility.Collapsed;
            if (_guestWindow != null) _guestWindow.HideReviewPhoto();
            BtnCaptureCountdown_Click(sender, e);
        }

        private void BtnNextGuest_Click(object sender, RoutedEventArgs e)
        {
            txtGuestName.Text = "";
            txtGuestWhatsApp.Text = "";
            cardReview.Visibility = Visibility.Collapsed;
            _currentGuest = null;
            if (_guestWindow != null)
            {
                _guestWindow.HideReviewPhoto();
                _guestWindow.SetGuestGreeting("");
            }
        }

        private void BtnOpenEndOfEvent_Click(object sender, RoutedEventArgs e)
        {
            var win = new EndOfEventWindow();
            win.Owner = this;
            win.ShowDialog();
            UpdateGuestCountDisplay();
        }

        private void UpdateGuestCountDisplay()
        {
            int count = SessionManager.Instance.Guests.Count;
            txtSessionGuestCount.Text = string.Format("{0} Guests Registered", count);
            txtLastCaptureTime.Text = count > 0 ? string.Format("(Last: {0:hh:mm tt})", DateTime.Now) : "";
        }
    }
}
