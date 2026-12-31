using SubtitleCompare.Core.Releases;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using SubtitleCompare.App.Ocr;
using SubtitleCompare.Core.Analysis;
using SubtitleCompare.Core.Diagnostics;
using SubtitleCompare.Core.Compare;
using SubtitleCompare.Core.Ffmpeg;
using SubtitleCompare.Core.Models;
using SubtitleCompare.Core.Ocr;
using SubtitleCompare.Core.Parsing;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.App;

public partial class MainWindow : Window
{
    private static readonly string[] MediaExtensions = [".mkv", ".mka", ".mks", ".mp4", ".m4v"];

    private readonly ComboBox[] _slots;
    private readonly TextBlock[] _hints;
    private readonly Border[] _overlays;
    private readonly TextBlock[] _overlayTexts;
    private readonly ProgressBar[] _overlayBars;

    private TempSession? _temp;
    private FfmpegExtract? _extractor;
    private ImageSubtitleLoader? _ocr;
    private FfmpegProbe _probe = new();
    private string? _currentFile;
    private IReadOnlyList<SubtitleTrackInfo> _tracks = Array.Empty<SubtitleTrackInfo>();
    private readonly ParsedSubtitles?[] _parsed = new ParsedSubtitles?[3];
    private IReadOnlyList<AlignedRow> _rows = Array.Empty<AlignedRow>();
    private readonly List<Border[]> _rowBorders = new();
    private readonly List<bool> _rowIsDiff = new();
    private int _selectedRow = -1;
    private int _loadGeneration;
    private bool _suppressSlotEvents;
    private readonly CancellationTokenSource?[] _paneCts = new CancellationTokenSource?[3];
    private readonly int[] _paneWorkId = new int[3];
    private readonly PaneSelection?[] _settled = new PaneSelection?[3];
    private readonly PaneSelection?[] _loading = new PaneSelection?[3];
    private readonly BusyPane?[] _busy = new BusyPane?[3];
    private CompareGridModel? _compareModel;
    private readonly DiffOverviewRuler _diffRuler;
    private int _compareGeneration;

    public MainWindow()
    {
        InitializeComponent();
        _slots = [SlotA, SlotB, SlotC];
        _hints = [HintA, HintB, HintC];
        _overlays = [OverlayA, OverlayB, OverlayC];
        _overlayTexts = [OverlayAText, OverlayBText, OverlayCText];
        _overlayBars = [OverlayABar, OverlayBBar, OverlayCBar];

        _diffRuler = new DiffOverviewRuler(CompareScroll, row => row < _rowBorders.Count ? _rowBorders[row][FirstActivePane()] : null);
        DiffRulerHost.Child = _diffRuler;
        CompareScroll.ScrollChanged += (_, _) => _diffRuler.Refresh();

        foreach (var box in _slots)
            box.DisplayMemberPath = nameof(TrackChoice.Label);

        Theme.Changed += OnThemeChanged;
        Loaded += OnWindowLoaded;

        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]) && IsSupportedMedia(args[1]))
            _ = LoadFileAsync(args[1]);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        Theme.AttachCaption(this);
        MaximizedFrameHook.Attach(this);
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (_currentFile is null && !FfmpegLocator.IsAvailable())
            OfferFfmpegIfMissing();
        _ = CheckForUpdatesOnLaunchAsync();
    }

    private void OfferFfmpegIfMissing()
    {
        var dlg = new FfmpegMissingWindow { Owner = this };
        dlg.ShowDialog();
        if (dlg.Installed)
        {
            SetBanner(null);
            SetStatusError(null);
            StatusExtract.Text = "Ready";
            return;
        }

        SetBanner("FFmpeg is required to read subtitle tracks. Use Install FFmpeg, or copy the winget command.");
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        Theme.ApplyCaption(this);
        if (_compareModel is { Rows.Count: > 0 } model)
            PaintCompare(model);
        else if (_rows.Count > 0)
            RebuildCompare();
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var settings = new SettingsWindow { Owner = this };
        settings.ShowDialog();
    }

    private void OnWindowClosed(object sender, EventArgs e)
    {
        Theme.Changed -= OnThemeChanged;
        ResetSession();
        TempSession.TryDeleteAllSessions();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OnOpenClick(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.F7)
        {
            OnPrevDiffClick(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.F8)
        {
            OnNextDiffClick(sender, e);
            e.Handled = true;
        }
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = TryGetDroppedFile(e, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (TryGetDroppedFile(e, out var path) && path is not null)
            _ = LoadFileAsync(path);
        e.Handled = true;
    }

    private void OnKeyClick(object sender, RoutedEventArgs e)
    {
        var key = new KeyWindow { Owner = this };
        key.ShowDialog();
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
        _ = CheckForUpdatesOnLaunchAsync(forceBanner: about.UpdateWasInstalled);
    }

    private async Task CheckForUpdatesOnLaunchAsync(bool forceBanner = false)
    {
        if (!UpdateSettings.ShouldRunAutomaticCheck())
            return;

        UpdateInfo info;
        try
        {
            info = await Task.Run(UpdateChecker.Check).ConfigureAwait(true);
        }
        catch
        {
            return;
        }

        if (!info.IsNewer)
            return;

        UpdateBannerText.Text = $"Version {info.RemoteVersion} is available (you have {AppVersion.Current}).";
        UpdateBanner.Visibility = Visibility.Visible;
        UpdateNowButton.IsEnabled = true;
        UpdateNowButton.Content = "Update";
        if (forceBanner)
            UpdateBanner.BringIntoView();
    }

    private async void OnUpdateNowClick(object sender, RoutedEventArgs e)
    {
        UpdateNowButton.IsEnabled = false;
        UpdateNowButton.Content = "Updating…";
        UpdateLaterButton.IsEnabled = false;
        UpdateBannerText.Text = "Downloading the new version. The app will restart when it is ready.";
        try
        {
            await Task.Run(UpdateChecker.DownloadAndRestart).ConfigureAwait(true);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            UpdateBannerText.Text = ex.Message;
            UpdateNowButton.IsEnabled = true;
            UpdateNowButton.Content = "Update";
            UpdateLaterButton.IsEnabled = true;
        }
    }

    private void OnUpdateLaterClick(object sender, RoutedEventArgs e)
    {
        UpdateBanner.Visibility = Visibility.Collapsed;
    }

    private void OnOpenClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open media file",
            Filter = "Matroska / media|*.mkv;*.mka;*.mks;*.mp4;*.m4v|All files|*.*",
        };
        if (dlg.ShowDialog(this) == true)
            _ = LoadFileAsync(dlg.FileName);
    }

    private async Task LoadFileAsync(string path)
    {
        var gen = ++_loadGeneration;
        ResetSession();
        _temp = new TempSession();
        _extractor = new FfmpegExtract(_temp.Root);
        _ocr = new ImageSubtitleLoader(_extractor);
        _currentFile = path;

        EmptyState.Visibility = Visibility.Collapsed;
        LoadedState.Visibility = Visibility.Visible;
        HideOverlays();
        CompareGrid.Children.Clear();
        CompareGrid.RowDefinitions.Clear();
        _diffRuler.SetMarks(Array.Empty<RulerMark>());
        DiffRulerHost.Visibility = Visibility.Collapsed;
        SetBanner(null);
        Title = $"Subtitle Compare — {Path.GetFileName(path)}";
        StatusExtract.Text = "Probing…";
        SetStatusError(null);
        ClearTrackHints();

        IReadOnlyList<SubtitleTrackInfo> tracks;
        try
        {
            tracks = await Task.Run(() => _probe.Probe(path)).ConfigureAwait(true);
        }
        catch (FfmpegNotFoundException)
        {
            if (gen != _loadGeneration) return;
            StatusExtract.Text = "ffprobe not found";
            SetStatusError(null);
            ShowEmptyAfterFailure();
            OfferFfmpegIfMissing();
            if (FfmpegLocator.IsAvailable() && gen == _loadGeneration)
                await LoadFileAsync(path);
            return;
        }
        catch (Exception ex)
        {
            if (gen != _loadGeneration) return;
            StatusExtract.Text = "Probe failed";
            SetStatusError(ex.Message);
            ShowEmptyAfterFailure();
            return;
        }

        if (gen != _loadGeneration) return;
        _tracks = tracks;

        if (_tracks.Count == 0)
        {
            StatusExtract.Text = "No subtitle tracks";
            SetStatusError("This file has no subtitle streams.");
            _suppressSlotEvents = true;
            PopulateEmptyCombos();
            _suppressSlotEvents = false;
            SetOverlay(0, "No subtitle tracks in this file.");
            SetOverlay(1, "No subtitle tracks in this file.");
            SetOverlay(2, "No subtitle tracks in this file.");
            PrevDiffButton.IsEnabled = false;
            NextDiffButton.IsEnabled = false;
            UpdateSdhHints();
            return;
        }

        _suppressSlotEvents = true;
        PopulateCombos();
        SelectDefaultTracks();
        _suppressSlotEvents = false;
        StatusExtract.Text = $"{_tracks.Count} subtitle track{(_tracks.Count == 1 ? "" : "s")}";
        await RefreshSlotsAsync(gen);
    }

    private void PopulateCombos()
    {
        var items = new List<TrackChoice> { TrackChoice.None };
        items.AddRange(_tracks.Select(t => new TrackChoice(t)));
        foreach (var box in _slots)
        {
            box.ItemsSource = null;
            box.ItemsSource = items;
            box.SelectedIndex = 0;
        }
    }

    private void PopulateEmptyCombos()
    {
        var items = new List<TrackChoice> { TrackChoice.None };
        foreach (var box in _slots)
        {
            box.ItemsSource = items;
            box.SelectedIndex = 0;
        }
    }

    private void SelectDefaultTracks()
    {
        var text = _tracks.Where(t => !t.IsImageBased).Take(3).ToList();
        for (var i = 0; i < 3; i++)
        {
            if (i < text.Count)
            {
                var match = _slots[i].Items.OfType<TrackChoice>().FirstOrDefault(c => c.Track == text[i]);
                _slots[i].SelectedItem = match ?? TrackChoice.None;
            }
            else
            {
                _slots[i].SelectedIndex = 0;
            }
        }
    }

    private async void OnSlotSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSlotEvents || _currentFile is null)
            return;
        await RefreshSlotsAsync(_loadGeneration);
    }

    private async Task RefreshSlotsAsync(int gen)
    {
        if (_currentFile is null || _extractor is null)
            return;

        SetStatusError(null);
        var tasks = new List<Task>();
        var cleared = false;
        for (var pane = 0; pane < 3; pane++)
        {
            var selected = CurrentSelection(pane);
            var action = PaneRefresh.Decide(selected, _settled[pane], BusyWithSameSelection(pane, selected));
            switch (action)
            {
                case PaneRefreshAction.Keep:
                    break;
                case PaneRefreshAction.Clear:
                    InvalidatePaneWork(pane);
                    _parsed[pane] = null;
                    _settled[pane] = PaneSelection.None;
                    SetOverlay(pane, null);
                    cleared = true;
                    break;
                case PaneRefreshAction.Load:
                    tasks.Add(StartPaneLoadAsync(pane, gen, selected));
                    break;
            }
        }

        if (cleared)
        {
            UpdateSdhHints();
            RebuildCompare();
            UpdateSharedBusyStatus();
        }

        if (tasks.Count > 0)
            await Task.WhenAll(tasks).ConfigureAwait(true);
    }

    private PaneSelection CurrentSelection(int pane)
    {
        var choice = _slots[pane].SelectedItem as TrackChoice;
        if (choice is null || choice.IsNone || choice.Track is null)
            return PaneSelection.None;
        return PaneSelection.ForTrack(choice.Track.Index);
    }

    private bool BusyWithSameSelection(int pane, PaneSelection selected) =>
        _busy[pane] is not null
        && _loading[pane] is { } loading
        && loading.Equals(selected);

    private async Task StartPaneLoadAsync(int pane, int gen, PaneSelection selected)
    {
        var hadResult = _parsed[pane] is not null;
        InvalidatePaneWork(pane);
        var cts = new CancellationTokenSource();
        _paneCts[pane] = cts;
        var workId = ++_paneWorkId[pane];
        _loading[pane] = selected;
        _parsed[pane] = null;
        if (hadResult)
        {
            UpdateSdhHints();
            RebuildCompare();
        }

        try
        {
            await LoadPaneAsync(pane, gen, workId, cts.Token).ConfigureAwait(true);
        }
        finally
        {
            if (gen == _loadGeneration && workId == _paneWorkId[pane])
            {
                _loading[pane] = null;
                _settled[pane] = selected;
                ClearPaneBusy(pane);
                UpdateSdhHints();
                RebuildCompare();
            }
        }
    }

    private async Task LoadPaneAsync(
        int pane,
        int gen,
        int workId,
        CancellationToken cancellationToken)
    {
        var choice = _slots[pane].SelectedItem as TrackChoice;
        if (choice is null || choice.IsNone)
        {
            SetOverlay(pane, null);
            return;
        }

        if (choice.IsImage)
        {
            if (choice.Track?.IsPgs != true)
            {
                SetOverlay(pane, "This image subtitle format can't be OCR'd yet (PGS is supported).");
                return;
            }

            await LoadImagePaneAsync(pane, gen, workId, choice, cancellationToken).ConfigureAwait(true);
            return;
        }

        SetPaneBusy(pane, BusyKind.Extracting, LoadSteps.PullingTrack);

        var file = _currentFile!;
        var index = choice.Track!.Index;
        var extractor = _extractor!;

        try
        {
            var path = await Task.Run(() => extractor.Extract(file, index), cancellationToken)
                .ConfigureAwait(true);
            if (!IsCurrentWork(pane, gen, workId))
                return;

            SetPaneBusy(pane, BusyKind.Parsing, LoadSteps.ReadingSrt);
            var parsed = await Task.Run(() => SubtitleParser.ParseFile(path), cancellationToken)
                .ConfigureAwait(true);
            if (!IsCurrentWork(pane, gen, workId))
                return;

            _parsed[pane] = parsed;
            SetOverlay(pane, parsed.Cues.Count == 0 ? "This track has no cues." : null);
        }
        catch (OperationCanceledException)
        {
            // Stale work after the user changed this track or opened another file.
        }
        catch (FfmpegNotFoundException ex)
        {
            if (!IsCurrentWork(pane, gen, workId))
                return;
            SetBanner(ex.Message);
            SetOverlay(pane, ex.Message);
            Dispatcher.Invoke(() =>
            {
                StatusExtract.Text = "ffmpeg not found";
                SetStatusError(ex.Message);
            });
        }
        catch (Exception ex)
        {
            if (!IsCurrentWork(pane, gen, workId))
                return;
            DebugLog.Error("pane load failed", ex);
            SetOverlay(pane, ex.Message);
            Dispatcher.Invoke(() =>
            {
                StatusExtract.Text = "Extract failed";
                SetStatusError(ex.Message);
            });
        }
    }

    private async Task LoadImagePaneAsync(
        int pane,
        int gen,
        int workId,
        TrackChoice choice,
        CancellationToken cancellationToken)
    {
        var file = _currentFile!;
        var track = choice.Track!;
        var loader = _ocr;
        if (loader is null)
        {
            SetOverlay(pane, "OCR is not available in this session.");
            return;
        }

        SetPaneBusy(pane, BusyKind.Extracting, LoadSteps.PullingTrack);

        var ui = new Progress<OcrProgress>(p =>
        {
            if (!IsCurrentWork(pane, gen, workId) || _busy[pane] is null)
                return;
            var kind = BusyStatus.Classify(p.Current, p.Total, p.Message);
            SetPaneBusy(pane, kind, p.Message, p.Current, p.Total);
        });
        var progress = new ThrottledProgress<OcrProgress>(
            ui,
            TimeSpan.FromMilliseconds(100),
            immediate: p => p.Total <= 0 || p.Current == 0 || p.Current >= p.Total);

        try
        {
            var parsed = await Task.Run(
                    () =>
                    {
                        try
                        {
                            return loader.Load(file, track, progress, cancellationToken);
                        }
                        finally
                        {
                            progress.Flush();
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(true);
            if (!IsCurrentWork(pane, gen, workId))
                return;

            _parsed[pane] = parsed;
            if (parsed.Cues.Count == 0)
                SetOverlay(pane, "This track has no cues.");
            else if (parsed.Cues.All(c => string.IsNullOrWhiteSpace(c.Text)))
                SetOverlay(pane, "OCR produced no readable text.");
            else
                SetOverlay(pane, null);
        }
        catch (OperationCanceledException)
        {
            // Stale work after the user changed this track or opened another file.
        }
        catch (FfmpegNotFoundException ex)
        {
            if (!IsCurrentWork(pane, gen, workId))
                return;
            SetBanner(ex.Message);
            SetOverlay(pane, ex.Message);
            Dispatcher.Invoke(() =>
            {
                StatusExtract.Text = "ffmpeg not found";
                SetStatusError(ex.Message);
            });
        }
        catch (Exception ex)
        {
            if (!IsCurrentWork(pane, gen, workId))
                return;
            DebugLog.Error("pane load failed", ex);
            SetOverlay(pane, ex.Message);
            Dispatcher.Invoke(() =>
            {
                StatusExtract.Text = "OCR failed";
                SetStatusError(ex.Message);
            });
        }
    }

    private bool IsCurrentWork(int pane, int gen, int workId) =>
        gen == _loadGeneration && workId == _paneWorkId[pane];

    private void InvalidatePaneWork(int pane)
    {
        var old = _paneCts[pane];
        _paneCts[pane] = null;
        _paneWorkId[pane]++;
        _loading[pane] = null;
        _busy[pane] = null;
        try
        {
            old?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // already gone
        }

        old?.Dispose();
    }

    private void ClearTrackHints()
    {
        foreach (var hint in _hints)
        {
            hint.Text = "";
            hint.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateSdhHints()
    {
        for (var pane = 0; pane < 3; pane++)
        {
            var hint = _hints[pane];
            var choice = _slots[pane].SelectedItem as TrackChoice;
            if (choice is null || choice.IsNone)
            {
                hint.Text = "";
                hint.Visibility = Visibility.Collapsed;
                continue;
            }

            var lines = new List<string>();
            if (choice.IsImage && _parsed[pane] is not null)
                lines.Add("OCR from image subtitle");
            lines.AddRange(SdhDetector.Describe(choice.Track, _parsed[pane]?.Cues));
            if (lines.Count == 0)
            {
                hint.Text = "";
                hint.Visibility = Visibility.Collapsed;
                continue;
            }

            hint.Text = string.Join(Environment.NewLine, lines);
            hint.Visibility = Visibility.Visible;
        }
    }

    private void RebuildCompare()
    {
        var gen = ++_compareGeneration;
        var snapshot = (ParsedSubtitles?[])_parsed.Clone();
        if (snapshot[0] is null && snapshot[1] is null && snapshot[2] is null)
        {
            ApplyCompareModel(CompareGridBuilder.Build(snapshot), gen);
            return;
        }

        _ = FinishCompareAsync(snapshot, gen);
    }

    private async Task FinishCompareAsync(ParsedSubtitles?[] snapshot, int gen)
    {
        CompareGridModel model;
        try
        {
            model = await Task.Run(() => CompareGridBuilder.Build(snapshot)).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            DebugLog.Error("compare rebuild failed", ex);
            return;
        }

        ApplyCompareModel(model, gen);
    }

    private void ApplyCompareModel(CompareGridModel model, int gen)
    {
        if (gen != _compareGeneration)
            return;
        PaintCompare(model);
    }

    private void PaintCompare(CompareGridModel model)
    {
        _compareModel = model;
        CompareGrid.Visibility = Visibility.Collapsed;
        CompareGrid.Children.Clear();
        CompareGrid.RowDefinitions.Clear();
        _rowBorders.Clear();
        _rowIsDiff.Clear();
        _selectedRow = -1;

        var active = model.Active;
        var rows = model.Rows;
        if (rows.Count == 0)
        {
            _rows = Array.Empty<AlignedRow>();
            _diffRuler.SetMarks(Array.Empty<RulerMark>());
            DiffRulerHost.Visibility = Visibility.Collapsed;
            PrevDiffButton.IsEnabled = false;
            NextDiffButton.IsEnabled = false;
            CompareGrid.Visibility = Visibility.Visible;
            if (!AnyBusy())
                SetIdleStatusText();
            return;
        }

        var aligned = new AlignedRow[rows.Count];
        var gutter = Theme.Get("GutterBg");
        for (var i = 0; i < rows.Count; i++)
        {
            var item = rows[i];
            aligned[i] = item.Row;
            _rowIsDiff.Add(item.IsDiff);
            CompareGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var borders = new Border[3];
            for (var p = 0; p < 3; p++)
            {
                var cell = BuildCell(
                    item.Row,
                    p,
                    active[p],
                    item.Present[p],
                    item.DiffByPane[p],
                    i,
                    item.DiffFrameByPane[p]);
                Grid.SetRow(cell, i);
                Grid.SetColumn(cell, p * 2);
                CompareGrid.Children.Add(cell);
                borders[p] = cell;
            }

            _rowBorders.Add(borders);
        }
        var marks = new RulerMark[rows.Count];
        for (var i = 0; i < rows.Count; i++)
            marks[i] = DiffRuler.Classify(active, rows[i].Present, rows[i].DiffByPane);
        _diffRuler.SetMarks(marks);
        DiffRulerHost.Visibility = _diffRuler.Visibility;

        for (var g = 0; g < 2; g++)
        {
            var divider = new Border { Background = gutter };
            Grid.SetRow(divider, 0);
            Grid.SetRowSpan(divider, rows.Count);
            Grid.SetColumn(divider, g * 2 + 1);
            CompareGrid.Children.Add(divider);
        }

        _rows = aligned;
        PrevDiffButton.IsEnabled = model.DiffCount > 0;
        NextDiffButton.IsEnabled = model.DiffCount > 0;
        CompareGrid.Visibility = Visibility.Visible;
        if (!AnyBusy())
            SetIdleStatusText();
    }

    private Border BuildCell(
        AlignedRow row,
        int pane,
        bool active,
        bool present,
        IReadOnlyList<DiffSegment>? segments,
        int rowIndex,
        bool showDiffFrame)
    {
        var bg = rowIndex % 2 == 0 ? Theme.Get("RowBg") : Theme.Get("AltRowBg");
        var border = new Border
        {
            Background = bg,
            Padding = new Thickness(10, 7, 10, 8),
            BorderBrush = showDiffFrame ? Theme.Get("DiffAccent") : Theme.Get("GutterBg"),
            BorderThickness = showDiffFrame ? new Thickness(3, 0, 0, 1) : new Thickness(0, 0, 0, 1),
            MinHeight = 36,
            Cursor = Cursors.Hand,
            Tag = rowIndex,
        };

        if (!active)
        {
            border.Background = Theme.Get("GutterBg");
            border.Cursor = Cursors.Arrow;
            return border;
        }

        if (!present)
        {
            // No-cue placeholder: faint diagonal hatch, dim gray italic text, no red.
            border.Background = Theme.Get("NoCueHatchBrush");
            border.Child = new TextBlock
            {
                Text = "no cue",
                Foreground = Theme.Get("NoCueFg"),
                FontStyle = FontStyles.Italic,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 8, 10, 8),
            };
            border.MouseLeftButtonDown += OnRowClicked;
            return border;
        }

        var cue = row[pane]!;
        var stack = new StackPanel();
        var stamp = FormatTimestamp(cue.Start, cue.End);
        stack.Children.Add(new TextBlock
        {
            Text = stamp,
            FontSize = 11,
            Foreground = Theme.Get("TimestampFg"),
            Margin = new Thickness(0, 0, 0, 2),
            FontFamily = new FontFamily("Consolas, Cascadia Mono, Courier New"),
        });

        var body = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13.5,
            LineHeight = 20,
        };

        if (segments is null || segments.Count == 0)
        {
            body.Text = cue.Text;
            body.Foreground = Theme.Get("EqualFg");
        }
        else
        {
            foreach (var seg in segments)
            {
                var run = new Run(seg.Text)
                {
                    Foreground = seg.Kind switch
                    {
                        DiffKind.Unique => Theme.Get("UniqueFg"),
                        DiffKind.Changed => Theme.Get("ChangedFg"),
                        _ => Theme.Get("EqualFg"),
                    },
                };
                run.Background = seg.Kind switch
                {
                    DiffKind.Unique => Theme.Get("UniqueBg"),
                    DiffKind.Changed => Theme.Get("ChangedBg"),
                    _ => Brushes.Transparent,
                };
                body.Inlines.Add(run);
            }
        }

        stack.Children.Add(body);
        border.Child = stack;
        border.MouseLeftButtonDown += OnRowClicked;
        return border;
    }

    private void OnRowClicked(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border { Tag: int index })
            SelectRow(index, scrollIntoView: false);
    }

    private void SelectRow(int index, bool scrollIntoView)
    {
        if (index < 0 || index >= _rowBorders.Count)
            return;

        if (_selectedRow >= 0 && _selectedRow < _rowBorders.Count)
        {
            var previous = _rowBorders[_selectedRow];
            var prevBg = _selectedRow % 2 == 0 ? Theme.Get("RowBg") : Theme.Get("AltRowBg");
            var wasDiff = _rowIsDiff[_selectedRow];
            for (var p = 0; p < 3; p++)
            {
                if (_compareModel?.Active[p] != true)
                {
                    previous[p].Background = Theme.Get("GutterBg");
                    previous[p].BorderBrush = Theme.Get("GutterBg");
                    previous[p].BorderThickness = new Thickness(0, 0, 0, 1);
                    continue;
                }

                var wasMissing = IsMissingCell(_selectedRow, p);
                previous[p].Background = wasMissing ? Theme.Get("NoCueHatchBrush") : prevBg;
                previous[p].BorderBrush = wasDiff ? Theme.Get("DiffAccent") : Theme.Get("GutterBg");
                previous[p].BorderThickness = wasDiff ? new Thickness(3, 0, 0, 1) : new Thickness(0, 0, 0, 1);
            }
        }

        _selectedRow = index;
        for (var p = 0; p < 3; p++)
        {
            if (_compareModel?.Active[p] != true)
                continue;

            var cell = _rowBorders[index][p];
            // A selected no-cue cell keeps its hatch; the selection shows through the border.
            if (!IsMissingCell(index, p))
                cell.Background = Theme.Get("SelectedBg");
            cell.BorderBrush = Theme.Get("SelectedBorder");
            cell.BorderThickness = new Thickness(0, 0, 0, 2);
        }

        if (scrollIntoView)
            _rowBorders[index][FirstActivePane()].BringIntoView();
    }

    private bool IsMissingCell(int row, int pane)
    {
        if (_parsed[pane] is null)
            return false;
        return _rows[row][pane] is null;
    }

    private int FirstActivePane()
    {
        for (var p = 0; p < 3; p++)
        {
            if (_parsed[p] is not null)
                return p;
        }
        return 0;
    }

    private void OnPrevDiffClick(object sender, RoutedEventArgs e) => JumpDifference(-1);

    private void OnNextDiffClick(object sender, RoutedEventArgs e) => JumpDifference(1);

    private void JumpDifference(int direction)
    {
        if (_rowIsDiff.Count == 0 || !_rowIsDiff.Contains(true))
            return;

        var start = _selectedRow;
        if (start < 0)
            start = direction > 0 ? -1 : _rowIsDiff.Count;

        var i = start;
        for (var n = 0; n < _rowIsDiff.Count; n++)
        {
            i += direction;
            if (i < 0) i = _rowIsDiff.Count - 1;
            if (i >= _rowIsDiff.Count) i = 0;
            if (_rowIsDiff[i])
            {
                SelectRow(i, scrollIntoView: true);
                return;
            }
        }
    }

    private void SetOverlay(int pane, string? message, double? fraction = null, bool busy = false)
    {
        Dispatcher.Invoke(() =>
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                _overlays[pane].Visibility = Visibility.Collapsed;
                _overlayTexts[pane].Text = "";
                var bar = _overlayBars[pane];
                bar.Visibility = Visibility.Collapsed;
                bar.IsIndeterminate = false;
                return;
            }

            _overlayTexts[pane].Text = message;
            _overlays[pane].Visibility = Visibility.Visible;
            ApplyProgress(_overlayBars[pane], fraction, busy);
        });
    }

    private static void ApplyProgress(ProgressBar bar, double? fraction, bool busy)
    {
        if (fraction is double f)
        {
            var value = Math.Clamp(f * 100, 0, 100);
            if (bar.IsIndeterminate)
            {
                bar.Visibility = Visibility.Collapsed;
                bar.IsIndeterminate = false;
            }
            bar.Value = value;
            bar.Visibility = Visibility.Visible;
        }
        else if (busy)
        {
            if (!bar.IsIndeterminate)
            {
                bar.Visibility = Visibility.Collapsed;
                bar.IsIndeterminate = true;
            }
            bar.Visibility = Visibility.Visible;
        }
        else
        {
            bar.Visibility = Visibility.Collapsed;
            bar.IsIndeterminate = false;
        }
    }

    private void SetPaneBusy(int pane, BusyKind kind, string step, int current = 0, int total = 0)
    {
        _busy[pane] = new BusyPane(pane, kind, current, total, step);
        if (total > 0)
            SetOverlay(pane, step, fraction: (double)current / total);
        else
            SetOverlay(pane, step, busy: true);
        UpdateSharedBusyStatus();
    }

    private void ClearPaneBusy(int pane)
    {
        _busy[pane] = null;
        UpdateSharedBusyStatus();
    }

    private void UpdateSharedBusyStatus()
    {
        Dispatcher.Invoke(() =>
        {
            var busy = CollectBusyPanes();
            if (busy.Count == 0)
            {
                HideStatusOcrChrome();
                return;
            }

            StatusOcrText.Text = BusyStatus.Format(busy);
            StatusOcrTextItem.Visibility = Visibility.Visible;
            if (BusyStatus.CombinedFraction(busy) is double fraction)
                ApplyProgress(StatusOcrBar, fraction, busy: false);
            else
                ApplyProgress(StatusOcrBar, null, busy: true);

            StatusOcrItem.Visibility = Visibility.Visible;
            StatusOcrSep.Visibility = Visibility.Visible;
        });
    }

    private List<BusyPane> CollectBusyPanes()
    {
        var busy = new List<BusyPane>(3);
        for (var i = 0; i < 3; i++)
        {
            if (_busy[i] is { } pane)
                busy.Add(pane);
        }

        return busy;
    }

    private void HideStatusOcrChrome()
    {
        StatusOcrBar.Visibility = Visibility.Collapsed;
        StatusOcrBar.IsIndeterminate = false;
        StatusOcrItem.Visibility = Visibility.Collapsed;
        StatusOcrText.Text = "";
        StatusOcrTextItem.Visibility = Visibility.Collapsed;
        StatusOcrSep.Visibility = Visibility.Collapsed;
    }

    private void SetIdleStatusText()
    {
        if (AnyBusy())
            return;
        StatusExtract.Text = IdleStatusText();
    }

    private string IdleStatusText()
    {
        if (_rows.Count > 0)
        {
            var diffsCount = _rowIsDiff.Count(x => x);
            return $"{_rows.Count} aligned row{(_rows.Count == 1 ? "" : "s")}, {diffsCount} difference{(diffsCount == 1 ? "" : "s")}";
        }

        if (_tracks.Count > 0)
            return $"{_tracks.Count} subtitle track{(_tracks.Count == 1 ? "" : "s")}";

        return "Ready";
    }

    private void SetStatusError(string? text)
    {
        StatusError.Text = text ?? "";
        StatusErrorSep.Visibility = string.IsNullOrWhiteSpace(text)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private bool AnyBusy()
    {
        for (var i = 0; i < 3; i++)
        {
            if (_busy[i] is not null)
                return true;
        }

        return false;
    }

    private void HideOverlays()
    {
        Array.Clear(_busy);
        foreach (var o in _overlays)
            o.Visibility = Visibility.Collapsed;
        foreach (var bar in _overlayBars)
        {
            bar.Visibility = Visibility.Collapsed;
            bar.IsIndeterminate = false;
        }
        HideStatusOcrChrome();
    }

    private void SetBanner(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            FfmpegBanner.Visibility = Visibility.Collapsed;
            FfmpegBannerText.Text = "";
            return;
        }

        FfmpegBannerText.Text = message;
        FfmpegBanner.Visibility = Visibility.Visible;
    }

    private void ShowEmptyAfterFailure()
    {
        Title = "Subtitle Compare";
        EmptyState.Visibility = Visibility.Visible;
        LoadedState.Visibility = Visibility.Collapsed;
    }

    private void ResetSession()
    {
        for (var pane = 0; pane < 3; pane++)
            InvalidatePaneWork(pane);
        Array.Clear(_settled);
        Array.Clear(_loading);
        Array.Clear(_busy);
        _ocr = null;
        _extractor = null;
        _temp?.Dispose();
        _temp = null;
        Array.Clear(_parsed);
        _tracks = Array.Empty<SubtitleTrackInfo>();
        _compareModel = null;
        _compareGeneration++;
        _rows = Array.Empty<AlignedRow>();
        _rowBorders.Clear();
        _rowIsDiff.Clear();
        _selectedRow = -1;
    }

    private static bool TryGetDroppedFile(DragEventArgs e, out string? path)
    {
        path = null;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return false;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return false;
        var file = files[0];
        if (!IsSupportedMedia(file))
            return false;
        path = file;
        return true;
    }

    private static bool IsSupportedMedia(string path)
    {
        var ext = Path.GetExtension(path);
        return MediaExtensions.Any(x => x.Equals(ext, StringComparison.OrdinalIgnoreCase));
    }

    private static string FormatTimestamp(TimeSpan start, TimeSpan end) =>
        $"{FormatTs(start)}  →  {FormatTs(end)}";

    private static string FormatTs(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        var h = (int)t.TotalHours;
        return h > 0
            ? $"{h:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}"
            : $"{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";
    }

}
