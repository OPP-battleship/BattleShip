using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using BattleShip.Shared;

namespace BattleShip.Client;

internal interface IConsoleCommandContext
{
    int BoardSize { get; }

    CommandExecutionResult PlaceShip(ShipPlacement placement);

    CommandExecutionResult UndoPlacement();

    CommandExecutionResult DescribeFleet();

    Task<CommandExecutionResult> FireShotAsync(
        ShotStrategyType strategy,
        GridPosition origin,
        ShotOrientation orientation);
}

internal readonly record struct CommandExecutionResult(
    bool Succeeded,
    string Message,
    bool ExitRequested = false)
{
    public static CommandExecutionResult Success(string message) => new(true, message);

    public static CommandExecutionResult Failure(string message) => new(false, message);
}

internal sealed class InterpretationException(string message) : Exception(message);

internal interface IValueExpression<out T>
{
    T Interpret(IConsoleCommandContext context);
}

internal abstract record ConsoleCommandExpression
{
    public abstract Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context);
}

internal sealed record NumberExpression(string Token) : IValueExpression<int>
{
    public int Interpret(IConsoleCommandContext context) =>
        int.TryParse(Token, NumberStyles.None, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw new InterpretationException($"'{Token}' is too large to be a coordinate.");
}

internal sealed record NameExpression<TEnum>(string Token, string Category) : IValueExpression<TEnum>
    where TEnum : struct, Enum
{
    public TEnum Interpret(IConsoleCommandContext context)
    {
        if (Enum.TryParse(Token, ignoreCase: true, out TEnum value) && Enum.IsDefined(value))
        {
            return value;
        }

        throw new InterpretationException(
            $"Unknown {Category} '{Token}'. Expected one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }
}

internal sealed record PositionExpression(
    IValueExpression<int> X,
    IValueExpression<int> Y) : IValueExpression<GridPosition>
{
    public GridPosition Interpret(IConsoleCommandContext context)
    {
        int x = X.Interpret(context);
        int y = Y.Interpret(context);
        if (x >= context.BoardSize || y >= context.BoardSize)
        {
            throw new InterpretationException(
                $"Position ({x}, {y}) is outside the board. Coordinates range from 0 to {context.BoardSize - 1}.");
        }

        return new GridPosition(x, y);
    }
}

internal sealed record PlaceShipExpression(
    IValueExpression<ShipType> ShipType,
    IValueExpression<GridPosition> Position,
    IValueExpression<ShipOrientation> Orientation) : ConsoleCommandExpression
{
    public override Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context)
    {
        var shipType = ShipType.Interpret(context);
        var position = Position.Interpret(context);
        var orientation = Orientation.Interpret(context);
        return Task.FromResult(context.PlaceShip(new ShipPlacement(position.X, position.Y, shipType, orientation)));
    }
}

internal sealed record FireShotExpression(
    IValueExpression<ShotStrategyType> Strategy,
    IValueExpression<GridPosition> Origin,
    IValueExpression<ShotOrientation> Orientation) : ConsoleCommandExpression
{
    public override Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context)
    {
        var strategy = Strategy.Interpret(context);
        var origin = Origin.Interpret(context);
        var orientation = Orientation.Interpret(context);
        return context.FireShotAsync(strategy, origin, orientation);
    }
}

internal sealed record UndoExpression : ConsoleCommandExpression
{
    public override Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context) =>
        Task.FromResult(context.UndoPlacement());
}

internal sealed record FleetExpression : ConsoleCommandExpression
{
    public override Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context) =>
        Task.FromResult(context.DescribeFleet());
}

internal sealed record HelpExpression : ConsoleCommandExpression
{
    public override Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context)
    {
        string nl = Environment.NewLine;
        string message =
            $"place <ShipType> <X> <Y> <ShipOrientation>{nl}" +
            $"  Ship types: {string.Join(", ", Enum.GetNames<ShipType>())}{nl}" +
            $"  Orientations: {string.Join(", ", Enum.GetNames<ShipOrientation>())}{nl}" +
            $"fire <ShotStrategyType> <X> <Y> <ShotOrientation>{nl}" +
            $"  Strategies: {string.Join(", ", Enum.GetNames<ShotStrategyType>())}{nl}" +
            $"  Orientations: {string.Join(", ", Enum.GetNames<ShotOrientation>())}{nl}" +
            $"fleet  (report of the ships you have placed){nl}" +
            $"undo, help, exit{nl}" +
            $"Coordinates range from 0 to {context.BoardSize - 1}.{nl}" +
            $"Chain commands with ';', e.g. place Destroyer 0 0 Horizontal; place Submarine 4 0 Vertical{nl}" +
            "Commands run in order and stop at the first one that fails.";
        return Task.FromResult(CommandExecutionResult.Success(message));
    }
}

internal sealed record ExitExpression : ConsoleCommandExpression
{
    public override Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context) =>
        Task.FromResult(new CommandExecutionResult(true, "Closing command console.", ExitRequested: true));
}

internal sealed record SequenceExpression(IReadOnlyList<ConsoleCommandExpression> Statements)
    : ConsoleCommandExpression
{
    public override async Task<CommandExecutionResult> InterpretAsync(IConsoleCommandContext context)
    {
        var lines = new List<string>(Statements.Count);
        for (int index = 0; index < Statements.Count; index++)
        {
            CommandExecutionResult result;
            try
            {
                result = await Statements[index].InterpretAsync(context);
            }
            catch (InterpretationException ex)
            {
                result = CommandExecutionResult.Failure(ex.Message);
            }

            if (!result.Succeeded)
            {
                string location = Statements.Count == 1 ? "Error" : $"Error in command {index + 1}";
                lines.Add($"{location}: {result.Message}");
                return new CommandExecutionResult(false, string.Join(Environment.NewLine, lines));
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                lines.Add(result.Message);
            }

            if (result.ExitRequested)
            {
                return new CommandExecutionResult(true, string.Join(Environment.NewLine, lines), ExitRequested: true);
            }
        }

        return CommandExecutionResult.Success(string.Join(Environment.NewLine, lines));
    }
}
