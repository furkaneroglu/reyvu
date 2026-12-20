using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class MainWindow
{
    record Source(string Location, string User, string Password, string EpgLocation = "");
    string Config => System.IO.Path.Combine(folder, "source.dat");
    CancellationTokenSource? load;
    CancellationTokenSource? epgLoad;
    EpgGuide epgGuide = EpgGuide.Empty;
    List<string> activeEpgSources = [];
    Uri? activeSourceOrigin;
    int epgVersion;
    bool epgLoading;
    string epgStatusText = "";
    string? epgErrorText;

    Window Dialog(string title, UIElement body, double width = 540, double height = 460) => new()
    {
        Owner = this,
        Icon = Icon,
        Title = title,
        Background = Paint("#16181D"),
        Foreground = Foreground,
        FontFamily = FontFamily,
        FontSize = 14,
        Width = width,
        Height = height,
        Content = body,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        ResizeMode = ResizeMode.NoResize
    };

    void ShortcutsClick(object s, RoutedEventArgs e)
    {
        var panel = new StackPanel { Margin = new(24, 20, 24, 22) };
        var title = Text(Strings.Get("shortcuts.title"), 22, Brushes.White, bold: true);
        title.Margin = new(0, 0, 0, 14);
        panel.Children.Add(title);

        (string Action, string Keys)[] shortcuts =
        [
            (Strings.Get("shortcuts.search"), "Ctrl K   /"),
            (Strings.Get("shortcuts.play_pause"), Strings.Get("shortcuts.space_key")),
            (Strings.Get("shortcuts.fullscreen"), "F"),
            (Strings.Get("shortcuts.mute"), "M"),
            (Strings.Get("shortcuts.seek"), "←   →"),
            (Strings.Get("shortcuts.switch_channel"), "↑   ↓"),
            (Strings.Get("shortcuts.back"), "Esc")
        ];

        foreach (var (action, keys) in shortcuts)
        {
            var row = new Border { BorderBrush = Paint("#1CFFFFFF"), BorderThickness = new(0, 0, 0, 1), Padding = new(0, 11, 0, 11) };
            var dock = new DockPanel();
            var kbd = new Border
            {
                Background = Paint("#20232B"),
                BorderBrush = Paint("#34FFFFFF"),
                BorderThickness = new(1),
                CornerRadius = new(6),
                Padding = new(9, 3, 9, 3),
                Child = Text(keys, 12.5, Lime, bold: true)
            };
            DockPanel.SetDock(kbd, Dock.Right);
            dock.Children.Add(kbd);
            var lbl = Text(action, 14, Paint("#E8EBF0"));
            lbl.VerticalAlignment = VerticalAlignment.Center;
            dock.Children.Add(lbl);
            row.Child = dock;
            panel.Children.Add(row);
        }

        var dlg = Dialog(Strings.Get("shortcuts.win_title"), panel, width: 470, height: 420);
        dlg.KeyDown += (_, ke) => { if (ke.Key == System.Windows.Input.Key.Escape) dlg.Close(); };
        dlg.ShowDialog();
    }

    void ShowDetails(Media m)
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new StackPanel();
        scroll.Content = root;

        var cover = new Border
        {
            Height = 215,
            Background = Picture(m.Artwork, 960, alignY: 0.30)
        };
        cover.Child = new Border
        {
            Background = new LinearGradientBrush(Color.FromArgb(20, 22, 24, 29), Color.FromArgb(245, 22, 24, 29), 90)
        };
        root.Children.Add(cover);

        var body = new StackPanel { Margin = new(24, -22, 24, 24) };
        body.Children.Add(Text(m.Kind switch { Kind.Series => Strings.Get("common.series_label"), Kind.Movie => Strings.Get("common.movie_label"), _ => Strings.Get("common.live_label") }, 11.5, Lime, bold: true));
        var heading = Text(m.Title, 28, Brushes.White, bold: true);
        heading.Margin = new(0, 4, 0, 6);
        body.Children.Add(heading);

        string meta = !string.IsNullOrWhiteSpace(m.MetaLine) ? m.MetaLine : m.Caption;
        if (!string.IsNullOrWhiteSpace(meta))
            body.Children.Add(Text(meta, 13, Paint("#B8BCC6"), bold: true));

        if (!string.IsNullOrWhiteSpace(m.Description))
        {
            var desc = Text(m.Description, 14, Paint("#E0E2E8"));
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new(0, 12, 0, 0);
            body.Children.Add(desc);
        }

        var win = Dialog($"Reyvu · {m.Title}", scroll, width: 620, height: m.Kind == Kind.Series ? 620 : 460);
        win.KeyDown += (_, ke) => { if (ke.Key == System.Windows.Input.Key.Escape) win.Close(); };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 18, 0, 0) };
        bool hasProgress = ProgressRatio(m) > 0;
        actions.Children.Add(Btn(demo ? Strings.Get("rail.add_source") : (hasProgress ? Strings.Get("common.resume") : Strings.Get("common.watch")), () =>
        {
            win.Close();
            if (demo) SourceClick(this, new());
            else if (m.Kind == Kind.Live) OpenLiveFromHome(m);
            else Open(m);
        }, "Primary"));

        Button? favBtn = null;
        favBtn = Btn(db.Ids(true).Contains(m.Id) ? Strings.Get("common.in_list") : Strings.Get("common.add_list"), () =>
        {
            db.Toggle(m.Id);
            favBtn!.Content = db.Ids(true).Contains(m.Id) ? Strings.Get("common.in_list") : Strings.Get("common.add_list");
            if (tab == 4) Redraw();
        }, "Outline");
        favBtn.Margin = new(10, 0, 0, 0);
        actions.Children.Add(favBtn);
        body.Children.Add(actions);

        if (m.Kind == Kind.Series)
        {
            if (demo)
            {
                int seasonsCount = Math.Max(1, m.Season);
                var seasons = new ComboBox
                {
                    Height = 34,
                    Width = 150,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new(0, 20, 0, 10),
                    ItemsSource = Enumerable.Range(1, seasonsCount).Select(n => Strings.Format("details.demo_season_fmt", n)).ToList(),
                    SelectedIndex = 0
                };
                var epList = new StackPanel();
                void BuildDemoEpisodes(int seasonNum)
                {
                    epList.Children.Clear();
                    Demo.DemoProgress.TryGetValue(m.Id, out var dp);
                    for (int ep = 1; ep <= 8; ep++)
                    {
                        bool resumeEp = dp.Season == seasonNum && dp.Episode == ep;
                        var dock = new DockPanel();
                        var right = Text(resumeEp ? Strings.Get("common.resume_short") : "50 min", 12, resumeEp ? Lime : Dim);
                        DockPanel.SetDock(right, Dock.Right);
                        dock.Children.Add(right);
                        dock.Children.Add(Text(Strings.Format("details.demo_episode_fmt", ep), 13.5, Brushes.White, bold: true));
                        var rowBtn = Btn(dock, () => { win.Close(); SourceClick(this, new()); });
                        rowBtn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                        rowBtn.Background = Paint("#1D2027");
                        rowBtn.Margin = new(0, 0, 0, 6);
                        epList.Children.Add(rowBtn);
                    }
                }
                seasons.SelectionChanged += (_, _) => BuildDemoEpisodes(seasons.SelectedIndex + 1);
                BuildDemoEpisodes(1);
                body.Children.Add(seasons);
                body.Children.Add(epList);
            }
            else if (m.Url.Contains("action=get_series_info"))
            {
                var statusText = Text(Strings.Get("details.episodes_loading"), 13, Dim);
                statusText.Margin = new(0, 18, 0, 8);
                body.Children.Add(statusText);

                var epHost = new StackPanel();
                body.Children.Add(epHost);

                var stamp = ++version;
                win.Loaded += async (_, _) =>
                {
                    try
                    {
                        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                        var list = await Playlist.EpisodesAsync(m, cancel.Token);
                        if (stamp != version || !win.IsVisible) return;
                        if (list.Count == 0) { statusText.Text = Strings.Get("details.episodes_none"); return; }
                        statusText.Visibility = Visibility.Collapsed;

                        var seasons = new ComboBox
                        {
                            Height = 34,
                            Width = 160,
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Margin = new(0, 18, 0, 10),
                            ItemsSource = list.Select(x => x.Season).Distinct().ToList(),
                            ItemStringFormat = Strings.Get("details.season_fmt")
                        };
                        var rows = new ListBox { DisplayMemberPath = "Title", MaxHeight = 240, Margin = new(0, 0, 0, 10) };
                        void SelectEp()
                        {
                            if (rows.SelectedItem is Media ep)
                            {
                                episodes[ep.Id] = ep;
                                win.Close();
                                Start(ep);
                            }
                        }
                        var playEp = Btn(Strings.Get("details.play_episode"), SelectEp, "Primary");
                        playEp.HorizontalAlignment = HorizontalAlignment.Left;
                        seasons.SelectionChanged += (_, _) =>
                        {
                            if (seasons.SelectedItem is int sNum)
                            {
                                rows.ItemsSource = list.Where(x => x.Season == sNum).ToList();
                                rows.SelectedIndex = 0;
                            }
                        };
                        rows.MouseDoubleClick += (_, _) => SelectEp();

                        var last = db.Ids().FirstOrDefault(id => list.Any(ep => ep.Id == id));
                        var recent = list.FirstOrDefault(ep => ep.Id == last);
                        seasons.SelectedItem = recent?.Season ?? list[0].Season;
                        if (recent != null) { rows.SelectedItem = recent; rows.ScrollIntoView(recent); }

                        epHost.Children.Add(seasons);
                        epHost.Children.Add(rows);
                        epHost.Children.Add(playEp);
                    }
                    catch
                    {
                        if (stamp == version && win.IsVisible)
                            statusText.Text = Strings.Get("details.episodes_failed");
                    }
                };
            }
        }

        root.Children.Add(body);
        win.ShowDialog();
    }

    async void SourceClick(object s, RoutedEventArgs e)
    {
        if (load != null) { load.Cancel(); return; }
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var form = new StackPanel { Margin = new(24, 18, 24, 22) };
        scroll.Content = form;

        var address = new TextBox();
        var user = new TextBox();
        var password = new PasswordBox { Padding = new(9), Background = Paint("#181B20"), Foreground = Brushes.White, BorderBrush = Paint("#2AFFFFFF"), BorderThickness = new(1) };
        var epgAddress = new TextBox();
        var remember = new CheckBox { Content = Strings.Get("source.remember"), Foreground = Dim, Margin = new(0, 14, 0, 14) };
        var dialog = Dialog(Strings.Get("source.win_title"), scroll, width: 540, height: 615);
        void Label(string text) { var label = Text(text, 13, Dim); label.Margin = new(0, 10, 0, 5); form.Children.Add(label); }

        Label(Strings.Get("source.addr_label"));
        form.Children.Add(address);
        var pick = Btn(Strings.Get("source.pick_m3u"), () =>
        {
            var file = new OpenFileDialog { Filter = Strings.Get("source.m3u_filter") };
            if (file.ShowDialog(dialog) == true) { address.Text = file.FileName; user.Clear(); password.Clear(); }
        });
        pick.Margin = new(0, 8, 0, 0);
        form.Children.Add(pick);

        Label(Strings.Get("source.user_label"));
        form.Children.Add(user);
        Label(Strings.Get("source.pass_label"));
        form.Children.Add(password);

        Label(Strings.Get("source.epg_label"));
        form.Children.Add(epgAddress);
        var epgPickRow = new DockPanel { Margin = new(0, 8, 0, 0) };
        var pickEpg = Btn(Strings.Get("source.pick_epg"), () =>
        {
            var file = new OpenFileDialog { Filter = Strings.Get("source.epg_filter") };
            if (file.ShowDialog(dialog) == true) epgAddress.Text = file.FileName;
        });
        DockPanel.SetDock(pickEpg, Dock.Left);
        epgPickRow.Children.Add(pickEpg);
        var epgNote = Text(Strings.Get("source.epg_note"), 11.5, Paint("#8F94A0"));
        epgNote.VerticalAlignment = VerticalAlignment.Center;
        epgNote.Margin = new(10, 0, 0, 0);
        epgPickRow.Children.Add(epgNote);
        form.Children.Add(epgPickRow);

        form.Children.Add(remember);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Btn(Strings.Get("source.open_btn"), () => { if (!string.IsNullOrWhiteSpace(address.Text)) dialog.DialogResult = true; }, "Primary"));
        var clear = Btn(Strings.Get("source.forget_btn"), () =>
        {
            try { File.Delete(Config); } catch { MessageBox.Show(dialog, Strings.Get("source.forget_failed")); return; }
            dialog.Close();
            StopVideo();
            ResetEpg();
            items = Demo.Items();
            RebuildSearchIndex();
            episodes.Clear();
            demo = true;
            SourceStatus.Text = Strings.Get("rail.demo_catalog");
            Go(0);
        });
        clear.Margin = new(10, 0, 0, 0);
        row.Children.Add(clear);
        form.Children.Add(row);

        var sample = Btn(Strings.Get("source.sample_btn"), () =>
        {
            address.Text = System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test.m3u");
            user.Clear();
            password.Clear();
            epgAddress.Clear();
            dialog.DialogResult = true;
        });
        sample.Margin = new(0, 10, 0, 0);
        form.Children.Add(sample);

        if (dialog.ShowDialog() == true)
            await LoadSource(new(address.Text.Trim(), user.Text.Trim(), password.Password, epgAddress.Text.Trim()), remember.IsChecked == true);
    }

    async Task RestoreSource()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            await LoadSource(new(System.IO.Path.GetFullPath(args[1]), "", "", ""), false, false);
            return;
        }
        if (!File.Exists(Config)) return;
        try
        {
            var data = ProtectedData.Unprotect(File.ReadAllBytes(Config), null, DataProtectionScope.CurrentUser);
            var stored = JsonSerializer.Deserialize<Source>(data);
            if (stored is null || string.IsNullOrWhiteSpace(stored.Location)) return;
            await LoadSource(stored with { EpgLocation = stored.EpgLocation ?? "" }, true);
        }
        catch { SourceStatus.Text = Strings.Get("rail.source_readd"); }
    }

    async Task LoadSource(Source config, bool persist, bool update = true)
    {
        load = new(TimeSpan.FromSeconds(75));
        var ct = load.Token;
        SourceStatus.Text = Strings.Get("rail.loading_cancel");
        try
        {
            var result = await Task.Run(() =>
                config.User.Length == 0
                    ? Playlist.LoadWithMetadataAsync(config.Location, ct)
                    : Playlist.XtreamWithMetadataAsync(config.Location, config.User, config.Password, ct), ct);
            ct.ThrowIfCancellationRequested();
            if (result.Items.Count == 0) throw new InvalidDataException();
            if (persist) File.WriteAllBytes(Config, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(config), null, DataProtectionScope.CurrentUser));
            else if (update && File.Exists(Config)) File.Delete(Config);
            StopVideo();
            ResetEpg();
            items = result.Items;
            RebuildSearchIndex();
            demo = false;
            episodes.Clear();
            cinemaState[2] = (Catalog.AllGroupToken, "featured", 0, 0);
            cinemaState[3] = (Catalog.AllGroupToken, "featured", 0, 0);
            SourceStatus.Text = Strings.Format("rail.items_count", items.Count);

            activeSourceOrigin = TryResolveOrigin(config.Location);
            var epgSources = new List<string>();
            if (!string.IsNullOrWhiteSpace(config.EpgLocation))
                epgSources.Add(config.EpgLocation.Trim());
            foreach (var autoUrl in result.EpgUrls)
                if (!epgSources.Contains(autoUrl, StringComparer.OrdinalIgnoreCase))
                    epgSources.Add(autoUrl);
            activeEpgSources = epgSources;

            Go(items.All(m => m.Kind == Kind.Live) ? 1 : 0);

            if (activeEpgSources.Count > 0)
                _ = LoadEpgAsync(activeEpgSources, activeSourceOrigin);
            else
                UpdateEpgIndicators();
        }
        catch (OperationCanceledException) { SourceStatus.Text = Strings.Get("rail.load_stopped"); }
        catch
        {
            SourceStatus.Text = Strings.Get("rail.source_failed");
            MessageBox.Show(this, Strings.Get("source.load_error_msg"), "Reyvu");
        }
        finally { load.Dispose(); load = null; }
    }

    static Uri? TryResolveOrigin(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        if (Uri.TryCreate(location, UriKind.Absolute, out var abs)) return abs;
        try { return new Uri(System.IO.Path.GetFullPath(location)); }
        catch { return null; }
    }

    void ResetEpg()
    {
        epgVersion++;
        try { epgLoad?.Cancel(); } catch { }
        epgLoad?.Dispose();
        epgLoad = null;
        epgGuide = EpgGuide.Empty;
        activeEpgSources = [];
        activeSourceOrigin = null;
        epgLoading = false;
        epgStatusText = "";
        epgErrorText = null;
        UpdateEpgIndicators();
    }

    internal async Task LoadEpgAsync(IEnumerable<string> sources, Uri? origin = null, DateTimeOffset? referenceNowUtc = null)
    {
        var sourceList = sources.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (sourceList.Count == 0)
        {
            epgLoading = false;
            epgStatusText = "";
            epgErrorText = null;
            UpdateEpgIndicators();
            return;
        }

        var stamp = ++epgVersion;
        try { epgLoad?.Cancel(); } catch { }
        epgLoad?.Dispose();
        epgLoad = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var ct = epgLoad.Token;

        epgLoading = true;
        epgErrorText = null;
        epgStatusText = Strings.Get("live.epg_loading");
        UpdateEpgIndicators();

        try
        {
            var now = referenceNowUtc ?? DateTimeOffset.UtcNow;
            var allowedKeys = BuildAllowedEpgKeys();
            var res = await Task.Run(() => Xmltv.LoadAsync(sourceList, origin, now, TimeSpan.FromHours(6), TimeSpan.FromHours(48), ct, allowedKeys), ct);
            if (stamp != epgVersion) return;

            epgLoading = false;
            if (res.SourcesLoaded > 0 && res.Guide.HasData)
            {
                epgGuide = res.Guide;
                epgErrorText = res.ErrorMessage;
                epgStatusText = Strings.Format("live.epg_updated", res.Guide.ChannelCount);
            }
            else if (res.SourcesLoaded > 0)
            {
                epgGuide = res.Guide;
                epgErrorText = null;
                epgStatusText = Strings.Get("live.epg_no_current");
            }
            else
            {
                epgErrorText = res.ErrorMessage ?? Strings.Get("live.epg_fetch_failed");
                epgStatusText = epgErrorText;
            }
        }
        catch (OperationCanceledException)
        {
            if (stamp != epgVersion) return;
            epgLoading = false;
            epgStatusText = Strings.Get("live.epg_cancelled");
        }
        catch
        {
            if (stamp != epgVersion) return;
            epgLoading = false;
            epgErrorText = Strings.Get("live.epg_read_failed");
            epgStatusText = epgErrorText;
        }

        if (stamp != epgVersion) return;
        RefreshEpgUi();
    }

    HashSet<string>? BuildAllowedEpgKeys()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in items)
        {
            if (m.Kind != Kind.Live) continue;
            AddKey(m.EpgId);
            AddKey(m.TvgName);
            AddKey(m.Title);
        }
        return keys.Count > 0 ? keys : null;

        void AddKey(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            var trimmed = raw.Trim();
            keys.Add(trimmed);
            var norm = Library.Normalize(trimmed);
            if (norm.Length > 0) keys.Add(norm);
        }
    }

    async void RefreshEpgClick(object s, RoutedEventArgs e)
    {
        if (demo) return;
        if (activeEpgSources.Count == 0)
        {
            await PromptManualEpgAsync();
            return;
        }
        await LoadEpgAsync(activeEpgSources, activeSourceOrigin);
    }

    async Task PromptManualEpgAsync()
    {
        var form = new StackPanel { Margin = new(24, 18, 24, 22) };
        var title = Text(Strings.Get("epg_dlg.title"), 20, Brushes.White, bold: true);
        title.Margin = new(0, 0, 0, 10);
        form.Children.Add(title);

        var lbl = Text(Strings.Get("epg_dlg.label"), 13, Dim);
        lbl.Margin = new(0, 4, 0, 6);
        form.Children.Add(lbl);

        var epgInput = new TextBox { Text = activeEpgSources.FirstOrDefault() ?? "" };
        form.Children.Add(epgInput);

        var dialog = Dialog(Strings.Get("epg_dlg.win_title"), form, width: 500, height: 270);
        var pick = Btn(Strings.Get("source.pick_epg"), () =>
        {
            var file = new OpenFileDialog { Filter = Strings.Get("source.epg_filter") };
            if (file.ShowDialog(dialog) == true) epgInput.Text = file.FileName;
        });
        pick.HorizontalAlignment = HorizontalAlignment.Left;
        pick.Margin = new(0, 10, 0, 16);
        form.Children.Add(pick);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(Btn(Strings.Get("epg_dlg.load_btn"), () => { if (!string.IsNullOrWhiteSpace(epgInput.Text)) dialog.DialogResult = true; }, "Primary"));
        var cancel = Btn(Strings.Get("common.cancel"), () => dialog.Close());
        cancel.Margin = new(10, 0, 0, 0);
        actions.Children.Add(cancel);
        form.Children.Add(actions);

        if (dialog.ShowDialog() == true)
        {
            activeEpgSources = [epgInput.Text.Trim()];
            await LoadEpgAsync(activeEpgSources, activeSourceOrigin);
        }
    }

    void UpdateEpgIndicators()
    {
        bool show = !demo && tab == 1 && Search.Text.Trim().Length == 0;
        EpgRefreshBtn.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        EpgRefreshBtn.IsEnabled = !epgLoading;
        EpgStatusBar.Visibility = show && !string.IsNullOrWhiteSpace(epgStatusText) ? Visibility.Visible : Visibility.Collapsed;
        EpgStatusBar.Text = epgStatusText;
        EpgStatusBar.Foreground = !string.IsNullOrWhiteSpace(epgErrorText) && !epgGuide.HasData
            ? Paint("#E5989B")
            : Paint("#959AA6");
    }

    void RefreshEpgUi()
    {
        UpdateEpgIndicators();
        if (Browse.IsVisible)
        {
            RefreshChannelRowSubtitles();
            if (current == null && SelectedBrowseMedia() is Media sel && sel.Kind == Kind.Live)
                Preview(sel);
        }
        else if (tab == 0 && current == null)
        {
            Redraw();
        }
        UpdateNowPlayingSubtitle();
    }

    void Open(Media m)
    {
        if (demo) { SourceClick(this, new()); return; }
        if (m.Kind == Kind.Series && m.Url.Contains("action=get_series_info"))
        {
            ShowDetails(m);
            return;
        }
        if (m.Kind == Kind.Live && (!Browse.IsVisible || SelectedBrowseMedia()?.Id != m.Id))
        {
            Go(1, m.Id);
        }
        Start(m);
    }
}
