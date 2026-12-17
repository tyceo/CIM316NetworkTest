using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace XRMultiplayer
{
    public class SessionUsernameRegistry : NetworkBehaviour
    {
        public struct UsernameClaim : INetworkSerializable, IEquatable<UsernameClaim>
        {
            public ulong ClientId;
            public FixedString64Bytes Username;

            public UsernameClaim(ulong clientId, FixedString64Bytes username)
            {
                ClientId = clientId;
                Username = username;
            }

            public void NetworkSerialize<T>(BufferSerializer<T> serializer)
                where T : IReaderWriter
            {
                serializer.SerializeValue(ref ClientId);
                serializer.SerializeValue(ref Username);
            }

            public bool Equals(UsernameClaim other) =>
                ClientId == other.ClientId && Username.Equals(other.Username);

            public override bool Equals(object obj) =>
                obj is UsernameClaim other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(ClientId, Username);
        }

        public static SessionUsernameRegistry Instance { get; private set; }
        public static event Action<SessionUsernameRegistry> RegistrySpawned;

        public event Action<uint, bool, string, string> ReservationCompleted;

        readonly NetworkList<UsernameClaim> m_Claims = new(
            null,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            RegistrySpawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            if (Instance == this)
            {
                Instance = null;
            }

            base.OnNetworkDespawn();
        }

        public void RequestReservation(string requestedName, uint requestId)
        {
            if (!UsernameDraft.TryNormalize(requestedName, out string normalized, out string error))
            {
                CompleteReservation(requestId, false, string.Empty, error, NetworkManager.LocalClientId);
                return;
            }

            FixedString64Bytes name = new(normalized);
            if (HasRegistryAuthority())
            {
                ApplyReservation(NetworkManager.LocalClientId, name, requestId);
            }
            else
            {
                RequestReservationRpc(name, requestId);
            }
        }

        [Rpc(SendTo.Authority, InvokePermission = RpcInvokePermission.Everyone)]
        void RequestReservationRpc(
            FixedString64Bytes requestedName,
            uint requestId,
            RpcParams rpcParams = default)
        {
            ApplyReservation(rpcParams.Receive.SenderClientId, requestedName, requestId);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void ReservationResultRpc(
            bool approved,
            FixedString64Bytes username,
            FixedString64Bytes reason,
            uint requestId,
            RpcParams rpcParams = default)
        {
            ReservationCompleted?.Invoke(
                requestId,
                approved,
                username.ToString(),
                reason.ToString());
        }

        void ApplyReservation(ulong clientId, FixedString64Bytes requestedName, uint requestId)
        {
            if (!HasRegistryAuthority())
            {
                CompleteReservation(
                    requestId,
                    false,
                    string.Empty,
                    "The username service is not available.",
                    clientId);
                return;
            }

            if (!UsernameDraft.TryNormalize(
                    requestedName.ToString(),
                    out string normalized,
                    out string error))
            {
                CompleteReservation(requestId, false, string.Empty, error, clientId);
                return;
            }

            for (int i = 0; i < m_Claims.Count; i++)
            {
                UsernameClaim claim = m_Claims[i];
                if (claim.ClientId != clientId &&
                    string.Equals(
                        claim.Username.ToString(),
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                {
                    CompleteReservation(
                        requestId,
                        false,
                        string.Empty,
                        "That name is already in use in this room.",
                        clientId);
                    return;
                }
            }

            RemoveClaimsForClient(clientId);
            m_Claims.Add(new UsernameClaim(clientId, new FixedString64Bytes(normalized)));
            CompleteReservation(requestId, true, normalized, string.Empty, clientId);
        }

        void CompleteReservation(
            uint requestId,
            bool approved,
            string username,
            string reason,
            ulong clientId)
        {
            if (NetworkManager != null && clientId == NetworkManager.LocalClientId)
            {
                ReservationCompleted?.Invoke(requestId, approved, username, reason);
                return;
            }

            ReservationResultRpc(
                approved,
                new FixedString64Bytes(username),
                new FixedString64Bytes(reason),
                requestId,
                RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (HasRegistryAuthority())
            {
                RemoveClaimsForClient(clientId);
            }
        }

        void RemoveClaimsForClient(ulong clientId)
        {
            for (int i = m_Claims.Count - 1; i >= 0; i--)
            {
                if (m_Claims[i].ClientId == clientId)
                {
                    m_Claims.RemoveAt(i);
                }
            }
        }

        bool HasRegistryAuthority()
        {
            if (!IsSpawned || NetworkManager == null)
            {
                return false;
            }

            if (NetworkManager.DistributedAuthorityMode)
            {
                return IsOwner &&
                       NetworkManager.LocalClient.IsSessionOwner &&
                       OwnerClientId == NetworkManager.CurrentSessionOwner;
            }

            return NetworkManager.IsServer;
        }
    }
}
