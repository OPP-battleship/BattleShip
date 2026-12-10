namespace BattleShip.Shared;

public sealed class Level2Factory : LevelFactory
{
    public override string LevelId => "Level2";

    public override IReadOnlyList<Obstacle> GetObstacles(BoardLayout boardLayout) =>
        PlaceObstacles(
            boardLayout,
            CreateIsland,
            position => new LargeObstacle(position),
            position => new WideObstacle(position, (WideObstacleOrientation)Random.Shared.Next(2)));

    public override IReadOnlyList<PowerUp> GetPowerUps(BoardLayout boardLayout, GridModel grid) =>
        PlacePowerUps(
            boardLayout,
            grid,
            position => new ShotAreaUp(position),
            position => new ShotAreaUp(position),
            position => new FreeShot(position));

    public override PowerUp CreatePowerUp(PowerUpType type, GridPosition position) =>
        type switch
        {
            PowerUpType.ShotAreaUp => new ShotAreaUp(position),
            PowerUpType.FreeShot => new FreeShot(position),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Power-up is not available in Level 2.")
        };

    private static CompositeObstacle CreateIsland(GridPosition position) =>
        new(
            position,
            [
                new LargeObstacle(position),
                new SmallObstacle(new GridPosition(position.X + 2, position.Y + 1))
            ]);
}