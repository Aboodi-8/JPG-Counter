using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace JpgZaehler
{
    public sealed class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--cli-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunCliSelfTest(args);
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            AppSettings settings = AppSettings.Load();
            FormatHelper.IsEnglish = settings.IsEnglish;
            ApplyThemeResources(app.Resources, settings.IsDarkTheme);

            Window window = LoadMainWindow();
            Controller controller = new Controller(app, window, settings);
            controller.Initialize();

            app.MainWindow = window;
            window.Show();
            return app.Run();
        }

        private static int RunCliSelfTest(string[] args)
        {
            if (args.Length < 2 || !Directory.Exists(args[1]))
            {
                Console.Error.WriteLine("Missing or invalid test folder.");
                return 2;
            }

            ScanOptions opts = new ScanOptions();
            opts.RootPath = args[1];
            opts.Extensions.Add(".jpg");
            opts.Extensions.Add(".jpeg");
            opts.IncludeSubfolders = true;
            opts.SkipReparsePoints = true;

            if (args.Length >= 3 && !string.IsNullOrWhiteSpace(args[2]))
            {
                opts.Extensions.Clear();
                string[] parts = args[2].Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string ext = parts[i].Trim();
                    if (ext.Length > 0)
                    {
                        if (!ext.StartsWith(".", StringComparison.Ordinal))
                        {
                            ext = "." + ext;
                        }
                        opts.Extensions.Add(ext);
                    }
                }
            }

            FastDirectoryScanner scanner = new FastDirectoryScanner();
            ScanResult result = scanner.Scan(opts, null, CancellationToken.None);
            Console.WriteLine(string.Format(
                "FILES={0};BYTES={1};FOLDERS={2};HITS={3};SKIPPED={4}",
                result.MatchedFiles,
                result.TotalBytes,
                result.ScannedFolders,
                result.Folders.Count,
                result.SkippedFolders));
            return 0;
        }

        private static Window LoadMainWindow()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream("MainWindow.xaml"))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Eingebettete XAML-Ressource 'MainWindow.xaml' nicht gefunden.");
                }
                return (Window)XamlReader.Load(stream);
            }
        }

        internal static void ApplyThemeResources(ResourceDictionary resources, bool isDark)
        {
            if (isDark)
            {
                SetBrush(resources, "BgWindow", "#0B1120");
                SetBrush(resources, "BgHeader", "#0F172A");
                SetBrush(resources, "BgCard", "#131C31");
                SetBrush(resources, "BgElevated", "#1E293B");
                SetBrush(resources, "BgHover", "#273549");
                SetBrush(resources, "BgInput", "#0D1526");
                SetBrush(resources, "PillActiveBg", "#172E46");
                SetBrush(resources, "DropOverlayBg", "#CC0F172A");

                SetBrush(resources, "BorderSubtle", "#243248");
                SetBrush(resources, "BorderStrong", "#3B4E6B");

                SetBrush(resources, "TextPrimary", "#F1F5F9");
                SetBrush(resources, "TextSecondary", "#94A3B8");
                SetBrush(resources, "TextMuted", "#64748B");

                SetBrush(resources, "AccentPrimary", "#38BDF8");
                SetBrush(resources, "AccentPrimaryHover", "#0EA5E9");
                SetBrush(resources, "AccentSuccess", "#10B981");
                SetBrush(resources, "AccentSuccessHover", "#059669");
                SetBrush(resources, "AccentDanger", "#EF4444");
                SetBrush(resources, "AccentDangerHover", "#DC2626");
                SetBrush(resources, "AccentWarning", "#F59E0B");
            }
            else
            {
                SetBrush(resources, "BgWindow", "#F1F5F9");
                SetBrush(resources, "BgHeader", "#FFFFFF");
                SetBrush(resources, "BgCard", "#FFFFFF");
                SetBrush(resources, "BgElevated", "#F8FAFC");
                SetBrush(resources, "BgHover", "#E2E8F0");
                SetBrush(resources, "BgInput", "#FFFFFF");
                SetBrush(resources, "PillActiveBg", "#E0F2FE");
                SetBrush(resources, "DropOverlayBg", "#DDF8FAFC");

                SetBrush(resources, "BorderSubtle", "#E2E8F0");
                SetBrush(resources, "BorderStrong", "#CBD5E1");

                SetBrush(resources, "TextPrimary", "#0F172A");
                SetBrush(resources, "TextSecondary", "#475569");
                SetBrush(resources, "TextMuted", "#94A3B8");

                SetBrush(resources, "AccentPrimary", "#0284C7");
                SetBrush(resources, "AccentPrimaryHover", "#0369A1");
                SetBrush(resources, "AccentSuccess", "#059669");
                SetBrush(resources, "AccentSuccessHover", "#047857");
                SetBrush(resources, "AccentDanger", "#DC2626");
                SetBrush(resources, "AccentDangerHover", "#B91C1C");
                SetBrush(resources, "AccentWarning", "#D97706");
            }
        }

        private static void SetBrush(ResourceDictionary resources, string key, string hexColor)
        {
            Color color = (Color)ColorConverter.ConvertFromString(hexColor);
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            resources[key] = brush;
        }
    }

    internal sealed class Controller
    {
        private readonly Application _app;
        private readonly Window _window;
        private readonly AppSettings _settings;

        private Border _rootFrame;
        private Border _dropOverlay;
        private TextBlock _dropOverlayText;
        private TextBlock _headerTitleText;
        private TextBlock _headerBadgeText;
        private Button _langToggleButton;
        private TextBlock _langLabel;
        private Button _themeToggleButton;
        private TextBlock _themeLabel;
        private System.Windows.Shapes.Path _themeIconPath;
        private Button _minButton;
        private Button _maxButton;
        private System.Windows.Shapes.Path _maxIconPath;
        private Button _closeButton;

        private TextBlock _inputHeadingText;
        private TextBlock _inputSubtitleText;
        private TextBox _pathTextBox;
        private TextBlock _pathPlaceholder;
        private Button _clearPathButton;
        private Button _recentButton;
        private TextBlock _recentButtonText;
        private Button _browseButton;
        private TextBlock _browseButtonText;
        private Button _scanButton;
        private TextBlock _scanButtonText;
        private Button _cancelButton;
        private TextBlock _cancelButtonText;

        private TextBlock _formatsLabelText;
        private CheckBox _extJpgCheck;
        private CheckBox _extJpegCheck;
        private CheckBox _extPngCheck;
        private CheckBox _extBmpCheck;
        private TextBlock _customExtLabelText;
        private TextBox _customExtTextBox;
        private TextBlock _customExtPlaceholder;
        private Button _formatPresetsButton;
        private CheckBox _subfoldersCheck;

        private TextBlock _kpiCountLabelText;
        private TextBlock _kpiCountText;
        private TextBlock _kpiExtBreakdownText;
        private TextBlock _kpiSizeLabelText;
        private TextBlock _kpiSizeText;
        private TextBlock _kpiAvgSizeText;
        private TextBlock _kpiFoldersLabelText;
        private TextBlock _kpiFoldersText;
        private TextBlock _kpiFolderHitsText;
        private TextBlock _kpiDurationLabelText;
        private TextBlock _kpiDurationText;
        private TextBlock _kpiThroughputText;

        private ProgressBar _scanProgressBar;
        private TextBlock _statusText;
        private TextBlock _skippedBadge;

        private TextBlock _tableTitleText;
        private TextBlock _tableCountHint;
        private TextBox _filterTableTextBox;
        private TextBlock _filterPlaceholder;
        private Button _copyButton;
        private TextBlock _copyButtonText;
        private Button _exportCsvButton;
        private TextBlock _exportCsvButtonText;
        private DataGrid _foldersGrid;
        private StackPanel _emptyStatePanel;
        private TextBlock _emptyStateTitle;
        private TextBlock _emptyStateHint;
        private TextBlock _footerCreditText;
        private TextBlock _footerTipText;

        private CancellationTokenSource _cts;
        private bool _isScanning;
        private ScanResult _lastResult;
        private string _lastCustomExtensions;
        private ICollectionView _foldersView;
        private DispatcherTimer _copyResetTimer;

        public Controller(Application app, Window window, AppSettings settings)
        {
            _app = app;
            _window = window;
            _settings = settings;
            _lastCustomExtensions = string.Empty;
        }

        private string T(string de, string en)
        {
            return _settings.IsEnglish ? en : de;
        }

        public void Initialize()
        {
            BindControls();
            ApplySettingsToControls();
            WireEvents();
            ApplyLanguage();
            UpdatePathUiState();
            UpdateEmptyState();
        }

        private void BindControls()
        {
            _rootFrame = (Border)_window.FindName("RootFrame");
            _dropOverlay = (Border)_window.FindName("DropOverlay");
            _dropOverlayText = (TextBlock)_window.FindName("DropOverlayText");
            _headerTitleText = (TextBlock)_window.FindName("HeaderTitleText");
            _headerBadgeText = (TextBlock)_window.FindName("HeaderBadgeText");
            _langToggleButton = (Button)_window.FindName("LangToggleButton");
            _langLabel = (TextBlock)_window.FindName("LangLabel");
            _themeToggleButton = (Button)_window.FindName("ThemeToggleButton");
            _themeLabel = (TextBlock)_window.FindName("ThemeLabel");
            _themeIconPath = (System.Windows.Shapes.Path)_window.FindName("ThemeIconPath");
            _minButton = (Button)_window.FindName("MinButton");
            _maxButton = (Button)_window.FindName("MaxButton");
            _maxIconPath = (System.Windows.Shapes.Path)_window.FindName("MaxIconPath");
            _closeButton = (Button)_window.FindName("CloseButton");

            _inputHeadingText = (TextBlock)_window.FindName("InputHeadingText");
            _inputSubtitleText = (TextBlock)_window.FindName("InputSubtitleText");
            _pathTextBox = (TextBox)_window.FindName("PathTextBox");
            _pathPlaceholder = (TextBlock)_window.FindName("PathPlaceholder");
            _clearPathButton = (Button)_window.FindName("ClearPathButton");
            _recentButton = (Button)_window.FindName("RecentButton");
            _recentButtonText = (TextBlock)_window.FindName("RecentButtonText");
            _browseButton = (Button)_window.FindName("BrowseButton");
            _browseButtonText = (TextBlock)_window.FindName("BrowseButtonText");
            _scanButton = (Button)_window.FindName("ScanButton");
            _scanButtonText = (TextBlock)_window.FindName("ScanButtonText");
            _cancelButton = (Button)_window.FindName("CancelButton");
            _cancelButtonText = (TextBlock)_window.FindName("CancelButtonText");

            _formatsLabelText = (TextBlock)_window.FindName("FormatsLabelText");
            _extJpgCheck = (CheckBox)_window.FindName("ExtJpgCheck");
            _extJpegCheck = (CheckBox)_window.FindName("ExtJpegCheck");
            _extPngCheck = (CheckBox)_window.FindName("ExtPngCheck");
            _extBmpCheck = (CheckBox)_window.FindName("ExtBmpCheck");
            _customExtLabelText = (TextBlock)_window.FindName("CustomExtLabelText");
            _customExtTextBox = (TextBox)_window.FindName("CustomExtTextBox");
            _customExtPlaceholder = (TextBlock)_window.FindName("CustomExtPlaceholder");
            _formatPresetsButton = (Button)_window.FindName("FormatPresetsButton");
            _subfoldersCheck = (CheckBox)_window.FindName("SubfoldersCheck");

            _kpiCountLabelText = (TextBlock)_window.FindName("KpiCountLabelText");
            _kpiCountText = (TextBlock)_window.FindName("KpiCountText");
            _kpiExtBreakdownText = (TextBlock)_window.FindName("KpiExtBreakdownText");
            _kpiSizeLabelText = (TextBlock)_window.FindName("KpiSizeLabelText");
            _kpiSizeText = (TextBlock)_window.FindName("KpiSizeText");
            _kpiAvgSizeText = (TextBlock)_window.FindName("KpiAvgSizeText");
            _kpiFoldersLabelText = (TextBlock)_window.FindName("KpiFoldersLabelText");
            _kpiFoldersText = (TextBlock)_window.FindName("KpiFoldersText");
            _kpiFolderHitsText = (TextBlock)_window.FindName("KpiFolderHitsText");
            _kpiDurationLabelText = (TextBlock)_window.FindName("KpiDurationLabelText");
            _kpiDurationText = (TextBlock)_window.FindName("KpiDurationText");
            _kpiThroughputText = (TextBlock)_window.FindName("KpiThroughputText");

            _scanProgressBar = (ProgressBar)_window.FindName("ScanProgressBar");
            _statusText = (TextBlock)_window.FindName("StatusText");
            _skippedBadge = (TextBlock)_window.FindName("SkippedBadge");

            _tableTitleText = (TextBlock)_window.FindName("TableTitleText");
            _tableCountHint = (TextBlock)_window.FindName("TableCountHint");
            _filterTableTextBox = (TextBox)_window.FindName("FilterTableTextBox");
            _filterPlaceholder = (TextBlock)_window.FindName("FilterPlaceholder");
            _copyButton = (Button)_window.FindName("CopyButton");
            _copyButtonText = (TextBlock)_window.FindName("CopyButtonText");
            _exportCsvButton = (Button)_window.FindName("ExportCsvButton");
            _exportCsvButtonText = (TextBlock)_window.FindName("ExportCsvButtonText");
            _foldersGrid = (DataGrid)_window.FindName("FoldersGrid");
            _emptyStatePanel = (StackPanel)_window.FindName("EmptyStatePanel");
            _emptyStateTitle = (TextBlock)_window.FindName("EmptyStateTitle");
            _emptyStateHint = (TextBlock)_window.FindName("EmptyStateHint");
            _footerCreditText = (TextBlock)_window.FindName("FooterCreditText");
            _footerTipText = (TextBlock)_window.FindName("FooterTipText");
        }

        private void ApplySettingsToControls()
        {
            _subfoldersCheck.IsChecked = _settings.IncludeSubfolders;
            _customExtTextBox.Text = _settings.CustomExtensions ?? string.Empty;
            _lastCustomExtensions = _customExtTextBox.Text.Trim();
            UpdateCustomExtPlaceholder();
            if (_settings.RecentPaths.Count > 0 && Directory.Exists(_settings.RecentPaths[0]))
            {
                _pathTextBox.Text = _settings.RecentPaths[0];
            }
            _recentButton.IsEnabled = _settings.RecentPaths.Count > 0;
        }

        private void UpdateCustomExtPlaceholder()
        {
            _customExtPlaceholder.Visibility = string.IsNullOrEmpty(_customExtTextBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void TriggerRescanIfReady()
        {
            if (_lastResult != null && !_isScanning && Directory.Exists(_pathTextBox.Text.Trim()))
            {
                StartScan();
            }
        }

        private void WireEvents()
        {
            _window.StateChanged += delegate
            {
                UpdateMaximizedChrome();
            };

            _window.Closing += delegate
            {
                if (_cts != null)
                {
                    _cts.Cancel();
                }
                _settings.IncludeSubfolders = _subfoldersCheck.IsChecked == true;
                _settings.CustomExtensions = _customExtTextBox.Text.Trim();
                _settings.Save();
            };

            _minButton.Click += delegate { _window.WindowState = WindowState.Minimized; };
            _maxButton.Click += delegate
            {
                _window.WindowState = _window.WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
            };
            _closeButton.Click += delegate { _window.Close(); };

            _langToggleButton.Click += delegate
            {
                _settings.IsEnglish = !_settings.IsEnglish;
                FormatHelper.IsEnglish = _settings.IsEnglish;
                ApplyLanguage();
                _settings.Save();
            };

            _themeToggleButton.Click += delegate
            {
                _settings.IsDarkTheme = !_settings.IsDarkTheme;
                Program.ApplyThemeResources(_app.Resources, _settings.IsDarkTheme);
                UpdateThemeToggleVisual();
                _settings.Save();
            };

            _browseButton.Click += delegate { BrowseForFolder(); };
            _scanButton.Click += delegate { StartScan(); };
            _cancelButton.Click += delegate { CancelScan(); };

            _extJpgCheck.Click += delegate { TriggerRescanIfReady(); };
            _extJpegCheck.Click += delegate { TriggerRescanIfReady(); };
            _extPngCheck.Click += delegate { TriggerRescanIfReady(); };
            _extBmpCheck.Click += delegate { TriggerRescanIfReady(); };
            _subfoldersCheck.Click += delegate { TriggerRescanIfReady(); };

            _customExtTextBox.TextChanged += delegate { UpdateCustomExtPlaceholder(); };
            _customExtTextBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && _scanButton.IsEnabled && !_isScanning)
                {
                    StartScan();
                    e.Handled = true;
                }
            };
            _customExtTextBox.LostFocus += delegate
            {
                string currentExt = _customExtTextBox.Text.Trim();
                if (!string.Equals(currentExt, _lastCustomExtensions, StringComparison.OrdinalIgnoreCase))
                {
                    TriggerRescanIfReady();
                }
            };

            _clearPathButton.Click += delegate
            {
                _pathTextBox.Text = string.Empty;
                _pathTextBox.Focus();
            };

            _pathTextBox.TextChanged += delegate { UpdatePathUiState(); };
            _pathTextBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && _scanButton.IsEnabled && !_isScanning)
                {
                    StartScan();
                    e.Handled = true;
                }
            };

            _recentButton.Click += delegate { ShowRecentMenu(); };
            _formatPresetsButton.Click += delegate { ShowFormatPresetsMenu(); };

            _filterTableTextBox.TextChanged += delegate
            {
                _filterPlaceholder.Visibility = string.IsNullOrEmpty(_filterTableTextBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                if (_foldersView != null)
                {
                    _foldersView.Refresh();
                    UpdateFilteredCountHint();
                }
            };

            _foldersGrid.MouseDoubleClick += delegate
            {
                OpenSelectedFolderInExplorer();
            };

            _copyButton.Click += delegate { CopySummaryToClipboard(); };
            _exportCsvButton.Click += delegate { ExportCsv(); };

            // Drag & Drop folder support
            _window.PreviewDragOver += delegate(object s, DragEventArgs e)
            {
                string droppedFolder = ExtractDroppedFolder(e.Data);
                if (!string.IsNullOrEmpty(droppedFolder) && !_isScanning)
                {
                    e.Effects = DragDropEffects.Copy;
                    _dropOverlay.Visibility = Visibility.Visible;
                }
                else
                {
                    e.Effects = DragDropEffects.None;
                }
                e.Handled = true;
            };

            _window.PreviewDragLeave += delegate
            {
                _dropOverlay.Visibility = Visibility.Collapsed;
            };

            _window.PreviewDrop += delegate(object s, DragEventArgs e)
            {
                _dropOverlay.Visibility = Visibility.Collapsed;
                if (_isScanning)
                {
                    return;
                }
                string droppedFolder = ExtractDroppedFolder(e.Data);
                if (!string.IsNullOrEmpty(droppedFolder))
                {
                    _pathTextBox.Text = droppedFolder;
                    StartScan();
                }
                e.Handled = true;
            };

            // Keyboard shortcuts
            _window.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    if (!_isScanning)
                    {
                        BrowseForFolder();
                    }
                    e.Handled = true;
                }
                else if (e.Key == Key.F5)
                {
                    if (!_isScanning && _scanButton.IsEnabled)
                    {
                        StartScan();
                    }
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    if (_isScanning)
                    {
                        CancelScan();
                        e.Handled = true;
                    }
                    else if (!string.IsNullOrEmpty(_filterTableTextBox.Text))
                    {
                        _filterTableTextBox.Text = string.Empty;
                        e.Handled = true;
                    }
                }
            };
        }

        private void UpdateMaximizedChrome()
        {
            if (_window.WindowState == WindowState.Maximized)
            {
                _rootFrame.Margin = new Thickness(7);
                _rootFrame.BorderThickness = new Thickness(0);
                _maxIconPath.Data = Geometry.Parse("M1,3 H7 V9 H1 Z M3,1 H9 V7");
            }
            else
            {
                _rootFrame.Margin = new Thickness(0);
                _rootFrame.BorderThickness = new Thickness(1);
                _maxIconPath.Data = Geometry.Parse("M1,1 H9 V9 H1 Z");
            }
        }

        private void ApplyLanguage()
        {
            _window.Title = T("JPG-Zähler", "JPG Counter");
            _headerTitleText.Text = T("JPG-Zähler", "JPG Counter");
            _headerBadgeText.Text = T("Einfach & Schnell", "Simple & Fast");

            _langLabel.Text = _settings.IsEnglish ? "Deutsch" : "English";
            _langToggleButton.ToolTip = _settings.IsEnglish ? "Zu Deutsch wechseln" : "Switch to English";
            _minButton.ToolTip = T("Minimieren", "Minimize");
            _maxButton.ToolTip = T("Maximieren / Wiederherstellen", "Maximize / Restore");
            _closeButton.ToolTip = T("Schließen", "Close");

            _inputHeadingText.Text = T("1. Ordner auswählen", "1. Select Folder");
            _inputSubtitleText.Text = T(
                "Klicken Sie auf „Ordner wählen“ – danach wird sofort gezählt. Sie können auch einen Ordner mit der Maus hierher ziehen.",
                "Click \"Choose Folder\" to count right away, or drag a folder into this window.");
            _recentButtonText.Text = T("Letzte Ordner ▾", "Recent Folders ▾");
            _recentButton.ToolTip = T("Zuletzt geöffnete Ordner anzeigen", "Show recently opened folders");
            _pathPlaceholder.Text = T("Hier erscheint der ausgewählte Ordner...", "Selected folder path appears here...");
            _clearPathButton.ToolTip = T("Eingabe leeren", "Clear input");
            _browseButtonText.Text = T("Ordner wählen", "Choose Folder");
            _scanButtonText.Text = T("Jetzt zählen", "Count Now");
            _cancelButtonText.Text = T("Abbrechen", "Cancel");

            _formatsLabelText.Text = T("Welche Bilder zählen:", "Image types:");
            _customExtLabelText.Text = T("Andere:", "Other:");
            _customExtPlaceholder.Text = T("z. B. .tif, .raw", "e.g. .tif, .raw");
            _customExtTextBox.ToolTip = T(
                "Weitere Endungen mit Komma trennen, z. B.: .tif, .gif, .raw",
                "Add extra extensions separated by comma, e.g.: .tif, .gif, .raw");
            _formatPresetsButton.ToolTip = T(
                "Bekannte Bildformate auswählen",
                "Choose popular image formats");
            _subfoldersCheck.Content = T("Auch Unterordner durchsuchen", "Include subfolders");

            _kpiCountLabelText.Text = T("GEFUNDENE BILDER", "IMAGES FOUND");
            _kpiSizeLabelText.Text = T("SPEICHERGRÖSSE", "TOTAL SIZE");
            _kpiFoldersLabelText.Text = T("DURCHSUCHTE ORDNER", "FOLDERS SCANNED");
            _kpiDurationLabelText.Text = T("DAUER", "TIME TAKEN");

            _tableTitleText.Text = T("Ergebnis nach Ordnern", "Results by Folder");
            _filterPlaceholder.Text = T("Ordner suchen...", "Search folder...");
            _copyButtonText.Text = T("Ergebnis kopieren", "Copy Result");
            _exportCsvButtonText.Text = T("Tabelle speichern", "Save Table");

            if (_foldersGrid.Columns.Count >= 4)
            {
                _foldersGrid.Columns[0].Header = T("Ordner (Doppelklick zum Öffnen)", "Folder (Double-click to open)");
                _foldersGrid.Columns[1].Header = T("Bilder", "Images");
                _foldersGrid.Columns[2].Header = T("Größe", "Size");
                _foldersGrid.Columns[3].Header = T("Anteil", "Share");
            }

            _dropOverlayText.Text = T(
                "Ordner hier loslassen, um sofort zu zählen",
                "Drop folder here to count right away");
            _footerCreditText.Text = T("Erstellt von Aboodi, dem Praktikant", "Made by Aboodi");
            _footerTipText.Text = T(
                "Tipp: Doppelklick auf eine Zeile öffnet den Ordner.",
                "Tip: Double-click a row to open the folder.");

            UpdateThemeToggleVisual();

            if (_lastResult != null)
            {
                DisplayResult(_lastResult);
            }
            else
            {
                _kpiCountText.Text = "0";
                _kpiExtBreakdownText.Text = T("Noch nicht gezählt", "Not counted yet");
                _kpiSizeText.Text = "0 B";
                _kpiAvgSizeText.Text = T("Pro Bild: –", "Per image: –");
                _kpiFoldersText.Text = "0";
                _kpiFolderHitsText.Text = T("Davon mit Bildern: 0", "With images: 0");
                _kpiDurationText.Text = "–";
                _kpiThroughputText.Text = T("Bereit", "Ready");
                UpdatePathUiState();
                UpdateEmptyState();
            }
        }

        private void UpdateThemeToggleVisual()
        {
            _themeToggleButton.ToolTip = T(
                "Helles oder dunkles Design wählen",
                "Switch between light and dark theme");
            if (_settings.IsDarkTheme)
            {
                _themeLabel.Text = T("Helles Design", "Light Mode");
                _themeIconPath.Data = Geometry.Parse("M12,18A6,6 0 0,1 6,12A6,6 0 0,1 12,6A6,6 0 0,1 18,12A6,6 0 0,1 12,18M20,15.31L23.31,12L20,8.69V4H15.31L12,0.69L8.69,4H4V8.69L0.69,12L4,15.31V20H8.69L12,23.31L15.31,20H20V15.31Z");
            }
            else
            {
                _themeLabel.Text = T("Dunkles Design", "Dark Mode");
                _themeIconPath.Data = Geometry.Parse("M17.75,4.09L15.22,6.03L16.13,9.09L13.5,7.28L10.87,9.09L11.78,6.03L9.25,4.09L12.44,4L13.5,1L14.56,4L17.75,4.09M21.25,11L19.61,12.25L20.2,14.23L18.5,13.06L16.8,14.23L17.39,12.25L15.75,11L17.81,10.95L18.5,9L19.19,10.95L21.25,11M18.97,15.95C19.8,15.87 20.69,17.05 20.16,17.8C19.84,18.25 19.5,18.67 19.08,19.07C15.17,23 8.84,23 4.94,19.07C1.03,15.17 1.03,8.83 4.94,4.93C5.34,4.53 5.76,4.17 6.21,3.85C6.96,3.32 8.14,4.21 8.06,5.04C7.79,7.9 8.75,10.87 10.95,13.06C13.14,15.26 16.1,16.22 18.97,15.95Z");
            }
        }

        private void UpdatePathUiState()
        {
            string current = _pathTextBox.Text;
            bool hasText = !string.IsNullOrWhiteSpace(current);
            _pathPlaceholder.Visibility = string.IsNullOrEmpty(current) ? Visibility.Visible : Visibility.Collapsed;
            _clearPathButton.Visibility = hasText && !_isScanning ? Visibility.Visible : Visibility.Collapsed;

            bool validDir = hasText && Directory.Exists(current.Trim());
            _scanButton.IsEnabled = validDir && !_isScanning;

            if (hasText && !validDir && !_isScanning)
            {
                _statusText.Text = T(
                    "Dieser Ordner wurde nicht gefunden. Bitte prüfen Sie den Pfad.",
                    "Folder not found. Please check the path.");
            }
            else if (!_isScanning && _lastResult == null)
            {
                _statusText.Text = validDir
                    ? T("Ordner bereit. Klicken Sie auf „Jetzt zählen“.", "Folder ready. Click \"Count Now\".")
                    : T("Klicken Sie oben auf „Ordner wählen“, um loszulegen.", "Click \"Choose Folder\" above to get started.");
            }
        }

        private void BrowseForFolder()
        {
            IntPtr hwnd = new WindowInteropHelper(_window).Handle;
            string current = _pathTextBox.Text.Trim();
            string selected = NativeMethods.PickFolder(
                hwnd,
                current,
                T("Bitte zu prüfenden Ordner auswählen", "Please choose a folder to count"));
            if (!string.IsNullOrEmpty(selected))
            {
                _pathTextBox.Text = selected;
                StartScan();
            }
        }

        private void ShowRecentMenu()
        {
            if (_settings.RecentPaths.Count == 0)
            {
                return;
            }
            ContextMenu menu = new ContextMenu();
            for (int i = 0; i < _settings.RecentPaths.Count; i++)
            {
                string path = _settings.RecentPaths[i];
                MenuItem item = new MenuItem();
                item.Header = path;
                item.Click += delegate
                {
                    if (Directory.Exists(path))
                    {
                        _pathTextBox.Text = path;
                        StartScan();
                    }
                };
                menu.Items.Add(item);
            }
            menu.PlacementTarget = _recentButton;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private static readonly string[][] PopularImageFormats = new string[][]
        {
            new string[] { ".webp", "WebP" },
            new string[] { ".gif",  "GIF" },
            new string[] { ".heic", "HEIC (iPhone)" },
            new string[] { ".heif", "HEIF" },
            new string[] { ".avif", "AVIF" },
            new string[] { ".svg",  "SVG" },
            new string[] { ".tif",  "TIFF (.tif)" },
            new string[] { ".tiff", "TIFF (.tiff)" },
            new string[] { ".raw",  "RAW" },
            new string[] { ".cr2",  "Canon RAW (.cr2)" },
            new string[] { ".cr3",  "Canon RAW (.cr3)" },
            new string[] { ".nef",  "Nikon RAW (.nef)" },
            new string[] { ".arw",  "Sony RAW (.arw)" },
            new string[] { ".dng",  "Adobe DNG (.dng)" },
            new string[] { ".orf",  "Olympus RAW (.orf)" },
            new string[] { ".raf",  "Fujifilm RAW (.raf)" },
            new string[] { ".rw2",  "Panasonic RAW (.rw2)" },
            new string[] { ".psd",  "Photoshop (.psd)" },
            new string[] { ".ico",  "Icon (.ico)" },
            new string[] { ".tga",  "TGA (.tga)" }
        };

        private static List<string> ParseCustomExtensionList(string raw)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return list;
            }
            string[] parts = raw.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string ext = parts[i].Trim();
                if (ext.StartsWith("*", StringComparison.Ordinal))
                {
                    ext = ext.Substring(1);
                }
                if (ext.Length > 0 && !ext.StartsWith(".", StringComparison.Ordinal))
                {
                    ext = "." + ext;
                }
                if (ext.Length > 1 && !ContainsIgnoreCase(list, ext))
                {
                    list.Add(ext.ToLowerInvariant());
                }
            }
            return list;
        }

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private void ShowFormatPresetsMenu()
        {
            string before = _customExtTextBox.Text.Trim();
            List<string> active = ParseCustomExtensionList(before);

            ContextMenu menu = new ContextMenu();
            for (int i = 0; i < PopularImageFormats.Length; i++)
            {
                string presetExt = PopularImageFormats[i][0];
                string presetLabel = PopularImageFormats[i][1];

                MenuItem item = new MenuItem();
                item.Header = presetExt + "   —   " + presetLabel;
                item.IsCheckable = true;
                item.StaysOpenOnClick = true;
                item.IsChecked = ContainsIgnoreCase(active, presetExt);
                item.Click += delegate
                {
                    List<string> current = ParseCustomExtensionList(_customExtTextBox.Text);
                    if (item.IsChecked)
                    {
                        if (!ContainsIgnoreCase(current, presetExt))
                        {
                            current.Add(presetExt);
                        }
                    }
                    else
                    {
                        for (int j = current.Count - 1; j >= 0; j--)
                        {
                            if (string.Equals(current[j], presetExt, StringComparison.OrdinalIgnoreCase))
                            {
                                current.RemoveAt(j);
                            }
                        }
                    }
                    _customExtTextBox.Text = string.Join(", ", current.ToArray());
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator());

            MenuItem addAllItem = new MenuItem();
            addAllItem.Header = T("Alle beliebten Formate hinzufügen", "Add all popular formats");
            addAllItem.Click += delegate
            {
                List<string> current = ParseCustomExtensionList(_customExtTextBox.Text);
                for (int i = 0; i < PopularImageFormats.Length; i++)
                {
                    string presetExt = PopularImageFormats[i][0];
                    if (!ContainsIgnoreCase(current, presetExt))
                    {
                        current.Add(presetExt);
                    }
                }
                _customExtTextBox.Text = string.Join(", ", current.ToArray());
            };
            menu.Items.Add(addAllItem);

            MenuItem clearItem = new MenuItem();
            clearItem.Header = T("Liste leeren", "Clear list");
            clearItem.Click += delegate
            {
                _customExtTextBox.Text = string.Empty;
            };
            menu.Items.Add(clearItem);

            menu.Closed += delegate
            {
                string after = _customExtTextBox.Text.Trim();
                if (!string.Equals(after, before, StringComparison.OrdinalIgnoreCase))
                {
                    TriggerRescanIfReady();
                }
            };

            menu.PlacementTarget = _formatPresetsButton;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private ScanOptions BuildScanOptions()
        {
            ScanOptions options = new ScanOptions();
            options.RootPath = _pathTextBox.Text.Trim();
            options.IncludeSubfolders = _subfoldersCheck.IsChecked == true;
            options.SkipReparsePoints = true;

            if (_extJpgCheck.IsChecked == true) options.Extensions.Add(".jpg");
            if (_extJpegCheck.IsChecked == true) options.Extensions.Add(".jpeg");
            if (_extPngCheck.IsChecked == true) options.Extensions.Add(".png");
            if (_extBmpCheck.IsChecked == true) options.Extensions.Add(".bmp");

            List<string> customList = ParseCustomExtensionList(_customExtTextBox.Text);
            for (int i = 0; i < customList.Count; i++)
            {
                options.Extensions.Add(customList[i]);
            }

            return options;
        }

        private sealed class DispatcherProgress : IProgress<ScanProgress>
        {
            private readonly Dispatcher _dispatcher;
            private readonly Action<ScanProgress> _callback;

            public DispatcherProgress(Dispatcher dispatcher, Action<ScanProgress> callback)
            {
                _dispatcher = dispatcher;
                _callback = callback;
            }

            public void Report(ScanProgress value)
            {
                if (_dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
                {
                    return;
                }
                _dispatcher.BeginInvoke(DispatcherPriority.Background, _callback, value);
            }
        }

        private void StartScan()
        {
            if (_isScanning)
            {
                return;
            }

            string targetPath = _pathTextBox.Text.Trim();
            if (!Directory.Exists(targetPath))
            {
                _statusText.Text = T(
                    "Der ausgewählte Ordner wurde nicht gefunden.",
                    "The selected folder was not found.");
                return;
            }

            ScanOptions options = BuildScanOptions();
            if (options.Extensions.Count == 0)
            {
                _statusText.Text = T(
                    "Bitte mindestens einen Bildtyp (z. B. .jpg) auswählen.",
                    "Please select or enter at least one image extension (e.g. .jpg).");
                return;
            }

            _lastCustomExtensions = _customExtTextBox.Text.Trim();
            _settings.AddRecentPath(targetPath);
            _settings.IncludeSubfolders = options.IncludeSubfolders;
            _settings.CustomExtensions = _lastCustomExtensions;
            _settings.Save();
            _recentButton.IsEnabled = _settings.RecentPaths.Count > 0;

            SetScanningState(true);
            _cts = new CancellationTokenSource();

            IProgress<ScanProgress> progress = new DispatcherProgress(_window.Dispatcher, delegate(ScanProgress p)
            {
                if (!_isScanning)
                {
                    return;
                }
                _kpiCountText.Text = FormatHelper.FormatNumber(p.MatchedFiles);
                _kpiSizeText.Text = FormatHelper.FormatBytes(p.TotalBytes);
                _kpiFoldersText.Text = FormatHelper.FormatNumber(p.ScannedFolders);
                _statusText.Text = T("Durchsuche: ", "Scanning: ") + p.CurrentFolder;
            });

            CancellationToken token = _cts.Token;
            Task<ScanResult> scanTask = Task.Factory.StartNew(delegate
            {
                FastDirectoryScanner scanner = new FastDirectoryScanner();
                return scanner.Scan(options, progress, token);
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            scanTask.ContinueWith(delegate(Task<ScanResult> completed)
            {
                _window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)delegate
                {
                    SetScanningState(false);

                    if (completed.IsFaulted && completed.Exception != null)
                    {
                        Exception inner = completed.Exception.GetBaseException();
                        _statusText.Text = T("Fehler beim Durchsuchen: ", "Error while scanning: ") + inner.Message;
                        return;
                    }

                    DisplayResult(completed.Result);
                });
            }, TaskScheduler.Default);
        }

        private void CancelScan()
        {
            if (_isScanning && _cts != null)
            {
                _statusText.Text = T("Suche wird abgebrochen...", "Cancelling scan...");
                _cancelButton.IsEnabled = false;
                _cts.Cancel();
            }
        }

        private void SetScanningState(bool scanning)
        {
            _isScanning = scanning;
            _langToggleButton.IsEnabled = !scanning;
            _browseButton.IsEnabled = !scanning;
            _pathTextBox.IsEnabled = !scanning;
            _clearPathButton.Visibility = !scanning && !string.IsNullOrWhiteSpace(_pathTextBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
            _recentButton.IsEnabled = !scanning && _settings.RecentPaths.Count > 0;
            _extJpgCheck.IsEnabled = !scanning;
            _extJpegCheck.IsEnabled = !scanning;
            _extPngCheck.IsEnabled = !scanning;
            _extBmpCheck.IsEnabled = !scanning;
            _customExtTextBox.IsEnabled = !scanning;
            _formatPresetsButton.IsEnabled = !scanning;
            _subfoldersCheck.IsEnabled = !scanning;

            if (scanning)
            {
                _scanButton.Visibility = Visibility.Collapsed;
                _cancelButton.Visibility = Visibility.Visible;
                _cancelButton.IsEnabled = true;
                _scanProgressBar.IsIndeterminate = true;
                _scanProgressBar.Visibility = Visibility.Visible;
                _skippedBadge.Visibility = Visibility.Collapsed;
                _copyButton.IsEnabled = false;
                _exportCsvButton.IsEnabled = false;

                _kpiCountText.Text = "0";
                _kpiExtBreakdownText.Text = T("Bilder werden gezählt...", "Counting images...");
                _kpiSizeText.Text = "0 B";
                _kpiAvgSizeText.Text = T("Wird berechnet...", "Calculating...");
                _kpiFoldersText.Text = "0";
                _kpiFolderHitsText.Text = "...";
                _kpiDurationText.Text = "...";
                _kpiThroughputText.Text = T("Suche läuft...", "Scanning...");
                _foldersGrid.ItemsSource = null;
                _emptyStatePanel.Visibility = Visibility.Visible;
                _emptyStateTitle.Text = T("Zählung läuft...", "Counting...");
                _emptyStateHint.Text = T("Bitte einen Moment Geduld.", "Please wait a moment.");
            }
            else
            {
                _cancelButton.Visibility = Visibility.Collapsed;
                _scanButton.Visibility = Visibility.Visible;
                _scanProgressBar.IsIndeterminate = false;
                _scanProgressBar.Visibility = Visibility.Collapsed;
                UpdatePathUiState();
            }
        }

        private void DisplayResult(ScanResult result)
        {
            _lastResult = result;

            _kpiCountText.Text = FormatHelper.FormatNumber(result.MatchedFiles);
            _kpiSizeText.Text = FormatHelper.FormatBytes(result.TotalBytes);
            _kpiFoldersText.Text = FormatHelper.FormatNumber(result.ScannedFolders);
            _kpiFolderHitsText.Text = T("Davon mit Bildern: ", "With images: ") + FormatHelper.FormatNumber(result.Folders.Count);
            _kpiDurationText.Text = FormatHelper.FormatDuration(result.ElapsedSeconds);

            if (result.MatchedFiles > 0)
            {
                long avgBytes = result.TotalBytes / result.MatchedFiles;
                _kpiAvgSizeText.Text = T("Pro Bild: ca. ", "Per image: ~") + FormatHelper.FormatBytes(avgBytes);
            }
            else
            {
                _kpiAvgSizeText.Text = T("Pro Bild: –", "Per image: –");
            }

            if (result.Extensions.Count > 0)
            {
                List<string> extParts = new List<string>();
                int limit = Math.Min(result.Extensions.Count, 4);
                for (int i = 0; i < limit; i++)
                {
                    extParts.Add(string.Format(
                        FormatHelper.ActiveCulture,
                        "{0}: {1:N0}",
                        result.Extensions[i].Extension,
                        result.Extensions[i].Count));
                }
                if (result.Extensions.Count > 4)
                {
                    extParts.Add("+" + (result.Extensions.Count - 4));
                }
                _kpiExtBreakdownText.Text = string.Join(" · ", extParts.ToArray());
            }
            else
            {
                _kpiExtBreakdownText.Text = T("Keine Bilder gefunden", "No images found");
            }

            _kpiThroughputText.Text = result.Cancelled
                ? T("Abgebrochen", "Cancelled")
                : T("Suche abgeschlossen", "Scan complete");

            if (result.SkippedFolders > 0)
            {
                _skippedBadge.Text = string.Format(
                    FormatHelper.ActiveCulture,
                    T("⚠ {0:N0} geschützte Ordner übersprungen", "⚠ {0:N0} protected folders skipped"),
                    result.SkippedFolders);
                _skippedBadge.Visibility = Visibility.Visible;
            }
            else
            {
                _skippedBadge.Visibility = Visibility.Collapsed;
            }

            _statusText.Text = result.Cancelled
                ? string.Format(
                    FormatHelper.ActiveCulture,
                    T("Abgebrochen — bis dahin {0:N0} Bilder gefunden.", "Cancelled — {0:N0} images found so far."),
                    result.MatchedFiles)
                : string.Format(
                    FormatHelper.ActiveCulture,
                    T("Fertig: {0:N0} Bilder gefunden.", "Done: {0:N0} images found."),
                    result.MatchedFiles);

            _foldersView = CollectionViewSource.GetDefaultView(result.Folders);
            _foldersView.Filter = delegate(object obj)
            {
                FolderStat item = obj as FolderStat;
                if (item == null)
                {
                    return false;
                }
                string query = _filterTableTextBox.Text;
                if (string.IsNullOrWhiteSpace(query))
                {
                    return true;
                }
                return item.DisplayPath.IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
            };
            _foldersGrid.ItemsSource = null;
            _foldersGrid.ItemsSource = _foldersView;

            _copyButton.IsEnabled = true;
            _exportCsvButton.IsEnabled = result.Folders.Count > 0;
            UpdateEmptyState();
            UpdateFilteredCountHint();
        }

        private void UpdateEmptyState()
        {
            if (_lastResult == null)
            {
                _emptyStatePanel.Visibility = Visibility.Visible;
                _emptyStateTitle.Text = T("Noch kein Ergebnis", "No results yet");
                _emptyStateHint.Text = T(
                    "Klicken Sie oben auf „Ordner wählen“ – danach wird sofort gezählt.",
                    "Click \"Choose Folder\" above to start counting right away.");
                return;
            }

            if (_lastResult.Folders.Count == 0)
            {
                _emptyStatePanel.Visibility = Visibility.Visible;
                _emptyStateTitle.Text = T("Keine passenden Bilder gefunden", "No matching images found");
                _emptyStateHint.Text = T(
                    "Prüfen Sie den Ordner oder schalten Sie weitere Bildtypen (z. B. .png oder .bmp) ein.",
                    "Check the folder or enable additional image types (such as .png or .bmp).");
            }
            else
            {
                _emptyStatePanel.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateFilteredCountHint()
        {
            if (_lastResult == null || _foldersView == null)
            {
                _tableCountHint.Text = string.Empty;
                return;
            }

            int shown = 0;
            foreach (object _ in _foldersView)
            {
                shown++;
            }
            int total = _lastResult.Folders.Count;
            _tableCountHint.Text = shown == total
                ? string.Format(FormatHelper.ActiveCulture, T("({0:N0} Ordner)", "({0:N0} folders)"), total)
                : string.Format(FormatHelper.ActiveCulture, T("({0:N0} von {1:N0} Ordnern)", "({0:N0} of {1:N0} folders)"), shown, total);
        }

        private void OpenSelectedFolderInExplorer()
        {
            FolderStat selected = _foldersGrid.SelectedItem as FolderStat;
            if (selected == null || string.IsNullOrEmpty(selected.FullPath) || !Directory.Exists(selected.FullPath))
            {
                return;
            }
            try
            {
                Process.Start("explorer.exe", "\"" + selected.FullPath + "\"");
            }
            catch
            {
                // Ignore shell launch error
            }
        }

        private void CopySummaryToClipboard()
        {
            if (_lastResult == null)
            {
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(T("JPG-Zähler Ergebnis", "JPG Counter Result"));
            sb.AppendLine(T("Ordner: ", "Folder: ") + _lastResult.RootPath);
            sb.AppendLine(T("Gefundene Bilder: ", "Images found: ") + FormatHelper.FormatNumber(_lastResult.MatchedFiles));
            sb.AppendLine(T("Speichergröße: ", "Total size: ") + FormatHelper.FormatBytes(_lastResult.TotalBytes));
            sb.AppendLine(T("Durchsuchte Ordner: ", "Folders scanned: ") + FormatHelper.FormatNumber(_lastResult.ScannedFolders));
            sb.AppendLine(T("Dauer: ", "Time taken: ") + FormatHelper.FormatDuration(_lastResult.ElapsedSeconds));

            if (_lastResult.Extensions.Count > 0)
            {
                sb.AppendLine(T("Nach Dateityp:", "By file type:"));
                for (int i = 0; i < _lastResult.Extensions.Count; i++)
                {
                    sb.AppendLine("  - " + _lastResult.Extensions[i].SummaryDisplay);
                }
            }

            if (_lastResult.Folders.Count > 0)
            {
                int top = Math.Min(_lastResult.Folders.Count, 10);
                sb.AppendLine(string.Format(FormatHelper.ActiveCulture, T("Top {0} Ordner:", "Top {0} folders:"), top));
                for (int i = 0; i < top; i++)
                {
                    FolderStat f = _lastResult.Folders[i];
                    sb.AppendLine(string.Format(
                        FormatHelper.ActiveCulture,
                        T("  {0}. {1} — {2} Bilder ({3}, {4})", "  {0}. {1} — {2} images ({3}, {4})"),
                        i + 1,
                        f.DisplayPath,
                        f.FileCountDisplay,
                        f.SizeDisplay,
                        f.ShareDisplay));
                }
            }

            Clipboard.SetText(sb.ToString());
            _copyButtonText.Text = T("✓ Kopiert!", "✓ Copied!");
            if (_copyResetTimer == null)
            {
                _copyResetTimer = new DispatcherTimer();
                _copyResetTimer.Interval = TimeSpan.FromSeconds(1.8);
                _copyResetTimer.Tick += delegate
                {
                    _copyButtonText.Text = T("Ergebnis kopieren", "Copy Result");
                    _copyResetTimer.Stop();
                };
            }
            _copyResetTimer.Stop();
            _copyResetTimer.Start();
        }

        private void ExportCsv()
        {
            if (_lastResult == null || _lastResult.Folders.Count == 0)
            {
                return;
            }

            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = T("Tabelle speichern (Excel / CSV)", "Save Table (CSV)");
            dlg.Filter = T("CSV-Tabelle (*.csv)|*.csv", "CSV File (*.csv)|*.csv");
            dlg.FileName = "JPG-Zaehler_Result_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";

            if (dlg.ShowDialog(_window) != true)
            {
                return;
            }

            StringBuilder sb = new StringBuilder();
            string delim = _settings.IsEnglish ? "," : ";";
            sb.AppendLine(_settings.IsEnglish
                ? "Folder,Full_Path,Images,Size_Bytes,Size_Readable,Share_Percent"
                : "Ordner;Vollstaendiger_Pfad;Bilder;Groesse_Bytes;Groesse_Lesbar;Anteil_Prozent");
            for (int i = 0; i < _lastResult.Folders.Count; i++)
            {
                FolderStat f = _lastResult.Folders[i];
                sb.AppendLine(string.Format(
                    FormatHelper.ActiveCulture,
                    "{0}{6}{1}{6}{2}{6}{3}{6}{4}{6}{5:N2}",
                    EscapeCsv(f.DisplayPath),
                    EscapeCsv(f.FullPath),
                    f.FileCount,
                    f.TotalBytes,
                    EscapeCsv(f.SizeDisplay),
                    f.SharePercent,
                    delim));
            }

            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            _statusText.Text = T("CSV-Bericht gespeichert: ", "CSV saved: ") + dlg.FileName;
        }

        private static string EscapeCsv(string text)
        {
            if (text == null)
            {
                return "\"\"";
            }
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private static string ExtractDroppedFolder(IDataObject data)
        {
            if (data == null || !data.GetDataPresent(DataFormats.FileDrop))
            {
                return null;
            }
            string[] items = data.GetData(DataFormats.FileDrop) as string[];
            if (items == null || items.Length == 0)
            {
                return null;
            }
            string first = items[0];
            if (Directory.Exists(first))
            {
                return first;
            }
            if (File.Exists(first))
            {
                return Path.GetDirectoryName(first);
            }
            return null;
        }
    }
}
