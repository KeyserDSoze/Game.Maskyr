using UnityEngine;
using Maskyr.Crowd;
namespace Maskyr.Localization
{
    public sealed class PrototypeOverlay : MonoBehaviour
    {
        private string locale;
        [SerializeField] private PlayerBlend blend;
        public void SetBlend(PlayerBlend value) => blend = value;
        private void Awake() => locale = Application.systemLanguage == SystemLanguage.Italian ? "it" : "en";
        private void OnGUI()
        {
            GUI.Label(new Rect(20,20,600,25), "MASKYR — " + LocalText.Get("motto", locale));
            GUI.Label(new Rect(20,48,600,25), LocalText.Get("prototype", locale));
            GUI.Label(new Rect(20,76,600,25), LocalText.Get("controls", locale));
            if (blend) GUI.Label(new Rect(20,148,600,25), LocalText.Get(blend.IsBlended ? "blended" : "exposed", locale));
            if (GUI.Button(new Rect(20,108,60,30),"EN")) locale = "en";
            if (GUI.Button(new Rect(86,108,60,30),"IT")) locale = "it";
        }
    }
}
