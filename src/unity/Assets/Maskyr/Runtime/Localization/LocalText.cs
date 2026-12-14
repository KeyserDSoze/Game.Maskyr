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
            ["ready"] = new[] { "Ready", "Pronta" },
            ["match-score"] = new[] { "Score", "Punteggio" },
            ["match-target"] = new[] { "Target archetype", "Archetipo bersaglio" },
            ["match-time"] = new[] { "Time", "Tempo" },
            ["match-find"] = new[] { "Find your target", "Trova il bersaglio" },
            ["match-hit"] = new[] { "Target eliminated", "Bersaglio eliminato" },
            ["match-wrong"] = new[] { "Wrong rival", "Avversario sbagliato" },
            ["match-civilian"] = new[] { "Civilian penalty", "Penalità civile" },
            ["match-miss"] = new[] { "No visible target in range", "Nessun bersaglio visibile a portata" },
            ["match-rejected"] = new[] { "Strike unavailable", "Attacco non disponibile" },
            ["match-eliminated"] = new[] { "Eliminated — waiting to respawn", "Eliminato — in attesa di rientro" },
            ["match-win"] = new[] { "Practice victory", "Vittoria allenamento" },
            ["match-loss"] = new[] { "Practice defeat", "Sconfitta allenamento" },
            ["match-draw"] = new[] { "Practice draw", "Pareggio allenamento" },
            ["match-controls"] = new[] { "E / west button: strike (offline practice)", "E / pulsante ovest: attacca (allenamento offline)" },
            ["color-1"] = new[] { "Red", "Rosso" },
            ["color-2"] = new[] { "Blue", "Blu" },
            ["color-3"] = new[] { "Green", "Verde" },
            ["color-4"] = new[] { "Ochre", "Ocra" },
            ["noble"] = new[] { "The Noble", "Il Nobile" },
            ["alchemist"] = new[] { "The Alchemist", "L’Alchimista" },
            ["mercenary"] = new[] { "The Mercenary", "Il Mercenario" },
            ["phantom"] = new[] { "The Phantom", "Il Fantasma" }
        };
        public static string Get(string key, string locale)
        {
            if (!Entries.TryGetValue(key, out var value)) return "[" + key + "]";
            return value[string.Equals(locale, "it", System.StringComparison.OrdinalIgnoreCase) ? 1 : 0];
        }
    }
}
