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
        var title = Text("Klavye kısayolları", 22, Brushes.White, bold: true);
        title.Margin = new(0, 0, 0, 14);
        panel.Children.Add(title);

        (string Action, string Keys)[] shortcuts =
        [
            ("Arama", "Ctrl K   /"),
            ("Oynat veya duraklat", "Boşluk"),
            ("Gerçek tam ekran", "F"),
            ("Sesi aç veya kapat", "M"),
            ("Film ve dizide 10 saniye atla", "←   →"),
            ("Canlı TV kanal değiştir", "↑   ↓"),
            ("Tam ekrandan çık / Geri dön", "Esc")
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

        var dlg = Dialog("Reyvu · Klavye kısayolları", panel, width: 470, height: 420);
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
        body.Children.Add(Text(m.Kind switch { Kind.Series => "DİZİ", Kind.Movie => "FİLM", _ => "CANLI TV" }, 11.5, Lime, bold: true));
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
        actions.Children.Add(Btn(demo ? "＋   Kaynak ekle" : (hasProgress ? "▶   Devam et" : "▶   İzle"), () =>
        {
            win.Close();
            if (demo) SourceClick(this, new());
            else if (m.Kind == Kind.Live) OpenLiveFromHome(m);
            else Open(m);
        }, "Primary"));

        Button? favBtn = null;
        favBtn = Btn(db.Ids(true).Contains(m.Id) ? "✓   Listemde" : "＋   Listeme ekle", () =>
        {
            db.Toggle(m.Id);
            favBtn!.Content = db.Ids(true).Contains(m.Id) ? "✓   Listemde" : "＋   Listeme ekle";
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
                    ItemsSource = Enumerable.Range(1, seasonsCount).Select(n => $"{n}. Sezon").ToList(),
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
                        var right = Text(resumeEp ? "Devam et" : "50 dk", 12, resumeEp ? Lime : Dim);
                        DockPanel.SetDock(right, Dock.Right);
                        dock.Children.Add(right);
                        dock.Children.Add(Text($"▶   {ep}. Bölüm", 13.5, Brushes.White, bold: true));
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
                var statusText = Text("Bölümler yükleniyor…", 13, Dim);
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
                        if (list.Count == 0) { statusText.Text = "Bu dizi için bölüm bulunamadı."; return; }
                        statusText.Visibility = Visibility.Collapsed;

                        var seasons = new ComboBox
                        {
                            Height = 34,
                            Width = 160,
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Margin = new(0, 18, 0, 10),
                            ItemsSource = list.Select(x => x.Season).Distinct().ToList(),
                            ItemStringFormat = "Sezon {0}"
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
                        var playEp = Btn("▶   Seçili bölümü izle", SelectEp, "Primary");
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
                            statusText.Text = "Bölüm listesi alınamadı.";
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
        var remember = new CheckBox { Content = "Kaynağı ve EPG ayarını bu Windows hesabında hatırla (DPAPI)", Foreground = Dim, Margin = new(0, 14, 0, 14) };
        var dialog = Dialog("Reyvu · Kaynak ekle", scroll, width: 540, height: 615);
        void Label(string text) { var label = Text(text, 13, Dim); label.Margin = new(0, 10, 0, 5); form.Children.Add(label); }

        Label("M3U dosyası, liste bağlantısı veya Xtream sunucu adresi");
        form.Children.Add(address);
        var pick = Btn("M3U dosyası seç", () =>
        {
            var file = new OpenFileDialog { Filter = "Oynatma listesi|*.m3u;*.m3u8" };
            if (file.ShowDialog(dialog) == true) { address.Text = file.FileName; user.Clear(); password.Clear(); }
        });
        pick.Margin = new(0, 8, 0, 0);
        form.Children.Add(pick);

        Label("Kullanıcı adı · yalnızca Xtream");
        form.Children.Add(user);
        Label("Parola · yalnızca Xtream");
        form.Children.Add(password);

        Label("XMLTV EPG dosyası veya HTTP(S) URL · isteğe bağlı (.xml, .gz)");
        form.Children.Add(epgAddress);
        var epgPickRow = new DockPanel { Margin = new(0, 8, 0, 0) };
        var pickEpg = Btn("EPG dosyası seç", () =>
        {
            var file = new OpenFileDialog { Filter = "XMLTV EPG|*.xml;*.xmltv;*.gz;*.xml.gz|Tüm dosyalar|*.*" };
            if (file.ShowDialog(dialog) == true) epgAddress.Text = file.FileName;
        });
        DockPanel.SetDock(pickEpg, Dock.Left);
        epgPickRow.Children.Add(pickEpg);
        var epgNote = Text("M3U x-tvg-url ve Xtream xmltv.php otomatik algılanır", 11.5, Paint("#8F94A0"));
        epgNote.VerticalAlignment = VerticalAlignment.Center;
        epgNote.Margin = new(10, 0, 0, 0);
        epgPickRow.Children.Add(epgNote);
        form.Children.Add(epgPickRow);

        form.Children.Add(remember);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Btn("Kaynağı aç", () => { if (!string.IsNullOrWhiteSpace(address.Text)) dialog.DialogResult = true; }, "Primary"));
        var clear = Btn("Kaynağı unut ve örneklere dön", () =>
        {
            try { File.Delete(Config); } catch { MessageBox.Show(dialog, "Kayıt silinemedi."); return; }
            dialog.Close();
            StopVideo();
            ResetEpg();
            items = Demo.Items();
            RebuildSearchIndex();
            episodes.Clear();
            demo = true;
            SourceStatus.Text = "Örnek katalog";
            Go(0);
        });
        clear.Margin = new(10, 0, 0, 0);
        row.Children.Add(clear);
        form.Children.Add(row);

        var sample = Btn("Yerel test listesini aç", () =>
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
        catch { SourceStatus.Text = "Kaynağı yeniden ekle"; }
    }

    async Task LoadSource(Source config, bool persist, bool update = true)
    {
        load = new(TimeSpan.FromSeconds(75));
        var ct = load.Token;
        SourceStatus.Text = "Yükleniyor · iptal için tıkla";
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
            cinemaState[2] = ("Tümü", "featured", 0, 0);
            cinemaState[3] = ("Tümü", "featured", 0, 0);
            SourceStatus.Text = $"{items.Count:N0} içerik";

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
        catch (OperationCanceledException) { SourceStatus.Text = "Yükleme durduruldu"; }
        catch
        {
            SourceStatus.Text = "Kaynak açılamadı";
            MessageBox.Show(this, "Liste boş veya bağlantı kurulamadı. Adresi ve giriş bilgilerini kontrol et.", "Reyvu");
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
        epgStatusText = "Yayın rehberi yükleniyor…";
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
                epgStatusText = $"Rehber güncel · {res.Guide.ChannelCount:N0} kanal";
            }
            else if (res.SourcesLoaded > 0)
            {
                epgGuide = res.Guide;
                epgErrorText = null;
                epgStatusText = "Rehberde güncel program bulunamadı";
            }
            else
            {
                epgErrorText = res.ErrorMessage ?? "Yayın rehberi alınamadı.";
                epgStatusText = epgErrorText;
            }
        }
        catch (OperationCanceledException)
        {
            if (stamp != epgVersion) return;
            epgLoading = false;
            epgStatusText = "Rehber yenileme iptal edildi";
        }
        catch
        {
            if (stamp != epgVersion) return;
            epgLoading = false;
            epgErrorText = "Yayın rehberi okunamadı.";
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
        var title = Text("XMLTV yayın rehberi ekle", 20, Brushes.White, bold: true);
        title.Margin = new(0, 0, 0, 10);
        form.Children.Add(title);

        var lbl = Text("XMLTV dosyası (.xml, .xmltv, .gz) veya HTTP(S) URL", 13, Dim);
        lbl.Margin = new(0, 4, 0, 6);
        form.Children.Add(lbl);

        var epgInput = new TextBox { Text = activeEpgSources.FirstOrDefault() ?? "" };
        form.Children.Add(epgInput);

        var dialog = Dialog("Reyvu · Yayın rehberi", form, width: 500, height: 270);
        var pick = Btn("EPG dosyası seç", () =>
        {
            var file = new OpenFileDialog { Filter = "XMLTV EPG|*.xml;*.xmltv;*.gz;*.xml.gz|Tüm dosyalar|*.*" };
            if (file.ShowDialog(dialog) == true) epgInput.Text = file.FileName;
        });
        pick.HorizontalAlignment = HorizontalAlignment.Left;
        pick.Margin = new(0, 10, 0, 16);
        form.Children.Add(pick);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(Btn("Rehberi yükle", () => { if (!string.IsNullOrWhiteSpace(epgInput.Text)) dialog.DialogResult = true; }, "Primary"));
        var cancel = Btn("Vazgeç", () => dialog.Close());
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
