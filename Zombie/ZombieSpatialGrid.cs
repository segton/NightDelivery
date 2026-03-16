using System.Collections.Generic;
using UnityEngine;

public class ZombieSpatialGrid : MonoBehaviour
{
    [SerializeField] private float cellSize = 2.5f;

    private readonly Dictionary<Vector2Int, List<ZombieFlowAgent>> cells = new();
    private readonly List<ZombieFlowAgent> queryResults = new(64);

    public float CellSize => cellSize;

    public void ClearGrid()
    {
        foreach (var kv in cells)
            kv.Value.Clear();
    }

    public void AddAgent(ZombieFlowAgent agent, Vector3 position)
    {
        Vector2Int key = WorldToCell(position);

        if (!cells.TryGetValue(key, out List<ZombieFlowAgent> list))
        {
            list = new List<ZombieFlowAgent>(16);
            cells.Add(key, list);
        }

        list.Add(agent);
    }

    public List<ZombieFlowAgent> QueryNeighbors(Vector3 position, float radius)
    {
        queryResults.Clear();

        int range = Mathf.CeilToInt(radius / cellSize);
        Vector2Int center = WorldToCell(position);
        float sqrRadius = radius * radius;

        for (int dx = -range; dx <= range; dx++)
        {
            for (int dy = -range; dy <= range; dy++)
            {
                Vector2Int key = new Vector2Int(center.x + dx, center.y + dy);

                if (!cells.TryGetValue(key, out List<ZombieFlowAgent> list))
                    continue;

                for (int i = 0; i < list.Count; i++)
                {
                    ZombieFlowAgent other = list[i];
                    if (other == null)
                        continue;

                    Vector3 delta = other.Position - position;
                    delta.y = 0f;

                    if (delta.sqrMagnitude <= sqrRadius)
                        queryResults.Add(other);
                }
            }
        }

        return queryResults;
    }

    public Vector2Int WorldToCell(Vector3 worldPos)
    {
        return new Vector2Int(
            Mathf.FloorToInt(worldPos.x / cellSize),
            Mathf.FloorToInt(worldPos.z / cellSize)
        );
    }
}