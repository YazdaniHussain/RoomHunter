using System.Collections.Generic;

/// <summary>
/// The room graph. Rooms are numbered 0..Width*Height-1 (index = y * Width + x).
/// Doors are stored as two bool grids: one for east-west doors, one for north-south doors.
/// Rooms = nodes, open doors = edges.
/// </summary>
public class Maze
{
    public readonly int Width;
    public readonly int Height;

    // doorEast[x, y]  -> open door between (x, y) and (x + 1, y)
    // doorNorth[x, y] -> open door between (x, y) and (x, y + 1)
    private readonly bool[,] doorEast;
    private readonly bool[,] doorNorth;

    public Maze(int width, int height)
    {
        Width = width;
        Height = height;
        doorEast = new bool[width, height];
        doorNorth = new bool[width, height];
    }

    public int RoomCount => Width * Height;
    public int Index(int x, int y) => y * Width + x;
    public int X(int room) => room % Width;
    public int Y(int room) => room / Width;

    /// <summary>All rooms that share a wall with this room (door or not).</summary>
    public List<int> AdjacentRooms(int room)
    {
        var list = new List<int>(4);
        int x = X(room), y = Y(room);
        if (x > 0) list.Add(Index(x - 1, y));
        if (x < Width - 1) list.Add(Index(x + 1, y));
        if (y > 0) list.Add(Index(x, y - 1));
        if (y < Height - 1) list.Add(Index(x, y + 1));
        return list;
    }

    /// <summary>Rooms you can actually walk to from this room (the graph edges).</summary>
    public List<int> Neighbors(int room)
    {
        var list = new List<int>(4);
        foreach (int other in AdjacentRooms(room))
            if (HasDoor(room, other)) list.Add(other);
        return list;
    }

    public bool HasDoor(int a, int b)
    {
        int ax = X(a), ay = Y(a), bx = X(b), by = Y(b);
        if (ay == by && System.Math.Abs(ax - bx) == 1) return doorEast[System.Math.Min(ax, bx), ay];
        if (ax == bx && System.Math.Abs(ay - by) == 1) return doorNorth[ax, System.Math.Min(ay, by)];
        return false; // not neighbours
    }

    public void SetDoor(int a, int b, bool open)
    {
        int ax = X(a), ay = Y(a), bx = X(b), by = Y(b);
        if (ay == by && System.Math.Abs(ax - bx) == 1) doorEast[System.Math.Min(ax, bx), ay] = open;
        else if (ax == bx && System.Math.Abs(ay - by) == 1) doorNorth[ax, System.Math.Min(ay, by)] = open;
        else throw new System.ArgumentException($"Rooms {a} and {b} are not neighbours");
    }
}

/// <summary>
/// Builds a new random Maze using DFS recursive backtracking,
/// then opens a few extra doors so the layout has loops.
/// </summary>
public static class MazeGenerator
{
    public static Maze Generate(int width, int height, int extraDoors, System.Random rng)
    {
        var maze = new Maze(width, height);
        var visited = new bool[maze.RoomCount];

        // 1) DFS from a random room: every room gets visited exactly once,
        //    so the result is a spanning tree -> every room is reachable.
        Carve(maze, rng.Next(maze.RoomCount), visited, rng);

        // 2) A tree has exactly one path between any two rooms. Opening a
        //    couple of extra walls creates loops so the player can circle the hunter.
        OpenExtraDoors(maze, extraDoors, rng);
        return maze;
    }

    /// <summary>
    /// Recursive backtracker: mark this room visited, look at neighbours in random
    /// order, and for each unvisited one knock down the wall and recurse into it.
    /// When a room has no unvisited neighbours the recursion returns = "backtrack".
    /// </summary>
    private static void Carve(Maze maze, int room, bool[] visited, System.Random rng)
    {
        visited[room] = true;

        List<int> neighbours = maze.AdjacentRooms(room);
        Shuffle(neighbours, rng); // random order = different maze every game

        foreach (int next in neighbours)
        {
            if (visited[next]) continue;
            maze.SetDoor(room, next, true);  // knock down the wall
            Carve(maze, next, visited, rng); // go deeper
        }
    }

    private static void OpenExtraDoors(Maze maze, int count, System.Random rng)
    {
        // Collect every internal wall that is still closed (each pair once).
        var closed = new List<(int a, int b)>();
        for (int room = 0; room < maze.RoomCount; room++)
            foreach (int other in maze.AdjacentRooms(room))
                if (room < other && !maze.HasDoor(room, other))
                    closed.Add((room, other));

        Shuffle(closed, rng);
        for (int i = 0; i < count && i < closed.Count; i++)
            maze.SetDoor(closed[i].a, closed[i].b, true);
    }

    /// <summary>
    /// Fairness rule: make sure a room has at least 'minDoors' doors by opening
    /// walls to random neighbours. Used so the start room and the safe room are
    /// never dead ends (one door = the hunter can trap you there).
    /// </summary>
    public static void EnsureMinDoors(Maze maze, int room, int minDoors, System.Random rng)
    {
        List<int> closed = new List<int>();
        foreach (int other in maze.AdjacentRooms(room))
            if (!maze.HasDoor(room, other)) closed.Add(other);
        Shuffle(closed, rng);

        int i = 0;
        while (maze.Neighbors(room).Count < minDoors && i < closed.Count)
            maze.SetDoor(room, closed[i++], true);
    }

    /// <summary>Fisher-Yates shuffle.</summary>
    public static void Shuffle<T>(IList<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
