using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using XRMultiplayer;

[RequireComponent(typeof(Collider))]
public class SwordDamageTrigger : MonoBehaviour
{
    [SerializeField] private float sameTargetCooldown = 0.5f;

    private MinigameSword sword;
    private Collider triggerCollider;
    private readonly Dictionary<ulong, float> lastHumanHitTimes = new();
    private readonly Dictionary<NPCCompetitor, float> lastNpcHitTimes = new();

    private void Awake()
    {
        sword = GetComponentInParent<MinigameSword>();
        triggerCollider = GetComponent<Collider>();

        if (triggerCollider != null && !triggerCollider.isTrigger)
        {
            Debug.LogWarning(
                "SwordDamageTrigger should be placed on a trigger collider.",
                this
            );
        }

        int swordDamageLayer = LayerMask.NameToLayer("SwordDamage");
        if (swordDamageLayer == -1)
        {
            Debug.LogError(
                "Layer 'SwordDamage' does not exist. Create it in Project Settings > Tags and Layers.",
                this
            );
        }
        else if (gameObject.layer != swordDamageLayer)
        {
            Debug.LogWarning(
                "SwordDamageTrigger is not on the SwordDamage layer.",
                this
            );
        }

        if (sword == null)
        {
            Debug.LogError(
                "SwordDamageTrigger could not find a MinigameSword on a parent object.",
                this
            );
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!CanLocalClientReportSwordHit())
        {
            return;
        }

        if (other.GetComponentInParent<MinigameSword>() == sword)
        {
            return;
        }

        TryHitHuman(other);
        TryHitNpc(other);
    }

    private bool CanLocalClientReportSwordHit()
    {
        if (sword == null ||
            sword.NetworkObject == null ||
            !sword.NetworkObject.IsSpawned ||
            NetworkManager.Singleton == null)
        {
            return false;
        }

        int swordDamageLayer = LayerMask.NameToLayer("SwordDamage");
        if (swordDamageLayer != -1 && gameObject.layer != swordDamageLayer)
        {
            return false;
        }

        return sword.NetworkObject.OwnerClientId ==
               NetworkManager.Singleton.LocalClientId;
    }

    private void TryHitHuman(Collider other)
    {
        HumanCompetitorElimination victimElimination =
            other.GetComponentInParent<HumanCompetitorElimination>();

        if (victimElimination == null ||
            victimElimination.IsEliminated ||
            !victimElimination.TryGetComponent(out XRINetworkPlayer victimPlayer))
        {
            return;
        }

        if (victimPlayer.OwnerClientId == sword.NetworkObject.OwnerClientId)
        {
            return;
        }

        if (IsHumanOnCooldown(victimPlayer.OwnerClientId))
        {
            return;
        }

        lastHumanHitTimes[victimPlayer.OwnerClientId] = Time.time;
        victimElimination.RequestElimination(sword.NetworkObject);
    }

    private void TryHitNpc(Collider other)
    {
        NPCCompetitor npc = other.GetComponentInParent<NPCCompetitor>();

        if (npc == null || npc.IsEliminated)
        {
            return;
        }

        if (IsNpcOnCooldown(npc))
        {
            return;
        }

        lastNpcHitTimes[npc] = Time.time;
        npc.RequestElimination(sword.NetworkObject);
    }

    private bool IsHumanOnCooldown(ulong victimClientId)
    {
        return lastHumanHitTimes.TryGetValue(victimClientId, out float lastHitTime) &&
               Time.time - lastHitTime < sameTargetCooldown;
    }

    private bool IsNpcOnCooldown(NPCCompetitor npc)
    {
        return lastNpcHitTimes.TryGetValue(npc, out float lastHitTime) &&
               Time.time - lastHitTime < sameTargetCooldown;
    }
}
