using System;
using System.Globalization;
using UnityEngine;

namespace XRMultiplayer
{
    public static class UsernameDraft
    {
        public const int MaximumLength = 16;
        const string k_ApprovedUsernameKey = "MiniMayhem.ApprovedUsername";

        public static string PendingUsername { get; private set; } = string.Empty;

        public static string LastApprovedUsername =>
            PlayerPrefs.GetString(k_ApprovedUsernameKey, string.Empty);

        public static string InitialUsername =>
            string.IsNullOrEmpty(PendingUsername) ? LastApprovedUsername : PendingUsername;

        public static void SetPendingUsername(string username)
        {
            PendingUsername = username;
        }

        public static void MarkApproved(string username)
        {
            PendingUsername = username;
            PlayerPrefs.SetString(k_ApprovedUsernameKey, username);
            PlayerPrefs.Save();
        }

        public static bool TryNormalize(string value, out string normalized, out string error)
        {
            normalized = (value ?? string.Empty).Trim();
            error = string.Empty;

            if (normalized.Length == 0)
            {
                error = "Enter a name.";
                return false;
            }

            if (normalized.Length > MaximumLength)
            {
                error = $"Names must be {MaximumLength} characters or fewer.";
                return false;
            }

            foreach (char character in normalized)
            {
                bool allowed =
                    character is >= 'a' and <= 'z' ||
                    character is >= 'A' and <= 'Z' ||
                    character is >= '0' and <= '9' ||
                    character is ' ' or '_' or '-';
                if (!allowed)
                {
                    error = "Use letters, numbers, spaces, underscores, or hyphens only.";
                    return false;
                }
            }

            if (IsNpcLabel(normalized))
            {
                error = "That name is reserved for an NPC.";
                return false;
            }

            return true;
        }

        static bool IsNpcLabel(string value)
        {
            const string prefix = "NPC ";
            if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string number = value.Substring(prefix.Length);
            return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int index) &&
                   index > 0;
        }
    }
}
