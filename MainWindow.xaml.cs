using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace BootStick;

public partial class MainWindow : Window
{
    readonly HttpClient http = Resolver.NewClient();
    readonly Resolver resolver;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    List<OsEntry> all = [];
    OsEntry? os;
    string? ownIso;
    CancellationTokenSource? resolving, flashing;
    string diskKey = "?";
    bool polling;

    public MainWindow()
    {
        InitializeComponent();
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
            if (MessageBox.Show(this, "BootStick is still working. Stop and close? If writing has started, the stick will not be usable until you flash it again.", "BootStick", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) e.Cancel = true;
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
        if (o.OwnIsoOnly) { VersionNote.Text = "Choose the ISO with the button below the list."; Changed(); return; }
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
            VersionNote.Text = x.Message + " You can download the image from the website and use your own ISO.";
        }
        Changed();
    }

    void OwnIso(object s, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Choose a disk image", Filter = "Disk images|*.iso;*.img;*.bin;*.raw;*.usb;*.usb-dd;*.gz;*.xz;*.bz2;*.lzma;*.zip|All files|*.*" };
        if (dlg.ShowDialog(this) != true) return;
        resolving?.Cancel(); os = null; OsList.SelectedItem = null; ownIso = dlg.FileName;
        OsName.Text = Path.GetFileName(ownIso); OsDesc.Text = "Your own image. BootStick cannot check where it came from."; HomeLine.Visibility = Visibility.Collapsed;
        Versions.ItemsSource = null; Versions.IsEnabled = false; VersionNote.Text = Fmt.Size(new FileInfo(ownIso).Length); Status.Text = "";
        Changed();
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
        Flash.IsEnabled = flashing is null && Sticks.SelectedItem is UsbDisk && (ownIso is not null || Versions.SelectedItem is Download);
    }

    async void FlashClick(object s, RoutedEventArgs e)
    {
        if (Sticks.SelectedItem is not UsbDisk disk) return;
        var dl = Versions.SelectedItem as Download;
        if (ownIso is null && dl is null) return;
        var what = ownIso is not null ? Path.GetFileName(ownIso) : $"{os!.Name} {dl!.Label}";
        if (MessageBox.Show(this, $"Everything on this drive will be permanently erased:\n\n{disk.Name}\n{Fmt.Size(disk.Size)}, {disk.Drives}\n\nIt will be replaced with {what}.\n\nErase this drive?",
            "Erase USB stick", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        var cts = flashing = new();
        SetBusy(true);
        var progress = new Progress<Update>(u => { if (flashing != cts) return; Status.Text = u.Stage; Bar.IsIndeterminate = u.Percent < 0; if (u.Percent >= 0) Bar.Value = u.Percent; });
        string end; string? unpacked = null;
        try
        {
            var get = new Downloader(progress);
            string file, note = "";
            if (ownIso is not null) file = ownIso;
            else
            {
                Report("Getting the download link");
                dl = await resolver.FinalizeAsync(dl!, cts.Token);
                file = await get.GetAsync(dl.Url, disk.Size, cts.Token);
                Report("Looking for the published checksum");
                var sum = dl.Checksum ?? await resolver.FindChecksumAsync(dl.Url, cts.Token);
                if (sum is not null) await get.VerifyAsync(file, sum, cts.Token);
                else note = " The publisher offers no checksum file, so the download itself could not be checked.";
            }
            var image = await get.UnpackAsync(file, disk.Size, cts.Token);
            if (image != file) unpacked = image;
            var warn = await Worker.RunElevatedAsync(image, disk, progress, cts.Token);
            end = $"Finished. {what} is on the stick and was verified. Eject the stick before you unplug it.{note} {warn}".Trim();
            Bar.IsIndeterminate = false; Bar.Value = 100;
        }
        catch (OperationCanceledException x) { end = cts.IsCancellationRequested ? "Cancelled. If writing had started, flash the stick again before using it." : x.Message; Bar.Visibility = Visibility.Hidden; }
        catch (Exception x) { end = x.Message; Bar.Visibility = Visibility.Hidden; }
        if (unpacked is not null) try { File.Delete(unpacked); } catch { }
        flashing = null; SetBusy(false); Status.Text = end; diskKey = "?";
        await PollDisks();

        void Report(string t) { Status.Text = t; Bar.IsIndeterminate = true; }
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
        OsList.SelectedItem = all.FirstOrDefault(o => o.Id == id);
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
