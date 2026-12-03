using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns a Maze + room types into actual 3D geometry at runtime:
/// floor tiles, walls with door gaps, corner pillars, coloured lights and props.
/// Also converts between room numbers and world positions.
/// </summary>
public class GridGenerator : MonoBehaviour
{
    [Header("Room layout (world units)")]
    public float roomSize = 8f;
    public float wallHeight = 3.4f;
    public float wallThickness = 0.35f;
    public float doorWidth = 2.8f;

    public Maze Maze { get; private set; }
    public RoomType[] RoomTypes { get; private set; }
    public Vector3 Center => Vector3.zero;
    public float WorldSize => Maze == null ? 20f : Mathf.Max(Maze.Width, Maze.Height) * roomSize;

    private Transform levelRoot;
    private Vector3 origin; // world position of the grid's bottom-left corner

    private Material floorMaterial, wallMaterial, pillarMaterial, darkMaterial;
    private Material keyMaterial, safeMaterial, trapMaterial, exitFrameMaterial;
    private readonly Dictionary<RoomType, Material> tintedFloors = new Dictionary<RoomType, Material>();

    private GameObject keyObject;
    private Light exitLight;

    // ------------------------------------------------------------------ build

    public void Build(Maze maze, RoomType[] types)
    {
        Clear();
        EnsureMaterials();

        Maze = maze;
        RoomTypes = types;
        levelRoot = new GameObject("Level").transform;
        origin = new Vector3(-maze.Width * roomSize / 2f, 0f, -maze.Height * roomSize / 2f);

        for (int room = 0; room < maze.RoomCount; room++)
        {
            BuildFloor(room);
            BuildRoomLight(room);
            BuildRoomProps(room);
        }
        BuildWalls();
        BuildPillars();
        SetExitUnlocked(false);
    }

    public void Clear()
    {
        if (levelRoot != null)
        {
            levelRoot.gameObject.SetActive(false); // turn colliders off right now
            Destroy(levelRoot.gameObject);         // actually removed at end of frame
        }
        levelRoot = null;
        keyObject = null;
        exitLight = null;
    }

    // ------------------------------------------------------- position helpers

    public Vector3 RoomCenter(int room)
    {
        return origin + new Vector3((Maze.X(room) + 0.5f) * roomSize, 0f, (Maze.Y(room) + 0.5f) * roomSize);
    }

    /// <summary>Which room is this world position in? -1 if outside the grid.</summary>
    public int RoomAt(Vector3 position)
    {
        if (Maze == null) return -1;
        int x = Mathf.FloorToInt((position.x - origin.x) / roomSize);
        int y = Mathf.FloorToInt((position.z - origin.z) / roomSize);
        if (x < 0 || y < 0 || x >= Maze.Width || y >= Maze.Height) return -1;
        return Maze.Index(x, y);
    }

    // --------------------------------------------------------- game events

    public void RemoveKey()
    {
        if (keyObject != null) Destroy(keyObject);
        keyObject = null;
    }

    public void SetExitUnlocked(bool unlocked)
    {
        Color c = unlocked ? new Color(0.3f, 0.9f, 1f) : new Color(0.9f, 0.15f, 0.1f);
        MaterialFactory.SetGlow(exitFrameMaterial, c, unlocked ? 3f : 1.2f);
        if (exitLight != null)
            exitLight.intensity = RoomTypeInfo.LightIntensity(RoomType.Exit) * (unlocked ? 1.6f : 0.8f);
    }

    // ---------------------------------------------------------------- floor

    private void BuildFloor(int room)
    {
        CreateBlock("Floor", levelRoot, RoomCenter(room) + Vector3.down * 0.1f,
            new Vector3(roomSize, 0.2f, roomSize), FloorMaterialFor(RoomTypes[room]), true);
    }

    private Material FloorMaterialFor(RoomType type)
    {
        if (type == RoomType.Normal || type == RoomType.Start) return floorMaterial;
        if (!tintedFloors.TryGetValue(type, out Material m))
        {
            m = new Material(floorMaterial) { name = "Floor_" + type };
            m.color = Color.Lerp(Color.white, RoomTypeInfo.LightColor(type), 0.45f);
            tintedFloors[type] = m;
        }
        return m;
    }

    // ---------------------------------------------------------------- walls

    private void BuildWalls()
    {
        int w = Maze.Width, h = Maze.Height;
        float half = roomSize / 2f;

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int room = Maze.Index(x, y);
            Vector3 c = RoomCenter(room);

            // East wall (internal ones may have a door, the outer edge never does)
            bool eastDoor = x < w - 1 && Maze.HasDoor(room, Maze.Index(x + 1, y));
            BuildWall(c + new Vector3(half, 0, 0), false, eastDoor);

            // North wall
            bool northDoor = y < h - 1 && Maze.HasDoor(room, Maze.Index(x, y + 1));
            BuildWall(c + new Vector3(0, 0, half), true, northDoor);

            // Outer west / south edges
            if (x == 0) BuildWall(c + new Vector3(-half, 0, 0), false, false);
            if (y == 0) BuildWall(c + new Vector3(0, 0, -half), true, false);
        }
    }

    /// <summary>
    /// One wall between two pillars. With a door it becomes two shorter pieces
    /// with a gap in the middle. The gap is centred, so the straight line between
    /// two room centres goes exactly through it (the hunter relies on this).
    /// </summary>
    private void BuildWall(Vector3 mid, bool alongX, bool hasDoor)
    {
        float length = roomSize - wallThickness; // pillars fill the corners
        Vector3 axis = alongX ? Vector3.right : Vector3.forward;

        if (!hasDoor)
        {
            PlaceWallSegment(mid, alongX, length);
            return;
        }

        float segment = (length - doorWidth) / 2f;
        float offset = doorWidth / 2f + segment / 2f;
        PlaceWallSegment(mid + axis * offset, alongX, segment);
        PlaceWallSegment(mid - axis * offset, alongX, segment);

        // dark threshold strip in the doorway
        Vector3 size = alongX ? new Vector3(doorWidth, 0.02f, wallThickness) : new Vector3(wallThickness, 0.02f, doorWidth);
        CreateBlock("Threshold", levelRoot, mid + Vector3.up * 0.01f, size, darkMaterial, false);
    }

    private void PlaceWallSegment(Vector3 mid, bool alongX, float length)
    {
        Vector3 size = alongX
            ? new Vector3(length, wallHeight, wallThickness)
            : new Vector3(wallThickness, wallHeight, length);
        CreateBlock("Wall", levelRoot, mid + Vector3.up * wallHeight / 2f, size, wallMaterial, true);
    }

    private void BuildPillars()
    {
        float h = wallHeight + 0.1f;
        float t = wallThickness + 0.06f;
        for (int i = 0; i <= Maze.Width; i++)
        for (int j = 0; j <= Maze.Height; j++)
        {
            Vector3 p = origin + new Vector3(i * roomSize, h / 2f, j * roomSize);
            CreateBlock("Pillar", levelRoot, p, new Vector3(t, h, t), pillarMaterial, true);
        }
    }

    // --------------------------------------------------------------- lights

    private void BuildRoomLight(int room)
    {
        RoomType type = RoomTypes[room];
        var go = new GameObject("Light_" + type);
        go.transform.SetParent(levelRoot, false);
        // High up and slightly toward the camera: lights the floor and the
        // characters' faces without blowing them out when they stand below it.
        go.transform.position = RoomCenter(room) + new Vector3(0f, 5.5f, -1.6f);

        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = RoomTypeInfo.LightColor(type);
        light.intensity = RoomTypeInfo.LightIntensity(type);
        light.range = roomSize * 1.35f;
        light.shadows = LightShadows.None; // cheap for WebGL

        if (type == RoomType.Normal || type == RoomType.Start || type == RoomType.Trap)
            go.AddComponent<LightFlicker>(); // horror flicker
        if (type == RoomType.Exit) exitLight = light;
    }

    // ---------------------------------------------------------------- props

    private void BuildRoomProps(int room)
    {
        Vector3 c = RoomCenter(room);
        switch (RoomTypes[room])
        {
            case RoomType.Key:  BuildKey(c); break;
            case RoomType.Exit: BuildExitDoor(c); break;
            case RoomType.Safe: BuildSafeCircle(c); break;
            case RoomType.Trap: BuildTrapSpikes(c); break;
        }
    }

    private void BuildKey(Vector3 c)
    {
        keyObject = new GameObject("Key");
        keyObject.transform.SetParent(levelRoot, false);
        keyObject.transform.position = c + Vector3.up * 1.6f;
        keyObject.transform.localScale = Vector3.one * 1.7f;
        Transform k = keyObject.transform;

        // ring
        GameObject ring = CreatePrimitive(PrimitiveType.Cylinder, "Ring", k, Vector3.zero, new Vector3(0.45f, 0.04f, 0.45f), keyMaterial);
        ring.transform.localPosition = new Vector3(0, 0.3f, 0);
        ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
        // shaft + teeth
        CreatePrimitive(PrimitiveType.Cube, "Shaft", k, new Vector3(0, -0.15f, 0), new Vector3(0.1f, 0.55f, 0.08f), keyMaterial);
        CreatePrimitive(PrimitiveType.Cube, "Tooth1", k, new Vector3(0.1f, -0.35f, 0), new Vector3(0.2f, 0.07f, 0.08f), keyMaterial);
        CreatePrimitive(PrimitiveType.Cube, "Tooth2", k, new Vector3(0.08f, -0.2f, 0), new Vector3(0.15f, 0.07f, 0.08f), keyMaterial);

        keyObject.AddComponent<Spinner>();
    }

    private void BuildExitDoor(Vector3 c)
    {
        var door = new GameObject("ExitDoor").transform;
        door.SetParent(levelRoot, false);
        door.position = c;
        CreatePrimitive(PrimitiveType.Cube, "PostL", door, new Vector3(-0.75f, 1.1f, 0), new Vector3(0.15f, 2.2f, 0.15f), exitFrameMaterial);
        CreatePrimitive(PrimitiveType.Cube, "PostR", door, new Vector3(0.75f, 1.1f, 0), new Vector3(0.15f, 2.2f, 0.15f), exitFrameMaterial);
        CreatePrimitive(PrimitiveType.Cube, "Lintel", door, new Vector3(0, 2.2f, 0), new Vector3(1.65f, 0.15f, 0.15f), exitFrameMaterial);
        CreatePrimitive(PrimitiveType.Cube, "Portal", door, new Vector3(0, 1.08f, 0), new Vector3(1.35f, 2.15f, 0.04f), darkMaterial);
    }

    private void BuildSafeCircle(Vector3 c)
    {
        CreatePrimitive(PrimitiveType.Cylinder, "SafeRing", levelRoot, c + Vector3.up * 0.01f, new Vector3(2.4f, 0.01f, 2.4f), safeMaterial);
        CreatePrimitive(PrimitiveType.Cylinder, "SafeInner", levelRoot, c + Vector3.up * 0.02f, new Vector3(2.1f, 0.01f, 2.1f), darkMaterial);
    }

    private void BuildTrapSpikes(Vector3 c)
    {
        float spread = roomSize * 0.32f;
        for (int i = 0; i < 7; i++)
        {
            Vector3 p = c + new Vector3(Random.Range(-spread, spread), 0.12f, Random.Range(-spread, spread));
            GameObject spike = CreatePrimitive(PrimitiveType.Cube, "Spike", levelRoot, p, Vector3.one * 0.28f, trapMaterial);
            spike.transform.rotation = Quaternion.Euler(45f, Random.Range(0f, 360f), 45f);
        }
    }

    // -------------------------------------------------------------- helpers

    private GameObject CreateBlock(string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// <summary>Decoration piece: positioned in the parent's local space, no collider.</summary>
    private GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    private void EnsureMaterials()
    {
        if (floorMaterial != null) return;

        floorMaterial = MaterialFactory.Solid(Color.white, 0.25f);
        floorMaterial.name = "WoodFloor";
        floorMaterial.mainTexture = WoodTexture.Create(new Color(0.45f, 0.29f, 0.17f), new Color(0.2f, 0.12f, 0.06f), 6, 11);

        wallMaterial = MaterialFactory.Solid(Color.white, 0.15f);
        wallMaterial.name = "WoodWall";
        wallMaterial.mainTexture = WoodTexture.Create(new Color(0.32f, 0.2f, 0.12f), new Color(0.12f, 0.07f, 0.04f), 4, 23);

        pillarMaterial = MaterialFactory.Solid(new Color(0.13f, 0.08f, 0.05f), 0.2f);
        darkMaterial = MaterialFactory.Solid(new Color(0.03f, 0.025f, 0.02f), 0.1f);
        keyMaterial = MaterialFactory.Glow(new Color(1f, 0.8f, 0.15f), 2f);
        safeMaterial = MaterialFactory.Glow(new Color(0.2f, 1f, 0.35f), 2f);
        trapMaterial = MaterialFactory.Glow(new Color(0.5f, 0.03f, 0.02f), 0.6f);
        exitFrameMaterial = MaterialFactory.Glow(new Color(0.9f, 0.15f, 0.1f), 1.2f);
    }
}

/// <summary>
/// Makes materials in code. It copies the URP Lit materials in Assets/Resources
/// (always included in builds), or the project's default material if they are missing.
/// </summary>
public static class MaterialFactory
{
    private static Material defaultMaterial;

    public static Material Default
    {
        get
        {
            if (defaultMaterial == null)
            {
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                defaultMaterial = temp.GetComponent<Renderer>().sharedMaterial;
                Object.DestroyImmediate(temp);
            }
            return defaultMaterial;
        }
    }

    // URP Lit materials shipped in Assets/Resources. Needed in player builds:
    // there, CreatePrimitive gets the Built-in "Default-Material", which URP draws magenta.
    private static Material litBase, glowBase;
    private static bool resourcesLoaded;

    private static void LoadResources()
    {
        if (resourcesLoaded) return;
        resourcesLoaded = true;
        litBase = Resources.Load<Material>("RoomHunterLit");
        glowBase = Resources.Load<Material>("RoomHunterLitGlow");
    }

    public static Material Solid(Color color, float smoothness) => Make(color, smoothness, false);

    private static Material Make(Color color, float smoothness, bool glow)
    {
        LoadResources();
        Material source = glow ? (glowBase != null ? glowBase : litBase) : litBase;
        var m = new Material(source != null ? source : Default);
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness); // URP
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness); // Built-in
        return m;
    }

    public static Material Glow(Color color, float strength)
    {
        Material m = Make(color, 0.5f, true);
        SetGlow(m, color, strength);
        return m;
    }

    public static void SetGlow(Material m, Color color, float strength)
    {
        if (m == null) return;
        m.color = color;
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * strength);
    }
}

/// <summary>Procedural wooden-plank texture, so no image files are needed.</summary>
public static class WoodTexture
{
    public static Texture2D Create(Color light, Color dark, int planks, int seed)
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var pixels = new Color[size * size];
        var rng = new System.Random(seed);

        float plankWidth = size / (float)planks;
        var shade = new float[planks];
        var offset = new float[planks];
        var joint = new int[planks];
        for (int i = 0; i < planks; i++)
        {
            shade[i] = 0.8f + (float)rng.NextDouble() * 0.35f;
            offset[i] = (float)rng.NextDouble() * 100f;
            joint[i] = rng.Next(size);
        }

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int p = Mathf.Min(planks - 1, (int)(x / plankWidth));
            float local = x - p * plankWidth;

            // long stretched noise = wood grain
            float grain = Mathf.PerlinNoise(x * 0.09f + offset[p], y * 0.012f + offset[p]);
            float fine = Mathf.PerlinNoise(x * 0.6f + offset[p], y * 0.05f);
            Color c = Color.Lerp(dark, light, grain * 0.75f + fine * 0.25f) * shade[p];

            if (local < 1.5f) c *= 0.3f;                    // gap between planks
            if (Mathf.Abs(y - joint[p]) < 1) c *= 0.4f;     // plank end joint
            c.a = 1f;
            pixels[y * size + x] = c;
        }

        tex.SetPixels(pixels);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;
        tex.Apply(true);
        return tex;
    }
}
