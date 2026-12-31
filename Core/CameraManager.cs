using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CameraControl.Devices;
using CameraControl.Devices.Classes;

namespace PhotoBoothPro.Core
{
    public class CameraManager
    {
        private static CameraManager _instance;
        public static CameraManager Instance
        {
            get
            {
                if (_instance == null) _instance = new CameraManager();
                return _instance;
            }
        }

        public CameraDeviceManager DeviceManager { get; private set; }

        public ICameraDevice CurrentCamera
        {
            get
            {
                return DeviceManager != null ? DeviceManager.SelectedCameraDevice : null;
            }
        }

        public bool IsConnected
        {
            get
            {
                return CurrentCamera != null && CurrentCamera.IsConnected;
            }
        }

        public string CameraName
        {
            get
            {
                return CurrentCamera != null ? CurrentCamera.DeviceName : "No Camera Connected";
            }
        }

        public int BatteryPercentage
        {
            get
            {
                try
                {
                    if (CurrentCamera != null && CurrentCamera.IsConnected)
                        return CurrentCamera.Battery;
                }
                catch { }
                return -1;
            }
        }

        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint uMilliseconds);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint uMilliseconds);

        private Thread _liveViewThread;
        private Thread _decodeThread;
        private volatile bool _isLiveViewRunning = false;
        private volatile bool _isCapturing = false;
        private volatile bool _isUpdatingSetting = false;
        private readonly object _cameraIoLock = new object();

        // Producer -> Consumer raw JPEG handoff (single-slot latest-frame buffer)
        private readonly object _rawLock = new object();
        private readonly AutoResetEvent _rawFrameSignal = new AutoResetEvent(false);
        private byte[] _rawStagingBuffer;
        private int _rawStagingLength;
        private bool _hasRawFrame;
        private byte[] _rawDecodeBuffer;

        // Consumer -> UI triple-buffered decoded pixel handoff
        private readonly object _frameLock = new object();
        private byte[] _decodePixelBuffer;
        private byte[] _stagingPixelBuffer;
        private byte[] _uiPixelBuffer;
        private int _frameWidth;
        private int _frameHeight;
        private int _frameStride;
        private PixelFormat _frameFormat;
        private bool _hasDecodedFrame;
        private volatile bool _isUiDispatchPending = false;

        public WriteableBitmap LiveViewBitmap { get; private set; }

        public event Action<BitmapSource> FrameAvailable;
        public event Action CameraStatusChanged;
        public event Action<string> PhotoCapturedAndTransferred;
        public event Action<string> CaptureError;
        public event Action<string> SettingError;

        private CameraManager()
        {
            DeviceManager = new CameraDeviceManager();
            DeviceManager.DetectWebcams = true; // Include webcams & virtual phone webcams (e.g. DroidCam, Iriun, Camo)
            DeviceManager.DetectWebcams = false; // Disabled: Accord.Video.DirectShow throws AccessViolationException on startup
            DeviceManager.CameraConnected += DeviceManager_CameraConnected;
            DeviceManager.CameraDisconnected += DeviceManager_CameraDisconnected;
            DeviceManager.PhotoCaptured += DeviceManager_PhotoCaptured;
        }

        public IList<ICameraDevice> GetConnectedCameras()
        {
            if (DeviceManager != null && DeviceManager.ConnectedDevices != null)
            {
                return DeviceManager.ConnectedDevices;
            }
            return new List<ICameraDevice>();
        }

        public void SelectCamera(ICameraDevice device)
        {
            if (DeviceManager == null || device == null || device == CurrentCamera)
                return;

            StopLiveView();
            DeviceManager.SelectedCameraDevice = device;

            var app = Application.Current;
            if (app != null)
            {
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (CameraStatusChanged != null) CameraStatusChanged();
                    StartLiveView();
                }));
            }
        }

        public void Initialize()
        {
            try
            {
                DeviceManager.ConnectToCamera();
                if (IsConnected && !_isLiveViewRunning)
                {
                    StartLiveView();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Camera init error: " + ex.Message);
            }
        }

        private void DeviceManager_CameraConnected(ICameraDevice cameraDevice)
        {
            Application.Current.Dispatcher.Invoke(new Action(() =>
            {
                if (CameraStatusChanged != null) CameraStatusChanged();
                StartLiveView();
            }));
        }

        private void DeviceManager_CameraDisconnected(ICameraDevice cameraDevice)
        {
            StopLiveView();
            Application.Current.Dispatcher.Invoke(new Action(() =>
            {
                if (CameraStatusChanged != null) CameraStatusChanged();
            }));
        }

        public void StartLiveView()
        {
            if (CurrentCamera == null || !CurrentCamera.IsConnected)
                return;

            if (_isLiveViewRunning)
                return;

            _isLiveViewRunning = true;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool cameraReady = false;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    if (!_isLiveViewRunning || CurrentCamera == null || !CurrentCamera.IsConnected)
                    {
                        _isLiveViewRunning = false;
                        return;
                    }

                    try
                    {
                        CurrentCamera.StartLiveView();
                        cameraReady = true;
                        break;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(string.Format("StartLiveView attempt {0} failed: {1}", attempt + 1, ex.Message));
                        Thread.Sleep(250);
                    }
                }

                if (!cameraReady)
                {
                    _isLiveViewRunning = false;
                    return;
                }

                EnableLiveViewExposurePreview();

                var app = Application.Current;
                if (app != null)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (CameraStatusChanged != null) CameraStatusChanged();
                    }));
                }

                _decodeThread = new Thread(DecodeLoop)
                {
                    IsBackground = true,
                    Name = "DSLR_Decode_Thread"
                };
                _decodeThread.Start();

                _liveViewThread = new Thread(LiveViewLoop)
                {
                    IsBackground = true,
                    Name = "DSLR_LiveView_Thread"
                };
                _liveViewThread.Start();
            });
        }

        public void StopLiveView()
        {
            _isLiveViewRunning = false;
            _rawFrameSignal.Set();
            try
            {
                if (CurrentCamera != null && CurrentCamera.IsConnected)
                {
                    CurrentCamera.StopLiveView();
                }
            }
            catch { }
        }

        private void LiveViewLoop()
        {
            var stopwatch = new System.Diagnostics.Stopwatch();
            bool timerBoosted = false;
            try
            {
                timerBoosted = TimeBeginPeriod(1) == 0;
            }
            catch { }

            try
            {
                while (_isLiveViewRunning)
                {
                    if (_isCapturing || _isUpdatingSetting || CurrentCamera == null || !CurrentCamera.IsConnected)
                    {
                        Thread.Sleep(25);
                        continue;
                    }

                    stopwatch.Restart();

                    try
                    {
                        LiveViewData data;
                        lock (_cameraIoLock)
                        {
                            data = CurrentCamera.GetLiveViewImage();
                        }
                        if (data != null && data.ImageData != null && data.ImageData.Length > 0)
                        {
                            int offset = data.ImageDataPosition;
                            if (offset < 0 || offset >= data.ImageData.Length)
                            {
                                offset = 0;
                            }

                            // Robust JPEG header check: if offset does not point to JPEG SOI marker (0xFF, 0xD8),
                            // scan the beginning of the buffer to locate it (e.g. past Nikon/Canon headers)
                            if (data.ImageData.Length > offset + 1 && (data.ImageData[offset] != 0xFF || data.ImageData[offset + 1] != 0xD8))
                            {
                                int searchLimit = Math.Min(data.ImageData.Length - 1, 1024);
                                for (int i = 0; i < searchLimit; i++)
                                {
                                    if (data.ImageData[i] == 0xFF && data.ImageData[i + 1] == 0xD8)
                                    {
                                        offset = i;
                                        break;
                                    }
                                }
                            }

                            int count = data.ImageData.Length - offset;
                            if (count > 0)
                            {
                                lock (_rawLock)
                                {
                                    if (_rawStagingBuffer == null || _rawStagingBuffer.Length < count)
                                    {
                                        _rawStagingBuffer = new byte[count];
                                    }
                                    Buffer.BlockCopy(data.ImageData, offset, _rawStagingBuffer, 0, count);
                                    _rawStagingLength = count;
                                    _hasRawFrame = true;
                                }
                                _rawFrameSignal.Set();
                            }
                        }
                    }
                    catch
                    {
                        // Frame drop during camera state change is normal
                    }

                    stopwatch.Stop();
                    // Target ~30 FPS (33ms). With 1ms timer resolution, sleep only the remaining budget.
                    int elapsed = (int)stopwatch.ElapsedMilliseconds;
                    int remainingDelay = 33 - elapsed;
                    if (remainingDelay > 1)
                    {
                        Thread.Sleep(remainingDelay);
                    }
                }
            }
            finally
            {
                if (timerBoosted)
                {
                    try { TimeEndPeriod(1); } catch { }
                }
            }
        }

        private void DecodeLoop()
        {
            while (_isLiveViewRunning)
            {
                _rawFrameSignal.WaitOne(100);
                if (!_isLiveViewRunning) break;

                int rawLength = 0;
                lock (_rawLock)
                {
                    if (!_hasRawFrame || _rawStagingLength <= 0)
                        continue;

                    byte[] tmp = _rawDecodeBuffer;
                    _rawDecodeBuffer = _rawStagingBuffer;
                    _rawStagingBuffer = tmp;

                    rawLength = _rawStagingLength;
                    _hasRawFrame = false;
                }

                try
                {
                    using (var ms = new MemoryStream(_rawDecodeBuffer, 0, rawLength, false))
                    {
                        var decoder = BitmapDecoder.Create(
                            ms,
                            BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.PreservePixelFormat,
                            BitmapCacheOption.None);

                        if (decoder.Frames.Count == 0) continue;

                        BitmapFrame frame = decoder.Frames[0];
                        int width = frame.PixelWidth;
                        int height = frame.PixelHeight;
                        PixelFormat format = frame.Format;
                        int stride = (width * format.BitsPerPixel + 7) / 8;
                        int requiredBytes = stride * height;

                        if (width <= 0 || height <= 0 || requiredBytes <= 0) continue;

                        if (_decodePixelBuffer == null || _decodePixelBuffer.Length < requiredBytes)
                        {
                            _decodePixelBuffer = new byte[requiredBytes];
                        }

                        frame.CopyPixels(_decodePixelBuffer, stride, 0);

                        string preset = ConfigManager.Current.SelectedPreset;
                        int wbWarmth = ConfigManager.Current.WhiteBalanceWarmth;
                        if ((!string.IsNullOrEmpty(preset) && preset != "None (Original)") || wbWarmth != 0)
                        {
                            int bpp = format.BitsPerPixel / 8;
                            if (bpp == 3 || bpp == 4)
                            {
                                ImageCompositor.ApplyPresetToBuffer(_decodePixelBuffer, width, height, stride, bpp, preset, wbWarmth);
                            }
                        }

                        lock (_frameLock)
                        {
                            byte[] tmp = _stagingPixelBuffer;
                            _stagingPixelBuffer = _decodePixelBuffer;
                            _decodePixelBuffer = tmp;

                            _frameWidth = width;
                            _frameHeight = height;
                            _frameStride = stride;
                            _frameFormat = format;
                            _hasDecodedFrame = true;
                        }

                        if (!_isUiDispatchPending)
                        {
                            var app = Application.Current;
                            if (app != null)
                            {
                                _isUiDispatchPending = true;
                                app.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(RenderFrameOnUiThread));
                            }
                        }
                    }
                }
                catch
                {
                    // Corrupted or partial live view JPEG frame; skip cleanly
                }
            }
        }

        private void RenderFrameOnUiThread()
        {
            try
            {
                int width, height, stride;
                PixelFormat format;

                lock (_frameLock)
                {
                    if (!_hasDecodedFrame || _stagingPixelBuffer == null)
                        return;

                    byte[] tmp = _uiPixelBuffer;
                    _uiPixelBuffer = _stagingPixelBuffer;
                    _stagingPixelBuffer = tmp;

                    width = _frameWidth;
                    height = _frameHeight;
                    stride = _frameStride;
                    format = _frameFormat;
                    _hasDecodedFrame = false;
                }

                bool surfaceChanged = LiveViewBitmap == null ||
                                      LiveViewBitmap.PixelWidth != width ||
                                      LiveViewBitmap.PixelHeight != height ||
                                      LiveViewBitmap.Format != format;

                if (surfaceChanged)
                {
                    LiveViewBitmap = new WriteableBitmap(width, height, 96, 96, format, null);
                }

                LiveViewBitmap.WritePixels(new Int32Rect(0, 0, width, height), _uiPixelBuffer, stride, 0);

                if (surfaceChanged && FrameAvailable != null)
                {
                    FrameAvailable(LiveViewBitmap);
                }
            }
            catch
            {
                // Ignore transient rendering errors on shutdown
            }
            finally
            {
                _isUiDispatchPending = false;
            }
        }

        public void TriggerCapture(string destinationFilePath)
        {
            if (CurrentCamera == null || !CurrentCamera.IsConnected)
            {
                if (CaptureError != null) CaptureError("No camera connected.");
                return;
            }

            _pendingCapturePath = destinationFilePath;
            _isCapturing = true;

            // Stop live view so DSLR mirror and shutter can fire cleanly
            StopLiveView();

            try
            {
                CurrentCamera.CapturePhoto();
            }
            catch (Exception ex)
            {
                _isCapturing = false;
                StartLiveView();
                if (CaptureError != null) CaptureError("Capture failed: " + ex.Message);
            }
        }

        private string _pendingCapturePath;

        private void DeviceManager_PhotoCaptured(object sender, PhotoCapturedEventArgs eventArgs)
        {
            ThreadPool.QueueUserWorkItem(new WaitCallback(_ =>
            {
                try
                {
                    string target = _pendingCapturePath;
                    if (string.IsNullOrWhiteSpace(target))
                    {
                        target = Path.Combine(ConfigManager.Current.CaptureFolder, string.Format("capture_{0:yyyyMMdd_HHmmss}.jpg", DateTime.Now));
                    }

                    string dir = Path.GetDirectoryName(target);
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                    if (eventArgs.CameraDevice != null)
                    {
                        eventArgs.CameraDevice.TransferFile(eventArgs.Handle, target);
                    }

                    _isCapturing = false;

                    Application.Current.Dispatcher.Invoke(new Action(() =>
                    {
                        if (PhotoCapturedAndTransferred != null) PhotoCapturedAndTransferred(target);
                    }));
                }
                catch (Exception ex)
                {
                    _isCapturing = false;
                    Application.Current.Dispatcher.Invoke(new Action(() =>
                    {
                        if (CaptureError != null) CaptureError("Transfer error: " + ex.Message);
                    }));
                }
            }));
        }

        // Camera setting helpers
        public IEnumerable<string> GetIsoValues()
        {
            if (CurrentCamera != null && CurrentCamera.IsoNumber != null && CurrentCamera.IsoNumber.Values != null)
                return CurrentCamera.IsoNumber.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentIso()
        {
            if (CurrentCamera != null && CurrentCamera.IsoNumber != null)
                return CurrentCamera.IsoNumber.Value;
            return "";
        }

        private void EnableLiveViewExposurePreview()
        {
            try
            {
                if (CurrentCamera == null || CurrentCamera.AdvancedProperties == null)
                    return;

                foreach (var prop in CurrentCamera.AdvancedProperties)
                {
                    if (prop == null || string.IsNullOrEmpty(prop.Name) || !prop.Available || prop.Values == null)
                        continue;

                    string name = prop.Name.ToLowerInvariant();
                    if (name.Contains("exposurepreview") || name.Contains("exposure preview") || name.Contains("exposuresimulation"))
                    {
                        foreach (string val in prop.Values)
                        {
                            if (string.Equals(val, "On", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(val, "Enable", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(val, "Enabled", StringComparison.OrdinalIgnoreCase))
                            {
                                lock (_cameraIoLock)
                                {
                                    prop.Value = val;
                                }
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void SetPropertyWithFallback(PropertyValue<long> prop, string value)
        {
            if (CurrentCamera == null || !CurrentCamera.IsConnected || prop == null || string.IsNullOrEmpty(value))
                return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                _isUpdatingSetting = true;
                try
                {
                    lock (_cameraIoLock)
                    {
                        if (CurrentCamera == null || !CurrentCamera.IsConnected)
                            return;

                        bool wasLiveView = _isLiveViewRunning;
                        try
                        {
                            if (wasLiveView)
                            {
                                CurrentCamera.StopLiveView();
                                Thread.Sleep(120);
                            }

                            prop.Value = value;
                            Thread.Sleep(80);
                        }
                        finally
                        {
                            if (wasLiveView && _isLiveViewRunning && CurrentCamera != null && CurrentCamera.IsConnected)
                            {
                                try
                                {
                                    CurrentCamera.StartLiveView();
                                    EnableLiveViewExposurePreview();
                                }
                                catch { }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    var app = Application.Current;
                    if (app != null && SettingError != null)
                    {
                        app.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (SettingError != null) SettingError(ex.Message);
                        }));
                    }
                }
                finally
                {
                    _isUpdatingSetting = false;
                }
            });
        }

        private void ExecuteCameraPropertyChange(Action apply)
        {
            if (CurrentCamera == null || !CurrentCamera.IsConnected)
                return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                _isUpdatingSetting = true;
                try
                {
                    lock (_cameraIoLock)
                    {
                        if (CurrentCamera == null || !CurrentCamera.IsConnected)
                            return;

                        try
                        {
                            apply();
                        }
                        catch
                        {
                            Thread.Sleep(80);
                            apply();
                        }
                    }
                }
                catch (Exception ex)
                {
                    var app = Application.Current;
                    if (app != null && SettingError != null)
                    {
                        app.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (SettingError != null) SettingError(ex.Message);
                        }));
                    }
                }
                finally
                {
                    _isUpdatingSetting = false;
                }
            });
        }

        public bool IsIsoEnabled() { return CurrentCamera != null && CurrentCamera.IsoNumber != null && CurrentCamera.IsoNumber.IsEnabled; }
        public bool IsShutterEnabled() { return CurrentCamera != null && CurrentCamera.ShutterSpeed != null && CurrentCamera.ShutterSpeed.IsEnabled; }
        public bool IsApertureEnabled() { return CurrentCamera != null && CurrentCamera.FNumber != null && CurrentCamera.FNumber.IsEnabled; }
        public bool IsWhiteBalanceEnabled() { return CurrentCamera != null && CurrentCamera.WhiteBalance != null && CurrentCamera.WhiteBalance.IsEnabled; }
        public bool IsExposureCompEnabled() { return CurrentCamera != null && CurrentCamera.ExposureCompensation != null && CurrentCamera.ExposureCompensation.IsEnabled; }

        public IEnumerable<string> GetExposureCompValues()
        {
            if (CurrentCamera != null && CurrentCamera.ExposureCompensation != null && CurrentCamera.ExposureCompensation.Values != null)
                return CurrentCamera.ExposureCompensation.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentExposureComp()
        {
            if (CurrentCamera != null && CurrentCamera.ExposureCompensation != null)
                return CurrentCamera.ExposureCompensation.Value;
            return "";
        }

        public void SetExposureComp(string value)
        {
            if (CurrentCamera != null)
                SetPropertyWithFallback(CurrentCamera.ExposureCompensation, value);
        }

        private PropertyValue<long> FindAdvancedPropertyByName(params string[] keywords)
        {
            if (CurrentCamera == null) return null;
            var collections = new[] { CurrentCamera.AdvancedProperties, CurrentCamera.Properties };
            foreach (var col in collections)
            {
                if (col == null) continue;
                foreach (var prop in col)
                {
                    if (prop == null || string.IsNullOrEmpty(prop.Name) || prop.Values == null || prop.Values.Count == 0)
                        continue;

                    foreach (var kw in keywords)
                    {
                        if (prop.Name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                            return prop;
                    }
                }
            }
            return null;
        }

        private PropertyValue<long> FindFlashProperty()
        {
            return FindAdvancedPropertyByName("flash");
        }

        private PropertyValue<long> FindKelvinProperty()
        {
            return FindAdvancedPropertyByName("kelvin", "colortemp", "color temp");
        }

        public bool IsKelvinEnabled()
        {
            var prop = FindKelvinProperty();
            return prop != null && prop.IsEnabled;
        }

        public IEnumerable<string> GetKelvinValues()
        {
            var prop = FindKelvinProperty();
            if (prop != null && prop.Values != null)
                return prop.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentKelvin()
        {
            var prop = FindKelvinProperty();
            return prop != null ? prop.Value : "";
        }

        public void SetKelvin(string value)
        {
            var prop = FindKelvinProperty();
            if (prop != null)
                SetPropertyWithFallback(prop, value);
        }

        public bool IsFlashEnabled()
        {
            var prop = FindFlashProperty();
            return prop != null && prop.IsEnabled;
        }

        public IEnumerable<string> GetFlashValues()
        {
            var prop = FindFlashProperty();
            if (prop != null && prop.Values != null)
                return prop.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentFlash()
        {
            var prop = FindFlashProperty();
            return prop != null ? prop.Value : "";
        }

        public void SetFlash(string value)
        {
            var prop = FindFlashProperty();
            if (prop != null)
                SetPropertyWithFallback(prop, value);
        }

        public void SetIso(string value)
        {
            if (CurrentCamera != null)
                SetPropertyWithFallback(CurrentCamera.IsoNumber, value);
        }

        public IEnumerable<string> GetShutterSpeedValues()
        {
            if (CurrentCamera != null && CurrentCamera.ShutterSpeed != null && CurrentCamera.ShutterSpeed.Values != null)
                return CurrentCamera.ShutterSpeed.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentShutterSpeed()
        {
            if (CurrentCamera != null && CurrentCamera.ShutterSpeed != null)
                return CurrentCamera.ShutterSpeed.Value;
            return "";
        }

        public void SetShutterSpeed(string value)
        {
            if (CurrentCamera != null)
                SetPropertyWithFallback(CurrentCamera.ShutterSpeed, value);
        }

        public IEnumerable<string> GetApertureValues()
        {
            if (CurrentCamera != null && CurrentCamera.FNumber != null && CurrentCamera.FNumber.Values != null)
                return CurrentCamera.FNumber.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentAperture()
        {
            if (CurrentCamera != null && CurrentCamera.FNumber != null)
                return CurrentCamera.FNumber.Value;
            return "";
        }

        public void SetAperture(string value)
        {
            if (CurrentCamera != null)
                SetPropertyWithFallback(CurrentCamera.FNumber, value);
        }

        public IEnumerable<string> GetWhiteBalanceValues()
        {
            if (CurrentCamera != null && CurrentCamera.WhiteBalance != null && CurrentCamera.WhiteBalance.Values != null)
                return CurrentCamera.WhiteBalance.Values;
            return new AsyncObservableCollection<string>();
        }

        public string GetCurrentWhiteBalance()
        {
            if (CurrentCamera != null && CurrentCamera.WhiteBalance != null)
                return CurrentCamera.WhiteBalance.Value;
            return "";
        }

        public void SetWhiteBalance(string value)
        {
            if (CurrentCamera != null)
                SetPropertyWithFallback(CurrentCamera.WhiteBalance, value);
        }

        public void AutoFocus()
        {
            ExecuteCameraPropertyChange(() =>
            {
                CurrentCamera.AutoFocus();
            });
        }
    }
}
