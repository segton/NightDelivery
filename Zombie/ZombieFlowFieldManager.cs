using System.Collections.Generic;
using UnityEngine;

public class ZombieFlowFieldManager : MonoBehaviour
{
    [Header("Grid Bounds")]
    [SerializeField] private Vector3 worldOrigin = new Vector3(-120f, 0f, -120f);
    [SerializeField] private int gridWidth = 120;
    [SerializeField] private int gridHeight = 120;
    [SerializeField] private float cellSize = 2f;

    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private float rebuildInterval = 0.25f;
    [SerializeField] private float targetMoveThreshold = 2f;

    [Header("Obstacles")]
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private float obstacleCheckHeight = 1f;
    [SerializeField] private bool rebuildObstacleMapOnStart = false;

    [Header("Debug")]
    [SerializeField] private bool drawGrid = false;
    [SerializeField] private bool drawDirections = false;
    [SerializeField] private int debugStep = 4;

    private FlowCell[,] cells;
    private float rebuildTimer;
    private Vector3 lastTargetPos;
    private bool fieldReady;

    private static readonly Vector2Int[] CardinalDirs =
    {
        new Vector2Int(0, 1),
        new Vector2Int(1, 0),
        new Vector2Int(0, -1),
        new Vector2Int(-1, 0)
    };

    private static readonly Vector2Int[] AllDirs =
    {
        new Vector2Int(0, 1),
        new Vector2Int(1, 1),
        new Vector2Int(1, 0),
        new Vector2Int(1, -1),
        new Vector2Int(0, -1),
        new Vector2Int(-1, -1),
        new Vector2Int(-1, 0),
        new Vector2Int(-1, 1)
    };

    private struct FlowCell
    {
        public bool walkable;
        public byte cost;
        public int integration;
        public Vector3 bestDirection;
    }

    private void Awake()
    {
        AllocateGrid();

        if (rebuildObstacleMapOnStart)
            BuildObstacleMap();
        else
            MarkAllWalkable();

        RebuildFieldImmediate();
    }

    private void Update()
    {
        if (target == null)
            return;

        rebuildTimer -= Time.deltaTime;

        bool movedEnough = (target.position - lastTargetPos).sqrMagnitude >= targetMoveThreshold * targetMoveThreshold;

        if (rebuildTimer <= 0f || movedEnough)
        {
            RebuildFieldImmediate();
            rebuildTimer = rebuildInterval;
        }
    }

    private void AllocateGrid()
    {
        cells = new FlowCell[gridWidth, gridHeight];
        MarkAllWalkable();
    }

    private void MarkAllWalkable()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                cells[x, y].walkable = true;
                cells[x, y].cost = 1;
                cells[x, y].integration = int.MaxValue;
                cells[x, y].bestDirection = Vector3.zero;
            }
        }
    }

    public void BuildObstacleMap()
    {
        float half = cellSize * 0.45f;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                Vector3 center = GetCellWorldCenter(x, y);
                center.y += obstacleCheckHeight;

                bool blocked = Physics.CheckBox(
                    center,
                    new Vector3(half, obstacleCheckHeight, half),
                    Quaternion.identity,
                    obstacleMask,
                    QueryTriggerInteraction.Ignore
                );

                cells[x, y].walkable = !blocked;
                cells[x, y].cost = blocked ? byte.MaxValue : (byte)1;
                cells[x, y].integration = int.MaxValue;
                cells[x, y].bestDirection = Vector3.zero;
            }
        }
    }

    public void RebuildFieldImmediate()
    {
        if (target == null || cells == null)
            return;

        lastTargetPos = target.position;

        ResetIntegration();
        BuildIntegrationField();
        BuildBestDirections();

        fieldReady = true;
    }

    private void ResetIntegration()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                cells[x, y].integration = int.MaxValue;
                cells[x, y].bestDirection = Vector3.zero;
            }
        }
    }

    private void BuildIntegrationField()
    {
        if (!WorldToCell(target.position, out int tx, out int ty))
            return;

        if (!cells[tx, ty].walkable)
        {
            if (!FindNearestWalkableCell(tx, ty, out tx, out ty))
                return;
        }

        Queue<Vector2Int> frontier = new();
        cells[tx, ty].integration = 0;
        frontier.Enqueue(new Vector2Int(tx, ty));

        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            int currentCost = cells[current.x, current.y].integration;

            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Vector2Int next = current + CardinalDirs[i];

                if (!InBounds(next.x, next.y))
                    continue;

                if (!cells[next.x, next.y].walkable)
                    continue;

                int newCost = currentCost + cells[next.x, next.y].cost;

                if (newCost < cells[next.x, next.y].integration)
                {
                    cells[next.x, next.y].integration = newCost;
                    frontier.Enqueue(next);
                }
            }
        }
    }

    private void BuildBestDirections()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (!cells[x, y].walkable || cells[x, y].integration == int.MaxValue)
                {
                    cells[x, y].bestDirection = Vector3.zero;
                    continue;
                }

                int bestCost = cells[x, y].integration;
                Vector3 bestDir = Vector3.zero;

                for (int i = 0; i < AllDirs.Length; i++)
                {
                    int nx = x + AllDirs[i].x;
                    int ny = y + AllDirs[i].y;

                    if (!InBounds(nx, ny))
                        continue;

                    if (!cells[nx, ny].walkable)
                        continue;

                    int neighborCost = cells[nx, ny].integration;

                    if (neighborCost < bestCost)
                    {
                        bestCost = neighborCost;
                        bestDir = new Vector3(AllDirs[i].x, 0f, AllDirs[i].y).normalized;
                    }
                }

                cells[x, y].bestDirection = bestDir;
            }
        }
    }

    public Vector3 SampleDirection(Vector3 worldPos)
    {
        if (!fieldReady)
            return Vector3.zero;

        if (!WorldToCell(worldPos, out int x, out int y))
            return Vector3.zero;

        if (!cells[x, y].walkable)
        {
            if (!FindNearestWalkableCell(x, y, out x, out y))
                return Vector3.zero;
        }

        return cells[x, y].bestDirection;
    }

    public bool WorldToCell(Vector3 worldPos, out int cellX, out int cellY)
    {
        Vector3 local = worldPos - worldOrigin;
        cellX = Mathf.FloorToInt(local.x / cellSize);
        cellY = Mathf.FloorToInt(local.z / cellSize);
        return InBounds(cellX, cellY);
    }

    public Vector3 GetCellWorldCenter(int x, int y)
    {
        return new Vector3(
            worldOrigin.x + (x + 0.5f) * cellSize,
            worldOrigin.y,
            worldOrigin.z + (y + 0.5f) * cellSize
        );
    }

    private bool FindNearestWalkableCell(int startX, int startY, out int resultX, out int resultY)
    {
        int maxRadius = Mathf.Max(gridWidth, gridHeight);

        for (int r = 1; r < maxRadius; r++)
        {
            for (int x = startX - r; x <= startX + r; x++)
            {
                for (int y = startY - r; y <= startY + r; y++)
                {
                    if (!InBounds(x, y))
                        continue;

                    if (cells[x, y].walkable)
                    {
                        resultX = x;
                        resultY = y;
                        return true;
                    }
                }
            }
        }

        resultX = startX;
        resultY = startY;
        return false;
    }

    private bool InBounds(int x, int y)
    {
        return x >= 0 && y >= 0 && x < gridWidth && y < gridHeight;
    }

    private void OnDrawGizmosSelected()
    {
        if ((!drawGrid && !drawDirections) || cells == null)
            return;

        int step = Mathf.Max(1, debugStep);

        for (int x = 0; x < gridWidth; x += step)
        {
            for (int y = 0; y < gridHeight; y += step)
            {
                Vector3 center = GetCellWorldCenter(x, y);

                if (drawGrid)
                {
                    Gizmos.color = cells[x, y].walkable ? new Color(0f, 1f, 0f, 0.05f) : new Color(1f, 0f, 0f, 0.08f);
                    Gizmos.DrawCube(center, new Vector3(cellSize, 0.02f, cellSize));
                }

                if (drawDirections && cells[x, y].walkable)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawLine(center, center + cells[x, y].bestDirection * (cellSize * 0.35f));
                }
            }
        }
    }
}