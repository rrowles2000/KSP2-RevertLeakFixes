using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

// The fixes are the source files of the single mods (../<Name>/src), compiled here unchanged. They say "KerbalMod" and "Harmony"; a type in the
// global namespace is found before one from a using line, so in this DLL both names mean the two types below.

/// <summary>One fix: started by LeakPackPlugin, not by the game.</summary>
public abstract class KerbalMod : MonoBehaviour
{
    public virtual void OnInitialized() { }
}

/// <summary>Harmony whose PatchAll applies the patch classes of one fix only: those in the namespace with the name of its ID.</summary>
public sealed class Harmony : HarmonyLib.Harmony
{
    public Harmony(string id) : base(id) { }

    public new void PatchAll(Assembly assembly)
    {
        int n = 0;
        foreach (var t in HarmonyLib.AccessTools.GetTypesFromAssembly(assembly).Where(t => t.Namespace == Id)) { CreateClassProcessor(t).Patch(); n++; }
        if (n == 0) throw new InvalidOperationException("no classes in namespace " + Id);
    }
}
