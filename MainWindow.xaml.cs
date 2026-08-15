using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace AnxACv3
{
    /// <summary>
    /// Interface WPF integrada ao motor original do AnxAC.
    /// A geração de cliques, o WH_MOUSE_LL, o áudio e as chamadas P/Invoke
    /// continuam isolados nas classes da pasta Engine.
    /// </summary>
    public partial class MainWindow : Window
    {
        private const int ToggleClickerHotkeyId = 1;
        private const int ToggleUiHotkeyId = 2;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModWin = 0x0008;
        private const uint ModNoRepeat = 0x4000;

        private HotkeyTarget? _capturingHotkey;
        private Button _capturingButton;
        private string _previousHotkeyText = string.Empty;
        private CancellationTokenSource _manualAttachCancellation = new CancellationTokenSource();

        private AudioFeedback _audio;
        private ClickEngine _engine;
        private PhysicalMouseMonitor _mouseMonitor;
        private Forms.NotifyIcon _trayIcon;
        private DispatcherTimer _uiTimer;
        private HwndSource _windowSource;
        private IntPtr _windowHandle;

        private bool _closing;
        private bool _hiddenByHotkey;
        private bool _globalEnabled = true;
        private volatile bool _minecraftOnly = true;
        private volatile bool _allowInMenus;

        private uint _selectedProcessId;
        private string _selectedProcessName = string.Empty;
        private string _selectedWindowTitle = string.Empty;

        private readonly object _targetCacheLock = new object();
        private long _targetCacheUntil;
        private bool _targetCacheValue;
        private uint _cachedProcessId;
        private string _cachedProcessName = string.Empty;

        public MainWindow()
        {
            InitializeComponent();

            ToggleClickerHotkey = new KeyGesture(Key.F6);
            ToggleUiHotkey = new KeyGesture(Key.Insert);

            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            _audio = new AudioFeedback(baseDirectory);
            _engine = new ClickEngine(_audio, IsTargetAllowed);
            _mouseMonitor = new PhysicalMouseMonitor(delegate(bool isLeft, bool down)
            {
                _engine.SetPhysical(isLeft, down);
            });

            InitializeTrayIcon();
            SubscribeEngineIntegration();

            _uiTimer = new DispatcherTimer(DispatcherPriority.Background);
            _uiTimer.Interval = TimeSpan.FromMilliseconds(120);
            _uiTimer.Tick += UiTimer_Tick;
            _uiTimer.Start();

            UpdateCpsLabels();
            ApplyBehaviorSettings();
            SyncEngine();
            UpdateRuntimeStatus();
            UpdateTargetIndicator();
        }

        #region Integration events

        public event EventHandler<ClickSettingsChangedEventArgs> ClickSettingsChanged;
        public event EventHandler<BehaviorSettingsChangedEventArgs> BehaviorSettingsChanged;
        public event EventHandler<MinecraftModeChangedEventArgs> MinecraftModeChanged;
        public event EventHandler ManualWindowAttachRequested;
        public event EventHandler<SoundSettingsChangedEventArgs> SoundSettingsChanged;
        public event EventHandler<HotkeyChangedEventArgs> HotkeyChanged;

        #endregion

        #region Public state

        public KeyGesture ToggleClickerHotkey { get; private set; }
        public KeyGesture ToggleUiHotkey { get; private set; }

        public ClickSettings CurrentClickSettings
        {
            get
            {
                return new ClickSettings
                {
                    LeftEnabled = LeftClickToggle.IsChecked == true,
                    LeftCps = (int)Math.Round(LeftCpsSlider.Value),
                    LeftHumanization = LeftHumanizationCheckBox.IsChecked == true,
                    RightEnabled = RightClickToggle.IsChecked == true,
                    RightCps = (int)Math.Round(RightCpsSlider.Value),
                    RightHumanization = RightHumanizationCheckBox.IsChecked == true
                };
            }
        }

        public BehaviorSettings CurrentBehaviorSettings
        {
            get
            {
                return new BehaviorSettings
                {
                    HoldToClick = HoldToClickToggle.IsChecked == true,
                    AllowInMenus = AllowInMenusToggle.IsChecked == true,
                    MinecraftOnly = MinecraftOnlyToggle.IsChecked == true
                };
            }
        }

        public void SetOperationalStatus(OperationalStatus status)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => SetOperationalStatus(status)));
                return;
            }

            string text;
            Brush color;
            switch (status)
            {
                case OperationalStatus.Armed:
                    text = "ARMADO";
                    color = ResourceBrush("WarningBrush");
                    break;
                case OperationalStatus.Clicking:
                    text = "CLICANDO";
                    color = ResourceBrush("BrandActiveBrush");
                    break;
                case OperationalStatus.Hidden:
                    text = "OCULTO";
                    color = ResourceBrush("SecondaryTextBrush");
                    break;
                default:
                    text = "INATIVO";
                    color = ResourceBrush("MutedTextBrush");
                    break;
            }

            StatusTextBlock.Text = text;
            StatusTextBlock.Foreground = color;
            StatusLed.Fill = color;
            StatusGlow.Fill = color;
            StatusGlow.Opacity = status == OperationalStatus.Inactive ? 0.15 : 0.52;
        }

        public void SetDetectedWindow(string processName, string clientName, bool detected)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => SetDetectedWindow(processName, clientName, detected)));
                return;
            }

            if (detected)
            {
                DetectedWindowTextBlock.Text = string.IsNullOrWhiteSpace(clientName)
                    ? "Minecraft detectado"
                    : clientName;
                DetectedProcessTextBlock.Text = string.IsNullOrWhiteSpace(processName)
                    ? "JANELA ANEXADA"
                    : NormalizeProcessDisplay(processName);
                DetectedWindowLed.Fill = ResourceBrush("SuccessBrush");
            }
            else
            {
                DetectedWindowTextBlock.Text = "Nenhuma janela detectada";
                DetectedProcessTextBlock.Text = "AGUARDANDO JAVAW.EXE";
                DetectedWindowLed.Fill = ResourceBrush("MutedTextBrush");
            }
        }

        #endregion

        #region Engine setup

        private void SubscribeEngineIntegration()
        {
            ClickSettingsChanged += delegate { SyncEngine(); };
            BehaviorSettingsChanged += delegate
            {
                ApplyBehaviorSettings();
                SyncEngine();
            };
            MinecraftModeChanged += delegate
            {
                ApplyBehaviorSettings();
                SyncEngine();
            };
            SoundSettingsChanged += SoundSettingsChanged_Internal;
            HotkeyChanged += delegate { RegisterGlobalHotkeys(); };
            ManualWindowAttachRequested += delegate { CaptureForegroundWindow(); };
        }

        private void ApplyBehaviorSettings()
        {
            _minecraftOnly = MinecraftOnlyToggle.IsChecked == true;
            _allowInMenus = AllowInMenusToggle.IsChecked == true;
            InvalidateTargetCache();
        }

        private void SyncEngine()
        {
            if (_engine == null || !Dispatcher.CheckAccess())
            {
                return;
            }

            ClickSettings click = CurrentClickSettings;
            BehaviorSettings behavior = CurrentBehaviorSettings;
            _engine.Configure(
                _globalEnabled && click.LeftEnabled,
                _globalEnabled && click.RightEnabled,
                behavior.HoldToClick,
                click.LeftCps,
                click.RightCps,
                click.LeftHumanization ? 2 : 0,
                click.RightHumanization ? 2 : 0,
                AsyncSoundsToggle.IsChecked == true);
            UpdateRuntimeStatus();
        }

        private void SoundSettingsChanged_Internal(object sender, SoundSettingsChangedEventArgs e)
        {
            if (_audio != null)
            {
                _audio.SetProfile(MapSoundProfile(e.ProfileId));
            }
            SyncEngine();
        }

        private static string MapSoundProfile(string profileId)
        {
            if (string.Equals(profileId, "LogitechGeneric", StringComparison.OrdinalIgnoreCase))
            {
                return "Logitech";
            }
            if (string.Equals(profileId, "RazerSwitch", StringComparison.OrdinalIgnoreCase))
            {
                return "Razer";
            }
            return "GPro";
        }

        #endregion

        #region Native window and hotkeys

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _windowHandle = new WindowInteropHelper(this).Handle;
            _windowSource = HwndSource.FromHwnd(_windowHandle);
            if (_windowSource != null)
            {
                _windowSource.AddHook(WindowMessageHook);
            }
            RegisterGlobalHotkeys();
        }

        private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != Native.WM_HOTKEY)
            {
                return IntPtr.Zero;
            }

            int id = wParam.ToInt32();
            if (id == ToggleClickerHotkeyId)
            {
                _globalEnabled = !_globalEnabled;
                SyncEngine();
                handled = true;
            }
            else if (id == ToggleUiHotkeyId)
            {
                ToggleGuiVisibility();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private bool RegisterGlobalHotkeys()
        {
            if (_windowHandle == IntPtr.Zero)
            {
                return false;
            }

            Native.UnregisterHotKey(_windowHandle, ToggleClickerHotkeyId);
            Native.UnregisterHotKey(_windowHandle, ToggleUiHotkeyId);
            bool clickerRegistered = RegisterGesture(ToggleClickerHotkeyId, ToggleClickerHotkey);
            bool uiRegistered = RegisterGesture(ToggleUiHotkeyId, ToggleUiHotkey);

            ToggleClickerHotkeyButton.ToolTip = clickerRegistered
                ? "Clique e pressione o novo atalho"
                : "Este atalho já está em uso por outro programa";
            ToggleUiHotkeyButton.ToolTip = uiRegistered
                ? "Clique e pressione o novo atalho"
                : "Este atalho já está em uso por outro programa";
            return clickerRegistered && uiRegistered;
        }

        private bool RegisterGesture(int id, KeyGesture gesture)
        {
            uint modifiers = ToNativeModifiers(gesture.Modifiers) | ModNoRepeat;
            uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(gesture.Key);
            return Native.RegisterHotKey(_windowHandle, id, modifiers, virtualKey);
        }

        private static uint ToNativeModifiers(ModifierKeys modifiers)
        {
            uint native = 0;
            if ((modifiers & ModifierKeys.Alt) != 0) native |= ModAlt;
            if ((modifiers & ModifierKeys.Control) != 0) native |= ModControl;
            if ((modifiers & ModifierKeys.Shift) != 0) native |= ModShift;
            if ((modifiers & ModifierKeys.Windows) != 0) native |= ModWin;
            return native;
        }

        private void ToggleGuiVisibility()
        {
            if (IsVisible) HideGui(); else ShowGui();
        }

        private void HideGui()
        {
            _hiddenByHotkey = true;
            SetOperationalStatus(OperationalStatus.Hidden);
            Hide();
            if (_trayIcon != null) _trayIcon.Visible = true;
        }

        private void ShowGui()
        {
            _hiddenByHotkey = false;
            Show();
            WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
            if (_trayIcon != null) _trayIcon.Visible = false;
            UpdateRuntimeStatus();
        }

        private void InitializeTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Text = "AnxAC v3";
            _trayIcon.Visible = false;
            try
            {
                _trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                    Process.GetCurrentProcess().MainModule.FileName);
            }
            catch
            {
                _trayIcon.Icon = System.Drawing.SystemIcons.Application;
            }
            _trayIcon.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(ShowGui)); };
        }

        #endregion

        #region Minecraft filtering

        private bool IsTargetAllowed()
        {
            long timestamp = Stopwatch.GetTimestamp();
            lock (_targetCacheLock)
            {
                if (timestamp < _targetCacheUntil) return _targetCacheValue;
            }

            IntPtr foregroundWindow = Native.GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero || foregroundWindow == _windowHandle)
            {
                return CacheTargetResult(false, timestamp);
            }

            uint processId;
            string processName;
            string windowTitle;
            ReadWindowIdentity(foregroundWindow, out processId, out processName, out windowTitle);
            bool manuallySelected = _selectedProcessId != 0 && processId == _selectedProcessId;
            bool minecraftDetected = IsMinecraftWindow(processName, windowTitle);
            bool result = true;

            if (_minecraftOnly && !manuallySelected && !minecraftDetected)
            {
                result = false;
            }
            else if ((manuallySelected || minecraftDetected) && !_allowInMenus && MenuCursorVisible())
            {
                result = false;
            }
            return CacheTargetResult(result, timestamp);
        }

        private bool CacheTargetResult(bool result, long timestamp)
        {
            lock (_targetCacheLock)
            {
                _targetCacheValue = result;
                _targetCacheUntil = timestamp + Stopwatch.Frequency / 20;
                return result;
            }
        }

        private void InvalidateTargetCache()
        {
            lock (_targetCacheLock) _targetCacheUntil = 0;
        }

        private void ReadWindowIdentity(IntPtr window, out uint processId, out string processName, out string windowTitle)
        {
            Native.GetWindowThreadProcessId(window, out processId);
            StringBuilder title = new StringBuilder(512);
            Native.GetWindowText(window, title, title.Capacity);
            windowTitle = title.ToString();

            processName = _cachedProcessName;
            if (processId != _cachedProcessId)
            {
                try
                {
                    processName = Process.GetProcessById((int)processId).ProcessName;
                }
                catch
                {
                    processName = string.Empty;
                }
                _cachedProcessId = processId;
                _cachedProcessName = processName;
            }
        }

        private static bool IsMinecraftWindow(string processName, string title)
        {
            return Contains(title, "Minecraft") || Contains(title, "Lunar Client") ||
                   Contains(title, "Badlion") || Contains(title, "Feather") ||
                   Contains(title, "Forge") || Contains(title, "LWJGL") ||
                   Contains(processName, "javaw") || Contains(processName, "Lunar") ||
                   Contains(processName, "Badlion") || Contains(processName, "Feather");
        }

        private static string FriendlyClientName(string processName, string title)
        {
            string combined = processName + " " + title;
            if (Contains(combined, "Lunar")) return "Lunar Client";
            if (Contains(combined, "Badlion")) return "Badlion Client";
            if (Contains(combined, "Feather")) return "Feather Client";
            if (Contains(combined, "Forge")) return "Minecraft Forge";
            return "Minecraft";
        }

        private static bool Contains(string value, string fragment)
        {
            return value != null && value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool MenuCursorVisible()
        {
            Native.CURSORINFO info = default(Native.CURSORINFO);
            info.size = Marshal.SizeOf(typeof(Native.CURSORINFO));
            if (!Native.GetCursorInfo(ref info) || (info.flags & 1) == 0) return false;
            IntPtr arrow = Native.LoadCursor(IntPtr.Zero, (IntPtr)32512);
            IntPtr text = Native.LoadCursor(IntPtr.Zero, (IntPtr)32513);
            IntPtr hand = Native.LoadCursor(IntPtr.Zero, (IntPtr)32649);
            return info.cursor == arrow || info.cursor == text || info.cursor == hand;
        }

        private void CaptureForegroundWindow()
        {
            IntPtr foregroundWindow = Native.GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero || foregroundWindow == _windowHandle)
            {
                SetDetectedWindow(null, null, false);
                return;
            }

            ReadWindowIdentity(foregroundWindow, out _selectedProcessId, out _selectedProcessName, out _selectedWindowTitle);
            InvalidateTargetCache();
            string client = IsMinecraftWindow(_selectedProcessName, _selectedWindowTitle)
                ? FriendlyClientName(_selectedProcessName, _selectedWindowTitle)
                : "Janela anexada manualmente";
            SetDetectedWindow(_selectedProcessName, client, true);
        }

        private void UpdateTargetIndicator()
        {
            if (_selectedProcessId != 0)
            {
                string client = IsMinecraftWindow(_selectedProcessName, _selectedWindowTitle)
                    ? FriendlyClientName(_selectedProcessName, _selectedWindowTitle)
                    : "Janela anexada manualmente";
                SetDetectedWindow(_selectedProcessName, client, true);
                return;
            }

            IntPtr foregroundWindow = Native.GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero || foregroundWindow == _windowHandle)
            {
                SetDetectedWindow(null, null, false);
                return;
            }

            uint processId;
            string processName;
            string title;
            ReadWindowIdentity(foregroundWindow, out processId, out processName, out title);
            bool detected = IsMinecraftWindow(processName, title);
            SetDetectedWindow(processName, detected ? FriendlyClientName(processName, title) : null, detected);
        }

        private static string NormalizeProcessDisplay(string processName)
        {
            string value = processName.Trim();
            if (!value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) value += ".exe";
            return value.ToUpperInvariant();
        }

        #endregion

        #region Window lifecycle

        private void HeaderDragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            ShutdownComponents();
        }

        private void ShutdownComponents()
        {
            if (_closing) return;
            _closing = true;
            _manualAttachCancellation.Cancel();
            _manualAttachCancellation.Dispose();
            if (_uiTimer != null) _uiTimer.Stop();
            if (_windowSource != null) _windowSource.RemoveHook(WindowMessageHook);
            if (_windowHandle != IntPtr.Zero)
            {
                Native.UnregisterHotKey(_windowHandle, ToggleClickerHotkeyId);
                Native.UnregisterHotKey(_windowHandle, ToggleUiHotkeyId);
            }
            if (_mouseMonitor != null) _mouseMonitor.Dispose();
            if (_engine != null) _engine.Dispose();
            if (_audio != null) _audio.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        }

        #endregion

        #region Click and behavior controls

        private void CpsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateCpsLabels();
            RaiseClickSettingsChanged();
        }

        private void ClickControl_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            RaiseClickSettingsChanged();
            UpdateRuntimeStatus();
        }

        private void BehaviorControl_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            EventHandler<BehaviorSettingsChangedEventArgs> handler = BehaviorSettingsChanged;
            if (handler != null) handler(this, new BehaviorSettingsChangedEventArgs(CurrentBehaviorSettings));
        }

        private void MinecraftOnlyToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            EventHandler<MinecraftModeChangedEventArgs> handler = MinecraftModeChanged;
            if (handler != null) handler(this, new MinecraftModeChangedEventArgs(MinecraftOnlyToggle.IsChecked == true));
        }

        private void UpdateCpsLabels()
        {
            if (LeftCpsValueTextBlock != null && LeftCpsSlider != null)
                LeftCpsValueTextBlock.Text = Math.Round(LeftCpsSlider.Value).ToString(CultureInfo.InvariantCulture);
            if (RightCpsValueTextBlock != null && RightCpsSlider != null)
                RightCpsValueTextBlock.Text = Math.Round(RightCpsSlider.Value).ToString(CultureInfo.InvariantCulture);
        }

        private void RaiseClickSettingsChanged()
        {
            if (!IsInitialized || LeftClickToggle == null || RightClickToggle == null) return;
            EventHandler<ClickSettingsChangedEventArgs> handler = ClickSettingsChanged;
            if (handler != null) handler(this, new ClickSettingsChangedEventArgs(CurrentClickSettings));
        }

        #endregion

        #region Manual attachment

        private async void ManualAttachButton_Click(object sender, RoutedEventArgs e)
        {
            _manualAttachCancellation.Cancel();
            _manualAttachCancellation.Dispose();
            _manualAttachCancellation = new CancellationTokenSource();
            CancellationToken token = _manualAttachCancellation.Token;
            ManualAttachButton.IsEnabled = false;
            try
            {
                for (int seconds = 3; seconds >= 1; seconds--)
                {
                    ManualAttachButton.Content = string.Format(CultureInfo.CurrentCulture, "Foque o Minecraft… {0}s", seconds);
                    await Task.Delay(1000, token);
                }
                ManualAttachButton.Content = "Capturando janela…";
                EventHandler handler = ManualWindowAttachRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            }
            catch (TaskCanceledException) { }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    ManualAttachButton.Content = "Anexar janela manualmente";
                    ManualAttachButton.IsEnabled = true;
                }
            }
        }

        #endregion

        #region Sound controls

        private void SoundControl_Changed(object sender, RoutedEventArgs e)
        {
            RaiseSoundSettingsChanged();
        }

        private void SoundProfileComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RaiseSoundSettingsChanged();
        }

        private void RaiseSoundSettingsChanged()
        {
            if (!IsInitialized || AsyncSoundsToggle == null || SoundProfileComboBox == null) return;
            ComboBoxItem selectedItem = SoundProfileComboBox.SelectedItem as ComboBoxItem;
            string profileId = selectedItem != null && selectedItem.Tag != null
                ? selectedItem.Tag.ToString()
                : "LogitechGPro";
            EventHandler<SoundSettingsChangedEventArgs> handler = SoundSettingsChanged;
            if (handler != null)
                handler(this, new SoundSettingsChangedEventArgs(AsyncSoundsToggle.IsChecked == true, profileId));
        }

        #endregion

        #region Hotkey capture

        private void HotkeyButton_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            if (button == null) return;
            CancelHotkeyCapture();
            _capturingButton = button;
            _previousHotkeyText = Convert.ToString(button.Content, CultureInfo.CurrentCulture);
            _capturingHotkey = button == ToggleClickerHotkeyButton ? HotkeyTarget.ToggleClicker : HotkeyTarget.ToggleUi;
            button.Content = "Pressione…";
            button.BorderBrush = ResourceBrush("BrandActiveBrush");
            button.Focus();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingHotkey == null || _capturingButton == null) return;
            e.Handled = true;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                CancelHotkeyCapture();
                return;
            }
            if (IsModifierKey(key)) return;

            KeyGesture gesture;
            try { gesture = new KeyGesture(key, Keyboard.Modifiers); }
            catch (NotSupportedException)
            {
                _capturingButton.Content = "Inválido";
                return;
            }

            HotkeyTarget target = _capturingHotkey.Value;
            KeyGesture otherGesture = target == HotkeyTarget.ToggleClicker ? ToggleUiHotkey : ToggleClickerHotkey;
            if (GesturesEqual(gesture, otherGesture))
            {
                _capturingButton.Content = "Já usado";
                return;
            }

            string displayText = FormatGesture(gesture);
            if (target == HotkeyTarget.ToggleClicker)
            {
                ToggleClickerHotkey = gesture;
                ToggleClickerHotkeyButton.Content = displayText;
            }
            else
            {
                ToggleUiHotkey = gesture;
                ToggleUiHotkeyButton.Content = displayText;
            }

            _capturingButton.ClearValue(Control.BorderBrushProperty);
            _capturingButton = null;
            _capturingHotkey = null;
            _previousHotkeyText = string.Empty;
            EventHandler<HotkeyChangedEventArgs> handler = HotkeyChanged;
            if (handler != null) handler(this, new HotkeyChangedEventArgs(target, gesture));
        }

        private static bool IsModifierKey(Key key)
        {
            return key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt ||
                   key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin;
        }

        private static bool GesturesEqual(KeyGesture first, KeyGesture second)
        {
            return first.Key == second.Key && first.Modifiers == second.Modifiers;
        }

        private void CancelHotkeyCapture()
        {
            if (_capturingButton != null)
            {
                _capturingButton.Content = _previousHotkeyText;
                _capturingButton.ClearValue(Control.BorderBrushProperty);
            }
            _capturingButton = null;
            _capturingHotkey = null;
            _previousHotkeyText = string.Empty;
        }

        private static string FormatGesture(KeyGesture gesture)
        {
            string display = gesture.GetDisplayStringForCulture(CultureInfo.CurrentCulture);
            return string.IsNullOrWhiteSpace(display) ? gesture.Key.ToString() : display;
        }

        #endregion

        private void UiTimer_Tick(object sender, EventArgs e)
        {
            UpdateRuntimeStatus();
            UpdateTargetIndicator();
        }

        private void UpdateRuntimeStatus()
        {
            if (_hiddenByHotkey)
            {
                SetOperationalStatus(OperationalStatus.Hidden);
                return;
            }
            bool anyConfigured = LeftClickToggle.IsChecked == true || RightClickToggle.IsChecked == true;
            if (!_globalEnabled || !anyConfigured) SetOperationalStatus(OperationalStatus.Inactive);
            else if (_engine != null && _engine.IsFiring) SetOperationalStatus(OperationalStatus.Clicking);
            else SetOperationalStatus(OperationalStatus.Armed);
        }

        private Brush ResourceBrush(string key)
        {
            return (Brush)FindResource(key);
        }
    }

    public enum OperationalStatus { Inactive, Armed, Clicking, Hidden }
    public enum HotkeyTarget { ToggleClicker, ToggleUi }

    public sealed class ClickSettings
    {
        public bool LeftEnabled { get; set; }
        public int LeftCps { get; set; }
        public bool LeftHumanization { get; set; }
        public bool RightEnabled { get; set; }
        public int RightCps { get; set; }
        public bool RightHumanization { get; set; }
    }

    public sealed class BehaviorSettings
    {
        public bool HoldToClick { get; set; }
        public bool AllowInMenus { get; set; }
        public bool MinecraftOnly { get; set; }
    }

    public sealed class ClickSettingsChangedEventArgs : EventArgs
    {
        public ClickSettingsChangedEventArgs(ClickSettings settings) { Settings = settings; }
        public ClickSettings Settings { get; private set; }
    }

    public sealed class BehaviorSettingsChangedEventArgs : EventArgs
    {
        public BehaviorSettingsChangedEventArgs(BehaviorSettings settings) { Settings = settings; }
        public BehaviorSettings Settings { get; private set; }
    }

    public sealed class MinecraftModeChangedEventArgs : EventArgs
    {
        public MinecraftModeChangedEventArgs(bool minecraftOnly) { MinecraftOnly = minecraftOnly; }
        public bool MinecraftOnly { get; private set; }
    }

    public sealed class SoundSettingsChangedEventArgs : EventArgs
    {
        public SoundSettingsChangedEventArgs(bool enabled, string profileId)
        {
            Enabled = enabled;
            ProfileId = profileId;
        }
        public bool Enabled { get; private set; }
        public string ProfileId { get; private set; }
    }

    public sealed class HotkeyChangedEventArgs : EventArgs
    {
        public HotkeyChangedEventArgs(HotkeyTarget target, KeyGesture gesture)
        {
            Target = target;
            Gesture = gesture;
        }
        public HotkeyTarget Target { get; private set; }
        public KeyGesture Gesture { get; private set; }
    }
}
