namespace BattleShip.Shared;

public sealed class Level1Factory : LevelFactory
{
    public override string LevelId => "Level1";

    public override IReadOnlyList<Obstacle> GetObstacles(BoardLayout boardLayout) =>
        PlaceObstacles(
            boardLayout,
            CreateRockCluster,
            position => new SmallObstacle(position),
            position => new SmallObstacle(position),
            position => new WideObstacle(position, (WideObstacleOrientation)Random.Shared.Next(2)));

    public override IReadOnlyList<PowerUp> GetPowerUps(BoardLayout boardLayout, GridModel grid) =>
        PlacePowerUps(
            boardLayout,
            grid,
            position => new ExtraTurn(position),
            position => new FreeShot(position));

    public override PowerUp CreatePowerUp(PowerUpType type, GridPosition position) =>
        type switch
        {
            PowerUpType.ExtraTurn => new ExtraTurn(position),
            PowerUpType.FreeShot => new FreeShot(position),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Power-up is not available in Level 1.")
        };

    private static CompositeObstacle CreateRockCluster(GridPosition position) =>
        new(
            position,
            [
                new SmallObstacle(position),
                new SmallObstacle(new GridPosition(position.X + 1, position.Y)),
                new SmallObstacle(new GridPosition(position.X, position.Y + 1))
            ]);
}