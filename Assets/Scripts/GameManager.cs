using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum GameState { Ready, Playing, Won, Lost }

/// <summary>
/// The "brain" of the game. Put this ONE script on an empty GameObject.
/// It builds each level, spawns the player and hunter, reacts to rooms,
/// and handles win / lose / next level.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Characters (drag from the Project window - optional, capsules are used if empty)")]
    public GameObject playerModel;
    public RuntimeAnimatorController playerAnimator;
    public GameObject hunterModel;
    public RuntimeAnimatorController hunterAnimator;
    public float characterHeight = 1.8f;
    [Tooltip("Makes both characters bigger on screen. 1 = normal human size.")]
    public float characterSize = 1.7f;

    [Header("Phone controls")]
    [Tooltip("Tick to test the on-screen joystick in the Unity editor with your mouse.")]
    public bool touchControlsInEditor = false;

    [Header("Maze")]
    public int gridWidth = 4;
    public int gridHeight = 4;
    [Tooltip("0 = new random layout every run. Any other number = repeatable layouts.")]
    public int seed = 0;

    [Header("Difficulty")]
    public float playerSpeed = 4.5f;
    public float hunterBaseSpeed = 2.6f;
    public float hunterSpeedPerLevel = 0.4f;
    public float hunterMaxSpeed = 6f;
    public float hunterThinkInterval = 2f;
    public float thinkIntervalDropPerLevel = 0.15f;
    public float minThinkInterval = 0.9f;
    public float hunterStartDelay = 2.5f;
    public float trapSlowSeconds = 3f;

    public GameState State { get; private set; }

    private GridGenerator grid;
    private UIManager ui;
    private CameraRig cameraRig;
    private PlayerController player;
    private HunterAI hunter;

    private Maze maze;
    private RoomType[] roomTypes;
    private System.Random rng;
    private int level = 1;
    private int playerRoom = -1;
    private int safeRoom = -1;
    private bool hasKey;

    // ------------------------------------------------------------ lifecycle

    private void Awake()
    {
        grid = GetOrAdd<GridGenerator>();
        ui = GetOrAdd<UIManager>();
        SetupCameraAndLighting();

        int s = seed != 0 ? seed : System.Environment.TickCount;
        rng = new System.Random(s);
        Debug.Log("[RoomHunter] seed = " + s);
    }

    private void Start()
    {
        // Phones (including phone browsers) get the on-screen joystick
        bool touch = Application.isMobilePlatform || (Application.isEditor && touchControlsInEditor);
        ui.Build(touch);
        LoadLevel(1);
        ui.ShowPanel("ROOM HUNTER",
            "Find the yellow KEY, then reach the blue EXIT.\nDon't let the hunter into your room. It can't enter the green SAFE room.",
            "PLAY", BeginLevel);
    }

    private void Update()
    {
        if (State != GameState.Playing) return;

        // Did the player walk into a new room?
        int room = grid.RoomAt(player.transform.position);
        if (room >= 0 && room != playerRoom)
        {
            playerRoom = room;
            OnPlayerEnteredRoom(room);
            if (State != GameState.Playing) return;
        }

        // Same room as the hunter = caught (unless safe)
        int hunterRoom = grid.RoomAt(hunter.transform.position);
        if (hunterRoom == playerRoom && playerRoom != safeRoom)
            StartCoroutine(CaughtSequence());
    }

    // ------------------------------------------------------------- levels

    private void LoadLevel(int newLevel)
    {
        StopAllCoroutines();
        level = newLevel;
        hasKey = false;
        playerRoom = -1;

        if (player != null) { player.gameObject.SetActive(false); Destroy(player.gameObject); }
        if (hunter != null) { hunter.gameObject.SetActive(false); Destroy(hunter.gameObject); }

        // 1) Maze (DFS) + 2-4 extra doors for loops
        maze = MazeGenerator.Generate(gridWidth, gridHeight, rng.Next(2, 5), rng);

        // 2) Player starts in a random corner (more variety between games)
        int startRoom = PickRandomCorner();

        // 3) Random special rooms
        roomTypes = AssignRoomTypes(maze, startRoom);

        // 4) Fairness: start and safe rooms are never dead ends
        MazeGenerator.EnsureMinDoors(maze, startRoom, 2, rng);
        if (safeRoom >= 0) MazeGenerator.EnsureMinDoors(maze, safeRoom, 2, rng);

        // 5) Geometry, lights, props
        grid.Build(maze, roomTypes);

        // 6) Characters
        player = SpawnPlayer(grid.RoomCenter(startRoom));
        hunter = SpawnHunter(ChooseHunterSpawn(startRoom));

        cameraRig.Setup(player.transform, hunter.transform, grid.WorldSize);

        player.ControlEnabled = false;
        hunter.Activate(false);
        State = GameState.Ready;

        ui.SetLevel(level);
        ui.SetKey(false);
        ui.HidePanel();
    }

    private void BeginLevel()
    {
        ui.HidePanel();
        player.ControlEnabled = true;
        hunter.Activate(true);
        State = GameState.Playing;
        ui.ShowMessage(level == 1 ? "Find the key..." : "Level " + level + " - the hunter is faster.", 3f);
    }

    private int PickRandomCorner()
    {
        int w = gridWidth, h = gridHeight;
        int[] corners = { 0, w - 1, (h - 1) * w, h * w - 1 };
        return corners[rng.Next(corners.Length)];
    }

    private RoomType[] AssignRoomTypes(Maze m, int startRoom)
    {
        var types = new RoomType[m.RoomCount];
        types[startRoom] = RoomType.Start;

        // Every room except the start, in random order
        var candidates = new List<int>();
        for (int r = 0; r < m.RoomCount; r++)
            if (r != startRoom) candidates.Add(r);
        MazeGenerator.Shuffle(candidates, rng);

        RoomType[] specials = { RoomType.Key, RoomType.Exit, RoomType.Safe, RoomType.Trap, RoomType.Trap };
        safeRoom = -1;
        for (int i = 0; i < specials.Length && i < candidates.Count; i++)
        {
            types[candidates[i]] = specials[i];
            if (specials[i] == RoomType.Safe) safeRoom = candidates[i];
        }
        return types;
    }

    /// <summary>
    /// Hunter starts far from the player in BOTH senses:
    /// far on the grid (not just behind a wall) and many doors away (BFS distance).
    /// Score = doors away * 2 + grid distance; rooms too close on the grid are skipped.
    /// </summary>
    private int ChooseHunterSpawn(int startRoom)
    {
        int minGridDistance = (gridWidth + gridHeight) / 2; // 4 on a 4x4 grid
        int best = -1, bestScore = -1;

        for (int r = 0; r < maze.RoomCount; r++)
        {
            if (r == startRoom || r == safeRoom) continue;

            int gridDistance = Mathf.Abs(maze.X(r) - maze.X(startRoom)) + Mathf.Abs(maze.Y(r) - maze.Y(startRoom));
            if (gridDistance < minGridDistance) continue;

            List<int> path = HunterAI.FindPath(maze, startRoom, r, safeRoom);
            if (path == null) continue; // hunter could never reach the player from there

            int score = (path.Count - 1) * 2 + gridDistance;
            if (score > bestScore) { bestScore = score; best = r; }
        }
        if (best >= 0) return best;

        // Fallback: the opposite corner (or any room that isn't start/safe)
        int opposite = maze.Index(gridWidth - 1 - maze.X(startRoom), gridHeight - 1 - maze.Y(startRoom));
        if (opposite != safeRoom) return opposite;
        for (int r = 0; r < maze.RoomCount; r++)
            if (r != startRoom && r != safeRoom) return r;
        return opposite;
    }

    // ------------------------------------------------------------- rooms

    private void OnPlayerEnteredRoom(int room)
    {
        switch (roomTypes[room])
        {
            case RoomType.Key:
                if (!hasKey)
                {
                    hasKey = true;
                    grid.RemoveKey();
                    grid.SetExitUnlocked(true);
                    ui.SetKey(true);
                    ui.ShowMessage("You found the KEY! Now get to the blue EXIT.", 3f);
                }
                break;

            case RoomType.Exit:
                if (hasKey) WinLevel();
                else ui.ShowMessage("The exit is locked. Find the yellow key first.", 2.5f);
                break;

            case RoomType.Safe:
                ui.ShowMessage("SAFE ROOM - the hunter can't get in here.", 2f);
                break;

            case RoomType.Trap:
                player.ApplySlow(trapSlowSeconds);
                ui.ShowMessage("TRAP! You're slowed for " + trapSlowSeconds + " seconds.", 2f);
                break;
        }
    }

    private void WinLevel()
    {
        State = GameState.Won;
        player.ControlEnabled = false;
        hunter.Activate(false);
        ui.ShowPanel("ESCAPED!", "Level " + level + " cleared.\nThe hunter gets faster...", "NEXT LEVEL", () =>
        {
            LoadLevel(level + 1);
            BeginLevel();
        });
    }

    private IEnumerator CaughtSequence()
    {
        State = GameState.Lost;
        player.ControlEnabled = false;
        hunter.Activate(false);

        // Player turns to face the hunter
        Vector3 toHunter = hunter.transform.position - player.transform.position;
        toHunter.y = 0f;
        if (toHunter.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(toHunter);

        // Hunter lunges to arm's length, then attacks
        Vector3 from = hunter.transform.position;
        Vector3 dir = toHunter.sqrMagnitude > 0.01f ? -toHunter.normalized : Vector3.forward;
        Vector3 to = player.transform.position + dir * 0.9f * characterSize;
        to.y = from.y;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            hunter.transform.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
        hunter.transform.position = to;
        hunter.PlayCatch(player.transform.position);

        yield return new WaitForSeconds(1.6f);

        ui.ShowPanel("CAUGHT!", "The hunter got you on level " + level + ".", "RESTART", () =>
        {
            LoadLevel(1);
            BeginLevel();
        });
    }

    // ------------------------------------------------------------ spawning

    private PlayerController SpawnPlayer(Vector3 position)
    {
        var root = new GameObject("Player");
        root.transform.position = position + Vector3.up * 0.05f;

        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f * characterSize;
        cc.radius = 0.3f * characterSize;
        cc.center = new Vector3(0f, 0.9f * characterSize, 0f);
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.03f;
        cc.minMoveDistance = 0f;

        var pc = root.AddComponent<PlayerController>();
        pc.runSpeed = playerSpeed * WorldScale;
        pc.SetAnimator(AttachModel(root.transform, playerModel, playerAnimator, new Color(0.3f, 0.55f, 1f)));

        // Small warm lantern so the player is always visible in the dark
        AddPointLight(root.transform, "Lantern", new Vector3(0f, 5f, 0f), new Color(1f, 0.85f, 0.65f), 4.5f, 7.5f);
        return pc;
    }

    private HunterAI SpawnHunter(int room)
    {
        var root = new GameObject("Hunter");
        var ai = root.AddComponent<HunterAI>();
        ai.SetAnimator(AttachModel(root.transform, hunterModel, hunterAnimator, new Color(0.55f, 0.04f, 0.04f)));

        // Creepy red glow around the hunter
        AddPointLight(root.transform, "EvilGlow", new Vector3(0f, 4.5f, 0f), new Color(1f, 0.12f, 0.06f), 2.8f, 6f);

        float speed = Mathf.Min(hunterMaxSpeed, hunterBaseSpeed + hunterSpeedPerLevel * (level - 1)) * WorldScale;
        float interval = Mathf.Max(minThinkInterval, hunterThinkInterval - thinkIntervalDropPerLevel * (level - 1));
        ai.Init(maze, grid, player.transform, room, safeRoom, speed, interval, hunterStartDelay);
        return ai;
    }

    /// <summary>
    /// Puts the Mixamo model under the root object and hooks up its Animator.
    /// If no model is assigned, builds a capsule so the game still works.
    /// </summary>
    private Animator AttachModel(Transform root, GameObject modelPrefab, RuntimeAnimatorController controller, Color fallbackColor)
    {
        if (modelPrefab == null)
        {
            BuildFallbackBody(root, fallbackColor);
            return null;
        }

        GameObject model = Instantiate(modelPrefab, root);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        NormalizeHeight(model);
        model.transform.localScale *= characterSize;

        foreach (Collider c in model.GetComponentsInChildren<Collider>()) DestroyImmediate(c);

        Animator animator = model.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false; // code moves the character, not the animation
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (controller != null) animator.runtimeAnimatorController = controller;
        }
        return animator;
    }

    /// <summary>Rescales a model only if its import scale is clearly wrong.</summary>
    private void NormalizeHeight(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        float h = b.size.y;
        if (h < 0.01f) return;
        if (Mathf.Abs(h - characterHeight) / characterHeight > 0.25f)
            model.transform.localScale *= characterHeight / h;
    }

    private void BuildFallbackBody(Transform root, Color color)
    {
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f) * characterSize;
        body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f) * characterSize;
        body.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Solid(color, 0.4f);
        DestroyImmediate(body.GetComponent<Collider>());

        // "Face" so you can see which way it is looking
        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "Face";
        face.transform.SetParent(root, false);
        face.transform.localPosition = new Vector3(0f, 1.5f, 0.28f) * characterSize;
        face.transform.localScale = new Vector3(0.35f, 0.1f, 0.1f);
        face.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Glow(Color.white, 1.5f);
        DestroyImmediate(face.GetComponent<Collider>());
    }

    private static void AddPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity * RoomTypeInfo.LightScale;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    // ------------------------------------------------------- scene setup

    private void SetupCameraAndLighting()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGO = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGO.AddComponent<Camera>();
            camGO.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.015f, 0.015f, 0.02f);
        cam.fieldOfView = 45f;
        cam.farClipPlane = 200f;

        cameraRig = cam.GetComponent<CameraRig>();
        if (cameraRig == null) cameraRig = cam.gameObject.AddComponent<CameraRig>();

        // Dark, slightly blue "moonlight" ambience
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.07f, 0.09f);

        bool foundSun = false;
        foreach (Light l in FindObjectsByType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            foundSun = true;
            l.intensity = 0.12f;
            l.color = new Color(0.55f, 0.6f, 0.85f);
        }
        if (!foundSun)
        {
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.12f;
            moon.color = new Color(0.55f, 0.6f, 0.85f);
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        }
    }

    /// <summary>Rooms were designed at 5 units; bigger rooms = proportionally faster movement.</summary>
    private float WorldScale => grid.roomSize / 5f;

    private T GetOrAdd<T>() where T : Component
    {
        T c = GetComponent<T>();
        return c != null ? c : gameObject.AddComponent<T>();
    }
}
