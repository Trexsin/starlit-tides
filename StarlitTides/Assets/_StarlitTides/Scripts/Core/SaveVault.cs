// SaveVault: the saved numbers worth cheating for, kept in one sealed block.
//
// Pearls, harbour upgrades, Captain's Log stats and claims, owned boats and best scores
// used to be plain PlayerPrefs, which anyone can open and edit (a .plist on macOS, the
// registry on Windows). Now they live together in "ST_Vault": the values, then a
// signature over them (HMAC-SHA256). Change one character and the signature no longer
// fits, so the block is refused. Settings stay in plain PlayerPrefs.
//
//   SaveVault.GetInt("ST_Pearls", 0);  SaveVault.SetInt("ST_Pearls", 5);  SaveVault.Save();
//
// - One block for everything: an old copy brings back the old pearls AND the old
//   purchases, so nothing can be spent twice.
// - It is written twice. If the first copy is damaged the second is used; if both are,
//   the save starts fresh (the refused block is kept in "ST_VaultRejected"). A block that
//   still reads perfectly but isn't signed was edited, not damaged: RunGuard is told.
// - Plain values from before the vault (versions older than 0.3.0) are never read. They
//   carry no signature, so accepting them would let anyone type in their own pearls.
// - In memory the numbers are guarded (Guarded.cs).
//
// The key is inside the game, so someone who takes the program apart can still forge a
// save. That only changes their own harbour: the leaderboard checks scores on the server.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace StarlitTides
{
    public static class SaveVault
    {
        const string Slot = "ST_Vault", Spare = "ST_VaultSpare", Rejected = "ST_VaultRejected";
        const string Header = "1";

        static Dictionary<string, GuardedInt> values;
        static bool dirty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot()
        {
            values = null;
            dirty = false;
            // Phones close games in the background without quitting them: save when the player looks away too.
            Application.quitting -= Save;
            Application.quitting += Save;
            Application.focusChanged -= HandleFocus;
            Application.focusChanged += HandleFocus;
        }

        static void HandleFocus(bool focused) { if (!focused) Save(); }

        // ------------------------------------------------------------------ values

        public static int GetInt(string key, int fallback)
        {
            Load();
            GuardedInt v;
            if (!values.TryGetValue(key, out v)) return fallback;
            if (v.Intact) return v.Value;
            Reload();
            return values.TryGetValue(key, out v) ? v.Value : fallback;
        }

        /// <summary>Kept in memory until Save().</summary>
        public static void SetInt(string key, int value)
        {
            Load();
            values[key] = new GuardedInt(value);
            dirty = true;
        }

        public static void DeleteKey(string key)
        {
            Load();
            if (values.Remove(key)) dirty = true;
        }

        public static void Save()
        {
            if (values == null || !dirty) return;
            foreach (GuardedInt v in values.Values) if (!v.Intact) { Reload(); return; }   // never sign a changed value
            string block = Seal(values);
            PlayerPrefs.SetString(Slot, block);
            PlayerPrefs.SetString(Spare, block);
            PlayerPrefs.Save();
            dirty = false;
        }

        // ------------------------------------------------------------------ loading

        static void Load()
        {
            if (values != null) return;
            string block = PlayerPrefs.GetString(Slot, ""), spare = PlayerPrefs.GetString(Spare, "");
            bool blockReads, spareReads;
            if (TryOpen(block, out values, out blockReads)) return;
            if (TryOpen(spare, out values, out spareReads)) { dirty = true; return; }   // (the next save repairs the first copy)

            values = new Dictionary<string, GuardedInt>();
            if (block.Length > 0)
            {
                PlayerPrefs.SetString(Rejected, block);
                if (blockReads && (spareReads || spare.Length == 0)) RunGuard.NoteEditedSave();
                Debug.LogWarning("[Starlit Tides] The save was changed outside the game or damaged, so it starts fresh.");
            }
            dirty = true;
            Save();
        }

        // Memory was changed: go back to the last sealed save.
        static void Reload()
        {
            RunGuard.MarkTampered(RunGuard.Memory, "the save changed in memory");
            values = null;
            dirty = false;
            Load();
        }

        // ------------------------------------------------------------------ the sealed block: base64(values) . base64(signature)

        static string Seal(Dictionary<string, GuardedInt> from)
        {
            var text = new StringBuilder(Header);
            foreach (KeyValuePair<string, GuardedInt> v in from)
                text.Append('\n').Append(v.Key).Append('=').Append(v.Value.Value.ToString(CultureInfo.InvariantCulture));
            byte[] payload = Encoding.UTF8.GetBytes(text.ToString());
            return Convert.ToBase64String(payload) + "." + Convert.ToBase64String(Sign(payload));
        }

        // reads: every line makes sense, signed or not.
        static bool TryOpen(string block, out Dictionary<string, GuardedInt> opened, out bool reads)
        {
            opened = null;
            reads = false;
            int dot = block.IndexOf('.');
            if (dot <= 0) return false;
            byte[] payload, signature;
            try
            {
                payload = Convert.FromBase64String(block.Substring(0, dot));
                signature = Convert.FromBase64String(block.Substring(dot + 1));
            }
            catch (FormatException) { return false; }

            var read = new Dictionary<string, GuardedInt>();
            string[] lines = Encoding.UTF8.GetString(payload).Split('\n');
            reads = lines[0] == Header && signature.Length == 32;
            for (int i = 1; i < lines.Length; i++)
            {
                int eq = lines[i].LastIndexOf('=');
                int value;
                if (eq > 0 && int.TryParse(lines[i].Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    read[lines[i].Substring(0, eq)] = new GuardedInt(value);
                else reads = false;
            }
            if (!Same(signature, Sign(payload))) return false;
            opened = read;
            return true;
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Never change these: every existing save would be refused.
        static readonly byte[] KeyA = { 0x5D, 0xE1, 0x0B, 0x97, 0x3C, 0xA8, 0x72, 0x1F, 0xC6, 0x44, 0xB9, 0x08, 0xEE, 0x63, 0x2A, 0xD5 };
        static readonly byte[] KeyB = { 0x91, 0x36, 0xFA, 0x4D, 0x80, 0x1B, 0xCF, 0x65, 0x29, 0xB2, 0x57, 0xE3, 0x0C, 0x9E, 0x78, 0xA4 };

        static byte[] Sign(byte[] payload)
        {
            byte[] key = new byte[KeyA.Length + KeyB.Length];
            for (int i = 0; i < KeyA.Length; i++)
            {
                key[2 * i] = (byte)(KeyA[i] ^ (i * 29 + 7));
                key[2 * i + 1] = (byte)(KeyB[KeyB.Length - 1 - i] ^ KeyA[i]);
            }
            using (var hmac = new HMACSHA256(key)) return hmac.ComputeHash(payload);
        }
    }
}
