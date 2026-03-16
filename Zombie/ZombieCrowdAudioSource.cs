using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

public class ZombieCrowdAudioManager : MonoBehaviour
{
    [Header("Tracking")]
    [SerializeField] private Transform listenerTarget;
    [SerializeField] private float sampleInterval = 0.15f;

    [Header("Radii")]
    [SerializeField] private float closeRadius = 10f;
    [SerializeField] private float farRadius = 28f;
    [SerializeField] private float oneShotRadius = 18f;

    [Header("Loop Sources")]
    [SerializeField] private AudioSource farLoopSource;
    [SerializeField] private AudioSource closeLoopSource;
    [SerializeField] private float loopFadeSpeed = 2.5f;
    [SerializeField] private float maxFarLoopVolume = 0.45f;
    [SerializeField] private float maxCloseLoopVolume = 0.8f;

    [Header("One-Shot Groans")]
    [SerializeField] private AudioSource[] oneShotPool;
    [SerializeField] private AudioClip[] groanClips;
    [SerializeField] private Vector2 oneShotIntervalRange = new Vector2(0.25f, 0.9f);
    [SerializeField] private float oneShotMinVolume = 0.35f;
    [SerializeField] private float oneShotMaxVolume = 0.85f;
    [SerializeField] private float oneShotMinPitch = 0.92f;
    [SerializeField] private float oneShotMaxPitch = 1.08f;
    [SerializeField] private int minZombiesForOneShot = 3;
    [SerializeField] private int maxBurstCount = 4;
    [SerializeField] private float burstPositionSpread = 2f;
    [SerializeField] private bool stealBusyOneShotSources = true;

    [Header("Global Audio Control")]
    [SerializeField] private bool muteDuringGarageDay = true;
    [SerializeField] private float muteFadeSpeed = 8f;

    private EntityManager em;
    private EntityQuery zombieQuery;

    private float sampleTimer;
    private float oneShotTimer;

    private int aliveCount;
    private int closeCount;
    private int farCount;
    private float nearestDistance = 9999f;

    private Vector3 sampledGroanPosition;
    private bool hasSampledGroanPosition;

    private float sfxScalar = 1f;
    private float zombieAudibility = 1f;
    private GamePhaseManager cachedPhaseManager;

    private void OnEnable()
    {
        GameAudioManager.OnSfxVolumeChanged += HandleSfxVolumeChanged;
        GamePhaseManager.OnPhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        GameAudioManager.OnSfxVolumeChanged -= HandleSfxVolumeChanged;
        GamePhaseManager.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void Awake()
    {
        if (listenerTarget == null && Camera.main != null)
            listenerTarget = Camera.main.transform;

        if (World.DefaultGameObjectInjectionWorld == null)
        {
            enabled = false;
            return;
        }

        em = World.DefaultGameObjectInjectionWorld.EntityManager;

        zombieQuery = em.CreateEntityQuery(
            ComponentType.ReadOnly<ECSZombieCrowdTag>(),
            ComponentType.ReadOnly<ECSZombieCrowdWorldPosition>(),
            ComponentType.ReadOnly<ECSZombieDead>()
        );

        SetupLoopSource(farLoopSource);
        SetupLoopSource(closeLoopSource);
        SetupOneShotPool();

        if (farLoopSource != null)
        {
            farLoopSource.volume = 0f;
            if (!farLoopSource.isPlaying && farLoopSource.clip != null)
                farLoopSource.Play();
        }

        if (closeLoopSource != null)
        {
            closeLoopSource.volume = 0f;
            if (!closeLoopSource.isPlaying && closeLoopSource.clip != null)
                closeLoopSource.Play();
        }

        if (GameAudioManager.Instance != null)
            sfxScalar = GameAudioManager.Instance.SfxVolume;

        cachedPhaseManager = FindFirstObjectByType<GamePhaseManager>();
        zombieAudibility = ComputeTargetZombieAudibility();

        ResetOneShotTimer();
    }

    private void Update()
    {
        if (listenerTarget == null)
            return;

        if (!IsFiniteVector3(listenerTarget.position))
            return;

        sampleTimer -= Time.deltaTime;
        oneShotTimer -= Time.deltaTime;

        if (sampleTimer <= 0f)
        {
            sampleTimer = sampleInterval;
            RefreshCrowdMetrics();
        }

        float targetAudibility = ComputeTargetZombieAudibility();
        zombieAudibility = Mathf.MoveTowards(zombieAudibility, targetAudibility, muteFadeSpeed * Time.deltaTime);

        UpdateLoopVolumes();
        UpdateOneShots();
    }

    private void HandleSfxVolumeChanged(float value)
    {
        sfxScalar = Mathf.Clamp01(value);
    }

    private void HandlePhaseChanged(GamePhaseManager.GamePhase phase)
    {
        cachedPhaseManager = FindFirstObjectByType<GamePhaseManager>();
    }

    private float ComputeTargetZombieAudibility()
    {
        if (!muteDuringGarageDay)
            return 1f;

        if (cachedPhaseManager == null)
            cachedPhaseManager = FindFirstObjectByType<GamePhaseManager>();

        if (cachedPhaseManager == null)
            return 1f;

        return cachedPhaseManager.IsGarageDay ? 0f : 1f;
    }

    private void RefreshCrowdMetrics()
    {
        aliveCount = 0;
        closeCount = 0;
        farCount = 0;
        nearestDistance = 9999f;
        hasSampledGroanPosition = false;

        Vector3 listenerPos = listenerTarget.position;
        if (!IsFiniteVector3(listenerPos))
            return;

        float closeRadiusSq = closeRadius * closeRadius;
        float farRadiusSq = farRadius * farRadius;
        float oneShotRadiusSq = oneShotRadius * oneShotRadius;

        NativeArray<ECSZombieCrowdWorldPosition> positions =
            zombieQuery.ToComponentDataArray<ECSZombieCrowdWorldPosition>(Allocator.Temp);

        NativeArray<ECSZombieDead> deadStates =
            zombieQuery.ToComponentDataArray<ECSZombieDead>(Allocator.Temp);

        int groanCandidateCount = 0;

        for (int i = 0; i < positions.Length; i++)
        {
            if (deadStates[i].Value != 0)
                continue;

            float3 pos = positions[i].Value;
            if (!IsFiniteFloat3(pos))
                continue;

            Vector3 worldPos = new Vector3(pos.x, pos.y, pos.z);
            if (!IsFiniteVector3(worldPos))
                continue;

            Vector3 delta = worldPos - listenerPos;
            delta.y = 0f;

            if (!IsFiniteVector3(delta))
                continue;

            float distSq = delta.sqrMagnitude;
            if (!float.IsFinite(distSq))
                continue;

            float dist = Mathf.Sqrt(distSq);
            if (!float.IsFinite(dist))
                continue;

            aliveCount++;

            if (dist < nearestDistance)
                nearestDistance = dist;

            if (distSq <= farRadiusSq)
                farCount++;

            if (distSq <= closeRadiusSq)
                closeCount++;

            if (distSq <= oneShotRadiusSq)
            {
                groanCandidateCount++;

                if (UnityEngine.Random.Range(0, groanCandidateCount) == 0)
                {
                    sampledGroanPosition = worldPos;
                    hasSampledGroanPosition = true;
                }
            }
        }

        positions.Dispose();
        deadStates.Dispose();

        if (aliveCount == 0)
            nearestDistance = 9999f;
    }

    private void UpdateLoopVolumes()
    {
        float farTarget = 0f;
        float closeTarget = 0f;

        if (farCount > 0)
        {
            float nearestT = Mathf.InverseLerp(farRadius, 0f, nearestDistance);
            float densityT = Mathf.Clamp01(farCount / 24f);
            farTarget = Mathf.Max(nearestT * 0.6f, densityT) * maxFarLoopVolume;
        }

        if (closeCount > 0)
        {
            float nearestT = Mathf.InverseLerp(closeRadius, 0f, nearestDistance);
            float densityT = Mathf.Clamp01(closeCount / 10f);
            closeTarget = Mathf.Max(nearestT * 0.7f, densityT) * maxCloseLoopVolume;
        }

        farTarget *= sfxScalar * zombieAudibility;
        closeTarget *= sfxScalar * zombieAudibility;

        if (!float.IsFinite(farTarget)) farTarget = 0f;
        if (!float.IsFinite(closeTarget)) closeTarget = 0f;

        if (farLoopSource != null)
        {
            farLoopSource.volume = Mathf.MoveTowards(
                farLoopSource.volume,
                farTarget,
                loopFadeSpeed * Time.deltaTime);
        }

        if (closeLoopSource != null)
        {
            closeLoopSource.volume = Mathf.MoveTowards(
                closeLoopSource.volume,
                closeTarget,
                loopFadeSpeed * Time.deltaTime);
        }
    }

    private void UpdateOneShots()
    {
        if (zombieAudibility <= 0.001f)
            return;

        if (sfxScalar <= 0.001f)
            return;

        if (groanClips == null || groanClips.Length == 0)
            return;

        if (oneShotPool == null || oneShotPool.Length == 0)
            return;

        if (oneShotTimer > 0f)
            return;

        if (!hasSampledGroanPosition || !IsFiniteVector3(sampledGroanPosition))
        {
            ResetOneShotTimer();
            return;
        }

        if (farCount < minZombiesForOneShot)
        {
            ResetOneShotTimer();
            return;
        }

        int burstCount = GetBurstCount();

        for (int i = 0; i < burstCount; i++)
        {
            AudioSource src = GetPlayableOneShotSource();
            if (src == null)
                break;

            AudioClip clip = groanClips[UnityEngine.Random.Range(0, groanClips.Length)];
            Vector3 pos = sampledGroanPosition + GetRandomPlanarOffset(burstPositionSpread);

            if (!IsFiniteVector3(pos))
                continue;

            float volume = 
                UnityEngine.Random.Range(oneShotMinVolume, oneShotMaxVolume) * sfxScalar * zombieAudibility;
            float pitch = UnityEngine.Random.Range(oneShotMinPitch, oneShotMaxPitch);

            if (!float.IsFinite(volume) || !float.IsFinite(pitch))
                continue;

            src.transform.position = pos;
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.Play();
        }

        ResetOneShotTimer();
    }

    private int GetBurstCount()
    {
        int burstCount = 1;

        if (closeCount >= 4) burstCount = 2;
        if (closeCount >= 8) burstCount = 3;
        if (closeCount >= 12) burstCount = 4;

        burstCount = Mathf.Min(burstCount, Mathf.Max(1, maxBurstCount));

        if (oneShotPool != null)
            burstCount = Mathf.Min(burstCount, oneShotPool.Length);

        return burstCount;  
    }

    private Vector3 GetRandomPlanarOffset(float radius)
    {
        if (radius <= 0f)
            return Vector3.zero;

        Vector2 circle = UnityEngine.Random.insideUnitCircle * radius;
        return new Vector3(circle.x, 0f, circle.y);
    }

    private AudioSource GetPlayableOneShotSource()
    {
        AudioSource bestBusy = null;
        float bestProgress = -1f;

        for (int i = 0; i < oneShotPool.Length; i++)
        {
            AudioSource src = oneShotPool[i];
            if (src == null)
                continue;

            if (src == farLoopSource || src == closeLoopSource)
                continue;

            if (!src.isPlaying)
                return src;

            if (!stealBusyOneShotSources)
                continue;

            if (src.clip != null && src.clip.length > 0.01f)
            {
                float progress = src.time / src.clip.length;
                if (float.IsFinite(progress) && progress > bestProgress)
                {
                    bestProgress = progress;
                    bestBusy = src;
                }
            }
        }

        return bestBusy;
    }

    private void ResetOneShotTimer()
    {
        float densityT = Mathf.Clamp01(closeCount / 12f);

        float min = Mathf.Lerp(oneShotIntervalRange.y, oneShotIntervalRange.x, densityT);
        float max = Mathf.Lerp(oneShotIntervalRange.y * 1.1f, oneShotIntervalRange.x * 1.2f, densityT);

        if (!float.IsFinite(min)) min = oneShotIntervalRange.x;
        if (!float.IsFinite(max)) max = oneShotIntervalRange.y;
        if (max < min) max = min;

        oneShotTimer = UnityEngine.Random.Range(min, max);
    }

    private void SetupLoopSource(AudioSource src)
    {
        if (src == null)
            return;

        src.playOnAwake = false;
        src.loop = true;
        src.dopplerLevel = 0f;
        src.spatialBlend = 0f;
    }

    private void SetupOneShotPool()
    {
        if (oneShotPool == null)
            return;

        for (int i = 0; i < oneShotPool.Length; i++)
        {
            AudioSource src = oneShotPool[i];
            if (src == null)
                continue;

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0f;
        }
    }

    private static bool IsFiniteVector3(Vector3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    private static bool IsFiniteFloat3(float3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}