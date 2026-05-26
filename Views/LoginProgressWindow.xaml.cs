using System.ComponentModel;
using System.Windows;

namespace CodexTrayWidget.Views;

public partial class LoginProgressWindow : Window, INotifyPropertyChanged
{
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private string _statusText = "Opening browser sign-in...";
    private bool _isCompleted;

    public LoginProgressWindow()
    {
        InitializeComponent();
        DataContext = this;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public CancellationToken CancellationToken => _cancellationTokenSource.Token;

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText == value)
            {
                return;
            }

            _statusText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusText)));
        }
    }

    public void UpdateStatus(string statusText)
    {
        StatusText = statusText;
    }

    public void MarkCompleted()
    {
        _isCompleted = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isCompleted && !_cancellationTokenSource.IsCancellationRequested)
        {
            _cancellationTokenSource.Cancel();
        }

        base.OnClosing(e);
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        _cancellationTokenSource.Cancel();
        Close();
    }
}
