using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PhotoBoothPro.Core;

namespace PhotoBoothPro.Views
{
    public partial class GuestWindow : Window
    {
        private DispatcherTimer _countdownTimer;
        private int _currentCount = 0;
        private Action _onCountdownFinished;
        private DispatcherTimer _reviewTimer;

        public GuestWindow()
        {
            InitializeComponent();
            txtEventTitle.Text = ConfigManager.Current.EventName.ToUpper();
            CameraManager.Instance.FrameAvailable += CameraManager_FrameAvailable;
            if (CameraManager.Instance.LiveViewBitmap != null)
            {
                imgLiveView.Source = CameraManager.Instance.LiveViewBitmap;
            }
            SetOverlay(ConfigManager.Current.SelectedFrameOverlay);
            RefreshBranding();
            ApplyViewMode(ConfigManager.Current.GuestScreenViewMode);
        }

        public void ApplyViewMode(string viewMode)
        {
            Dispatcher.Invoke(new Action(() =>
            {
                bool isFullFrame = string.Equals(viewMode, "Full Frame (Uncropped)", StringComparison.OrdinalIgnoreCase);
                var stretch = isFullFrame ? System.Windows.Media.Stretch.Uniform : System.Windows.Media.Stretch.UniformToFill;
                imgLiveView.Stretch = stretch;
                imgReview.Stretch = stretch;
            }));
        }

        public void RefreshBranding()
        {
            Dispatcher.Invoke(new Action(() =>
            {
                txtEventTitle.Text = ConfigManager.Current.EventName.ToUpper();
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
                        imgGuestLogo.Source = bmp;
                        imgGuestLogo.Visibility = Visibility.Visible;
                        txtGuestLogoFallback.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        imgGuestLogo.Source = null;
                        imgGuestLogo.Visibility = Visibility.Collapsed;
                        txtGuestLogoFallback.Visibility = Visibility.Visible;
                    }
                }
                catch
                {
                    imgGuestLogo.Source = null;
                    imgGuestLogo.Visibility = Visibility.Collapsed;
                    txtGuestLogoFallback.Visibility = Visibility.Visible;
                }
            }));
        }

        public void SetOverlay(string overlayPath)
        {
            Dispatcher.Invoke(new Action(() =>
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(overlayPath) && File.Exists(overlayPath))
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.UriSource = new Uri(overlayPath);
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        imgOverlay.Source = bmp;
                        imgOverlay.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        imgOverlay.Source = null;
                        imgOverlay.Visibility = Visibility.Collapsed;
                    }
                }
                catch
                {
                    imgOverlay.Source = null;
                    imgOverlay.Visibility = Visibility.Collapsed;
                }
            }));
        }

        private void CameraManager_FrameAvailable(BitmapSource frame)
        {
            if (imgLiveView.Source != frame)
            {
                imgLiveView.Source = frame;
            }
        }

        public void SetGuestGreeting(string name)
        {
            Dispatcher.Invoke(new Action(() =>
            {
                txtGuestGreeting.Text = string.IsNullOrWhiteSpace(name) ? "Strike a Pose!" : string.Format("Welcome, {0}!", name);
            }));
        }

        private string _currentOrientation = "Horizontal";
        private bool _isSingleMonitor = true;

        public void ApplyOrientation(string orientation, bool isSingleMonitor)
        {
            Dispatcher.Invoke(new Action(() =>
            {
                _currentOrientation = string.IsNullOrEmpty(orientation) ? "Horizontal" : orientation;
                _isSingleMonitor = isSingleMonitor;
                bool isVertical = string.Equals(_currentOrientation, "Vertical", StringComparison.OrdinalIgnoreCase);

                if (isSingleMonitor)
                {
                    WindowState = WindowState.Normal;
                    if (isVertical)
                    {
                        Width = 540;
                        Height = 860;
                    }
                    else
                    {
                        Width = 800;
                        Height = 550;
                    }
                }

                txtEventTitle.FontSize = isVertical ? 18 : 24;
                txtGuestGreeting.FontSize = isVertical ? 16 : 20;
                txtFooterPrompt.FontSize = isVertical ? 15 : 18;

                UpdateGuestStageBounds();
            }));
        }

        private void RootHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateGuestStageBounds();
        }

        private void UpdateGuestStageBounds()
        {
            double availW = rootHost.ActualWidth;
            double availH = rootHost.ActualHeight;
            if (availW <= 0 || availH <= 0) return;

            bool isVertical = string.Equals(_currentOrientation, "Vertical", StringComparison.OrdinalIgnoreCase);

            if (_isSingleMonitor)
            {
                guestStage.Width = availW;
                guestStage.Height = availH;
                return;
            }

            // On a secondary monitor, if the monitor's physical orientation already matches the chosen mode, fill it.
            // Otherwise constrain guestStage to 16:9 (Horizontal) or 9:16 (Vertical) centered on the black screen.
            bool monitorIsVertical = availH > availW;
            if (monitorIsVertical == isVertical)
            {
                guestStage.Width = availW;
                guestStage.Height = availH;
                return;
            }

            double targetAspect = isVertical ? (9.0 / 16.0) : (16.0 / 9.0);
            double w = availW;
            double h = w / targetAspect;
            if (h > availH)
            {
                h = availH;
                w = h * targetAspect;
            }

            guestStage.Width = Math.Max(1, w);
            guestStage.Height = Math.Max(1, h);
        }

        public void StartCountdown(int seconds, Action onFinished)
        {
            Dispatcher.Invoke(new Action(() =>
            {
                reviewBackdrop.Visibility = Visibility.Collapsed;
                imgLiveView.Visibility = Visibility.Visible;
                borderFooterPrompt.Visibility = Visibility.Visible;

                _currentCount = seconds;
                _onCountdownFinished = onFinished;

                txtCountdownNumber.Text = _currentCount.ToString();
                gridCountdown.Visibility = Visibility.Visible;

                _countdownTimer = new DispatcherTimer();
                _countdownTimer.Interval = TimeSpan.FromSeconds(1);
                _countdownTimer.Tick += CountdownTimer_Tick;
                _countdownTimer.Start();
            }));
        }

        private void CountdownTimer_Tick(object sender, EventArgs e)
        {
            _currentCount--;
            if (_currentCount > 0)
            {
                txtCountdownNumber.Text = _currentCount.ToString();
            }
            else if (_currentCount == 0)
            {
                txtCountdownNumber.Text = "OK";
                txtCountdownSub.Text = "SMILE!";
            }
            else
            {
                _countdownTimer.Stop();
                gridCountdown.Visibility = Visibility.Collapsed;
                TriggerFlashAnimation();
                if (_onCountdownFinished != null) _onCountdownFinished();
            }
        }

        public void TriggerFlashAnimation()
        {
            Dispatcher.Invoke(new Action(() =>
            {
                var anim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(400));
                rectFlash.BeginAnimation(UIElement.OpacityProperty, anim);
            }));
        }

        public void ShowReviewPhoto(string photoPath, int durationSeconds)
        {
            Dispatcher.Invoke(new Action(() =>
            {
                if (!File.Exists(photoPath)) return;

                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(photoPath);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();

                    imgReview.Source = bitmap;
                    reviewBackdrop.Visibility = Visibility.Visible;
                    borderFooterPrompt.Visibility = Visibility.Collapsed;

                    if (_reviewTimer != null) _reviewTimer.Stop();
                    if (durationSeconds > 0)
                    {
                        _reviewTimer = new DispatcherTimer();
                        _reviewTimer.Interval = TimeSpan.FromSeconds(durationSeconds);
                        _reviewTimer.Tick += (s, args) =>
                        {
                            _reviewTimer.Stop();
                            reviewBackdrop.Visibility = Visibility.Collapsed;
                            borderFooterPrompt.Visibility = Visibility.Visible;
                        };
                        _reviewTimer.Start();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error showing review: " + ex.Message);
                }
            }));
        }

        public void HideReviewPhoto()
        {
            Dispatcher.Invoke(new Action(() =>
            {
                if (_reviewTimer != null) _reviewTimer.Stop();
                reviewBackdrop.Visibility = Visibility.Collapsed;
                borderFooterPrompt.Visibility = Visibility.Visible;
            }));
        }

        protected override void OnClosed(EventArgs e)
        {
            CameraManager.Instance.FrameAvailable -= CameraManager_FrameAvailable;
            base.OnClosed(e);
        }
    }
}
