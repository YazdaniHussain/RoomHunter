using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The hunter. Every thinkInterval seconds it runs BFS on the room graph
/// (rooms = nodes, open doors = edges) to find the shortest route to the
/// player's room, then walks one room along that route.
/// It is never allowed to step into the safe room.
/// </summary>
public class HunterAI : MonoBehaviour
{
    public float moveSpeed = 2.6f;
    public float thinkInterval = 2f;
    public float turnSpeed = 540f;

    public int CurrentRoom { get; private set; }
    public bool IsMoving { get; private set; }

    private Maze maze;
    private GridGenerator grid;
    private Transform player;
    private int safeRoom = -1;
    private int targetRoom = -1;
    private bool isActive;
    private float thinkTimer;

    private Animator animator;
    private bool hasSpeedParam, hasAttackParam;

    public void Init(Maze maze, GridGenerator grid, Transform player, int startRoom, int safeRoom,
                     float speed, float interval, float startDelay)
    {
        this.maze = maze;
        this.grid = grid;
        this.player = player;
        this.safeRoom = safeRoom;
        moveSpeed = speed;
        thinkInterval = interval;
        thinkTimer = startDelay;   // gives the player a head start
        CurrentRoom = startRoom;
        IsMoving = false;
        transform.position = grid.RoomCenter(startRoom);
    }

    public void SetAnimator(Animator a)
    {
        animator = a;
        hasSpeedParam = AnimatorUtil.HasParameter(a, "Speed");
        hasAttackParam = AnimatorUtil.HasParameter(a, "Attack");
    }

    public void Activate(bool active) => isActive = active;

    private void Update()
    {
        float speedNow = 0f;

        if (isActive && grid != null)
        {
            thinkTimer -= Time.deltaTime;

            // Decide only when standing in a room centre and the timer is up
            if (!IsMoving && thinkTimer <= 0f)
            {
                thinkTimer = thinkInterval;
                ChooseNextRoom();
            }

            if (IsMoving) speedNow = MoveTowardTarget();
        }

        if (animator != null && hasSpeedParam)
            animator.SetFloat("Speed", speedNow, 0.1f, Time.deltaTime);
    }

    private void ChooseNextRoom()
    {
        int playerRoom = grid.RoomAt(player.position);
        if (playerRoom < 0 || playerRoom == CurrentRoom) return;

        List<int> path = FindPath(maze, CurrentRoom, playerRoom, safeRoom);
        if (path == null || path.Count < 2) return; // no route

        int next = path[1]; // path[0] is where we stand now

        if (next == safeRoom)
        {
            // Player is hiding in the safe room: wait at its door and stare in.
            FaceTowards(grid.RoomCenter(next), 9999f);
            return;
        }

        targetRoom = next;
        IsMoving = true;
    }

    /// <summary>
    /// Walk in a straight line to the next room's centre. Doors are centred on
    /// walls, so that line passes right through the doorway.
    /// </summary>
    private float MoveTowardTarget()
    {
        Vector3 target = grid.RoomCenter(targetRoom);
        target.y = transform.position.y;

        Vector3 toTarget = target - transform.position;
        float step = moveSpeed * Time.deltaTime;

        if (toTarget.magnitude <= step)
        {
            transform.position = target;
            CurrentRoom = targetRoom;
            IsMoving = false;
            return 0f;
        }

        transform.position += toTarget.normalized * step;
        FaceTowards(target, turnSpeed * Time.deltaTime);
        return moveSpeed;
    }

    private void FaceTowards(Vector3 point, float maxDegrees)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), maxDegrees);
    }

    /// <summary>Stops, turns to the player and plays the catch animation if there is one.</summary>
    public void PlayCatch(Vector3 victimPosition)
    {
        isActive = false;
        IsMoving = false;
        FaceTowards(victimPosition, 9999f);
        if (animator != null && hasAttackParam) animator.SetTrigger("Attack");
    }

    // ------------------------------------------------------------------ BFS

    /// <summary>
    /// Breadth-first search from start to goal over open doors.
    /// Explores rooms in "rings": all rooms 1 door away, then 2 doors away, etc.,
    /// so the first time we reach the goal we have a shortest path.
    /// 'blocked' rooms are never walked through (the goal itself is allowed,
    /// so we can still learn "the player is in the safe room next door").
    /// Returns the list of rooms from start to goal, or null if unreachable.
    /// </summary>
    public static List<int> FindPath(Maze maze, int start, int goal, int blocked)
    {
        if (start == goal) return new List<int> { start };

        var cameFrom = new int[maze.RoomCount];
        var visited = new bool[maze.RoomCount];
        for (int i = 0; i < cameFrom.Length; i++) cameFrom[i] = -1;

        var queue = new Queue<int>();
        visited[start] = true;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            int room = queue.Dequeue();

            foreach (int next in maze.Neighbors(room))
            {
                if (visited[next]) continue;
                if (next == blocked && next != goal) continue;

                visited[next] = true;
                cameFrom[next] = room;           // remember how we got here

                if (next == goal) return BuildPath(cameFrom, start, goal);
                queue.Enqueue(next);
            }
        }
        return null;
    }

    /// <summary>Walk the cameFrom links backwards from goal to start, then reverse.</summary>
    private static List<int> BuildPath(int[] cameFrom, int start, int goal)
    {
        var path = new List<int>();
        for (int room = goal; room != -1; room = cameFrom[room])
        {
            path.Add(room);
            if (room == start) break;
        }
        path.Reverse();
        return path;
    }
}
