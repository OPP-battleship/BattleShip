# Interpreter pattern: the command console

The command console (Console button in the game window) accepts typed commands such as

```
place Destroyer 0 0 Horizontal; place Submarine 4 0 Vertical
fire Single 3 4 Horizontal; fire Single 5 5 Horizontal
```

The input is a small language. The Interpreter pattern gives each rule of its grammar its own
class, builds a tree of those classes from the text, and then runs the program by calling
`Interpret` on the root of the tree.

Code: `BattleShip.Client/Commands/ConsoleExpressions.cs` (the tree) and
`BattleShip.Client/Commands/ConsoleCommandParser.cs` (builds the tree).

## 1. Grammar: how the parser knows what to parse

```
program         ::= statement { ';' statement } [ ';' ]
statement       ::= place | fire | undo | help | exit
place           ::= 'place' shipType position shipOrientation
fire            ::= 'fire' shotStrategy position shotOrientation
undo            ::= 'undo'
help            ::= 'help'
exit            ::= 'exit'
position        ::= number number
shipType        ::= word            e.g. Destroyer
shipOrientation ::= word            Horizontal | Vertical
shotStrategy    ::= word            e.g. Single
shotOrientation ::= word
number          ::= digit { digit }
word            ::= letter { letter }
```

| Grammar rule | Expression class | Kind |
|---|---|---|
| `program` | `SequenceExpression` | non-terminal (list of statements) |
| `place` | `PlaceShipExpression` | non-terminal (ship type + position + orientation) |
| `fire` | `FireShotExpression` | non-terminal (strategy + position + orientation) |
| `position` | `PositionExpression` | non-terminal (X + Y) |
| `number` | `NumberExpression` | terminal (operand) |
| `word` | `NameExpression<TEnum>` | terminal (operand) |
| `undo`, `help`, `exit` | `UndoExpression`, `HelpExpression`, `ExitExpression` | terminal (single keyword) |

## 2. Class diagram

```mermaid
classDiagram
    direction TB

    class ConsoleCommandParser {
        +TryParse(input, out expression, out error) bool
    }
    class ConsoleLexer {
        +Tokenize(input) Token[]
    }
    class IConsoleCommandContext {
        <<interface>>
        +BoardSize int
        +PlaceShip(placement) CommandExecutionResult
        +UndoPlacement() CommandExecutionResult
        +FireShotAsync(strategy, origin, orientation) CommandExecutionResult
    }
    class MainWindow

    class ConsoleCommandExpression {
        <<abstract>>
        +InterpretAsync(context) CommandExecutionResult
    }
    class SequenceExpression {
        +Statements : ConsoleCommandExpression[]
    }
    class PlaceShipExpression
    class FireShotExpression
    class UndoExpression
    class HelpExpression
    class ExitExpression

    class IValueExpression~T~ {
        <<interface>>
        +Interpret(context) T
    }
    class PositionExpression {
        +X : IValueExpression~int~
        +Y : IValueExpression~int~
    }
    class NumberExpression {
        +Token : string
    }
    class NameExpression~TEnum~ {
        +Token : string
    }

    ConsoleCommandParser ..> ConsoleLexer : tokens
    ConsoleCommandParser ..> ConsoleCommandExpression : builds tree
    MainWindow ..|> IConsoleCommandContext
    MainWindow ..> ConsoleCommandParser : parses input
    ConsoleCommandExpression ..> IConsoleCommandContext : interprets in

    ConsoleCommandExpression <|-- SequenceExpression
    ConsoleCommandExpression <|-- PlaceShipExpression
    ConsoleCommandExpression <|-- FireShotExpression
    ConsoleCommandExpression <|-- UndoExpression
    ConsoleCommandExpression <|-- HelpExpression
    ConsoleCommandExpression <|-- ExitExpression
    SequenceExpression o-- "1..*" ConsoleCommandExpression : statements

    IValueExpression <|.. PositionExpression
    IValueExpression <|.. NumberExpression
    IValueExpression <|.. NameExpression
    PositionExpression o-- "2" NumberExpression : X, Y
    PlaceShipExpression o-- NameExpression : ship type, orientation
    PlaceShipExpression o-- PositionExpression : position
    FireShotExpression o-- NameExpression : strategy, orientation
    FireShotExpression o-- PositionExpression : origin
```

Roles in the pattern:

- **AbstractExpression:** `ConsoleCommandExpression` (statements) and `IValueExpression<T>` (operands).
- **TerminalExpression:** `NumberExpression` and `NameExpression<TEnum>`. These are the operands: each one
  turns a single token into a value (`"3"` → `3`, `"Destroyer"` → `ShipType.Destroyer`).
  `UndoExpression`, `HelpExpression` and `ExitExpression` are single-keyword terminals.
- **NonterminalExpression:** `SequenceExpression`, `PlaceShipExpression`, `FireShotExpression`,
  `PositionExpression`. They hold child expressions and interpret by interpreting their children first.
- **Context:** `IConsoleCommandContext`, implemented by `MainWindow`. It gives the board size and carries
  out the game actions.
- **Client:** `ConsoleCommandParser`. It builds the tree from text, following the grammar.

## 3. Example: one input, one tree

Input:

```
place Destroyer 0 0 Horizontal; fire Single 3 4 Horizontal
```

The lexer produces the tokens:

```
word(place) word(Destroyer) number(0) number(0) word(Horizontal) ';'
word(fire)  word(Single)    number(3) number(4) word(Horizontal) END
```

The parser builds this tree:

```mermaid
graph TD
    S["SequenceExpression"] --> P["PlaceShipExpression"]
    S --> F["FireShotExpression"]

    P --> P1["NameExpression&lt;ShipType&gt; 'Destroyer'"]
    P --> P2["PositionExpression"]
    P --> P3["NameExpression&lt;ShipOrientation&gt; 'Horizontal'"]
    P2 --> P2x["NumberExpression '0'"]
    P2 --> P2y["NumberExpression '0'"]

    F --> F1["NameExpression&lt;ShotStrategyType&gt; 'Single'"]
    F --> F2["PositionExpression"]
    F --> F3["NameExpression&lt;ShotOrientation&gt; 'Horizontal'"]
    F2 --> F2x["NumberExpression '3'"]
    F2 --> F2y["NumberExpression '4'"]
```

## 4. What happens when the user presses Enter

```mermaid
sequenceDiagram
    actor User
    participant MW as MainWindow (Context)
    participant Parser as ConsoleCommandParser
    participant Seq as SequenceExpression
    participant Place as PlaceShipExpression
    participant Pos as PositionExpression
    participant Num as NumberExpression
    participant Name as NameExpression

    User->>MW: "place Destroyer 0 0 Horizontal; fire ..."
    MW->>Parser: TryParse(input)
    Parser-->>MW: tree (or a syntax error, e.g. "Command 2: expected a number for Y")
    MW->>Seq: InterpretAsync(context = MainWindow)
    loop each statement, in order
        Seq->>Place: InterpretAsync(context)
        Place->>Name: Interpret(context)
        Name-->>Place: ShipType.Destroyer
        Place->>Pos: Interpret(context)
        Pos->>Num: Interpret(context)
        Num-->>Pos: 0
        Pos->>Num: Interpret(context)
        Num-->>Pos: 0
        Pos-->>Place: GridPosition(0, 0) (checked against context.BoardSize)
        Place->>Name: Interpret(context)
        Name-->>Place: ShipOrientation.Horizontal
        Place->>MW: PlaceShip(placement)
        MW-->>Place: CommandExecutionResult
        Place-->>Seq: result
        Note over Seq: stops at the first failed statement or at 'exit'
    end
    Seq-->>MW: combined result
    MW->>User: prints messages in the console
```

### Two kinds of errors

- **Syntax errors** are found by the parser before anything runs: a missing number, an unknown command,
  a stray symbol. Nothing is executed.
- **Meaning errors** are found while interpreting: an unknown ship type name, a coordinate off the board,
  or a move the game does not allow (ship does not fit, not your turn). Statements run in order, so
  earlier statements in the sequence stay applied. Use `undo` to take back a placement.
