using System;
using System.Collections.Generic;
using System.Linq;
using BattleShip.Shared;

namespace BattleShip.Client;

internal sealed class ConsoleCommandParser
{
    public bool TryParse(
        string input,
        out ConsoleCommandExpression? expression,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(input);

        expression = null;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        try
        {
            expression = new Parser(ConsoleLexer.Tokenize(input)).ParseProgram();
            return true;
        }
        catch (ConsoleSyntaxException ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    private sealed class Parser(IReadOnlyList<Token> tokens)
    {
        private int _position;
        private int _statementNumber;

        private Token Current => tokens[_position];

        public SequenceExpression ParseProgram()
        {
            var statements = new List<ConsoleCommandExpression> { ParseStatement() };
            while (Accept(TokenKind.Separator))
            {
                if (Current.Kind == TokenKind.End)
                {
                    break;
                }

                statements.Add(ParseStatement());
            }

            if (Current.Kind != TokenKind.End)
            {
                throw Error($"expected ';' or the end of the line but found {Describe(Current)}.");
            }

            return new SequenceExpression(statements);
        }

        private ConsoleCommandExpression ParseStatement()
        {
            _statementNumber++;
            var keyword = Expect(TokenKind.Word, "a command (place, fire, fleet, undo, help, exit)");
            return keyword.Text.ToLowerInvariant() switch
            {
                "place" => ParsePlace(),
                "fire" => ParseFire(),
                "fleet" => new FleetExpression(),
                "undo" => new UndoExpression(),
                "help" => new HelpExpression(),
                "exit" => new ExitExpression(),
                _ => throw Error($"unknown command '{keyword.Text}'. Type 'help' for available commands.")
            };
        }

        private PlaceShipExpression ParsePlace() =>
            new(
                ParseName<ShipType>("ship type"),
                ParsePosition(),
                ParseName<ShipOrientation>("ship orientation"));

        private FireShotExpression ParseFire() =>
            new(
                ParseName<ShotStrategyType>("shot strategy"),
                ParsePosition(),
                ParseName<ShotOrientation>("shot orientation"));

        private PositionExpression ParsePosition() => new(ParseNumber("X"), ParseNumber("Y"));

        private NumberExpression ParseNumber(string coordinate) =>
            new(Expect(TokenKind.Number, $"a number for {coordinate}").Text);

        private NameExpression<TEnum> ParseName<TEnum>(string category)
            where TEnum : struct, Enum =>
            new(Expect(TokenKind.Word, $"a {category}").Text, category);

        private Token Expect(TokenKind kind, string description)
        {
            if (Current.Kind != kind)
            {
                throw Error($"expected {description} but found {Describe(Current)}.");
            }

            return tokens[_position++];
        }

        private bool Accept(TokenKind kind)
        {
            if (Current.Kind != kind)
            {
                return false;
            }

            _position++;
            return true;
        }

        private ConsoleSyntaxException Error(string detail) => new($"Command {_statementNumber}: {detail}");

        private static string Describe(Token token) => token.Kind switch
        {
            TokenKind.End => "the end of the line",
            TokenKind.Separator => "';'",
            _ => $"'{token.Text}'"
        };
    }
}

internal enum TokenKind
{
    Word,
    Number,
    Separator,
    End
}

internal readonly record struct Token(TokenKind Kind, string Text);

internal sealed class ConsoleSyntaxException(string message) : Exception(message);

internal static class ConsoleLexer
{
    public static IReadOnlyList<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        int index = 0;
        while (index < input.Length)
        {
            char current = input[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            if (current == ';')
            {
                tokens.Add(new Token(TokenKind.Separator, ";"));
                index++;
                continue;
            }

            int start = index;
            while (index < input.Length && !char.IsWhiteSpace(input[index]) && input[index] != ';')
            {
                index++;
            }

            string text = input[start..index];
            if (text.All(char.IsAsciiDigit))
            {
                tokens.Add(new Token(TokenKind.Number, text));
            }
            else if (text.All(char.IsAsciiLetter))
            {
                tokens.Add(new Token(TokenKind.Word, text));
            }
            else
            {
                throw new ConsoleSyntaxException(
                    $"'{text}' is not a valid word or number (column {start + 1}). Use letters for names and digits for coordinates.");
            }
        }

        tokens.Add(new Token(TokenKind.End, string.Empty));
        return tokens;
    }
}
