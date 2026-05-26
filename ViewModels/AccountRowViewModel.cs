using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using CodexTrayWidget.Models;

namespace CodexTrayWidget.ViewModels;

public sealed class AccountRowViewModel : ObservableObject
{
    private string _label;
    private int _percentLeft;
    private string _percentText = "--";
    private string _resetTimeText = "--";
    private string _resetTooltip = "Reset unavailable";
    private Brush _percentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F2F4F7"));
    private Brush _resetBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8C939D"));

    public AccountRowViewModel(AccountRecord accountRecord)
    {
        Id = accountRecord.Id;
        _label = ResolveDisplayLabel(accountRecord);
    }

    public string Id { get; }

    public string Label
    {
        get => _label;
        private set => SetProperty(ref _label, value);
    }

    public int PercentLeft
    {
        get => _percentLeft;
        private set => SetProperty(ref _percentLeft, value);
    }

    public string PercentText
    {
        get => _percentText;
        private set => SetProperty(ref _percentText, value);
    }

    public string ResetTimeText
    {
        get => _resetTimeText;
        private set => SetProperty(ref _resetTimeText, value);
    }

    public string ResetTooltip
    {
        get => _resetTooltip;
        private set => SetProperty(ref _resetTooltip, value);
    }

    public Brush PercentBrush
    {
        get => _percentBrush;
        private set => SetProperty(ref _percentBrush, value);
    }

    public Brush ResetBrush
    {
        get => _resetBrush;
        private set => SetProperty(ref _resetBrush, value);
    }

    public void ApplyRecord(AccountRecord accountRecord)
    {
        Label = ResolveDisplayLabel(accountRecord);
    }

    public void ApplySnapshot(AccountSnapshot snapshot)
    {
        PercentLeft = snapshot.PercentLeft;
        ResetTooltip = snapshot.ResetsAt?.ToString("ddd d MMM, HH:mm") ?? snapshot.ResetText;

        if (snapshot.HasError && !snapshot.IsAuthenticated)
        {
            PercentText = "Sign in";
            ResetTimeText = string.Empty;
            PercentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F08B7E"));
            ResetBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F08B7E"));
            return;
        }

        if (snapshot.HasError)
        {
            PercentText = "Error";
            ResetTimeText = string.Empty;
            PercentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0B36D"));
            ResetBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0B36D"));
            return;
        }

        PercentText = $"{snapshot.PercentLeft}%";
        ResetTimeText = snapshot.ResetsAt?.ToString("HH:mm") ?? "--";
        ResetTooltip = snapshot.ResetsAt?.ToString("ddd d MMM, HH:mm") ?? snapshot.ResetText;
        PercentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F2F4F7"));
        ResetBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8C939D"));
    }

    private static string ResolveDisplayLabel(AccountRecord accountRecord)
    {
        if (!string.IsNullOrWhiteSpace(accountRecord.Label))
        {
            return accountRecord.Label.Trim();
        }

        return !string.IsNullOrWhiteSpace(accountRecord.Email)
            ? accountRecord.Email
            : "Codex account";
    }
}
