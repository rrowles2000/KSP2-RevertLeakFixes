using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;

namespace RevertLeakFixes
{
    // Checks that this mod's patches really run (compiled into each mod). Harmony 2.3.6 on KSP2 Redux sometimes writes a patched
    // method's start-up jump with an address cut to 32 bits; the method then throws NullReferenceException at its first instruction
    // on every call, so neither the game's code there nor the patch runs - and PatchAll still reports success. Seen in a test run
    // with this mod set (Module_Engine.OnDestroy failed all session, the engine collider lookup was never emptied).
    // Each of this mod's patched methods is checked after patching and about every 5 s for 5 minutes (a later patch by any mod rewrites
    // the jump). One method a frame, and each mod starts at its own time: all mods in one frame cost 55-110 ms every 5 s (25 Dec 2026). A broken jump is mended when its real address can be found exactly once; otherwise it is logged as an error.
    internal sealed class PatchCheck : MonoBehaviour
    {
        [DllImport("kernel32.dll")] static extern UIntPtr VirtualQuery(IntPtr p, IntPtr info, UIntPtr size);
        static Harmony harmony; static string mod;
        /// <summary>Patched methods of this mod whose jump is broken and could not be mended (their code does not run).</summary>
        internal static int Unmended { get; private set; }
        static MethodBase[] mine; static int unmendedNow;
        float next, relist; int at;

        internal static void Watch(Harmony h, string name)
        {
            harmony = h; mod = name;
            mine = h.GetPatchedMethods().ToArray();         // walks every mod's patches: slow, so not on every round
            unmendedNow = 0; Check(mine, true); Unmended = unmendedNow; unmendedNow = 0;
            var go = new GameObject(name + ".PatchCheck"); DontDestroyOnLoad(go); var c = go.AddComponent<PatchCheck>();
            float own = Math.Abs(name.GetHashCode() % 997) / 997f;
            c.next = Time.realtimeSinceStartup + 5 * own; c.relist = Time.realtimeSinceStartup + 20 + 40 * own;
        }

        void Update()
        {
            if (Time.realtimeSinceStartup > 300) { enabled = false; return; }
            float now = Time.realtimeSinceStartup;
            if (now < next || harmony == null) return;
            if (at == 0 && now > relist) { relist = now + 60; mine = harmony.GetPatchedMethods().ToArray(); return; }     // methods patched later on
            if (at < mine.Length) { one[0] = mine[at++]; Check(one, false); return; }
            at = 0; Unmended = unmendedNow; unmendedNow = 0; next = now + 5;
        }

        static readonly MethodBase[] one = new MethodBase[1];

        static bool Ok(long p, IntPtr buf, bool write)
        {
            if (p < 0x10000 || VirtualQuery((IntPtr)p, buf, (UIntPtr)48) == UIntPtr.Zero) return false;
            int state = Marshal.ReadInt32(buf, 32), prot = Marshal.ReadInt32(buf, 36);
            return state == 0x1000 && (prot & 0x101) == 0 && (!write || prot == 0x40);
        }

        static void Check(MethodBase[] methods, bool first)
        {
            if (IntPtr.Size != 8 || harmony == null) return;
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
