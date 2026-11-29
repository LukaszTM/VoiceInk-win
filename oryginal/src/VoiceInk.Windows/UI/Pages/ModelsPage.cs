using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

/// <summary>Models page: local whisper models, cloud providers (keys), custom OpenAI-compatible models.</summary>
public class ModelsPage : UserControl
{
    sealed class Dl { public double P; public CancellationTokenSource Cts = new(); public Action<double>? Sink; }
    static readonly Dictionary<string, Dl> Downloads = new();

    readonly StackPanel _root = new() { Margin = new Thickness(24, 20, 24, 24) };
    readonly ComboBox _lang = new() { MinWidth = 180, DisplayMemberPath = "Value", SelectedValuePath = "Key" };
    readonly ComboBox _kind = new() { MinWidth = 120 };
    readonly TextBox _search = new() { MinWidth = 160 };
    string _langKey = "";   // "" = any
    bool _building;
    static readonly Brush Dim = Brushes.Gray;

    public ModelsPage()
    {
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _root };
        _kind.ItemsSource = new[] { Loc.T("All models"), Loc.T("Local"), Loc.T("Cloud"), Loc.T("Custom") };
        _kind.SelectedIndex = 0;
        _kind.SelectionChanged += (_, _) => { if (!_building) Rebuild(); };
        _lang.SelectionChanged += (_, _) => { if (!_building) { _langKey = _lang.SelectedValue as string ?? ""; Rebuild(); } };
        _search.TextChanged += (_, _) => { if (_building) return; Rebuild(); _search.Focus(); _search.CaretIndex = _search.Text.Length; };
        Rebuild();
    }

    static string DefaultId => App.Instance.Settings.ModelName;

    // ---------------------------------------------------------------- build
    void Rebuild()
    {
        _building = true;
        var all = ModelCatalog.All();
        // language filter list (union of all languages)
        var langs = new List<KeyValuePair<string, string>> { new("", Loc.T("Any language")) };
        langs.AddRange(all.SelectMany(m => m.Languages).GroupBy(k => k.Key).Select(g => g.First())
            .Where(k => k.Key != "auto").Select(k => new KeyValuePair<string, string>(k.Key, Loc.T(k.Value))).OrderBy(k => k.Value, StringComparer.CurrentCultureIgnoreCase));
        _lang.ItemsSource = langs;
        _lang.SelectedValue = langs.Any(l => l.Key == _langKey) ? _langKey : "";
        _building = false;

        _root.Children.Clear();
        _root.Children.Add(new TextBlock { Text = Loc.T("Models"), FontSize = 24, FontWeight = FontWeights.SemiBold });
        var cur = all.FirstOrDefault(m => m.Id == DefaultId);
        _root.Children.Add(new TextBlock { Text = Loc.T("Default model: ") + (cur != null ? $"{cur.Display} ({cur.ProviderName})" : DefaultId), Foreground = Dim, Margin = new Thickness(0, 2, 0, 12) });

        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        void Lbl(string t) => bar.Children.Add(new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        Lbl(Loc.T("Show:")); bar.Children.Add(_kind); _kind.Margin = new Thickness(0, 0, 14, 0);
        Lbl(Loc.T("Language:")); bar.Children.Add(_lang); _lang.Margin = new Thickness(0, 0, 14, 0);
        Lbl(Loc.T("Search:")); bar.Children.Add(_search);
        _root.Children.Add(bar);

        int kind = _kind.SelectedIndex;
        string q = _search.Text.Trim();
        bool Match(ModelInfo m) =>
            (_langKey == "" || m.SupportsLanguage(_langKey)) &&
            (q == "" || (m.Display + " " + m.ProviderName + " " + m.Description).Contains(q, StringComparison.OrdinalIgnoreCase));

        if (kind is 0 or 1) BuildLocal(all.Where(m => m.Kind == ModelKind.Local && Match(m)).ToList());
        if (kind is 0 or 2) BuildCloud(all.Where(m => m.Kind == ModelKind.Cloud).ToList(), Match);
        if (kind is 0 or 3) BuildCustom(all.Where(m => m.Kind == ModelKind.Custom && Match(m)).ToList());
    }

    TextBlock Header(string t, string? sub = null)
    {
        var tb = new TextBlock { Text = t, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 2) };
        _root.Children.Add(tb);
        if (sub != null) _root.Children.Add(new TextBlock { Text = sub, Foreground = Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        return tb;
    }

    static Button Btn(string t, Action a, bool enabled = true)
    {
        var b = new Button { Content = t, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(6, 0, 0, 0), IsEnabled = enabled };
        b.Click += (_, _) => a();
        return b;
    }

    static Border Card(UIElement child) => new()
    {
        BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
        Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 8), Child = child,
    };

    static FrameworkElement Meter(string label, double v, string suffix = "")
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0) };
        sp.Children.Add(new TextBlock { Text = label + " ", Foreground = Dim, FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(new ProgressBar { Width = 56, Height = 6, Maximum = 1, Value = Math.Clamp(v, 0, 1) });
        if (suffix != "") sp.Children.Add(new TextBlock { Text = " " + suffix, Foreground = Dim, FontSize = 11 });
        return sp;
    }

    string LangSummary(ModelInfo m)
    {
        if (m.Languages.Count <= 1) return Loc.T(m.Languages.Values.FirstOrDefault() ?? "");
        int n = m.Languages.Count - (m.Languages.ContainsKey("auto") ? 1 : 0);
        return Loc.F("{0} languages", n) + (m.Languages.ContainsKey("auto") ? Loc.T(", auto-detect") : "");
    }

    // ---------------------------------------------------------------- rows
    FrameworkElement ModelRow(ModelInfo m, bool ready, UIElement? extraButtons, bool showMeters)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var info = new StackPanel();
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new TextBlock { Text = m.Display, FontWeight = FontWeights.SemiBold, FontSize = 14 });
        if (m.Id == DefaultId) title.Children.Add(new TextBlock { Text = "  " + Loc.T("DEFAULT"), Foreground = Brushes.SeaGreen, FontWeight = FontWeights.Bold, FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        if (m.SupportsStreaming) title.Children.Add(new TextBlock { Text = "  " + Loc.T("realtime-capable"), Foreground = Dim, FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        info.Children.Add(title);
        info.Children.Add(new TextBlock { Text = Loc.T(m.Description), Foreground = Dim, TextWrapping = TextWrapping.Wrap });
        var meta = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
        if (m.Size != "") meta.Children.Add(new TextBlock { Text = m.Size + "   ", FontSize = 11, Foreground = Dim });
        meta.Children.Add(new TextBlock { Text = LangSummary(m) + "   ", FontSize = 11, Foreground = Dim });
        if (showMeters)
        {
            meta.Children.Add(Meter(Loc.T("Speed"), m.Speed));
            meta.Children.Add(Meter(Loc.T("Accuracy"), m.Accuracy));
            meta.Children.Add(Meter("RAM", m.Ram / 4.0, $"{m.Ram:0.#} GB"));
        }
        info.Children.Add(meta);

        if (Downloads.TryGetValue(m.Id, out var dl))
        {
            var pb = new ProgressBar { Height = 5, Maximum = 1, Value = dl.P, Margin = new Thickness(0, 5, 0, 0) };
            dl.Sink = p => pb.Dispatcher.Invoke(() => pb.Value = p);
            info.Children.Add(pb);
        }
        grid.Children.Add(info);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (extraButtons != null) btns.Children.Add(extraButtons);
        btns.Children.Add(Btn(m.Id == DefaultId ? Loc.T("Default") : Loc.T("Set as default"), () => SetDefault(m), ready && m.Id != DefaultId));
        Grid.SetColumn(btns, 1);
        grid.Children.Add(btns);
        return Card(grid);
    }

    void SetDefault(ModelInfo m)
    {
        App.Instance.Settings.ModelName = m.Id;
        App.Instance.Settings.Save();
        Rebuild();
    }

    // ---------------------------------------------------------------- local
    void BuildLocal(List<ModelInfo> models)
    {
        var tb = Header(Loc.T("Local models (whisper.cpp)"), Loc.T("Run privately on this PC. Models are ggml files downloaded from Hugging Face."));
        _root.Children.Add(new TextBlock { Text = Loc.T(TranscriptionService.LocalRuntimeNote), Foreground = Dim, FontSize = 11, Margin = new Thickness(0, 0, 0, 6) });
        string[] accModes = { "auto", "gpu", "cpu" };
        var accCombo = SaUi.Combo(new[] { "Automatic (measure and use the faster)", "Graphics card (Vulkan)", "Processor only" },
            Math.Max(0, Array.IndexOf(accModes, AccelerationSettings.Current.Mode)), i => { Acceleration.SetMode(accModes[i]); Rebuild(); }, 280);
        var accReset = new Button { Content = Loc.T("Measure again"), Padding = new Thickness(10, 3, 10, 3), VerticalAlignment = VerticalAlignment.Center };
        accReset.Click += (_, _) => { Acceleration.ResetMeasurements(); Rebuild(); };
        _root.Children.Add(SaUi.Row("Acceleration", accCombo, accReset));
        _root.Children.Add(new TextBlock { Text = Acceleration.Status(DefaultId), Foreground = Dim, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) });
        var imp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        imp.Children.Add(Btn(Loc.T("Import custom ggml .bin..."), ImportModel));
        ((Button)imp.Children[0]).Margin = new Thickness(0);
        imp.Children.Add(Btn(Loc.T("Open models folder"), () =>
        {
            System.IO.Directory.CreateDirectory(ModelManager.Dir);
            System.Diagnostics.Process.Start("explorer.exe", ModelManager.Dir);
        }));
        _root.Children.Add(imp);

        foreach (var m in models)
        {
            bool have = ModelManager.IsDownloaded(m.Id);
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (Downloads.TryGetValue(m.Id, out var dl)) sp.Children.Add(Btn(Loc.T("Cancel"), () => dl.Cts.Cancel()));
            else if (have) sp.Children.Add(Btn(Loc.T("Delete"), () => DeleteLocal(m)));
            else sp.Children.Add(Btn(Loc.T("Download"), () => _ = DownloadAsync(m)));
            _root.Children.Add(ModelRow(m, have, sp, !m.Imported));
        }
        if (models.Count == 0) _root.Children.Add(new TextBlock { Text = Loc.T("No local models match the filter."), Foreground = Dim });
    }

    async Task DownloadAsync(ModelInfo m)
    {
        var d = new Dl();
        Downloads[m.Id] = d;
        Rebuild();
        try
        {
            await ModelManager.DownloadAsync(m.Id, new Progress<double>(p => { d.P = p; d.Sink?.Invoke(p); }), d.Cts.Token);
            Downloads.Remove(m.Id);
            if (!ModelManager.IsDownloaded(DefaultId)) SetDefault(m);
        }
        catch (OperationCanceledException) { Downloads.Remove(m.Id); }
        catch (Exception ex)
        {
            Downloads.Remove(m.Id);
            MessageBox.Show(Window.GetWindow(this), ex.Message, Loc.T("Download failed"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        Rebuild();
    }

    void DeleteLocal(ModelInfo m)
    {
        if (MessageBox.Show(Window.GetWindow(this), Loc.F("Delete the model file '{0}'?", m.Display), Loc.T("Delete model"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { ModelManager.Delete(m.Id); }
        catch (Exception ex) { MessageBox.Show(Window.GetWindow(this), ex.Message, Loc.T("Delete failed")); }
        Rebuild();
    }

    void ImportModel()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("ggml whisper model (*.bin)|*.bin"), Title = Loc.T("Import whisper.cpp ggml model") };
        if (dlg.ShowDialog() != true) return;
        try { ModelManager.Import(dlg.FileName); }
        catch (Exception ex) { MessageBox.Show(Window.GetWindow(this), ex.Message, Loc.T("Import failed"), MessageBoxButton.OK, MessageBoxImage.Warning); }
        Rebuild();
    }

    // ---------------------------------------------------------------- cloud
    void BuildCloud(List<ModelInfo> cloud, Func<ModelInfo, bool> match)
    {
        Header(Loc.T("Cloud models"), Loc.T("Audio is uploaded to the provider you choose. Enter an API key per provider; keys are stored encrypted for your Windows account."));
        foreach (var p in ModelCatalog.Providers)
        {
            var models = cloud.Where(m => m.ProviderId == p.Id).ToList();
            var shown = models.Where(match).ToList();
            if (shown.Count == 0 && !(p.Id == "openrouter" && _langKey == "" && _search.Text == "")) continue;

            var exp = new Expander { Header = p.Name + (CloudKeys.Has(p.Id) ? "   " + Loc.T("(key saved)") : ""), IsExpanded = CloudKeys.Has(p.Id) || p.Id == "groq", Margin = new Thickness(0, 4, 0, 4), FontWeight = FontWeights.SemiBold };
            var body = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Tag = null };
            body.Children.Add(KeyEditor(p));
            if (p.StreamingOnly) body.Children.Add(new TextBlock { Text = Loc.T("Streaming-only provider: audio is sent over a WebSocket after recording stops."), Foreground = Dim, FontSize = 11, Margin = new Thickness(0, 0, 0, 6) });
            if (p.Id == "openrouter") body.Children.Add(OpenRouterRefresh(models.Count));
            bool hasKey = CloudKeys.Has(p.Id);
            foreach (var m in shown) body.Children.Add(ModelRow(m, hasKey, null, false));
            exp.Content = body;
            _root.Children.Add(exp);
        }
    }

    FrameworkElement KeyEditor(CloudProviderInfo p)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        row.Children.Add(new TextBlock { Text = Loc.T("API key"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        var box = new PasswordBox { Width = 280, VerticalContentAlignment = VerticalAlignment.Center };
        if (CloudKeys.Has(p.Id)) box.Password = CloudKeys.Get(p.Id);
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Foreground = Dim };
        row.Children.Add(box);
        row.Children.Add(Btn(Loc.T("Save"), () => { CloudKeys.Set(p.Id, box.Password); Rebuild(); }));
        Button? verify = null;
        verify = Btn(Loc.T("Verify"), async () =>
        {
            verify!.IsEnabled = false; status.Foreground = Dim; status.Text = Loc.T("Checking...");
            var (ok, msg) = await CloudClients.VerifyKeyAsync(p.Id, box.Password);
            status.Foreground = ok ? Brushes.SeaGreen : Brushes.IndianRed; status.Text = msg;
            verify.IsEnabled = true;
        });
        row.Children.Add(verify);
        if (CloudKeys.Has(p.Id)) row.Children.Add(Btn(Loc.T("Remove"), () => { CloudKeys.Set(p.Id, ""); Rebuild(); }));
        var link = new TextBlock { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var h = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(Loc.T("Get a key"))) { NavigateUri = new Uri(p.KeyUrl) };
        h.RequestNavigate += (_, e) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { } };
        link.Inlines.Add(h);
        row.Children.Add(link);
        row.Children.Add(status);
        return row;
    }

    FrameworkElement OpenRouterRefresh(int count)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var st = new TextBlock { Text = count == 0 ? Loc.T("No speech-to-text models loaded yet.") : Loc.F("{0} models loaded.", count), Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        Button? b = null;
        b = Btn(Loc.T("Refresh catalog"), async () =>
        {
            b!.IsEnabled = false; st.Text = Loc.T("Loading...");
            try { var n = await CloudClients.RefreshOpenRouterAsync(); Rebuild(); }
            catch (Exception ex) { st.Text = ex.Message; b.IsEnabled = true; }
        });
        b.Margin = new Thickness(0);
        row.Children.Add(b); row.Children.Add(st);
        return row;
    }

    // ---------------------------------------------------------------- custom
    void BuildCustom(List<ModelInfo> models)
    {
        Header(Loc.T("Custom models"), Loc.T("Any OpenAI-compatible /audio/transcriptions endpoint (self-hosted whisper servers, other vendors)."));
        var add = Btn(Loc.T("Add custom model..."), () => EditCustom(null));
        add.Margin = new Thickness(0, 0, 0, 8); add.HorizontalAlignment = HorizontalAlignment.Left;
        _root.Children.Add(add);
        foreach (var m in models)
        {
            var cm = ModelCatalog.FindCustom(m.Id);
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (cm != null)
            {
                sp.Children.Add(Btn(Loc.T("Edit"), () => EditCustom(cm)));
                sp.Children.Add(Btn(Loc.T("Delete"), () =>
                {
                    if (MessageBox.Show(Window.GetWindow(this), Loc.F("Delete custom model '{0}'?", cm.DisplayName), Loc.T("Delete"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    { ModelCatalog.RemoveCustom(cm.Id); Rebuild(); }
                }));
            }
            _root.Children.Add(ModelRow(m, true, sp, false));
        }
        if (models.Count == 0) _root.Children.Add(new TextBlock { Text = Loc.T("No custom models."), Foreground = Dim });
    }

    void EditCustom(CustomCloudModel? existing)
    {
        var m = existing ?? new CustomCloudModel();
        var win = new Window
        {
            Title = existing == null ? Loc.T("Add custom model") : Loc.T("Edit custom model"), Width = 520, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Window.GetWindow(this), ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
        };
        var sp = new StackPanel { Margin = new Thickness(18) };
        TextBox Field(string label, string val)
        {
            sp.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 2) });
            var t = new TextBox { Text = val, Padding = new Thickness(4) };
            sp.Children.Add(t); return t;
        }
        var name = Field(Loc.T("Display name"), m.DisplayName);
        var ep = Field(Loc.T("API endpoint (full URL)"), m.ApiEndpoint);
        var mn = Field(Loc.T("Model name"), m.ModelName);
        sp.Children.Add(new TextBlock { Text = Loc.T("API key"), Margin = new Thickness(0, 8, 0, 2) });
        var key = new PasswordBox { Password = m.ApiKey, Padding = new Thickness(4) };
        sp.Children.Add(key);
        var multi = new CheckBox { Content = Loc.T("Multilingual model"), IsChecked = m.IsMultilingual, Margin = new Thickness(0, 10, 0, 0) };
        sp.Children.Add(multi);
        var status = new TextBlock { Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = Dim };
        sp.Children.Add(status);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        Button? test = null;
        test = Btn(Loc.T("Test connection"), async () =>
        {
            test!.IsEnabled = false; status.Foreground = Dim; status.Text = Loc.T("Testing...");
            var (ok, msg) = await CloudClients.TestCustomEndpointAsync(ep.Text.Trim(), key.Password, mn.Text.Trim());
            status.Foreground = ok ? Brushes.SeaGreen : Brushes.IndianRed; status.Text = msg; test.IsEnabled = true;
        });
        btns.Children.Add(test);
        btns.Children.Add(Btn(Loc.T("Save"), () =>
        {
            if (name.Text.Trim() == "" || ep.Text.Trim() == "" || mn.Text.Trim() == "")
            { status.Foreground = Brushes.IndianRed; status.Text = Loc.T("Name, endpoint and model name are required."); return; }
            if (!Uri.TryCreate(ep.Text.Trim(), UriKind.Absolute, out var u) || !(u.Scheme == "https" || (u.Scheme == "http" && u.IsLoopback)))
            { status.Foreground = Brushes.IndianRed; status.Text = Loc.T("Endpoint must use HTTPS (plain HTTP only for localhost)."); return; }
            m.DisplayName = name.Text.Trim(); m.ApiEndpoint = ep.Text.Trim(); m.ModelName = mn.Text.Trim();
            m.ApiKey = key.Password; m.IsMultilingual = multi.IsChecked == true;
            ModelCatalog.UpsertCustom(m);
            win.DialogResult = true;
        }));
        btns.Children.Add(Btn(Loc.T("Cancel"), () => win.DialogResult = false));
        sp.Children.Add(btns);
        win.Content = sp;
        if (win.ShowDialog() == true) Rebuild();
    }
}
