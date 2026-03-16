using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Barmetler.RoadSystem
{
    using PointList = List<Bezier.OrientedPoint>;

    public class TruckRoadSystemNavigator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RoadSystem currentRoadSystem;
        [SerializeField] private Transform startTransform;

        [Header("Route")]
        [SerializeField] private float graphStepSize = 1f;
        [SerializeField] private float minDistanceYScale = 1f;
        [SerializeField] private float minDistanceToRoadToConnect = 10f;

        [Header("Repath Settings")]
        [SerializeField] private bool calculateOnStart = true;
        [SerializeField] private bool trimPassedPoints = true;
        [SerializeField] private float repathInterval = 0.25f;
        [SerializeField] private float repathDistanceThreshold = 5f;
        [SerializeField] private float goalChangeThreshold = 1f;
        [SerializeField] private bool alwaysRepathAtInterval = false;

        [Header("Debug")]
        [SerializeField] private bool logRepathReason = false;

        public PointList CurrentPoints { get; private set; } = new PointList();
        public bool PathDirty { get; private set; }
        public bool HasGoal => hasGoal;
        public Vector3 CurrentGoal => goal;
        public Transform StartTransform => startTransform;

        private Vector3 goal;
        private bool hasGoal;

        private Vector3 lastRepathPosition;
        private Vector3 lastGoal;
        private float nextRepathTime;

        private float RepathDistanceThresholdSqr => repathDistanceThreshold * repathDistanceThreshold;
        private float GoalChangeThresholdSqr => goalChangeThreshold * goalChangeThreshold;

        private static readonly ProfilerMarker GetNewWayPointsPerfMarker =
            new ProfilerMarker("TruckRoadSystemNavigator.GetNewWayPoints");

        private Vector3 StartPosition => startTransform != null ? startTransform.position : transform.position;

        private void Start()
        {
            lastRepathPosition = StartPosition;
            lastGoal = goal;
            nextRepathTime = Time.time;

            if (calculateOnStart && hasGoal)
                RecalculatePath("Start");
        }

        private void Update()
        {
            if (!currentRoadSystem || !hasGoal)
                return;

            if (trimPassedPoints && CurrentPoints.Count > 1)
                RemovePointsBehind();

            if (ShouldRepath())
                RecalculatePath(GetRepathReason());
        }

        public void SetStartTransform(Transform target)
        {
            startTransform = target;
        }

        public void SetGoal(Vector3 newGoal)
        {
            goal = newGoal;
            hasGoal = true;
        }

        public void SetGoalAndRepath(Vector3 newGoal)
        {
            SetGoal(newGoal);
            ForceRepath();
        }

        public void ClearGoal()
        {
            hasGoal = false;
            CurrentPoints.Clear();
            PathDirty = true;
        }

        private bool ShouldRepath()
        {
            if (Time.time < nextRepathTime)
                return false;

            if (alwaysRepathAtInterval)
                return true;

            if ((goal - lastGoal).sqrMagnitude >= GoalChangeThresholdSqr)
                return true;

            if ((StartPosition - lastRepathPosition).sqrMagnitude >= RepathDistanceThresholdSqr)
                return true;

            return false;
        }

        private string GetRepathReason()
        {
            if (alwaysRepathAtInterval)
                return "Timed";

            if ((goal - lastGoal).sqrMagnitude >= GoalChangeThresholdSqr)
                return "GoalChanged";

            if ((StartPosition - lastRepathPosition).sqrMagnitude >= RepathDistanceThresholdSqr)
                return "MovedEnough";

            return "Timed";
        }

        private void RecalculatePath(string reason)
        {
            if (!hasGoal)
                return;

            PointList newPoints = GetNewWayPoints();
            if (newPoints == null)
                return;

            CurrentPoints = newPoints;

            if (CurrentPoints.Count > 1)
            {
                RemovePointsAhead();

                if (trimPassedPoints)
                    RemovePointsBehind();
            }

            lastRepathPosition = StartPosition;
            lastGoal = goal;
            nextRepathTime = Time.time + repathInterval;
            PathDirty = true;

            if (logRepathReason)
                Debug.Log($"[TruckRoadSystemNavigator] Repath: {reason}, points: {CurrentPoints.Count}", this);
        }

        public void ForceRepath()
        {
            if (!currentRoadSystem || !hasGoal)
                return;

            RecalculatePath("Forced");
        }

        public void CalculateWayPointsSync()
        {
            ForceRepath();
        }

        public void ConsumePathDirty()
        {
            PathDirty = false;
        }

        public float GetMinDistance(out Road road, out Vector3 closestPoint, out float distanceAlongRoad)
        {
            if (!currentRoadSystem)
            {
                road = null;
                closestPoint = Vector3.zero;
                distanceAlongRoad = 0f;
                return float.PositiveInfinity;
            }

            return currentRoadSystem.GetMinDistance(
                StartPosition,
                Mathf.Max(0.1f, graphStepSize),
                minDistanceYScale,
                out road,
                out closestPoint,
                out distanceAlongRoad
            );
        }

        public float GetMinDistance(
            out Intersection intersection,
            out RoadAnchor anchor,
            out Vector3 closestPoint,
            out float distanceAlongRoad)
        {
            if (!currentRoadSystem)
            {
                intersection = null;
                anchor = null;
                closestPoint = Vector3.zero;
                distanceAlongRoad = 0f;
                return float.PositiveInfinity;
            }

            return currentRoadSystem.GetMinDistance(
                StartPosition,
                minDistanceYScale,
                out intersection,
                out anchor,
                out closestPoint,
                out distanceAlongRoad
            );
        }

        private void RemovePointsBehind()
        {
            if (CurrentPoints == null || CurrentPoints.Count < 2)
                return;

            Vector3 pos = StartPosition;
            int count = 0;

            float minKeepDistance = Mathf.Max(0.01f, graphStepSize * 0.5f);
            float minKeepDistanceSqr = minKeepDistance * minKeepDistance;

            for (; count < CurrentPoints.Count - 1; ++count)
            {
                float currentSqr = (CurrentPoints[count].position - pos).sqrMagnitude;
                float nextSqr = (CurrentPoints[count + 1].position - pos).sqrMagnitude;

                if (currentSqr < nextSqr && currentSqr > minKeepDistanceSqr)
                    break;
            }

            if (count > 0)
            {
                CurrentPoints.RemoveRange(0, count);
                PathDirty = true;
            }
        }

        private void RemovePointsAhead()
        {
            if (CurrentPoints == null || CurrentPoints.Count < 2)
                return;

            Vector3 pos = goal;
            int count = 0;

            float minKeepDistance = Mathf.Max(0.01f, graphStepSize * 0.5f);
            float minKeepDistanceSqr = minKeepDistance * minKeepDistance;

            for (; count < CurrentPoints.Count - 1; ++count)
            {
                int currentIndex = CurrentPoints.Count - 1 - count;
                int previousIndex = currentIndex - 1;

                float currentSqr = (CurrentPoints[currentIndex].position - pos).sqrMagnitude;
                float previousSqr = (CurrentPoints[previousIndex].position - pos).sqrMagnitude;

                if (currentSqr < previousSqr && currentSqr > minKeepDistanceSqr)
                    break;
            }

            if (count > 0)
            {
                CurrentPoints.RemoveRange(CurrentPoints.Count - count, count);
                PathDirty = true;
            }
        }

        private PointList GetNewWayPoints()
        {
            using var marker = GetNewWayPointsPerfMarker.Auto();

            if (!currentRoadSystem || !hasGoal)
                return new PointList();

            return currentRoadSystem.FindPath(
                StartPosition,
                goal,
                yScale: minDistanceYScale,
                stepSize: Mathf.Max(0.1f, graphStepSize),
                minDstToRoadToConnect: minDistanceToRoadToConnect
            );
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (CurrentPoints != null && CurrentPoints.Count >= 2)
            {
                Gizmos.color = Color.cyan;
                for (int i = 0; i < CurrentPoints.Count - 1; i++)
                    Gizmos.DrawLine(CurrentPoints[i].position, CurrentPoints[i + 1].position);
            }

            if (hasGoal)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(goal, 1f);
            }
        }
#endif
    }
}