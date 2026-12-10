using Avalonia.Controls;
using Avalonia.Input;
using System;
using System.Threading.Tasks;

namespace BattleShip.Client.Views;

public partial class ConsoleWindow : Window
{
    public event Func<string, Task>? CommandSubmitted;

    public ConsoleWindow()
    {
        InitializeComponent();
        CommandTextBox.KeyDown += OnCommandKeyDown;
        Opened += (_, _) => CommandTextBox.Focus();
        WriteLine("BattleShip command console. Type 'help' to see available commands.");
    }

    public void WriteLine(string text)
    {
        OutputTextBox.Text = string.IsNullOrEmpty(OutputTextBox.Text)
            ? text
            : $"{OutputTextBox.Text}{Environment.NewLine}{text}";
        OutputTextBox.CaretIndex = OutputTextBox.Text.Length;
    }

    private async void OnRunClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        await SubmitCommandAsync();

    private async void OnCommandKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SubmitCommandAsync();
        }
    }

    private async Task SubmitCommandAsync()
    {
        string? command = CommandTextBox.Text?.Trim();
        if (string.IsNullOrEmpty(command))
        {
            return;
        }

        CommandTextBox.Clear();
        if (CommandSubmitted is { } commandSubmitted)
        {
            await commandSubmitted(command);
        }
    }
}
