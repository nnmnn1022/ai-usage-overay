using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;

namespace ai_usage_overlay;

public partial class MainWindow : Window
{
    private readonly UsageReader _reader = new();
    private readonly System.Windows.Threading.DispatcherTimer _timer = new()
    {
        Interval = TimeSpan.FromMinutes(5)
    };
    private bool _refreshing;
    private Edge _snappedEdge;
    private System.Drawing.Point _dragOffset;
    private readonly System.Windows.Forms.NotifyIcon _tray = new() { Text = "Usage Float", Visible = true };

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        _timer.Tick += async (_, _) => await RefreshUsage();

        // × hides to tray; tray "종료" really exits.
        _tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        _tray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Show(); };
        _tray.ContextMenuStrip = new();
        _tray.ContextMenuStrip.Items.Add("표시", null, (_, _) => Show());
        _tray.ContextMenuStrip.Items.Add("종료", null, (_, _) => Close());
        Closed += (_, _) => _tray.Dispose();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(OnWindowMessage);
    }

    [Flags]
    private enum Edge { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    private static int ClampPosition(int position, int start, int end, int size) =>
        end - start < size ? start : Math.Clamp(position, start, end - size);

    private IntPtr OnWindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_MOVING = 0x0216;
        const int SnapDistance = 16;
        if (message != WM_MOVING) return IntPtr.Zero;

        var rect = Marshal.PtrToStructure<NativeRect>(lParam);
        var cursor = System.Windows.Forms.Cursor.Position;
        var bounds = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;

        // Clamp each axis independently; if the window exceeds the work area, align it to the start.
        // Keep the original grab point so clamping does not shift the drag origin.
        var left = ClampPosition(cursor.X - _dragOffset.X, bounds.Left, bounds.Right, width);
        var top = ClampPosition(cursor.Y - _dragOffset.Y, bounds.Top, bounds.Bottom, height);

        _snappedEdge = Edge.None;
        if (width <= bounds.Width && Math.Abs(left - bounds.Left) <= SnapDistance)
        {
            left = bounds.Left;
            _snappedEdge = Edge.Left;
        }
        else if (width <= bounds.Width && Math.Abs(bounds.Right - (left + width)) <= SnapDistance)
        {
            left = bounds.Right - width;
            _snappedEdge = Edge.Right;
        }

        if (height <= bounds.Height && Math.Abs(top - bounds.Top) <= SnapDistance)
        {
            top = bounds.Top;
            _snappedEdge |= Edge.Top;
        }
        else if (height <= bounds.Height && Math.Abs(bounds.Bottom - (top + height)) <= SnapDistance)
        {
            top = bounds.Bottom - height;
            _snappedEdge |= Edge.Bottom;
        }

        rect.Left = left;
        rect.Top = top;
        rect.Right = left + width;
        rect.Bottom = top + height;
        Marshal.StructureToPtr(rect, lParam, false);
        handled = true;
        return new IntPtr(1);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await Browser.EnsureCoreWebView2Async();
            Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            Browser.CoreWebView2.WebMessageReceived += OnWebMessage;
            // Real origin (not NavigateToString) so localStorage keeps theme/opacity across restarts.
            Browser.CoreWebView2.SetVirtualHostNameToFolderMapping("usagefloat.local",
                Path.Combine(AppContext.BaseDirectory, "ui"), CoreWebView2HostResourceAccessKind.Deny);
            Browser.CoreWebView2.Navigate("https://usagefloat.local/index.html");
            _timer.Start(); // first refresh is requested by the page once it is ready
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "usagefloat-err.txt"), ex.ToString());
            Close();
        }
    }

    private async void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var message = JsonDocument.Parse(e.WebMessageAsJson);
        if (message.RootElement.ValueKind == JsonValueKind.String)
        {
            switch (message.RootElement.GetString())
            {
                case "refresh": await RefreshUsage(); break;
                case "close": Hide(); break;
                case "drag": BeginDrag(); break;
            }
        }
        else if (message.RootElement.TryGetProperty("type", out var type) && type.GetString() == "size")
        {
            Resize(message.RootElement.GetProperty("width").GetDouble(),
                message.RootElement.GetProperty("height").GetDouble());
        }
    }

    private bool _placed;

    // Fit window to the bar. First time: top-center of work area. Later: keep current center.
    private void Resize(double width, double height)
    {
        if (width <= 0) return;
        var area = SystemParameters.WorkArea;
        if (!_placed)
        {
            Left = area.Left + (area.Width - width) / 2;
            Top = area.Top;
        }
        else
        {
            if (_snappedEdge.HasFlag(Edge.Right)) Left += Width - width;
            else if (!_snappedEdge.HasFlag(Edge.Left)) Left += (Width - width) / 2;
            if (_snappedEdge.HasFlag(Edge.Bottom)) Top += Height - height;
        }
        Width = width;
        Height = height;
        _placed = true;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    // DragMove() throws here: WPF never sees the mouse-down (WebView2 owns it).
    // Hand the drag to Windows as a caption click instead.
    private void BeginDrag()
    {
        const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!GetWindowRect(hwnd, out var rect)) return;
        var cursor = System.Windows.Forms.Cursor.Position;
        _dragOffset = new System.Drawing.Point(cursor.X - rect.Left, cursor.Y - rect.Top);
        ReleaseCapture();
        SendMessage(hwnd, WM_NCLBUTTONDOWN, HTCAPTION, IntPtr.Zero);
    }

    private async Task RefreshUsage()
    {
        if (_refreshing || Browser.CoreWebView2 is null) return;
        _refreshing = true;
        try
        {
            var results = await _reader.ReadAll();
            Browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(results));
        }
        finally { _refreshing = false; }
    }
}
