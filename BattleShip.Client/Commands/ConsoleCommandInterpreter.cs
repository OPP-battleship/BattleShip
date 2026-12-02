using System;
using System.Globalization;
using BattleShip.Shared;

namespace BattleShip.Client;

internal interface IConsoleCommandExecutor
{
    string? PlaceShip(ShipPlacement placement);
    string? UndoPlacement();
}

internal abstract record ConsoleCommandExpression
{
    public abstract string? Interpret(IConsoleCommandExecutor executor);
}

internal sealed record PlaceShipExpression(ShipPlacement Placement) : ConsoleCommandExpression
{
    public override string? Interpret(IConsoleCommandExecutor executor) => executor.PlaceShip(Placement);
}

internal sealed record UndoPlacementExpression : ConsoleCommandExpression
{
    public override string? Interpret(IConsoleCommandExecutor executor) => executor.UndoPlacement();
}

internal sealed record HelpExpression : ConsoleCommandExpression
{
    public override string? Interpret(IConsoleCommandExecutor executor) =>
        $"Usage: place <ShipType> <X> <Y> <Orientation>{Environment.NewLine}" +
        $"Ship types: {string.Join(", ", Enum.GetNames<ShipType>())}{Environment.NewLine}" +
        $"Orientations: {string.Join(", ", Enum.GetNames<ShipOrientation>())}{Environment.NewLine}" +
        $"Coordinates: X and Y range from 0 to {GridModel.Size - 1}.{Environment.NewLine}" +
        $"Example: place Submarine 2 3 Horizontal{Environment.NewLine}" +
        "Other commands: undo, help, exit";
}

internal sealed record ExitExpression : ConsoleCommandExpression
{
    public override string? Interpret(IConsoleCommandExecutor executor) => null;
}

internal sealed class ConsoleCommandInterpreter
{
    public bool TryInterpret(
        string input,
        out ConsoleCommandExpression? expression,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(input);

        expression = null;
        errorMessage = null;
        var tokens = input.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return true;
        }

        switch (tokens[0].ToLowerInvariant())
        {
            case "place":
                if (tokens.Length != 5 ||
                    !Enum.TryParse(tokens[1], true, out ShipType shipType) ||
                    !Enum.IsDefined(shipType) ||
                    !int.TryParse(tokens[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ||
                    !int.TryParse(tokens[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) ||
                    !Enum.TryParse(tokens[4], true, out ShipOrientation orientation) ||
                    !Enum.IsDefined(orientation))
                {
                    errorMessage = "Usage: place <ShipType> <X> <Y> <Horizontal|Vertical>";
                    return false;
                }

                expression = new PlaceShipExpression(new ShipPlacement(x, y, shipType, orientation));
                return true;
            case "undo" when tokens.Length == 1:
                expression = new UndoPlacementExpression();
                return true;
            case "help" when tokens.Length == 1:
                expression = new HelpExpression();
                return true;
            case "exit" when tokens.Length == 1:
                expression = new ExitExpression();
                return true;
            default:
                errorMessage = "Unknown or malformed command. Type 'help' for available commands.";
                return false;
        }
    }
}