// SameIL PACK.dll MODS_DIR NAME... : is every method of each single mod in the pack with the same instructions? Prints what differs.
// "Harmony" and "KerbalMod" are the pack's own types (src/Shared.cs), so those two names are made equal first; PatchCheck is the pack's own.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.RegularExpressions; using Mono.Cecil; using Mono.Cecil.Cil;
static class SameIL
{
    static string Fix(string s) { return Regex.Replace(s.Replace("Redux.ExtraModTypes.KerbalMod", "KerbalMod"), @"HarmonyLib\.Harmony(?![A-Za-z])", "Harmony"); }
    static string Op(object o)
    {
        if (o is Instruction i) return "@" + i.Offset.ToString("x"); if (o is Instruction[] a) return string.Join(",", a.Select(x => "@" + x.Offset.ToString("x")));
        if (o is VariableDefinition v) return "v" + v.Index; if (o is ParameterDefinition p) return "p" + p.Index; return Fix(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture));
    }
    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> t) { return t.SelectMany(x => new[] { x }.Concat(All(x.NestedTypes))); }
    static string Body(MethodDefinition m)
    {
        if (!m.HasBody) return "none";
        return string.Join("\n", m.Body.Variables.Select(v => "var " + Fix(v.VariableType.FullName)).Concat(m.Body.Instructions.Select(i => i.Offset.ToString("x") + " " + i.OpCode + " " + Op(i.Operand)))
            .Concat(m.Body.ExceptionHandlers.Select(e => "eh " + e.HandlerType + " " + e.TryStart?.Offset + " " + e.TryEnd?.Offset + " " + e.HandlerStart?.Offset + " " + e.HandlerEnd?.Offset + " " + e.CatchType)));
    }
    static string Attr(ICustomAttributeProvider p) { return string.Join(";", p.CustomAttributes.Select(a => a.AttributeType.FullName + "(" + string.Join(",", a.ConstructorArguments.Select(x => x.Type + "=" + (x.Value is CustomAttributeArgument[] l ? string.Join("|", l.Select(y => y.Value)) : x.Value))) + ")")); }
    static int Main(string[] a)
    {
        var dir = new DefaultAssemblyResolver(); dir.AddSearchDirectory(AppDomain.CurrentDomain.BaseDirectory); var with = new ReaderParameters { AssemblyResolver = dir };    // the game's DLLs are copied beside this program
        var pack = All(ModuleDefinition.ReadModule(a[0], with).Types).ToDictionary(t => t.FullName); int bad = 0, same = 0, mods = 0;
        foreach (var name in a.Skip(2))
        {
            var seen = new HashSet<string>(); var diff = new List<string>(); int n = 0; mods++;
            foreach (var t in All(ModuleDefinition.ReadModule(Path.Combine(a[1], name, name + ".dll"), with).Types).Where(t => t.FullName != "<Module>" && !t.FullName.StartsWith("RevertLeakFixes.PatchCheck")))
            {
                seen.Add(t.FullName); if (!pack.TryGetValue(t.FullName, out var u)) { diff.Add("no type " + t.FullName); continue; }
                if (Attr(t) != Attr(u) || Fix(t.BaseType?.FullName ?? "") != Fix(u.BaseType?.FullName ?? "")) diff.Add("attributes / base " + t.FullName);
                if (string.Join(";", t.Fields.Select(f => f.FullName + f.Constant)) != string.Join(";", u.Fields.Select(f => f.FullName + f.Constant))) diff.Add("fields " + t.FullName);
                foreach (var m in t.Methods)
                {
                    var o = u.Methods.FirstOrDefault(x => x.FullName == m.FullName); n++;
                    if (o == null) diff.Add("no method " + m.FullName); else if (Attr(m) != Attr(o) || Body(m) != Body(o)) diff.Add("differs " + m.FullName.Split(' ').Last()); else same++;
                }
                foreach (var m in u.Methods) if (!t.Methods.Any(x => x.FullName == m.FullName)) diff.Add("new method " + m.FullName);
            }
            foreach (var t in pack.Values) if (t.FullName.StartsWith(name + ".") && !seen.Contains(t.FullName)) diff.Add("new type " + t.FullName);
            if (diff.Count > 0) Console.WriteLine(name + ": " + n + " methods, " + diff.Count + " differences" + string.Concat(diff.Select(d => "\n    " + d))); bad += diff.Count;
        }
        Console.WriteLine("SameIL: " + mods + " mods, " + same + " methods the same, " + bad + " differences"); return bad == 0 ? 0 : 1;
    }
}
