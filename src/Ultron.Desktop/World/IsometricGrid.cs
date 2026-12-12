using Godot;

namespace Ultron.Desktop.World;

/// <summary>
/// Shared 2:1 dimetric grid transforms for the isometric city.
/// A logical cell is 128×64 world units; cell coordinates refer to tile centres.
/// </summary>
public static class IsometricGrid
{
    public const float TileWidth = 128f;
    public const float TileHeight = 64f;
    private const float HalfWidth = TileWidth / 2f;
    private const float HalfHeight = TileHeight / 2f;

    /// <summary>Maps a logical cell to the centre of its diamond in world space.</summary>
    public static Vector2 CellToWorld(Vector2I cell, Vector2 origin = default) =>
        origin + new Vector2(
            (cell.X - cell.Y) * HalfWidth,
            (cell.X + cell.Y) * HalfHeight);

    /// <summary>
    /// Maps a world position to the nearest logical cell.
    /// The optional origin must match the origin used by CellToWorld.
    /// </summary>
    public static Vector2I WorldToCell(Vector2 world, Vector2 origin = default)
    {
        var local = world - origin;
        var x = (local.X / HalfWidth + local.Y / HalfHeight) / 2f;
        var y = (local.Y / HalfHeight - local.X / HalfWidth) / 2f;
        return new Vector2I(Mathf.RoundToInt(x), Mathf.RoundToInt(y));
    }

    /// <summary>Returns the four corners of a cell diamond, clockwise from the top.</summary>
    public static Vector2[] GetDiamondCorners(Vector2I cell, Vector2 origin = default)
    {
        var centre = CellToWorld(cell, origin);
        return
        [
            centre + new Vector2(0, -HalfHeight),
            centre + new Vector2(HalfWidth, 0),
            centre + new Vector2(0, HalfHeight),
            centre + new Vector2(-HalfWidth, 0)
        ];
    }
}
