using System;
using System.Collections.Generic;
using System.Linq;
using SpaceWarp2.API.Configuration;
using UnityEngine;

namespace LeakPack
{
    // All memory leak fixes in one mod, each with a switch in the game's settings (Settings > Mods > Leak Pack; saved in LeakPack-config.json beside
    // the DLL). A switch counts from the next start of the game: a fix that is off is not loaded at all.
    public partial class LeakPackPlugin : Redux.ExtraModTypes.KerbalMod
    {
        sealed class Item { internal string Name; internal Type Plugin; internal ConfigValue<bool> Wanted; }

        readonly List<Item> items = new List<Item>(); string section;

        void Add<T>(string label, string text, bool on = true) where T : KerbalMod
        {
            string name = typeof(T).Namespace;
            var entry = SWConfiguration.Bind(section, label, on, text + " Counts from the next start of the game.");
            items.Add(new Item { Name = name, Plugin = typeof(T), Wanted = new ConfigValue<bool>(entry) });
        }

        public override void OnInitialized()
        {
            base.OnInitialized();
            section = "All";
            var all = new ConfigValue<bool>(SWConfiguration.Bind(section, "Leak Pack", true, "Switches every fix below off or on together. Counts from the next start of the game."));
            Fixes();

            var apart = new HashSet<string>(AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name));
            var off = new List<string>(); var single = new List<string>(); var failed = new List<string>(); int works = 0;
            // the order in which the game started them as single mods: Z to A (it decides whose patch of a shared method runs first)
            foreach (var i in items.OrderByDescending(i => i.Name, StringComparer.Ordinal))
            {
                if (!all.Value || !i.Wanted.Value) off.Add(i.Name);
                else if (apart.Contains(i.Name)) single.Add(i.Name);
                else if (Start(i)) works++;
                else failed.Add(i.Name);
            }
            Debug.Log("[LeakPack] started: " + works + " of " + items.Count + " fixes working" + (off.Count > 0 ? "; switched off: " + string.Join(", ", off) : ""));
            if (single.Count > 0) Debug.LogWarning("[LeakPack] also installed as mods of their own, those are used (take them out of the mods folder): " + string.Join(", ", single));
            if (failed.Count > 0) Debug.LogError("[LeakPack] not working: " + string.Join(", ", failed));
        }

        // A fix catches its own start-up errors and logs them as "[Name] not patched / not active: ...", so an error logged while it starts means it does not work.
        bool Start(Item i)
        {
            bool ok = true;
            Application.LogCallback listen = (text, stack, type) => { if ((type == LogType.Error || type == LogType.Exception) && text.StartsWith("[" + i.Name + "]")) ok = false; };
            Application.logMessageReceived += listen;
            try { ((KerbalMod)gameObject.AddComponent(i.Plugin)).OnInitialized(); }
            catch (Exception e) { ok = false; Debug.LogError("[LeakPack] " + i.Name + " not started: " + e); }
            finally { Application.logMessageReceived -= listen; }
            return ok;
        }
    }
}
