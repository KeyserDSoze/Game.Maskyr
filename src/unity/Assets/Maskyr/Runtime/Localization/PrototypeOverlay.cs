using UnityEngine;
using Maskyr.Crowd;
using Maskyr.Gameplay;
using Maskyr.Rules;
namespace Maskyr.Localization
{
    public sealed class PrototypeOverlay : MonoBehaviour
    {
        private string locale;
        [SerializeField] private PracticeDeathmatch match;
        public void SetMatch(PracticeDeathmatch value) => match = value;
        [SerializeField] private PracticeAbilities abilities;
        public void SetAbilities(PracticeAbilities value) => abilities = value;
        [SerializeField] private PlayerBlend blend;
        public void SetBlend(PlayerBlend value) => blend = value;
        private void Awake() => locale = Application.systemLanguage == SystemLanguage.Italian ? "it" : "en";
        private void OnGUI()
        {
            GUI.Label(new Rect(20,20,600,25), "MASKYR — " + LocalText.Get("motto", locale));
            GUI.Label(new Rect(20,48,600,25), LocalText.Get("prototype", locale));
            GUI.Label(new Rect(20,76,600,25), LocalText.Get("controls", locale));
            if (blend) GUI.Label(new Rect(20,148,600,25), LocalText.Get(blend.IsBlended ? "blended" : "exposed", locale));
            if (abilities)
            {
                GUI.Label(new Rect(20,180,600,25), LocalText.Get("ability-demo", locale));
                GUI.Label(new Rect(20,208,600,25), "Q: " + AbilityLabel("disguise"));
                GUI.Label(new Rect(20,236,600,25), "F: " + AbilityLabel("smoke"));
            }
            if (match && match.Ready)
            {
                var seconds = (match.RemainingMs + 999) / 1000;
                GUI.Label(new Rect(20,268,600,25), LocalText.Get("match-controls", locale));
                GUI.Label(new Rect(20,296,600,25), LocalText.Get("match-score",locale) + ": " + match.Score +
                    "  |  " + LocalText.Get("match-time",locale) + ": " + (seconds/60) + ":" + (seconds%60).ToString("00"));
                GUI.Label(new Rect(20,324,600,25), LocalText.Get("match-target",locale) + ": " +
                    LocalText.Get(AvatarCatalog.At(match.Target-1).Id,locale));
                GUI.Label(new Rect(20,352,600,25), LocalText.Get(match.Running ? match.Feedback : match.Result,locale));
            }
            if (GUI.Button(new Rect(20,108,60,30),"EN")) locale = "en";
            if (GUI.Button(new Rect(86,108,60,30),"IT")) locale = "it";
        }
        private string AbilityLabel(string id)
        {
            var state = abilities.IsActive(id) ? LocalText.Get("active", locale) :
                abilities.Cooldown(id) > 0 ? (abilities.Cooldown(id) / 1000f).ToString("0.0") + " s" :
                LocalText.Get("ready", locale);
            return LocalText.Get(id, locale) + " — " + state;
        }
    }
}
