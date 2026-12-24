using Microsoft.Xna.Framework;
using Mikew.NestCore.Framework.Random;
using StardewValley;

namespace EggsInWild.Application.Spawning;

public interface ITileFinder
{
    Vector2? FindTile(GameLocation location, SpawnJob job, IRandomProvider random, int maxAttempts, out TileSearchStats stats);
}
