using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WizControl;

public class AppSettings
{
    public bool IsDarkMode { get; set; }
}

public partial class MainWindow : Window, INotifyPropertyChanged
{
    public ObservableCollection<WizLamp> Lamps { get; set; } = new();
    private const string ConfigFile = "config.json";
    private AppSettings _settings = new();

    private bool _isMasterOn = true;
    private bool _isSyncing;
    private bool _isDarkMode;

    public bool IsDarkMode
    {
        get => _isDarkMode;
        set
        {
            if (_isDarkMode != value)
            {
                _isDarkMode = value;
                Log($"IsDarkMode changed to {value}");
                OnPropertyChanged();
                ApplyTheme(value);
                SaveSettings();
            }
        }
    }

    public bool IsMasterOn
    {
        get => _isMasterOn;
        set
        {
            if (_isMasterOn != value)
            {
                _isMasterOn = value;
                OnPropertyChanged();

                if (!_isSyncing)
                {
                    _isSyncing = true;
                    try 
                    {
                        foreach (var lamp in Lamps)
                        {
                            lamp.IsOn = value;
                        }
                    }
                    finally 
                    {
                        _isSyncing = false;
                    }
                }
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        
        LoadSettings();
        ApplyTheme(IsDarkMode); // Ensure theme initialization even if value didn't change

        Lamps.CollectionChanged += Lamps_CollectionChanged;

        // Pre-load your specific lamps
        Lamps.Add(new WizLamp { Name = "wiz_acd4fc", Ip = "192.168.8.223" });
        Lamps.Add(new WizLamp { Name = "wiz_4e1f7e", Ip = "192.168.8.160" });
    }

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(ConfigFile))
            {
                string json = File.ReadAllText(ConfigFile);
                _settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                IsDarkMode = _settings.IsDarkMode; // Triggers ApplyTheme
            }
        }
        catch { /* Fallback to defaults */ }
    }

    private void SaveSettings()
    {
        try
        {
            _settings.IsDarkMode = IsDarkMode;
            string json = JsonSerializer.Serialize(_settings);
            File.WriteAllText(ConfigFile, json);
        }
        catch { /* Ignore save errors */ }
    }

    private void Log(string message)
    {
        try
        {
            File.AppendAllText("theme.log", $"{DateTime.Now:HH:mm:ss} {message}\n");
        }
        catch { /* ignore logging errors */ }
    }

    private bool _themeInitialized;

    private void ApplyTheme(bool isDark)
    {
        Log($"ApplyTheme called: isDark={isDark}");
        
        // On first call, clone all frozen XAML brushes to make them mutable.
        // After that, we never replace the dictionary entry — we animate in-place.
        if (!_themeInitialized)
        {
            string[] keys = [
                "BgCard",
                "ControlBg",
                "TextDark",
                "TextLight",
                "WindowBg",
                "InputBg",
                "InputBorder",
                "NavTabForeground",
                "DangerBg",
                "DangerBgHover",
                "DangerText"
            ];
            foreach (var key in keys)
            {
                if (Resources.Contains(key))
                {
                    var resource = Resources[key];
                    Log($"  Key '{key}': Type={resource?.GetType().Name}, IsFrozen={(resource as SolidColorBrush)?.IsFrozen}");
                    
                    if (resource is SolidColorBrush frozen && frozen.IsFrozen)
                    {
                        Resources[key] = frozen.Clone();
                        Log($"    -> Cloned to mutable");
                    }
                }
                else
                {
                    Log($"  Key '{key}': NOT FOUND in Resources");
                }
            }
            _themeInitialized = true;
        }

        void AnimateColor(string key, string hex)
        {
            if (Resources.Contains(key) && Resources[key] is SolidColorBrush brush)
            {
                var target = (Color)ColorConverter.ConvertFromString(hex);
                var start = brush.Color;
                Log($"  Animating '{key}' from {start} to {target}");
                var anim = new ColorAnimation
                {
                    From = start,
                    To = target,
                    Duration = TimeSpan.FromMilliseconds(300),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                    FillBehavior = FillBehavior.Stop
                };
                anim.Completed += (_, __) => brush.Color = target; // persist final color
                brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
            }
            else
            {
                Log($"  Cannot animate '{key}': not found or not SolidColorBrush");
            }
        }

        if (isDark)
        {
            AnimateColor("BgCard", "#2d3748");
            AnimateColor("ControlBg", "#4a5568");
            AnimateColor("TextDark", "#f7fafc");
            AnimateColor("TextLight", "#cbd5e0");
            AnimateColor("WindowBg", "#1a202c");
            AnimateColor("InputBg", "#4a5568");
            AnimateColor("InputBorder", "#718096");
            AnimateColor("NavTabForeground", "#e2e8f0");
            AnimateColor("DangerBg", "#4b1b1b");
            AnimateColor("DangerBgHover", "#5a2525");
            AnimateColor("DangerText", "#fca5a5");
        }
        else
        {
            AnimateColor("BgCard", "#FFFFFF");
            AnimateColor("ControlBg", "#e5e7eb");
            AnimateColor("TextDark", "#4a5568");
            AnimateColor("TextLight", "#9ca3af");
            AnimateColor("WindowBg", "#FAFAFA");
            AnimateColor("InputBg", "#FFFFFF");
            AnimateColor("InputBorder", "#e5e7eb");
            AnimateColor("NavTabForeground", "#757575");
            AnimateColor("DangerBg", "#FFEEEE");
            AnimateColor("DangerBgHover", "#FFDDDD");
            AnimateColor("DangerText", "#EF4444");
        }
    }

    private void Lamps_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (WizLamp lamp in e.NewItems)
            {
                lamp.PropertyChanged += Lamp_PropertyChanged;
            }
        }
        if (e.OldItems != null)
        {
            foreach (WizLamp lamp in e.OldItems)
            {
                lamp.PropertyChanged -= Lamp_PropertyChanged;
            }
        }
        UpdateMasterState();
    }

    private void Lamp_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isSyncing) return;
        
        if (e.PropertyName == nameof(WizLamp.IsOn))
        {
            UpdateMasterState();
        }
    }

    private void UpdateMasterState()
    {
        _isSyncing = true;
        // Logic: Master is ON if ANY lamp is ON. Master only OFF if ALL are OFF.
        IsMasterOn = Lamps.Any(l => l.IsOn);
        _isSyncing = false;
    }

    private async void SendCommand(string ip, object payload)
    {
        try {
            using UdpClient client = new UdpClient();
            string json = JsonSerializer.Serialize(payload);
            byte[] data = Encoding.UTF8.GetBytes(json);
            await client.SendAsync(data, data.Length, ip, 38899);
        } catch { /* Handle offline lamps */ }
    }

    private void PowerOn_Click(object sender, RoutedEventArgs e) {
        if (sender is FrameworkElement fe && fe.DataContext is WizLamp lamp)
            SendCommand(lamp.Ip, new { method = "setPilot", @params = new { state = true } });
    }

    private void PowerOff_Click(object sender, RoutedEventArgs e) {
        if (sender is FrameworkElement fe && fe.DataContext is WizLamp lamp)
            SendCommand(lamp.Ip, new { method = "setPilot", @params = new { state = false } });
    }

    private void Dimming_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) {
        if (sender is FrameworkElement fe && fe.DataContext is WizLamp lamp)
            SendCommand(lamp.Ip, new { method = "setPilot", @params = new { dimming = (int)e.NewValue } });
    }

    // Removed AllOn_Click and AllOff_Click as they are now handled by IsMasterOn property logic
    
    private void GlobalDim_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => 
        Lamps.ToList().ForEach(l => SendCommand(l.Ip, new { method = "setPilot", @params = new { dimming = (int)e.NewValue } }));

    private void AddLamp_Click(object sender, RoutedEventArgs e) {
        if (!string.IsNullOrWhiteSpace(NewIpEntry.Text)) {
            string name = string.IsNullOrWhiteSpace(NewNameEntry.Text) ? "Manual Lamp" : NewNameEntry.Text;
            Lamps.Add(new WizLamp { Name = name, Ip = NewIpEntry.Text });
            NewIpEntry.Clear();
            NewNameEntry.Clear();
        }
    }

    private void RemoveLamp_Click(object sender, RoutedEventArgs e) {
        if (sender is FrameworkElement fe && fe.DataContext is WizLamp lamp)
            Lamps.Remove(lamp);
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}

public class WizLamp : INotifyPropertyChanged {
    public string Name { get; set; } = "";
    public string Ip { get; set; } = "";
    
    private bool _isOn = true;
    public bool IsOn {
        get => _isOn;
        set {
            if (_isOn != value) {
                _isOn = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => 
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}