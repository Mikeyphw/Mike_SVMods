namespace EggsInWild.Application.Spawning;

/// <summary>
/// Per-search counters used for diagnosis (and histogram aggregation).
/// </summary>
public sealed record TileSearchStats(
    int Attempts,
    int RejectedOutOfBounds,
    int RejectedExcludedRect,
    int RejectedTerrain,
    int RejectedWater,
    int RejectedOccupied,
    int RejectedImpassable);
