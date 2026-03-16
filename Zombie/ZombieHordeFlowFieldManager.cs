using System.Collections.Generic;
using UnityEngine;

public class ZombieHordeFlowFieldManager : MonoBehaviour
{
    public static ZombieHordeFlowFieldManager Instance { get; private set; }

    [Header("Grid")]
    [SerializeField] private Vector3 origin = new Vector3(-512f, 0f, -512f);
    [SerializeField] private int gridSizeX = 512;
    [SerializeField] private int gridSizeZ = 512;
    [SerializeField] private float cellSize = 2f;

    [Header("Flow")]
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private float sampleHeight = 2f;
    [SerializeField] private float obstacleHalfExtents = 0.75f;
    [SerializeField] private int rebuildEveryNFrames = 10;

    [Header("Routing")]
    [SerializeField] private bool allowDiagonals = true;
    [SerializeField] private int obstacleInflationCells = 1;

    private Vector3[,] flowDirs;
    private bool[,] blocked;
    private int[,] costField;
    private Transform truck;

    private static readonly int[] DirX4 = { 1, -1, 0, 0 };
    private static readonly int[] DirZ4 = { 0, 0, 1, -1 };

    private static readonly int[] DirX8 = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DirZ8 = { 0, 0, 1, -1, 1, -1, 1, -1 };

    private const int BlockedCost = int.MaxValue;

    private void Awake()
    {
        Instance = this;
        flowDirs = new Vector3[gridSizeX, gridSizeZ];
        blocked = new bool[gridSizeX, gridSizeZ];
        costField = new int[gridSizeX, gridSizeZ];
    }

    public void Initialize(Transform truckTransform)
    {
        truck = truckTransform;
        ScanBlockedCells();
        RebuildFlowField();
    }

    private void Update()
    {
        if (truck == null)
            return;

        if (Time.frameCount % Mathf.Max(1, rebuildEveryNFrames) == 0)
            RebuildFlowField();
    }

    private void ScanBlockedCells()
    {
        Vector3 half = new Vector3(obstacleHalfExtents, sampleHeight, obstacleHalfExtents);

        for (int x = 0; x < gridSizeX; x++)
        {
            for (int z = 0; z < gridSizeZ; z++)
            {
                Vector3 world = CellToWorld(x, z);
                world.y += sampleHeight;

                blocked[x, z] = Physics.CheckBox(
                    world,
                    half,
                    Quaternion.identity,
                    obstacleMask,
                    QueryTriggerInteraction.Ignore);
            }
        }

        if (obstacleInflationCells > 0)
            InflateBlockedCells(obstacleInflationCells);
    }

    private void InflateBlockedCells(int radius)
    {
        bool[,] expanded = new bool[gridSizeX, gridSizeZ];

        for (int x = 0; x < gridSizeX; x++)
        {
            for (int z = 0; z < gridSizeZ; z++)
            {
                if (!blocked[x, z])
                    continue;

                for (int ox = -radius; ox <= radius; ox++)
                {
                    for (int oz = -radius; oz <= radius; oz++)
                    {
                        int nx = x + ox;
                        int nz = z + oz;

                        if (nx < 0 || nx >= gridSizeX || nz < 0 || nz >= gridSizeZ)
                            continue;

                        expanded[nx, nz] = true;
                    }
                }
            }
        }

        blocked = expanded;
    }

    private void RebuildFlowField()
    {
        if (truck == null)
            return;

        for (int x = 0; x < gridSizeX; x++)
        {
            for (int z = 0; z < gridSizeZ; z++)
            {
                costField[x, z] = blocked[x, z] ? BlockedCost : int.MaxValue;
                flowDirs[x, z] = Vector3.zero;
            }
        }

        if (!WorldToCell(truck.position, out int tx, out int tz))
            return;

        if (blocked[tx, tz])
            return;

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        costField[tx, tz] = 0;
        queue.Enqueue(new Vector2Int(tx, tz));

        int[] dirsX = allowDiagonals ? DirX8 : DirX4;
        int[] dirsZ = allowDiagonals ? DirZ8 : DirZ4;
        int dirCount = allowDiagonals ? 8 : 4;

        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            int baseCost = costField[c.x, c.y];

            for (int i = 0; i < dirCount; i++)
            {
                int nx = c.x + dirsX[i];
                int nz = c.y + dirsZ[i];

                if (nx < 0 || nx >= gridSizeX || nz < 0 || nz >= gridSizeZ)
                    continue;

                if (blocked[nx, nz])
                    continue;

                int stepCost = (i >= 4) ? 14 : 10;
                int nextCost = baseCost + stepCost;

                if (nextCost < costField[nx, nz])
                {
                    costField[nx, nz] = nextCost;
                    queue.Enqueue(new Vector2Int(nx, nz));
                }
            }
        }

        for (int x = 0; x < gridSizeX; x++)
        {
            for (int z = 0; z < gridSizeZ; z++)
            {
                if (blocked[x, z] || costField[x, z] == int.MaxValue)
                {
                    flowDirs[x, z] = Vector3.zero;
                    continue;
                }

                int bestCost = costField[x, z];
                Vector3 bestDir = Vector3.zero;
                Vector3 world = CellToWorld(x, z);

                for (int i = 0; i < dirCount; i++)
                {
                    int nx = x + dirsX[i];
                    int nz = z + dirsZ[i];

                    if (nx < 0 || nx >= gridSizeX || nz < 0 || nz >= gridSizeZ)
                        continue;

                    int nCost = costField[nx, nz];
                    if (nCost >= bestCost)
                        continue;

                    bestCost = nCost;
                    Vector3 nWorld = CellToWorld(nx, nz);
                    Vector3 dir = nWorld - world;
                    dir.y = 0f;
                    bestDir = dir.normalized;
                }

                flowDirs[x, z] = bestDir;
            }
        }
    }

    public Vector3 SampleDirection(Vector3 worldPos)
    {
        if (!WorldToCell(worldPos, out int x, out int z))
            return Vector3.zero;

        return flowDirs[x, z];
    }

    public bool IsBlocked(Vector3 worldPos)
    {
        if (!WorldToCell(worldPos, out int x, out int z))
            return false;

        return blocked[x, z];
    }

    private bool WorldToCell(Vector3 worldPos, out int x, out int z)
    {
        x = Mathf.FloorToInt((worldPos.x - origin.x) / cellSize);
        z = Mathf.FloorToInt((worldPos.z - origin.z) / cellSize);

        return x >= 0 && x < gridSizeX && z >= 0 && z < gridSizeZ;
    }

    private Vector3 CellToWorld(int x, int z)
    {
        return new Vector3(
            origin.x + (x + 0.5f) * cellSize,
            origin.y,
            origin.z + (z + 0.5f) * cellSize);
    }
}