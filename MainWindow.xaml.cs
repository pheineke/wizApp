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

    private void ApplyTheme(bool isDark)
    {
        void SetColor(string key, string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var newBrush = new SolidColorBrush(color);
            // Replace the resource to ensure DynamicResource picks it up
            this.Resources[key] = newBrush;
        }

        if (isDark)
        {
            SetColor("BgCard", "#2d3748");     // Darker card
            SetColor("ControlBg", "#4a5568");  // Dark inputs
            SetColor("TextDark", "#f7fafc");   // White text
            SetColor("TextLight", "#cbd5e0");  // Light grey text
            SetColor("WindowBg", "#1a202c");   // Darkest background
            SetColor("InputBg", "#4a5568");    // Input background
            SetColor("InputBorder", "#718096");// Input border
        }
        else
        {
            SetColor("BgCard", "#FFFFFF");
            SetColor("ControlBg", "#e5e7eb");
            SetColor("TextDark", "#4a5568");
            SetColor("TextLight", "#9ca3af");
            SetColor("WindowBg", "#FAFAFA");
            SetColor("InputBg", "#FFFFFF");
            SetColor("InputBorder", "#e5e7eb");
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