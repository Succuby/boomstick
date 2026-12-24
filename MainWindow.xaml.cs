using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace BoomStick;

public partial class MainWindow : Window
{
    readonly HttpClient http = Resolver.NewClient();
    readonly Resolver resolver;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    List<OsEntry> all = [];
    OsEntry? os;
    string? ownIso;
    record Step(string Number, string Text);
    CancellationTokenSource? resolving, flashing;
    string diskKey = "?";
    bool polling;
    readonly Tray tray;

    public MainWindow()
    {
        InitializeComponent();
        tray = new(this);
        Closed += (_, _) => tray.Dispose();
        resolver = new(http);
        all = Catalog.Load();
        Category.ItemsSource = new[] { "All systems" }.Concat(all.Select(o => o.Category).Distinct()).ToList();
        Category.SelectedIndex = 0;
        timer.Tick += async (_, _) => await PollDisks();
        Loaded += async (_, _) =>
        {
            timer.Start();
            _ = PollDisks();
            if (await Catalog.RefreshFeedAsync(http) && flashing is null)
            {
                var id = os?.Id; all = Catalog.Load(); Filter();
                if (id is not null) OsList.SelectedItem = all.FirstOrDefault(o => o.Id == id);
            }
        };
        Closing += (_, e) =>
        {
            if (flashing is null) return;
            if (MessageBox.Show(this, "BoomStick is still working. Stop and close? If writing has started, the stick will not be usable until you flash it again.", "BoomStick", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) e.Cancel = true;
            else flashing?.Cancel();
        };
    }

    void FilterChanged(object s, RoutedEventArgs e) { if (all.Count > 0) Filter(); }
    void Filter()
    {
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var cat = Category.SelectedIndex > 0 ? (string)Category.SelectedItem : null; var q = Search.Text.Trim();
        OsList.ItemsSource = all.Where(o => (cat is null || o.Category == cat) && (q.Length == 0 || o.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || o.Id.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    async void OsChanged(object s, SelectionChangedEventArgs e)
    {
        if (OsList.SelectedItem is not OsEntry o || o == os) return;
        os = o; ownIso = null;
        resolving?.Cancel(); var cts = resolving = new();
        OsName.Text = o.Name; OsDesc.Text = o.Description; HomeLine.Visibility = o.Home.StartsWith("http") ? Visibility.Visible : Visibility.Collapsed;
        Versions.ItemsSource = null; Versions.IsEnabled = false; Status.Text = "";
        ShowSteps(null);
        if (o.OwnIsoOnly) { VersionNote.Text = "No automatic download for this system."; ShowSteps(o.Steps); Changed(); return; }
        VersionNote.Text = "Looking up the current versions…"; Changed();
        try
        {
            var d = await resolver.ResolveAsync(o, cts.Token);
            if (cts.IsCancellationRequested) return;
            Versions.ItemsSource = d; Versions.IsEnabled = true; Versions.SelectedIndex = 0;
        }
        catch (Exception x)
        {
            if (cts.IsCancellationRequested) return;
            VersionNote.Text = x.Message; ShowSteps(o.Steps);
        }
        Changed();
    }

    async void OwnIso(object s, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Choose a disk image or archive", Filter = "Disk images and archives|*.iso;*.img;*.bin;*.raw;*.usb;*.usb-dd;*.7z;*.rar;*.zip;*.tar;*.gz;*.xz;*.bz2;*.zst;*.lzma;*.001|All files|*.*" };
        if (dlg.ShowDialog(this) == true) await UseFileAsync(dlg.FileName);
    }

    /// <summary>Looks inside the file right away, so problems show up before anything is erased.</summary>
    async Task UseFileAsync(string file)
    {
        resolving?.Cancel(); var cts = resolving = new();
        os = null; OsList.SelectedItem = null; ownIso = null; ShowSteps(null);
        OsName.Text = Path.GetFileName(file); OsDesc.Text = "Your own file. BoomStick cannot check where it came from."; HomeLine.Visibility = Visibility.Collapsed;
        Versions.ItemsSource = null; Versions.IsEnabled = false; Status.Text = ""; VersionNote.Text = "Looking inside the file…"; Changed();
        try
        {
            var size = Fmt.Size(new FileInfo(file).Length);
            var found = await Task.Run(() => Unpacker.Inspect(file));
            if (cts.IsCancellationRequested) return;
            ownIso = file;
            if (found is not { } f) VersionNote.Text = size;
            else if (f.Images.Count == 0) VersionNote.Text = $"{f.Type} file, {size}. BoomStick will unpack it.";
            else
            {
                Versions.ItemsSource = f.Images; Versions.IsEnabled = f.Images.Count > 1; Versions.SelectedIndex = 0;
                VersionNote.Text = f.Images.Count == 1 ? $"Found in the {f.Type} file. BoomStick will unpack it." : $"The {f.Type} file holds {f.Images.Count} images. Choose the one you want.";
            }
        }
        catch (StepsException x) { if (cts.IsCancellationRequested) return; VersionNote.Text = x.Message; ShowSteps(x.Steps); }
        catch (Exception x) { if (cts.IsCancellationRequested) return; VersionNote.Text = "The file could not be opened: " + x.Message; }
        Changed();
    }

    void ShowSteps(string[]? steps)
    {
        StepsList.ItemsSource = steps?.Select((t, i) => new Step($"{i + 1}.", t)).ToList();
        StepsBox.Visibility = steps is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
    }

    async Task PollDisks()
    {
        if (polling || flashing is not null) return;
        polling = true;
        try
        {
            var list = await Task.Run(() => Disks.List());
            if (flashing is not null) return;
            bool ext = ShowExternal.IsChecked == true;
            var shown = list.Where(d => d.Blocked is null && (ext || d.Removable)).ToList();
            int hidden = list.Count(d => d.Blocked is null && !d.Removable);
            var key = string.Join("|", shown) + hidden + ext;
            if (key == diskKey) return;
            diskKey = key;
            var old = Sticks.SelectedItem as UsbDisk;
            Sticks.ItemsSource = shown; Sticks.IsEnabled = shown.Count > 0;
            // Only a removable stick is ever chosen for the user, and only if it is the only one.
            Sticks.SelectedItem = shown.FirstOrDefault(d => old is not null && d.SameAs(old)) ?? (shown.Count == 1 && shown[0].Removable ? shown[0] : null);
            StickNote.Text = shown.Count > 0 ? "" : hidden > 0 ? "No USB stick found. An external drive is connected but hidden." : "Insert a USB stick. It will show up here.";
        }
        catch (Exception x) { diskKey = "?"; StickNote.Text = "Could not list USB sticks: " + x.Message; }
        finally { polling = false; Changed(); }
    }
    async void ExternalClick(object s, RoutedEventArgs e) => await PollDisks();

    void Changed(object s, SelectionChangedEventArgs e) => Changed();
    void Changed()
    {
        if (Versions.SelectedItem is Download d)
            VersionNote.Text = d.Arch switch { "ARM64" => "For ARM computers only. It will not start on a normal Intel or AMD PC.", "RISC-V" => "For RISC-V computers only. It will not start on a normal PC.", _ => "" };
        Save.IsEnabled = flashing is null && Versions.SelectedItem is Download;
        Flash.IsEnabled = flashing is null && Sticks.SelectedItem is UsbDisk && (ownIso is not null || Versions.SelectedItem is Download);
    }

    async void FlashClick(object s, RoutedEventArgs e)
    {
        if (Sticks.SelectedItem is not UsbDisk disk) return;
        var dl = Versions.SelectedItem as Download; var inner = Versions.SelectedItem as ArchiveImage;
        if (ownIso is null && dl is null) return;
        var what = ownIso is not null ? inner?.ToString() ?? Path.GetFileName(ownIso) : $"{os!.Name} {dl!.Label}";
        if (MessageBox.Show(this, $"Everything on this drive will be permanently erased:\n\n{disk.Name}\n{Fmt.Size(disk.Size)}, {disk.Drives}\n\nIt will be replaced with {what}.\n\nErase this drive?",
            "Erase USB stick", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        var cts = flashing = new();
        if (StepsBox.Visibility == Visibility.Visible) ShowSteps(null);
        SetBusy(true);
        var progress = Progress(cts);
        string end; string? unpacked = null; bool ok = false;
        try
        {
            var (file, note) = ownIso is not null ? (ownIso, "") : await DownloadAsync(dl!, disk.Size, progress, cts.Token);
            var image = await Unpacker.UnpackAsync(file, inner?.Key, disk.Size, progress, cts.Token);
            if (image != file) unpacked = image;
            var warn = await Worker.RunElevatedAsync(image, disk, progress, cts.Token);
            end = $"Finished. {what} is on the stick and was verified. Eject the stick before you unplug it.{note} {warn}".Trim();
            Bar.IsIndeterminate = false; Bar.Value = 100; ok = true;
        }
        catch (OperationCanceledException x) { end = cts.IsCancellationRequested ? "Cancelled. If writing had started, flash the stick again before using it." : x.Message; Bar.Visibility = Visibility.Hidden; }
        catch (StepsException x) { end = x.Message; Bar.Visibility = Visibility.Hidden; ShowSteps(x.Steps); }
        catch (Exception x) { end = x.Message; Bar.Visibility = Visibility.Hidden; }
        if (unpacked is not null) try { File.Delete(unpacked); } catch { }
        flashing = null; SetBusy(false); Status.Text = end; diskKey = "?"; tray.Text = "BoomStick";
        if (!cts.IsCancellationRequested) tray.Notify(end, ok);
        await PollDisks();
    }

    Progress<Update> Progress(CancellationTokenSource cts) => new(u =>
    {
        if (flashing != cts) return;
        Status.Text = u.Stage; tray.Text = $"BoomStick\n{u.Stage}"; Bar.IsIndeterminate = u.Percent < 0; if (u.Percent >= 0) Bar.Value = u.Percent;
    });

    /// <summary>Downloads an image and compares it with its checksum. The note says so if there is none.</summary>
    async Task<(string File, string Note)> DownloadAsync(Download dl, long maxSize, Progress<Update> progress, CancellationToken ct)
    {
        var get = new Downloader(progress);
        Status.Text = "Getting the download link"; Bar.IsIndeterminate = true;
        dl = await resolver.FinalizeAsync(dl, ct);
        var file = await get.GetAsync(dl.Url, maxSize, ct);
        Status.Text = "Looking for the published checksum"; Bar.IsIndeterminate = true;
        if (await resolver.ChecksumAsync(dl, ct) is not { } sum) return (file, " The publisher offers no checksum file, so the download itself could not be checked.");
        await get.VerifyAsync(file, sum, ct);
        return (file, "");
    }

    /// <summary>Downloads the image without a stick. Flashing it later uses the same file again.</summary>
    async void SaveClick(object s, RoutedEventArgs e)
    {
        if (flashing is not null || Versions.SelectedItem is not Download dl) return;
        var cts = flashing = new();
        SetBusy(true);
        string end; bool ok = false;
        try
        {
            var (file, note) = await DownloadAsync(dl, long.MaxValue, Progress(cts), cts.Token);
            end = $"Downloaded{(note.Length == 0 ? " and checked" : "")}: {file}.{note}";
            Bar.IsIndeterminate = false; Bar.Value = 100; ok = true;
            Process.Start("explorer.exe", $"/select,\"{file}\"");
        }
        catch (OperationCanceledException x) { end = cts.IsCancellationRequested ? "Cancelled. The next try continues where this one stopped, if the server allows it." : x.Message; Bar.Visibility = Visibility.Hidden; }
        catch (Exception x) { end = x.Message; Bar.Visibility = Visibility.Hidden; }
        flashing = null; SetBusy(false); Status.Text = end; tray.Text = "BoomStick";
        if (!cts.IsCancellationRequested) tray.Notify(end, ok);
        await PollDisks();
    }

    void SetBusy(bool b)
    {
        Picker.IsEnabled = Details.IsEnabled = !b;
        Cancel.Visibility = b ? Visibility.Visible : Visibility.Collapsed; Cancel.IsEnabled = true;
        if (b) { Bar.Visibility = Visibility.Visible; Bar.Value = 0; }
        Changed();
    }
    /// <summary>Development aid: selects a system, waits for its versions and saves a picture of the window.</summary>
    public async Task ScreenshotAsync(string id, string png)
    {
        if (File.Exists(id)) await UseFileAsync(id);
        else { OsList.SelectedItem = all.FirstOrDefault(o => o.Id == id); OsList.ScrollIntoView(OsList.SelectedItem); }
        for (int i = 0; i < 60 && (i < 6 || VersionNote.Text.StartsWith("Looking")); i++) await Task.Delay(500);
        var root = (FrameworkElement)Content;
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        var bg = new System.Windows.Media.DrawingVisual();
        bool dark = Foreground is System.Windows.Media.SolidColorBrush { Color.R: > 128 };
        using (var c = bg.RenderOpen()) c.DrawRectangle(dark ? System.Windows.Media.Brushes.Black : System.Windows.Media.Brushes.WhiteSmoke, null, new Rect(0, 0, ActualWidth, ActualHeight));
        bmp.Render(bg); bmp.Render(root);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using (var f = File.Create(png)) enc.Save(f);
        Close();
    }
    void CancelClick(object s, RoutedEventArgs e) { Cancel.IsEnabled = false; Status.Text = "Cancelling"; flashing?.Cancel(); }
    void OpenHome(object s, RoutedEventArgs e) { if (os is not null) Process.Start(new ProcessStartInfo(os.Home) { UseShellExecute = true }); }
}
