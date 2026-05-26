using System.Windows;
using CodexTrayWidget.Models;

namespace CodexTrayWidget.Views;

public enum EditAccountAction
{
    None,
    Save,
    Delete
}

public partial class EditAccountWindow : Window
{
    public EditAccountWindow(AccountRecord accountRecord)
    {
        InitializeComponent();
        Label = accountRecord.Label;
        Email = accountRecord.Email ?? "Unknown account";
        DataContext = this;
        Loaded += (_, _) => LabelTextBox.Focus();
    }

    public string Label { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public EditAccountAction Action { get; private set; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        Action = EditAccountAction.Save;
        DialogResult = true;
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        Action = EditAccountAction.Delete;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
