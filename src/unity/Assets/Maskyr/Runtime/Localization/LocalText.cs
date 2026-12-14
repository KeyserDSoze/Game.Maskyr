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
            ["decoy"] = new[] { "Decoy", "Esca" },
            ["morph"] = new[] { "Morph", "Mimetismo" },
            ["reveal"] = new[] { "Reveal", "Rivelazione" },
            ["poison"] = new[] { "Poison", "Veleno" },
            ["silence"] = new[] { "Silence", "Silenzio" },
            ["blink"] = new[] { "Blink", "Scatto" },
            ["silence-active"] = new[] { "Reveal protection active", "Protezione rivelazione attiva" },
            ["poison-active"] = new[] { "Marked by poison", "Marchiato dal veleno" },
            ["revealed-target"] = new[] { "Target", "Bersaglio" },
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
            ["phantom"] = new[] { "The Phantom", "Il Fantasma" },
            ["network-title"] = new[] { "Local network test arena", "Arena di rete locale" },
            ["network-idle"] = new[] { "Sign in to find a practice match", "Accedi per trovare una partita di prova" },
            ["network-login"] = new[] { "Complete sign-in in your browser", "Completa l’accesso nel browser" },
            ["network-profile"] = new[] { "Choose your saved profile loadout", "Scegli il loadout del profilo" },
            ["profile-title"] = new[] { "Player profile", "Profilo giocatore" },
            ["profile-level"] = new[] { "Level", "Livello" },
            ["profile-character"] = new[] { "Character", "Personaggio" },
            ["profile-skills"] = new[] { "Skills (1–2)", "Abilità (1–2)" },
            ["profile-locked"] = new[] { "locked", "bloccato" },
            ["profile-save"] = new[] { "Save and find practice match", "Salva e trova allenamento" },
            ["profile-practice"] = new[] { "Practice: all 8 skills, no XP; saved loadout separate.", "Allenamento: 8 abilità, niente XP; loadout separato." },
            ["network-queued"] = new[] { "Searching for four players", "Ricerca di quattro giocatori" },
            ["network-connecting"] = new[] { "Connecting to test server", "Connessione al server di prova" },
            ["network-waiting"] = new[] { "Waiting for all admitted players", "In attesa di tutti i giocatori ammessi" },
            ["network-running"] = new[] { "Online practice — no XP", "Allenamento online — nessun XP" },
            ["network-finished"] = new[] { "Practice match finished", "Partita di allenamento terminata" },
            ["network-aborted"] = new[] { "Practice match interrupted", "Partita di allenamento interrotta" },
            ["network-cancelled"] = new[] { "Cancelled", "Annullato" },
            ["network-error"] = new[] { "Local connection or login failed", "Connessione locale o accesso non riusciti" },
            ["network-start"] = new[] { "Sign in and find match", "Accedi e trova partita" },
            ["network-cancel"] = new[] { "Cancel / disconnect", "Annulla / disconnetti" },
            ["network-controls"] = new[] { "WASD / left stick; Shift walk; E strike; 1–8 skills", "WASD / levetta; Shift cammina; E attacca; 1–8 abilità" }
        };
        public static string Get(string key, string locale)
        {
            if (!Entries.TryGetValue(key, out var value)) return "[" + key + "]";
            return value[string.Equals(locale, "it", System.StringComparison.OrdinalIgnoreCase) ? 1 : 0];
        }
    }
}
