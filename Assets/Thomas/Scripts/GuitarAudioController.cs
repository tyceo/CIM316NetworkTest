using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using XRMultiplayer;

public class GuitarAudioController : NetworkBehaviour
{
    [SerializeField, Header("Guitar Audio Clips")]
    private AudioClip guitarMusic;
    [SerializeField] private AudioClip guitarHitSound;
    [SerializeField] private AudioClip explosionSound;

    [SerializeField, Header("Volume Settings"), Range(0f, 1f)]
    private float musicVolume = 0.7f;
    [SerializeField, Range(0f, 1f)] private float hitVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float explosionVolume = 0.8f;

    [SerializeField, Header("Playback Settings")]
    private bool loopMusic = true;
    [SerializeField] private bool pauseWhenDropped = true;

    private AudioSource musicSource;
    private AudioSource impactSource;
    private MinigameManager minigameManager;
    private NetworkBaseInteractable networkInteractable;
    private XRGrabInteractable grabInteractable;

    private readonly NetworkVariable<float> playbackTime =
        new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly HashSet<ulong> impactedVictims = new();

    private AudioSource suppressedBackgroundSource;
    private bool backgroundSuppressed;
    private bool wasBackgroundPlaying;
    private bool isSwordRoundActive;
    private bool musicPrepared;
    private float lastImpactTime = float.NegativeInfinity;

    private void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
        networkInteractable = GetComponent<NetworkBaseInteractable>();

        musicSource = GetMusicSource();
        impactSource = GetImpactSource();
        ConfigureSources();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        minigameManager = FindFirstObjectByType<MinigameManager>();
        if (minigameManager != null)
        {
            minigameManager.currentMinigame.OnValueChanged += OnSwordRoundStateChanged;
            minigameManager.minigameRunning.OnValueChanged += OnSwordRoundStateChanged;
        }

        if (networkInteractable != null)
        {
            networkInteractable.OnInteractingChanged.AddListener(OnInteractingChanged);
            OnInteractingChanged(networkInteractable.isInteracting);
        }

        playbackTime.OnValueChanged += OnPlaybackTimeChanged;
        playbackTime.Value = IsOwner ? 0f : playbackTime.Value;
        ApplyRoundState();
    }

    public override void OnNetworkDespawn()
    {
        if (minigameManager != null)
        {
            minigameManager.currentMinigame.OnValueChanged -= OnSwordRoundStateChanged;
            minigameManager.minigameRunning.OnValueChanged -= OnSwordRoundStateChanged;
        }

        if (networkInteractable != null)
        {
            networkInteractable.OnInteractingChanged.RemoveListener(OnInteractingChanged);
        }

        playbackTime.OnValueChanged -= OnPlaybackTimeChanged;
        CleanupAudio();
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (isSwordRoundActive && suppressedBackgroundSource != null &&
            suppressedBackgroundSource.isPlaying)
        {
            suppressedBackgroundSource.Pause();
        }
    }

    private void OnSwordRoundStateChanged(int previousValue, int newValue)
    {
        ApplyRoundState();
    }

    private void OnSwordRoundStateChanged(bool previousValue, bool newValue)
    {
        ApplyRoundState();
    }

    private void ApplyRoundState()
    {
        bool swordRoundActive = minigameManager != null &&
            minigameManager.currentMinigame.Value == 2 &&
            minigameManager.minigameRunning.Value;

        if (swordRoundActive == isSwordRoundActive)
        {
            if (swordRoundActive)
            {
                SuppressBackgroundMusic();
            }
            return;
        }

        isSwordRoundActive = swordRoundActive;
        if (isSwordRoundActive)
        {
            impactedVictims.Clear();
            SuppressBackgroundMusic();
        }
        else
        {
            StopGuitarMusic();
            impactedVictims.Clear();
            RestoreBackgroundMusic();
        }
    }

    private void OnInteractingChanged(bool isInteracting)
    {
        if (!IsSpawned || !isSwordRoundActive)
        {
            if (!isInteracting)
            {
                PauseGuitarMusic();
            }
            return;
        }

        if (isInteracting)
        {
            PrepareMusic();
            UnPauseGuitarMusic();
        }
        else if (pauseWhenDropped)
        {
            if (IsOwner && musicSource != null)
            {
                playbackTime.Value = musicSource.isPlaying ? musicSource.time : playbackTime.Value;
            }
            PauseGuitarMusic();
        }
    }

    private void OnPlaybackTimeChanged(float previousValue, float newValue)
    {
        if (networkInteractable != null && networkInteractable.isInteracting &&
            musicSource != null && guitarMusic != null)
        {
            musicSource.time = Mathf.Clamp(newValue, 0f, guitarMusic.length);
        }
    }

    private void PrepareMusic()
    {
        if (guitarMusic == null || musicSource == null)
        {
            return;
        }

        if (!musicPrepared || musicSource.clip != guitarMusic)
        {
            musicSource.Stop();
            musicSource.clip = guitarMusic;
            musicSource.loop = loopMusic;
            musicSource.volume = musicVolume;
            musicSource.time = Mathf.Clamp(playbackTime.Value, 0f, guitarMusic.length);
            musicPrepared = true;
        }
    }

    private void UnPauseGuitarMusic()
    {
        if (guitarMusic == null || musicSource == null)
        {
            return;
        }

        if (!musicSource.isPlaying)
        {
            musicSource.UnPause();
            if (!musicSource.isPlaying)
            {
                musicSource.Play();
            }
        }
    }

    private void PauseGuitarMusic()
    {
        if (musicSource == null)
        {
            return;
        }

        if (musicSource.isPlaying)
        {
            if (pauseWhenDropped)
            {
                musicSource.Pause();
            }
            else
            {
                musicSource.Stop();
            }
        }
    }

    private void StopGuitarMusic()
    {
        if (musicSource == null)
        {
            return;
        }

        musicSource.Stop();
        musicSource.time = 0f;
        musicPrepared = false;
        if (IsOwner)
        {
            playbackTime.Value = 0f;
        }
    }

    public void RequestImpact(NetworkObject victim)
    {
        if (victim == null)
        {
            return;
        }

        PlayImpactRpc(victim.NetworkObjectId);
    }

    [Rpc(SendTo.Everyone)]
    private void PlayImpactRpc(ulong victimNetworkObjectId)
    {
        if (Time.unscaledTime - lastImpactTime < 0.12f ||
            !impactedVictims.Add(victimNetworkObjectId))
        {
            return;
        }

        lastImpactTime = Time.unscaledTime;
        if (impactSource == null)
        {
            return;
        }

        if (guitarHitSound != null)
        {
            impactSource.PlayOneShot(guitarHitSound, hitVolume);
        }
        if (explosionSound != null)
        {
            impactSource.PlayOneShot(explosionSound, explosionVolume);
        }
    }

    private void SuppressBackgroundMusic()
    {
        if (suppressedBackgroundSource == null && minigameManager != null)
        {
            suppressedBackgroundSource = minigameManager.GetComponent<AudioSource>();
        }

        if (suppressedBackgroundSource == null)
        {
            return;
        }

        if (!backgroundSuppressed)
        {
            wasBackgroundPlaying = suppressedBackgroundSource.isPlaying;
            backgroundSuppressed = true;
        }

        if (suppressedBackgroundSource.isPlaying)
        {
            suppressedBackgroundSource.Pause();
        }
    }

    private void RestoreBackgroundMusic()
    {
        if (!backgroundSuppressed || suppressedBackgroundSource == null)
        {
            return;
        }

        if (wasBackgroundPlaying)
        {
            suppressedBackgroundSource.UnPause();
        }

        backgroundSuppressed = false;
        wasBackgroundPlaying = false;
    }

    private void CleanupAudio()
    {
        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.time = 0f;
        }
        if (impactSource != null)
        {
            impactSource.Stop();
        }
        RestoreBackgroundMusic();
    }

    private AudioSource GetMusicSource()
    {
        if (grabInteractable == null)
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
        }

        AudioSource[] sources = GetComponents<AudioSource>();
        if (sources.Length > 0)
        {
            sources[0].playOnAwake = false;
            sources[0].loop = loopMusic;
            sources[0].spatialBlend = 0f;
            return sources[0];
        }

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loopMusic;
        source.spatialBlend = 0f;
        return source;
    }

    private AudioSource GetImpactSource()
    {
        AudioSource[] sources = GetComponents<AudioSource>();
        if (sources.Length > 1)
        {
            sources[1].playOnAwake = false;
            sources[1].loop = false;
            sources[1].spatialBlend = 1f;
            return sources[1];
        }

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        return source;
    }

    private void ConfigureSources()
    {
        if (musicSource != null)
        {
            musicSource.playOnAwake = false;
            musicSource.loop = loopMusic;
            musicSource.volume = musicVolume;
            musicSource.spatialBlend = 0f;
        }
        if (impactSource != null)
        {
            impactSource.playOnAwake = false;
            impactSource.loop = false;
            impactSource.volume = 1f;
            impactSource.spatialBlend = 1f;
        }
    }
}
