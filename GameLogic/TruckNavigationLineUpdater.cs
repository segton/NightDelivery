using System.Collections.Generic;
using UnityEngine;

namespace Barmetler.RoadSystem.Util
{
    [ExecuteAlways]
    [RequireComponent(typeof(LineRenderer))]
    public class TruckNavigationLineUpdater : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TruckRoadSystemNavigator navigator;
        [SerializeField] private TruckDeliveryDestinationManager destinationManager;
        [SerializeField] private Transform truckTransform;
        [SerializeField] private LineRenderer lineRenderer;

        [Header("Line")]
        [SerializeField] private float lineWidth = 2f;
        [SerializeField] private float heightAboveWorld = 100f;
        [SerializeField] private bool updateContinuously = true;

        private readonly List<Vector3> points = new List<Vector3>();

        private void OnValidate()
        {
            if (lineRenderer == null)
                lineRenderer = GetComponent<LineRenderer>();

            if (navigator == null)
                navigator = GetComponent<TruckRoadSystemNavigator>();

            if (destinationManager == null)
                destinationManager = GetComponent<TruckDeliveryDestinationManager>();

            if (truckTransform == null && destinationManager != null)
                truckTransform = destinationManager.CurrentDestination != null ? truckTransform : truckTransform;
        }

        private void Awake()
        {
            OnValidate();
        }

        private void Update()
        {
            if (!updateContinuously && navigator != null && !navigator.PathDirty)
                return;

            RefreshLine();

            if (!updateContinuously && navigator != null)
                navigator.ConsumePathDirty();
        }

        public void RefreshLine()
        {
            if (lineRenderer == null || truckTransform == null || destinationManager == null)
                return;

            Transform destination = destinationManager.CurrentDestination;
            if (destination == null)
            {
                lineRenderer.positionCount = 0;
                return;
            }

            points.Clear();

            Vector3 truckPos = truckTransform.position;
            truckPos.y = heightAboveWorld;
            points.Add(truckPos);

            bool usedNavigatorPath = navigator != null &&
                                     navigator.CurrentPoints != null &&
                                     navigator.CurrentPoints.Count > 0;

            if (usedNavigatorPath)
            {
                for (int i = 0; i < navigator.CurrentPoints.Count; i++)
                {
                    Vector3 p = navigator.CurrentPoints[i].position;
                    p.y = heightAboveWorld;
                    points.Add(p);
                }
            }

            Vector3 destPos = destination.position;
            destPos.y = heightAboveWorld;

            if (points.Count == 0 || (points[points.Count - 1] - destPos).sqrMagnitude > 0.01f)
                points.Add(destPos);

            lineRenderer.useWorldSpace = true;
            lineRenderer.widthMultiplier = lineWidth;
            lineRenderer.positionCount = points.Count;
            lineRenderer.SetPositions(points.ToArray());
            //Debug.Log($"[TruckNavigationLineUpdater] Destination: {(destinationManager.CurrentDestination ? destinationManager.CurrentDestination.name : "NULL")}, Path Points: {(navigator != null ? navigator.CurrentPoints.Count : -1)}");
        }
    }
}