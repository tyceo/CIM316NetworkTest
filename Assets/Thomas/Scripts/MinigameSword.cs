using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(XRGrabInteractable))]
public class MinigameSword : NetworkBehaviour
{
    private MinigameManager minigameManager;

    public XRGrabInteractable GrabInteractable { get; private set; }

    private void Awake()
    {
        GrabInteractable = GetComponent<XRGrabInteractable>();
    }

    public void RequestOwnerDespawn()
    {
        if (NetworkObject == null || !NetworkObject.IsSpawned)
        {
            Destroy(gameObject);
            return;
        }

        if (IsOwner)
        {
            NetworkObject.Despawn(true);
            return;
        }

        DespawnOnOwnerRpc();
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    private void DespawnOnOwnerRpc()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned && IsOwner)
        {
            NetworkObject.Despawn(true);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        minigameManager = FindFirstObjectByType<MinigameManager>();
        if (minigameManager != null)
        {
            minigameManager.RegisterSword(this);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (minigameManager != null)
        {
            minigameManager.UnregisterSword(this);
        }

        base.OnNetworkDespawn();
    }
}
