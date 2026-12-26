using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RevertLeakFixes
{
    // Checks that the patches of the fixes really run: why and how, see ../../Common/PatchCheck.cs, which the single mods use. Here one watcher
    // serves all fixes: each patched method is checked after patching and again about every 5 s for the first 5 minutes, one method a frame.
    internal sealed class PatchCheck : MonoBehaviour
    {
        [DllImport("kernel32.dll")] static extern UIntPtr VirtualQuery(IntPtr p, IntPtr info, UIntPtr size);
        static readonly List<KeyValuePair<string, MethodBase>> all = new List<KeyValuePair<string, MethodBase>>();
        static readonly Dictionary<string, int> unmendedOf = new Dictionary<string, int>();
        static PatchCheck watcher; static int unmendedNow;
        float next; int at;

        /// <summary>Methods whose broken jump could not be mended. Only EngineColliderPrune asks, about its own.</summary>
        internal static int Unmended => unmendedOf.TryGetValue("EngineColliderPrune", out int n) ? n : 0;

        internal static void Watch(Harmony h, string name)
        {
            var mine = h.GetPatchedMethods().ToArray();
            unmendedNow = 0; Check(mine, name, true); unmendedOf[name] = unmendedNow;
            foreach (var m in mine) all.Add(new KeyValuePair<string, MethodBase>(name, m));
            if (watcher != null) return;
            var go = new GameObject("LeakPack.PatchCheck"); DontDestroyOnLoad(go); watcher = go.AddComponent<PatchCheck>(); watcher.next = Time.realtimeSinceStartup + 5;
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now > 300) { enabled = false; return; }
            if (now < next) return;
            if (at < all.Count)
            {
                string name = all[at].Key; one[0] = all[at].Value;
                if (at == 0 || all[at - 1].Key != name) unmendedNow = 0;
                Check(one, name, false); at++;
                if (at == all.Count || all[at].Key != name) unmendedOf[name] = unmendedNow;
                return;
            }
            at = 0; next = now + 5;
        }

        // the game destroys this object when it goes back to the main menu
        void OnDestroy() { if (ReferenceEquals(watcher, this)) watcher = null; }

        static readonly MethodBase[] one = new MethodBase[1];

        static bool Ok(long p, IntPtr buf, bool write)
        {
            if (p < 0x10000 || VirtualQuery((IntPtr)p, buf, (UIntPtr)48) == UIntPtr.Zero) return false;
            int state = Marshal.ReadInt32(buf, 32), prot = Marshal.ReadInt32(buf, 36);
            return state == 0x1000 && (prot & 0x101) == 0 && (!write || prot == 0x40);
        }

        static void Check(MethodBase[] methods, string mod, bool first)
        {
            if (IntPtr.Size != 8) return;
            IntPtr buf = Marshal.AllocHGlobal(64); int seen = 0, mended = 0, unmended = 0; string bad = "", done = "";
            try
            {
                foreach (var m in methods)
                {
                    seen++;
                    string name = m.DeclaringType?.Name + "." + m.Name;
                    try
                    {
                        IntPtr p = m.MethodHandle.GetFunctionPointer(); long at = p.ToInt64();
                        if (!Ok(at, buf, false) || Marshal.ReadInt16(p) != 0x25FF) continue;      // not a jump through a cell
                        long cell0 = at + 6 + Marshal.ReadInt32(p, 2);
                        if (Ok(cell0, buf, false) && Ok(Marshal.ReadInt64((IntPtr)cell0), buf, true)) continue;   // cell holds a code address: good
                        long low = (uint)cell0, target = 0; int found = 0;     // only the low 32 bits are right: try every upper half
                        for (long hi = 0; hi < 0x8000; hi++)
                        {
                            long cell = hi << 32 | low;
                            if (!Ok(cell, buf, false) || Marshal.ReadInt64(buf, 24) == 0) continue;
                            long t = Marshal.ReadInt64((IntPtr)cell);
                            if ((t & 7) != 0 || !Ok(t, buf, true) || Marshal.ReadInt32((IntPtr)t) != unchecked((int)0xEC8B4855)) continue;
                            found++; target = t;
                        }
                        if (found != 1 || !Ok(at, buf, true)) { unmended++; bad += " " + name + " (" + found + " candidates)"; continue; }
                        Marshal.WriteInt64(p, 6, target); Marshal.WriteInt32(p, 2, 0);
                        mended++; done += " " + name;
                    }
                    catch (Exception e) { unmended++; bad += " " + name + " (" + e.Message + ")"; }
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            unmendedNow += unmended;
            if (mended > 0) Debug.LogWarning("[" + mod + "] patch check: mended " + mended + " broken jump(s):" + done);
            if (bad != "") Debug.LogError("[" + mod + "] patch check: BROKEN, not mended - this code does not run:" + bad);
            if (first) Debug.Log("[" + mod + "] patch check: " + seen + " patched method(s), " + (seen - unmended) + " good");
        }
    }
}
