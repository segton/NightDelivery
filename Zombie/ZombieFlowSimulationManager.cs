using System.Collections.Generic;
using UnityEngine;

public class ZombieFlowSimulationManager : MonoBehaviour
{
    [SerializeField] private ZombieSpatialGrid spatialGrid;
    [SerializeField] private List<ZombieFlowAgent> agents = new();

    [Header("Tick")]
    [SerializeField] private float tickRate = 20f;

    private float tickTimer;

    public void RegisterAgent(ZombieFlowAgent agent)
    {
        if (agent == null)
            return;

        if (!agents.Contains(agent))
            agents.Add(agent);
    }

    public void UnregisterAgent(ZombieFlowAgent agent)
    {
        if (agent == null)
            return;

        agents.Remove(agent);
    }

    private void Update()
    {
        if (spatialGrid == null || agents.Count == 0)
            return;

        tickTimer += Time.deltaTime;
        float dt = 1f / Mathf.Max(1f, tickRate);

        while (tickTimer >= dt)
        {
            TickSimulation(dt);
            tickTimer -= dt;
        }
    }

    private void TickSimulation(float dt)
    {
        spatialGrid.ClearGrid();

        for (int i = agents.Count - 1; i >= 0; i--)
        {
            ZombieFlowAgent agent = agents[i];

            if (agent == null)
            {
                agents.RemoveAt(i);
                continue;
            }

            if (!agent.isActiveAndEnabled || !agent.IsInitialized)
                continue;

            spatialGrid.AddAgent(agent, agent.Position);
        }

        for (int i = 0; i < agents.Count; i++)
        {
            ZombieFlowAgent agent = agents[i];

            if (agent == null || !agent.isActiveAndEnabled || !agent.IsInitialized)
                continue;

            agent.SimTick(dt);
        }
    }
}