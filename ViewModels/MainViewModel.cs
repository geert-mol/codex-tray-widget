using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CodexTrayWidget.Models;
using CodexTrayWidget.Services;
using CodexTrayWidget.Views;

namespace CodexTrayWidget.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly AccountStore _accountStore;
    private readonly CodexAccountMonitorService _codexAccountMonitorService;
    private readonly AppState _state;
    private readonly AppPaths _appPaths;
    private readonly DispatcherTimer _refreshTimer;
    private bool _isRefreshing;
    private string _statusMessage = "Loading...";
    private Visibility _accountsVisibility = Visibility.Collapsed;
    private Visibility _emptyStateVisibility = Visibility.Visible;
    private DateTimeOffset _lastRefreshAt = DateTimeOffset.MinValue;

    public MainViewModel(
        AccountStore accountStore,
        CodexAccountMonitorService codexAccountMonitorService,
        AppState state)
    {
        _accountStore = accountStore;
        _codexAccountMonitorService = codexAccountMonitorService;
        _state = state;
        _appPaths = new AppPaths("CodexTrayWidget");

        Accounts = new ObservableCollection<AccountRowViewModel>(
            _state.Accounts.Select(accountRecord => new AccountRowViewModel(accountRecord)));
        UpdateCollectionVisibility();

        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(5)
        };
        _refreshTimer.Tick += async (_, _) => await RefreshAllAsync();
    }

    public ObservableCollection<AccountRowViewModel> Accounts { get; }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public Visibility AccountsVisibility
    {
        get => _accountsVisibility;
        private set => SetProperty(ref _accountsVisibility, value);
    }

    public Visibility EmptyStateVisibility
    {
        get => _emptyStateVisibility;
        private set => SetProperty(ref _emptyStateVisibility, value);
    }

    public async Task InitializeAsync()
    {
        _refreshTimer.Start();
        await RefreshAllAsync();
    }

    public async Task RefreshVisibleAsync()
    {
        if (DateTimeOffset.Now - _lastRefreshAt > TimeSpan.FromMinutes(1))
        {
            await RefreshAllAsync();
        }
    }

    public async Task AddAccountAsync(Window owner)
    {
        var accountId = Guid.NewGuid().ToString("N");
        var accountRecord = new AccountRecord
        {
            Id = accountId,
            CodexHomePath = _appPaths.GetAccountHomePath(accountId),
            CreatedAt = DateTimeOffset.Now
        };

        var loginWindow = new LoginProgressWindow
        {
            Owner = owner
        };
        loginWindow.UpdateStatus("Preparing isolated Codex session...");
        loginWindow.Show();

        try
        {
            var snapshot = await _codexAccountMonitorService.LoginAsync(
                accountRecord,
                new Progress<string>(loginWindow.UpdateStatus),
                loginWindow.CancellationToken);

            loginWindow.MarkCompleted();

            accountRecord.Email = snapshot.Email;
            accountRecord.Label = snapshot.Email ?? "Codex account";
            accountRecord.LastSuccessfulRefreshAt = DateTimeOffset.Now;

            _state.Accounts.Add(accountRecord);
            await _accountStore.SaveAsync(_state);

            var row = new AccountRowViewModel(accountRecord);
            row.ApplySnapshot(snapshot);
            Accounts.Add(row);
            UpdateCollectionVisibility();
            StatusMessage = "Account added";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Login cancelled";
        }
        catch (Exception exception)
        {
            StatusMessage = "Login failed";
            System.Windows.MessageBox.Show(owner, exception.Message, "Codex login failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            loginWindow.Close();
        }
    }

    public async Task EditAccountAsync(Window owner, AccountRowViewModel accountRowViewModel)
    {
        var accountRecord = _state.Accounts.First(account => account.Id == accountRowViewModel.Id);
        var dialog = new EditAccountWindow(accountRecord)
        {
            Owner = owner
        };

        var result = dialog.ShowDialog();
        if (result != true)
        {
            return;
        }

        if (dialog.Action == EditAccountAction.Delete)
        {
            _state.Accounts.Remove(accountRecord);
            Accounts.Remove(accountRowViewModel);
            await _accountStore.SaveAsync(_state);
            await _codexAccountMonitorService.DeleteLocalDataAsync(accountRecord);
            UpdateCollectionVisibility();
            StatusMessage = "Account deleted";
            return;
        }

        accountRecord.Label = dialog.Label.Trim();
        await _accountStore.SaveAsync(_state);
        accountRowViewModel.ApplyRecord(accountRecord);
        StatusMessage = "Account updated";
    }

    public async Task RefreshAllAsync()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        StatusMessage = Accounts.Count == 0 ? "No accounts" : "Refreshing...";

        try
        {
            var refreshResults = await Task.WhenAll(_state.Accounts.Select(RefreshSingleAsync));
            foreach (var result in refreshResults)
            {
                var row = Accounts.FirstOrDefault(account => account.Id == result.AccountId);
                if (row is null)
                {
                    continue;
                }

                row.ApplyRecord(result.AccountRecord);
                row.ApplySnapshot(result.Snapshot);
            }

            await _accountStore.SaveAsync(_state);
            _lastRefreshAt = DateTimeOffset.Now;
            StatusMessage = Accounts.Count == 0
                ? "No accounts"
                : $"Updated {_lastRefreshAt:HH:mm}";
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    public void Dispose()
    {
        _refreshTimer.Stop();
    }

    private async Task<(string AccountId, AccountRecord AccountRecord, AccountSnapshot Snapshot)> RefreshSingleAsync(AccountRecord accountRecord)
    {
        try
        {
            var snapshot = await _codexAccountMonitorService.RefreshAsync(accountRecord, CancellationToken.None);
            if (!string.IsNullOrWhiteSpace(snapshot.Email))
            {
                accountRecord.Email = snapshot.Email;
            }

            if (!snapshot.HasError)
            {
                accountRecord.LastSuccessfulRefreshAt = DateTimeOffset.Now;
            }

            return (accountRecord.Id, accountRecord, snapshot);
        }
        catch (Exception exception)
        {
            return (accountRecord.Id, accountRecord, new AccountSnapshot
            {
                Email = accountRecord.Email,
                IsAuthenticated = true,
                PercentLeft = 0,
                UsedPercent = 0,
                ResetText = "Refresh failed",
                ErrorText = exception.Message
            });
        }
    }

    private void UpdateCollectionVisibility()
    {
        var hasAccounts = Accounts.Count > 0;
        AccountsVisibility = hasAccounts ? Visibility.Visible : Visibility.Collapsed;
        EmptyStateVisibility = hasAccounts ? Visibility.Collapsed : Visibility.Visible;
    }
}
