using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What kind of room a grid cell is. Decides the room's light colour
/// and what happens when the player walks in.
/// </summary>
public enum RoomType
{
    Normal,
    Start,  // player spawns here, never special
    Key,    // yellow - pick up the key
    Exit,   // blue   - leave the level (needs the key)
    Safe,   // green  - the hunter can never enter
    Trap    // red    - slows the player for a few seconds
}

/// <summary>
/// Small helper so colours/brightness for each room type live in one place.
/// </summary>
public static class RoomTypeInfo
{
    public static Color LightColor(RoomType type)
    {
        switch (type)
        {
            case RoomType.Key:  return new Color(1f, 0.82f, 0.2f);
            case RoomType.Exit: return new Color(0.3f, 0.65f, 1f);
            case RoomType.Safe: return new Color(0.25f, 1f, 0.35f);
            case RoomType.Trap: return new Color(1f, 0.12f, 0.08f);
            default:            return new Color(1f, 0.6f, 0.32f); // dim warm bulb
        }
    }

    public static float LightIntensity(RoomType type)
    {
        bool special = type != RoomType.Normal && type != RoomType.Start;
        return (special ? 28f : 16f) * LightScale;
    }

    /// <summary>
    /// URP lights fall off physically (1/d²) so they need bigger numbers than
    /// the old Built-in pipeline. This keeps brightness similar in both.
    /// </summary>
    public static float LightScale =>
        GraphicsSettings.currentRenderPipeline != null ? 1f : 0.3f;
}
