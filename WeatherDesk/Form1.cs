using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinFormsTimer = System.Windows.Forms.Timer;

namespace WeatherDesk
{
    public partial class Form1 : Form
    {
        private readonly WeatherService _weatherService = new();
        private readonly string _settingsFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WeatherDesk_settings.json");

        private WeatherReport? _currentReport;
        private bool _useFahrenheit = false;
        private bool _isDarkMode = false;
        private int _autoRefreshMinutes = 15;
        private bool _isLoading = false;
        private bool _trayHintShown = false;

        // Timer & System Tray
        private readonly WinFormsTimer _refreshTimer = new();
        private NotifyIcon _trayIcon = null!;

        // UI Controls
        private ToolStrip _toolStrip = null!;
        private StatusStrip _statusStrip = null!;
        private SplitContainer _split = null!;
        private Panel _leftPanel = null!;
        private Panel _rightPanel = null!;
        private GradientCardPanel _cardCurrent = null!;
        private FlowLayoutPanel _pnlForecast = null!;
        private ToolStripTextBox _txtSearch = null!;
        private ToolStripButton _btnUnitToggle = null!;
        private ToolStripButton _btnThemeToggle = null!;
        private ToolStripComboBox _cmbRefresh = null!;
        private ListBox _lstCities = null!;
        private Button _btnSaveCity = null!;
        private Button _btnRemoveCity = null!;
        private Label _lblSavedHeader = null!;
        private Label _lblForecastHeader = null!;
        private Label _lblCity = null!;
        private Label _lblTemp = null!;
        private Label _lblCondition = null!;
        private Label _lblFeelsLike = null!;
        private Label _lblHumidity = null!;
        private Label _lblWind = null!;
        private ToolStripStatusLabel _lblStatus = null!;

        private record ThemePalette(
            Color WindowBg,
            Color SurfaceBg,
            Color CardBorder,
            Color StripBg,
            Color SplitterBg,
            Color TextPrimary,
            Color TextSecondary,
            Color Accent,
            Color ButtonBg,
            Color InputBg,
            Color ListSelectBg);

        private static readonly ThemePalette LightTheme = new(
            WindowBg: Color.FromArgb(241, 245, 249),
            SurfaceBg: Color.White,
            CardBorder: Color.FromArgb(226, 232, 240),
            StripBg: Color.White,
            SplitterBg: Color.FromArgb(226, 232, 240),
            TextPrimary: Color.FromArgb(15, 23, 42),
            TextSecondary: Color.FromArgb(100, 116, 139),
            Accent: Color.FromArgb(2, 132, 199),
            ButtonBg: Color.FromArgb(226, 232, 240),
            InputBg: Color.FromArgb(248, 250, 252),
            ListSelectBg: Color.FromArgb(224, 242, 254));

        private static readonly ThemePalette DarkTheme = new(
            WindowBg: Color.FromArgb(15, 23, 42),
            SurfaceBg: Color.FromArgb(30, 41, 59),
            CardBorder: Color.FromArgb(51, 65, 85),
            StripBg: Color.FromArgb(22, 31, 48),
            SplitterBg: Color.FromArgb(51, 65, 85),
            TextPrimary: Color.FromArgb(241, 245, 249),
            TextSecondary: Color.FromArgb(148, 163, 184),
            Accent: Color.FromArgb(56, 189, 248),
            ButtonBg: Color.FromArgb(51, 65, 85),
            InputBg: Color.FromArgb(15, 23, 42),
            ListSelectBg: Color.FromArgb(12, 74, 110));

        private ThemePalette CurrentTheme => _isDarkMode ? DarkTheme : LightTheme;

        public Form1()
        {
            InitializeComponent();
            BuildInterface();
            SetupTrayIcon();
            SetupAutoRefreshTimer();
            LoadSettings();
            ApplyTheme();

            Load += async (_, _) =>
            {
                string initialCity = _lstCities.Items.Count > 0
                    ? _lstCities.Items[0]?.ToString() ?? "Mombasa"
                    : "Mombasa";
                await LoadWeatherAsync(initialCity);
            };
        }

        private void BuildInterface()
        {
            Text = "WeatherDesk";
            Size = new Size(1000, 640);
            MinimumSize = new Size(860, 540);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10F);

            // --- Top ToolStrip ---
            _toolStrip = new ToolStrip
            {
                GripStyle = ToolStripGripStyle.Hidden,
                Padding = new Padding(10, 6, 10, 6),
                Renderer = new BorderlessToolStripRenderer()
            };

            _txtSearch = new ToolStripTextBox
            {
                Size = new Size(210, 28),
                BorderStyle = BorderStyle.FixedSingle,
                ToolTipText = "Enter city name..."
            };
            _txtSearch.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await LoadWeatherAsync(_txtSearch.Text);
                }
            };

            var btnSearch = new ToolStripButton("Search") { Padding = new Padding(6, 2, 6, 2) };
            btnSearch.Click += async (_, _) => await LoadWeatherAsync(_txtSearch.Text);

            var btnRefresh = new ToolStripButton("Refresh") { Padding = new Padding(6, 2, 6, 2) };
            btnRefresh.Click += async (_, _) =>
            {
                if (_currentReport != null)
                    await LoadWeatherAsync(_currentReport.CityName);
            };

            _btnUnitToggle = new ToolStripButton("Showing \u00B0C") { Padding = new Padding(6, 2, 6, 2) };
            _btnUnitToggle.Click += (_, _) =>
            {
                _useFahrenheit = !_useFahrenheit;
                _btnUnitToggle.Text = _useFahrenheit ? "Showing \u00B0F" : "Showing \u00B0C";
                SaveSettings();
                RenderWeather();
                UpdateTrayTooltip();
            };
            
            _cmbRefresh = new ToolStripComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 115
            };
            _cmbRefresh.Items.AddRange(new object[] { "Auto: Off", "Auto: 5 min", "Auto: 15 min", "Auto: 30 min" });
            _cmbRefresh.SelectedIndexChanged += (_, _) =>
            {
                _autoRefreshMinutes = _cmbRefresh.SelectedIndex switch
                {
                    1 => 5,
                    2 => 15,
                    3 => 30,
                    _ => 0
                };
                ConfigureRefreshTimer();
                SaveSettings();
            };

            _btnThemeToggle = new ToolStripButton("Dark Mode") { Padding = new Padding(6, 2, 6, 2) };
            _btnThemeToggle.Click += (_, _) =>
            {
                _isDarkMode = !_isDarkMode;
                SaveSettings();
                ApplyTheme();
            };

            _toolStrip.Items.AddRange(new ToolStripItem[]
            {
                new ToolStripLabel("City: "),
                _txtSearch,
                btnSearch,
                new ToolStripSeparator(),
                btnRefresh,
                _btnUnitToggle,
                new ToolStripSeparator(),
                _cmbRefresh,
                new ToolStripSeparator(),
                _btnThemeToggle
            });

            // --- Bottom StatusStrip ---
            _statusStrip = new StatusStrip { SizingGrip = false, Padding = new Padding(10, 2, 10, 2) };
            _lblStatus = new ToolStripStatusLabel("Ready");
            _statusStrip.Items.Add(_lblStatus);

            // --- Main SplitContainer ---
            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 285,
                SplitterWidth = 1,
                FixedPanel = FixedPanel.Panel1
            };

            // Left Panel: Saved Cities
            _leftPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            _lblSavedHeader = new Label
            {
                Text = "Saved Cities",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 36
            };

            _lstCities = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 40,
                IntegralHeight = false
            };
            _lstCities.DrawItem += DrawCityListItem;
            _lstCities.SelectedIndexChanged += async (_, _) =>
            {
                if (_lstCities.SelectedItem is string city)
                    await LoadWeatherAsync(city);
            };

            var btnPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                Padding = new Padding(0, 10, 0, 0),
                WrapContents = false
            };

            _btnSaveCity = new Button
            {
                Text = "+ Save",
                Width = 98,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnSaveCity.FlatAppearance.BorderSize = 0;
            _btnSaveCity.Click += (_, _) => SaveCurrentCity();

            _btnRemoveCity = new Button
            {
                Text = "Remove",
                Width = 98,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 3, 0, 0)
            };
            _btnRemoveCity.FlatAppearance.BorderSize = 0;
            _btnRemoveCity.Click += (_, _) => RemoveSelectedCity();

            btnPanel.Controls.AddRange(new Control[] { _btnSaveCity, _btnRemoveCity });
            _leftPanel.Controls.Add(_lstCities);
            _leftPanel.Controls.Add(_lblSavedHeader);
            _leftPanel.Controls.Add(btnPanel);
            _split.Panel1.Controls.Add(_leftPanel);

            // Right Panel: Weather Dashboard
            _rightPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(26, 22, 26, 22), AutoScroll = true };

            // Gradient Hero Card
            _cardCurrent = new GradientCardPanel
            {
                Dock = DockStyle.Top,
                Height = 215,
                Padding = new Padding(28, 22, 28, 22),
                CornerRadius = 18
            };

            _lblCity = new Label
            {
                Text = "Loading...",
                Font = new Font("Segoe UI", 19F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(28, 22),
                AutoSize = true
            };
            _lblTemp = new Label
            {
                Text = "--\u00B0",
                Font = new Font("Segoe UI", 42F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(22, 62),
                AutoSize = true
            };
            _lblCondition = new Label
            {
                Text = "--",
                Font = new Font("Segoe UI Emoji", 13F),
                ForeColor = Color.FromArgb(235, 245, 255),
                BackColor = Color.Transparent,
                Location = new Point(28, 152),
                AutoSize = true
            };

            _lblFeelsLike = new Label
            {
                Text = "Feels like: --",
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = Color.FromArgb(235, 245, 255),
                BackColor = Color.Transparent,
                Location = new Point(360, 76),
                AutoSize = true
            };
            _lblHumidity = new Label
            {
                Text = "Humidity: --",
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = Color.FromArgb(235, 245, 255),
                BackColor = Color.Transparent,
                Location = new Point(360, 108),
                AutoSize = true
            };
            _lblWind = new Label
            {
                Text = "Wind: --",
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = Color.FromArgb(235, 245, 255),
                BackColor = Color.Transparent,
                Location = new Point(360, 140),
                AutoSize = true
            };

            _cardCurrent.Controls.AddRange(new Control[]
            {
                _lblCity, _lblTemp, _lblCondition, _lblFeelsLike, _lblHumidity, _lblWind
            });

            _lblForecastHeader = new Label
            {
                Text = "5-Day Forecast",
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 48,
                Padding = new Padding(2, 20, 0, 0)
            };

            _pnlForecast = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 180,
                WrapContents = true,
                AutoSize = true
            };

            _rightPanel.Controls.Add(_pnlForecast);
            _rightPanel.Controls.Add(_lblForecastHeader);
            _rightPanel.Controls.Add(_cardCurrent);
            _split.Panel2.Controls.Add(_rightPanel);

            Controls.Add(_split);
            Controls.Add(_toolStrip);
            Controls.Add(_statusStrip);
        }

        // --- Custom Sidebar ListBox Drawing ---

        private void DrawCityListItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstCities.Items.Count) return;

            var t = CurrentTheme;
            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            string text = _lstCities.Items[e.Index]?.ToString() ?? string.Empty;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bgBrush = new SolidBrush(t.SurfaceBg))
                e.Graphics.FillRectangle(bgBrush, e.Bounds);

            var pillRect = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 3, e.Bounds.Width - 6, e.Bounds.Height - 6);
            if (isSelected)
            {
                using var path = CreateRoundedPath(pillRect, 8);
                using var selBrush = new SolidBrush(t.ListSelectBg);
                e.Graphics.FillPath(selBrush, path);
            }

            using var textFont = new Font("Segoe UI", 10.5F, isSelected ? FontStyle.Bold : FontStyle.Regular);
            Color textColor = isSelected ? t.Accent : t.TextPrimary;
            TextRenderer.DrawText(
                e.Graphics,
                text,
                textFont,
                new Rectangle(pillRect.X + 12, pillRect.Y, pillRect.Width - 16, pillRect.Height),
                textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        // --- System Tray ---

        private void SetupTrayIcon()
        {
            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Open WeatherDesk", null, (_, _) => RestoreFromTray());
            trayMenu.Items.Add("Refresh Now", null, async (_, _) =>
            {
                if (_currentReport != null)
                    await LoadWeatherAsync(_currentReport.CityName, isAutoRefresh: true);
            });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Exit", null, (_, _) => Close());

            _trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Application,
                Text = "WeatherDesk",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (_, _) => RestoreFromTray();

            Resize += (_, _) =>
            {
                if (WindowState == FormWindowState.Minimized)
                {
                    Hide();
                    if (!_trayHintShown)
                    {
                        _trayIcon.ShowBalloonTip(2500, "WeatherDesk", "Minimized to the system tray. Double-click to reopen.", ToolTipIcon.Info);
                        _trayHintShown = true;
                    }
                }
            };
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void UpdateTrayTooltip()
        {
            if (_currentReport == null) return;
            var (_, desc) = WeatherCodeMapper.Describe(_currentReport.WeatherCode);
            string tip = $"WeatherDesk: {_currentReport.CityName} {FormatTemp(_currentReport.TemperatureC)} ({desc})";
            _trayIcon.Text = tip.Length > 63 ? tip[..60] + "..." : tip;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            base.OnFormClosing(e);
        }

        // --- Auto-Refresh Timer ---

        private void SetupAutoRefreshTimer()
        {
            _refreshTimer.Tick += async (_, _) =>
            {
                if (_currentReport != null && !_isLoading)
                    await LoadWeatherAsync(_currentReport.CityName, isAutoRefresh: true);
            };
        }

        private void ConfigureRefreshTimer()
        {
            _refreshTimer.Stop();
            if (_autoRefreshMinutes > 0)
            {
                _refreshTimer.Interval = _autoRefreshMinutes * 60 * 1000;
                _refreshTimer.Start();
            }
        }

        // --- Dark / Light Mode ---

        private void ApplyTheme()
        {
            var t = CurrentTheme;

            BackColor = t.WindowBg;
            ForeColor = t.TextPrimary;

            _toolStrip.BackColor = t.StripBg;
            _toolStrip.ForeColor = t.TextPrimary;
            foreach (ToolStripItem item in _toolStrip.Items)
            {
                item.ForeColor = t.TextPrimary;
                if (item is ToolStripTextBox or ToolStripComboBox)
                    item.BackColor = t.InputBg;
            }

            _statusStrip.BackColor = t.StripBg;
            _lblStatus.ForeColor = t.TextSecondary;

            _split.BackColor = t.SplitterBg;
            _leftPanel.BackColor = t.SurfaceBg;
            _rightPanel.BackColor = t.WindowBg;

            _lblSavedHeader.ForeColor = t.TextPrimary;
            _lblForecastHeader.ForeColor = t.TextPrimary;

            _lstCities.BackColor = t.SurfaceBg;
            _lstCities.ForeColor = t.TextPrimary;
            _lstCities.Invalidate();

            _btnSaveCity.BackColor = t.Accent;
            _btnSaveCity.ForeColor = Color.White;
            _btnRemoveCity.BackColor = t.ButtonBg;
            _btnRemoveCity.ForeColor = t.TextPrimary;

            _btnThemeToggle.Text = _isDarkMode ? "Light Mode" : "Dark Mode";

            RenderWeather();
        }

        // --- Weather Fetching & Rendering ---

        private async Task LoadWeatherAsync(string cityName, bool isAutoRefresh = false)
        {
            if (string.IsNullOrWhiteSpace(cityName) || _isLoading) return;

            try
            {
                _isLoading = true;
                _lblStatus.Text = isAutoRefresh
                    ? $"Auto-refreshing {cityName}..."
                    : $"Fetching weather for {cityName}...";

                if (!isAutoRefresh) Cursor = Cursors.WaitCursor;

                _currentReport = await _weatherService.GetWeatherByCityAsync(cityName);
                RenderWeather();
                UpdateTrayTooltip();

                string autoLabel = _autoRefreshMinutes > 0 ? $"  |  Auto-refresh: {_autoRefreshMinutes}m" : "";
                _lblStatus.Text = $"Updated {_currentReport.CityName} at {_currentReport.RetrievedAt:HH:mm:ss}{autoLabel}";
            }
            catch (Exception ex)
            {
                _lblStatus.Text = $"Refresh failed at {DateTime.Now:HH:mm:ss}: {ex.Message}";
                if (!isAutoRefresh)
                    MessageBox.Show(ex.Message, "WeatherDesk", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _isLoading = false;
                Cursor = Cursors.Default;
            }
        }

        private void RenderWeather()
        {
            if (_currentReport == null) return;

            var t = CurrentTheme;
            var (icon, desc) = WeatherCodeMapper.Describe(_currentReport.WeatherCode);

            // Dynamic hero gradient based on weather condition
            var (gradStart, gradEnd) = GetWeatherGradient(_currentReport.WeatherCode);
            _cardCurrent.GradientStart = gradStart;
            _cardCurrent.GradientEnd = gradEnd;
            _cardCurrent.Invalidate();

            _lblCity.Text = $"{_currentReport.CityName}, {_currentReport.Country}";
            _lblTemp.Text = FormatTemp(_currentReport.TemperatureC);
            _lblCondition.Text = $"{icon}  {desc}";
            _lblFeelsLike.Text = $"Feels like:  {FormatTemp(_currentReport.FeelsLikeC)}";
            _lblHumidity.Text = $"Humidity:   {_currentReport.Humidity}%";
            _lblWind.Text = $"Wind:       {_currentReport.WindSpeedKmh:0.0} km/h";

            _pnlForecast.Controls.Clear();
            foreach (var day in _currentReport.Forecast)
            {
                var (dayIcon, dayDesc) = WeatherCodeMapper.Describe(day.WeatherCode);

                var dayCard = new RoundedCardPanel
                {
                    Width = 122,
                    Height = 148,
                    CardColor = t.SurfaceBg,
                    BorderColor = t.CardBorder,
                    CornerRadius = 14,
                    Margin = new Padding(0, 0, 12, 12),
                    Padding = new Padding(10)
                };

                dayCard.Controls.Add(new Label
                {
                    Text = day.Date.ToString("ddd, MMM d"),
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    ForeColor = t.TextPrimary,
                    BackColor = Color.Transparent,
                    Dock = DockStyle.Top,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Height = 24
                });

                dayCard.Controls.Add(new Label
                {
                    Text = dayIcon,
                    Font = new Font("Segoe UI Emoji", 22F),
                    ForeColor = t.TextPrimary,
                    BackColor = Color.Transparent,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                });

                dayCard.Controls.Add(new Label
                {
                    Text = $"{FormatTemp(day.MaxTempC)} / {FormatTemp(day.MinTempC)}",
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = t.Accent,
                    BackColor = Color.Transparent,
                    Dock = DockStyle.Bottom,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Height = 24
                });

                dayCard.Controls.Add(new Label
                {
                    Text = dayDesc,
                    Font = new Font("Segoe UI", 8F),
                    ForeColor = t.TextSecondary,
                    BackColor = Color.Transparent,
                    Dock = DockStyle.Bottom,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Height = 20
                });

                _pnlForecast.Controls.Add(dayCard);
            }
        }

        private static (Color Start, Color End) GetWeatherGradient(int code) => code switch
        {
            0 => (Color.FromArgb(14, 165, 233), Color.FromArgb(37, 99, 235)),       // Clear sky: bright sky blue
            1 or 2 => (Color.FromArgb(56, 189, 248), Color.FromArgb(59, 130, 246)), // Partly cloudy
            3 or 45 or 48 => (Color.FromArgb(71, 85, 105), Color.FromArgb(51, 65, 85)), // Overcast / Fog: sleek slate
            51 or 53 or 55 or 61 or 63 or 65 or 80 or 81 or 82
                => (Color.FromArgb(30, 64, 175), Color.FromArgb(49, 46, 129)),      // Rain / Drizzle: deep indigo
            95 or 96 or 99 => (Color.FromArgb(49, 46, 129), Color.FromArgb(88, 28, 135)), // Storm: dark violet
            _ => (Color.FromArgb(2, 132, 199), Color.FromArgb(30, 64, 175))
        };

        private string FormatTemp(double tempC)
        {
            double val = _useFahrenheit ? (tempC * 9.0 / 5.0) + 32.0 : tempC;
            string unit = _useFahrenheit ? "\u00B0F" : "\u00B0C";
            return $"{Math.Round(val)}{unit}";
        }

        // --- Persistent Settings ---

        private void LoadSettings()
        {
            var settings = new AppSettings();

            if (File.Exists(_settingsFilePath))
            {
                try
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsFilePath));
                    if (loaded != null) settings = loaded;
                }
                catch { /* Fall back to defaults */ }
            }

            _useFahrenheit = settings.UseFahrenheit;
            _isDarkMode = settings.IsDarkMode;
            _autoRefreshMinutes = settings.AutoRefreshMinutes;

            _btnUnitToggle.Text = _useFahrenheit ? "Showing \u00B0F" : "Showing \u00B0C";
            _cmbRefresh.SelectedIndex = _autoRefreshMinutes switch
            {
                5 => 1,
                15 => 2,
                30 => 3,
                _ => 0
            };
            ConfigureRefreshTimer();

            _lstCities.Items.Clear();
            var cities = settings.SavedCities is { Count: > 0 }
                ? settings.SavedCities
                : new List<string> { "Mombasa", "Nairobi", "London", "Tokyo" };

            foreach (var c in cities) _lstCities.Items.Add(c);
        }

        private void SaveSettings()
        {
            var cities = new List<string>();
            foreach (var item in _lstCities.Items)
                if (item is string s) cities.Add(s);

            var settings = new AppSettings
            {
                SavedCities = cities,
                UseFahrenheit = _useFahrenheit,
                IsDarkMode = _isDarkMode,
                AutoRefreshMinutes = _autoRefreshMinutes
            };

            File.WriteAllText(_settingsFilePath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }

        private void SaveCurrentCity()
        {
            if (_currentReport == null) return;
            if (!_lstCities.Items.Contains(_currentReport.CityName))
            {
                _lstCities.Items.Add(_currentReport.CityName);
                SaveSettings();
            }
        }

        private void RemoveSelectedCity()
        {
            if (_lstCities.SelectedIndex >= 0)
            {
                _lstCities.Items.RemoveAt(_lstCities.SelectedIndex);
                SaveSettings();
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // --- Custom Modern Panel & Renderer Helpers ---

        private class GradientCardPanel : Panel
        {
            internal Color GradientStart = Color.FromArgb(14, 165, 233);
            internal Color GradientEnd = Color.FromArgb(37, 99, 235);
            internal int CornerRadius = 16;

            public GradientCardPanel() => DoubleBuffered = true;

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using var path = CreateRoundedPath(rect, CornerRadius);
                using var brush = new LinearGradientBrush(rect, GradientStart, GradientEnd, 135f);
                e.Graphics.FillPath(brush, path);
            }
        }

        private class RoundedCardPanel : Panel
        {
            internal Color CardColor = Color.White;
            internal Color BorderColor = Color.FromArgb(226, 232, 240);
            internal int CornerRadius = 14;

            public RoundedCardPanel() => DoubleBuffered = true;

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using var path = CreateRoundedPath(rect, CornerRadius);
                using var fill = new SolidBrush(CardColor);
                using var pen = new Pen(BorderColor, 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        private class BorderlessToolStripRenderer : ToolStripSystemRenderer
        {
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        }

        private class AppSettings
        {
            public List<string> SavedCities { get; set; } = new() { "Mombasa", "Nairobi", "London", "Tokyo" };
            public bool UseFahrenheit { get; set; }
            public bool IsDarkMode { get; set; }
            public int AutoRefreshMinutes { get; set; } = 15;
        }
    }
}