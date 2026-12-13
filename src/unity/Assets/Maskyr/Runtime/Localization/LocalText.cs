using System.Collections.Generic;
namespace Maskyr.Localization
{
    public static class LocalText
    {
        private static readonly Dictionary<string, string[]> Entries = new()
        {
            ["motto"] = new[] { "Trust no one.", "Fidati di nessuno." },
            ["prototype"] = new[] { "Development courtyard — movement prototype", "Cortile di sviluppo — prototipo di movimento" },
            ["controls"] = new[] { "WASD / left stick to move; Shift to walk", "WASD / levetta sinistra per muoverti; Shift per camminare" },
            ["blended"] = new[] { "Blended", "Mimetizzato" },
            ["exposed"] = new[] { "Exposed", "Visibile" },
            ["ability-demo"] = new[] { "Ability timer prototype (no visual effects)", "Prototipo timer abilità (senza effetti visivi)" },
            ["disguise"] = new[] { "Disguise", "Travestimento" },
            ["smoke"] = new[] { "Smoke", "Fumogeno" },
            ["active"] = new[] { "Active", "Attiva" },
            ["ready"] = new[] { "Ready", "Pronta" }
        };
        public static string Get(string key, string locale)
        {
            if (!Entries.TryGetValue(key, out var value)) return "[" + key + "]";
            return value[string.Equals(locale, "it", System.StringComparison.OrdinalIgnoreCase) ? 1 : 0];
        }
    }
}
