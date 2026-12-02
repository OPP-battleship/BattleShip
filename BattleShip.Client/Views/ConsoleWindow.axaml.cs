using Avalonia.Controls;
using Avalonia.Input;
using System;

namespace BattleShip.Client.Views;

public partial class ConsoleWindow : Window
{
    public event Action<string>? CommandSubmitted;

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

    private void OnRunClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => SubmitCommand();

    private void OnCommandKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitCommand();
        }
    }

    private void SubmitCommand()
    {
        string? command = CommandTextBox.Text?.Trim();
        if (string.IsNullOrEmpty(command))
        {
            return;
        }

        CommandTextBox.Clear();
        CommandSubmitted?.Invoke(command);
    }
}
