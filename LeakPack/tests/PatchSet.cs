// PatchSet pack PACK.dll NAME... | PatchSet single MODS_DIR NAME... : applies each fix's patches to the game's real code (system Mono, no game) and
// prints, per fix, which game methods got which patch methods. The two lists must be equal: then no fix applies another fix's patches.
using System; using System.IO; using System.Linq; using System.Reflection;
static class PatchSet
{
    static int Main(string[] a)
    {
        bool pack = a[0] == "pack"; var one = pack ? Assembly.LoadFrom(Path.GetFullPath(a[1])) : null;
        foreach (var name in a.Skip(2))
        {
            var asm = one ?? Assembly.LoadFrom(Path.GetFullPath(Path.Combine(a[1], name, name + ".dll")));
            var h = pack ? (HarmonyLib.Harmony)Activator.CreateInstance(asm.GetType("Harmony", true), name) : new HarmonyLib.Harmony(name);
            string error = "";
            try { h.GetType().GetMethod("PatchAll", new[] { typeof(Assembly) }).Invoke(h, new object[] { asm }); }
            catch (Exception e) { while (e.InnerException != null) e = e.InnerException; error = " ERROR " + e.GetType().Name + ": " + e.Message.Split('\n')[0]; }
            var lines = HarmonyLib.Harmony.GetAllPatchedMethods().SelectMany(m => { var i = HarmonyLib.Harmony.GetPatchInfo(m);
                return i.Prefixes.Select(p => new { p, k = "prefix" }).Concat(i.Postfixes.Select(p => new { p, k = "postfix" })).Concat(i.Transpilers.Select(p => new { p, k = "transpiler" })).Concat(i.Finalizers.Select(p => new { p, k = "finalizer" }))
                    .Where(x => x.p.owner == name).Select(x => m.DeclaringType.FullName + "." + m.Name + " " + x.k + " " + x.p.PatchMethod.DeclaringType.FullName + "." + x.p.PatchMethod.Name); }).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Console.WriteLine(name + ": " + lines.Length + " patches" + error + string.Concat(lines.Select(l => "\n    " + l)));
        }
        return 0;
    }
}
