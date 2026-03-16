using System.Collections.Generic;
using UnityEngine;

public class ECSZombieDeathFxBridge : MonoBehaviour
{
    [Header("VFX")]
    [SerializeField] private ParticleSystem deathFxPrefab;
    [SerializeField] private float destroyAfter = 3f;

    [Header("Death Audio")]
    [SerializeField] private AudioSource[] oneShotAudioPool;
    [SerializeField] private AudioClip[] deathClips;
    [SerializeField] private float minVolume = 0.7f;
    [SerializeField] private float maxVolume = 1.0f;
    [SerializeField] private float minPitch = 0.92f;
    [SerializeField] private float maxPitch = 1.08f;
    [SerializeField] private float maxSoundDistance = 22f;
    [SerializeField] private bool stealOldestSourceIfBusy = true;

    private static ECSZombieDeathFxBridge instance;

    private struct QueuedDeathEvent
    {
        public Vector3 Position;

        public QueuedDeathEvent(Vector3 position)
        {
            Position = position;
        }
    }

    private static readonly Queue<QueuedDeathEvent> queuedEvents = new Queue<QueuedDeathEvent>();

    private void Awake()
    {
        instance = this;

        ConfigureAudioPool();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public static void Enqueue(Vector3 position)
    {
        if (instance == null)
            return;

        queuedEvents.Enqueue(new QueuedDeathEvent(position));
    }

    private void Update()
    {
        while (queuedEvents.Count > 0)
        {
            QueuedDeathEvent evt = queuedEvents.Dequeue();

            SpawnDeathFx(evt.Position);
            PlayDeathSound(evt.Position);
        }
    }

    private void SpawnDeathFx(Vector3 pos)
    {
        if (deathFxPrefab == null)
            return;

        ParticleSystem fx = Instantiate(deathFxPrefab, pos, Quaternion.identity);
        fx.Play();
        Destroy(fx.gameObject, destroyAfter);
    }

    private void PlayDeathSound(Vector3 pos)
    {
        if (deathClips == null || deathClips.Length == 0)
            return;

        if (oneShotAudioPool == null || oneShotAudioPool.Length == 0)
            return;

        AudioSource src = GetAvailableSource();
        if (src == null)
            return;

        src.transform.position = pos;
        src.clip = deathClips[Random.Range(0, deathClips.Length)];
        src.volume = Random.Range(minVolume, maxVolume);
        src.pitch = Random.Range(minPitch, maxPitch);
        src.maxDistance = maxSoundDistance;
        src.Play();
    }

    private AudioSource GetAvailableSource()
    {
        AudioSource oldest = null;
        float oldestTime = float.MaxValue;

        for (int i = 0; i < oneShotAudioPool.Length; i++)
        {
            AudioSource src = oneShotAudioPool[i];
            if (src == null)
                continue;

            if (!src.isPlaying)
                return src;

            if (src.time < oldestTime)
            {
                oldestTime = src.time;
                oldest = src;
            }
        }

        if (!stealOldestSourceIfBusy)
            return null;

        return oldest;
    }

    private void ConfigureAudioPool()
    {
        if (oneShotAudioPool == null)
            return;

        for (int i = 0; i < oneShotAudioPool.Length; i++)
        {
            AudioSource src = oneShotAudioPool[i];
            if (src == null)
                continue;

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.5f;
            src.maxDistance = maxSoundDistance;
            src.dopplerLevel = 0f;
        }
    }
}