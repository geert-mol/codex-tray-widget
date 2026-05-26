using System.Windows;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using CodexTrayWidget.ViewModels;

namespace CodexTrayWidget;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private int _autoCloseSuppressionDepth;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public bool SuppressAutoClose { get; set; }

    public void BeginAutoCloseSuppression()
    {
        _autoCloseSuppressionDepth++;
        SuppressAutoClose = true;
    }

    public void EndAutoCloseSuppression()
    {
        _autoCloseSuppressionDepth = Math.Max(0, _autoCloseSuppressionDepth - 1);
        SuppressAutoClose = _autoCloseSuppressionDepth > 0;
    }

    public void ShowNearTray()
    {
        Opacity = 0;
        Show();
        UpdateLayout();

        var cursorPosition = Forms.Cursor.Position;
        var screen = Forms.Screen.FromPoint(cursorPosition);
        var transformFromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var cursorPoint = transformFromDevice.Transform(new System.Windows.Point(cursorPosition.X, cursorPosition.Y));
        var workAreaTopLeft = transformFromDevice.Transform(new System.Windows.Point(screen.WorkingArea.Left, screen.WorkingArea.Top));
        var workAreaBottomRight = transformFromDevice.Transform(new System.Windows.Point(screen.WorkingArea.Right, screen.WorkingArea.Bottom));
        var windowWidth = ActualWidth > 0 ? ActualWidth : Width;
        var windowHeight = ActualHeight > 0 ? ActualHeight : Height;
        const double edgePadding = 8;

        Left = Math.Clamp(
            cursorPoint.X - (windowWidth / 2),
            workAreaTopLeft.X + edgePadding,
            workAreaBottomRight.X - windowWidth - edgePadding);
        Top = Math.Clamp(
            cursorPoint.Y - windowHeight - 10,
            workAreaTopLeft.Y + edgePadding,
            workAreaBottomRight.Y - windowHeight - edgePadding);

        Opacity = 1;
        Activate();
    }

    private async void OnAddAccountClick(object sender, RoutedEventArgs e)
    {
        BeginAutoCloseSuppression();
        try
        {
            await _viewModel.AddAccountAsync(this);
        }
        finally
        {
            EndAutoCloseSuppression();
        }
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.RefreshAllAsync();
    }

    private async void OnAccountRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button || button.Tag is not AccountRowViewModel accountRow)
        {
            return;
        }

        BeginAutoCloseSuppression();
        try
        {
            await _viewModel.EditAccountAsync(this, accountRow);
        }
        finally
        {
            EndAutoCloseSuppression();
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (!SuppressAutoClose)
        {
            Hide();
        }
    }
}
