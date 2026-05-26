using System.Drawing;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using CodexTrayWidget.Services;
using CodexTrayWidget.ViewModels;

namespace CodexTrayWidget;

public partial class App : System.Windows.Application
{
    private Forms.NotifyIcon? _notifyIcon;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private bool _wasPopupVisibleOnTrayMouseDown;
    private bool _trayInteractionActive;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var appPaths = new AppPaths("CodexTrayWidget");
        var accountStore = new AccountStore(appPaths);
        var state = await accountStore.LoadAsync();
        var startupRegistrationService = new StartupRegistrationService();
        startupRegistrationService.SetEnabled(state.LaunchOnStartup, Environment.ProcessPath ?? string.Empty);

        var accountMonitor = new CodexAccountMonitorService(appPaths, new CodexExecutableLocator());
        _mainViewModel = new MainViewModel(accountStore, accountMonitor, state);
        _mainWindow = new MainWindow(_mainViewModel);

        ConfigureTrayIcon();
        _ = _mainViewModel.InitializeAsync();
    }

    private void ConfigureTrayIcon()
    {
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "Codex Tray Widget",
            Icon = CodexTrayIconFactory.Create(),
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _notifyIcon.MouseDown += OnTrayIconMouseDown;
        _notifyIcon.MouseUp += OnTrayIconMouseUp;
    }

    private Forms.ContextMenuStrip BuildContextMenu()
    {
        var menu = new Forms.ContextMenuStrip();

        var refreshItem = new Forms.ToolStripMenuItem("Refresh now");
        refreshItem.Click += async (_, _) =>
        {
            if (_mainViewModel is not null)
            {
                await _mainViewModel.RefreshAllAsync();
            }
        };

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => Shutdown();

        menu.Items.Add(refreshItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        return menu;
    }

    private void OnTrayIconMouseDown(object? sender, Forms.MouseEventArgs e)
    {
        if (e.Button != Forms.MouseButtons.Left || _mainWindow is null)
        {
            return;
        }

        _trayInteractionActive = true;
        _mainWindow.BeginAutoCloseSuppression();
        _wasPopupVisibleOnTrayMouseDown = _mainWindow.IsVisible;
    }

    private async void OnTrayIconMouseUp(object? sender, Forms.MouseEventArgs e)
    {
        if (e.Button != Forms.MouseButtons.Left || _mainWindow is null || _mainViewModel is null || !_trayInteractionActive)
        {
            return;
        }

        try
        {
            if (_wasPopupVisibleOnTrayMouseDown)
            {
                _mainWindow.Hide();
                return;
            }

            await _mainViewModel.RefreshVisibleAsync();
            _mainWindow.ShowNearTray();
        }
        finally
        {
            _wasPopupVisibleOnTrayMouseDown = false;
            _trayInteractionActive = false;
            _ = _mainWindow.Dispatcher.BeginInvoke(
                _mainWindow.EndAutoCloseSuppression,
                DispatcherPriority.ApplicationIdle);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _notifyIcon?.Dispose();
        _mainViewModel?.Dispose();
        _mainWindow?.Close();
        base.OnExit(e);
    }
}
