using System.Collections.Generic;
using UnityEngine;

namespace Barmetler.RoadSystem
{
    public class TruckDeliveryDestinationManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TruckRoadSystemNavigator navigator;
        [SerializeField] private Transform truckTransform;

        [Header("Optional Debug / Fallback Destinations")]
        [SerializeField] private List<Transform> destinationPoints = new List<Transform>();
        [SerializeField] private Transform currentDestination;

        [Header("Random Selection Rules")]
        [SerializeField] private float minDistanceFromTruck = 50f;
        [SerializeField] private bool preferFurthestPoint = false;

        public Transform CurrentDestination => currentDestination;
        public bool HasDestination => currentDestination != null;

        private void Awake()
        {
            if (navigator == null)
                navigator = GetComponent<TruckRoadSystemNavigator>();

            if (truckTransform == null)
                truckTransform = transform;

            if (navigator != null)
                navigator.SetStartTransform(truckTransform);
        }

        private void Start()
        {
            if (navigator != null)
                navigator.SetStartTransform(truckTransform);

            // Optional: if a current destination was assigned in inspector, use it
            if (currentDestination != null && navigator != null)
            {
                navigator.SetGoalAndRepath(currentDestination.position);
            }
        }

        private void Update()
        {
            // Keep navigator start synced to truck
            if (navigator != null && truckTransform != null)
                navigator.SetStartTransform(truckTransform);
        }

        /// <summary>
        /// Main method used by DeliveryDayRouteManager.
        /// </summary>
        public bool SetDestination(Transform target)
        {
            if (target == null || navigator == null)
                return false;

            currentDestination = target;
            navigator.SetGoalAndRepath(target.position);
            return true;
        }

        /// <summary>
        /// Optional direct world position target.
        /// </summary>
        public bool SetDestination(Vector3 worldPosition)
        {
            if (navigator == null)
                return false;

            currentDestination = null;
            navigator.SetGoalAndRepath(worldPosition);

            Debug.Log($"[TruckDeliveryDestinationManager] New world destination: {worldPosition}");

            return true;
        }

        public void ClearDestination()
        {
            currentDestination = null;

            if (navigator != null)
                navigator.ClearGoal();
        }

        /// <summary>
        /// Optional fallback for testing only.
        /// Route manager should usually decide destinations instead.
        /// </summary>
        public bool SetRandomDestination()
        {
            if (truckTransform == null || navigator == null || destinationPoints == null || destinationPoints.Count == 0)
                return false;

            List<Transform> valid = new List<Transform>();
            float minDistSqr = minDistanceFromTruck * minDistanceFromTruck;
            Vector3 truckPos = truckTransform.position;

            for (int i = 0; i < destinationPoints.Count; i++)
            {
                Transform point = destinationPoints[i];
                if (point == null)
                    continue;

                if ((point.position - truckPos).sqrMagnitude >= minDistSqr)
                    valid.Add(point);
            }

            if (valid.Count == 0)
                return false;

            Transform chosen;

            if (preferFurthestPoint)
            {
                float bestSqr = float.MinValue;
                chosen = valid[0];

                for (int i = 0; i < valid.Count; i++)
                {
                    float d = (valid[i].position - truckPos).sqrMagnitude;
                    if (d > bestSqr)
                    {
                        bestSqr = d;
                        chosen = valid[i];
                    }
                }
            }
            else
            {
                chosen = valid[Random.Range(0, valid.Count)];
            }

            return SetDestination(chosen);
        }
    }
}