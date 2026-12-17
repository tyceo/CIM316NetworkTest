using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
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

    private AudioSource musicSource;
    private AudioSource impactSource;
    private MinigameManager minigameManager;
    private XRGrabInteractable guitarGrabInteractable;

    private readonly NetworkVariable<bool> guitarMusicRequested =
        new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly HashSet<ulong> impactedVictims = new();

    private AudioSource suppressedBackgroundSource;
    private bool backgroundSuppressed;
    private bool wasBackgroundPlaying;
    private bool isSwordRoundActive;
    private bool swordRoundHasEnded;
    private bool pickupRequestPending;
    private bool pickupRequestSent;
    private float lastImpactTime = float.NegativeInfinity;

    private void Awake()
    {
        guitarGrabInteractable = GetComponent<XRGrabInteractable>();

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

        if (guitarGrabInteractable != null)
        {
            guitarGrabInteractable.selectEntered.AddListener(OnGuitarGrabbed);
        }
        else
        {
            Debug.LogError("GuitarAudioController requires an XRGrabInteractable.", this);
        }

        guitarMusicRequested.OnValueChanged += OnGuitarMusicRequestedChanged;
        ApplyRoundState();
        ApplyGuitarMusicState();
    }

    public override void OnNetworkDespawn()
    {
        if (minigameManager != null)
        {
            minigameManager.currentMinigame.OnValueChanged -= OnSwordRoundStateChanged;
            minigameManager.minigameRunning.OnValueChanged -= OnSwordRoundStateChanged;
        }

        if (guitarGrabInteractable != null)
        {
            guitarGrabInteractable.selectEntered.RemoveListener(OnGuitarGrabbed);
        }

        guitarMusicRequested.OnValueChanged -= OnGuitarMusicRequestedChanged;
        ClearPickupRequest();
        CleanupAudio();
        base.OnNetworkDespawn();
    }

    public override void OnGainedOwnership()
    {
        base.OnGainedOwnership();

        if (pickupRequestSent && !guitarMusicRequested.Value && !swordRoundHasEnded)
        {
            pickupRequestPending = true;
            pickupRequestSent = false;
            RecordMusicStartRequest();
        }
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

            ApplyGuitarMusicState();
            return;
        }

        isSwordRoundActive = swordRoundActive;
        Debug.Log($"Sword round active state changed: {isSwordRoundActive}.", this);

        if (isSwordRoundActive)
        {
            swordRoundHasEnded = false;
            impactedVictims.Clear();
            SuppressBackgroundMusic();
            ApplyGuitarMusicState();
        }
        else
        {
            swordRoundHasEnded = true;
            ClearPickupRequest();
            if (HasAuthority && guitarMusicRequested.Value)
            {
                guitarMusicRequested.Value = false;
            }

            StopGuitarMusic();
            impactedVictims.Clear();
            RestoreBackgroundMusic();
        }
    }

    private void OnGuitarGrabbed(SelectEnterEventArgs args)
    {
        string interactorName = args.interactorObject.transform.name;
        Debug.Log($"XR grab detected by {interactorName}.", this);

        if (!IsSpawned || swordRoundHasEnded || guitarMusicRequested.Value ||
            pickupRequestPending || pickupRequestSent)
        {
            return;
        }

        pickupRequestPending = true;
        Debug.Log("Music start requested by guitar pickup.", this);

        if (HasAuthority)
        {
            RecordMusicStartRequest();
        }
        else
        {
            RequestStartGuitarMusicRpc();
            pickupRequestSent = true;
        }
    }

    [Rpc(SendTo.Authority, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestStartGuitarMusicRpc()
    {
        RecordMusicStartRequest();
    }

    private void RecordMusicStartRequest()
    {
        if (!HasAuthority || !IsSpawned || swordRoundHasEnded ||
            guitarMusicRequested.Value)
        {
            return;
        }

        pickupRequestPending = false;
        pickupRequestSent = true;
        guitarMusicRequested.Value = true;
        ApplyGuitarMusicState();
    }

    private void OnGuitarMusicRequestedChanged(bool previousValue, bool newValue)
    {
        Debug.Log($"Network music state changed: {previousValue} -> {newValue}.", this);

        if (newValue)
        {
            pickupRequestPending = false;
            pickupRequestSent = true;
        }
        else if (!isSwordRoundActive)
        {
            ClearPickupRequest();
        }

        ApplyGuitarMusicState();
    }

    private void ApplyGuitarMusicState()
    {
        if (isSwordRoundActive && guitarMusicRequested.Value)
        {
            PlayGuitarMusic();
        }
        else
        {
            StopGuitarMusic();
        }
    }

    private void PlayGuitarMusic()
    {
        if (guitarMusic == null || musicSource == null)
        {
            Debug.LogWarning("Cannot start guitar music because its clip or AudioSource is missing.", this);
            return;
        }

        if (musicSource.isPlaying && musicSource.clip == guitarMusic)
        {
            return;
        }

        musicSource.clip = guitarMusic;
        musicSource.loop = true;
        musicSource.volume = musicVolume;
        musicSource.time = 0f;
        musicSource.Play();
        Debug.Log("Guitar music started.", this);
    }

    private void StopGuitarMusic()
    {
        if (musicSource == null)
        {
            return;
        }

        bool wasPlaying = musicSource.isPlaying;
        musicSource.Stop();
        musicSource.time = 0f;
        if (wasPlaying)
        {
            Debug.Log("Guitar music stopped.", this);
        }
    }

    private void ClearPickupRequest()
    {
        pickupRequestPending = false;
        pickupRequestSent = false;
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
            StopGuitarMusic();
        }
        if (impactSource != null)
        {
            impactSource.Stop();
        }
        RestoreBackgroundMusic();
    }

    private AudioSource GetMusicSource()
    {
        AudioSource[] sources = GetComponents<AudioSource>();
        if (sources.Length > 0)
        {
            sources[0].playOnAwake = false;
            sources[0].loop = true;
            sources[0].spatialBlend = 0f;
            return sources[0];
        }

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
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
            musicSource.loop = true;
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
