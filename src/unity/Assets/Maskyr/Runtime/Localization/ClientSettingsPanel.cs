using Maskyr.Art;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Localization
{
    // Local presentation preferences only. No account IDs, tickets or tokens persisted.
    public sealed class ClientSettingsPanel
    {
        private const string Prefix="Maskyr.Presentation.";
        public PresentationSettings Value{get;private set;}
        public ClientSettingsPanel(string fallbackLocale)
        {
            Value=new PresentationSettings(PlayerPrefs.GetString(Prefix+"Locale",fallbackLocale),
                PlayerPrefs.GetFloat(Prefix+"Master",1),PlayerPrefs.GetFloat(Prefix+"Ambience",1),
                PlayerPrefs.GetFloat(Prefix+"Footsteps",1),PlayerPrefs.GetFloat(Prefix+"Scale",1),
                PlayerPrefs.GetInt(Prefix+"Contrast",0)!=0);
            Apply();
        }
        private void Apply()
        {
            AudioListener.volume=Value.Master;
            PresentationAudio.Ambience=Value.Ambience;
            PresentationAudio.Footsteps=Value.Footsteps;
        }
        private void Save(PresentationSettings next)
        {
            if(Value.Equals(next))return;
            Value=next;Apply();
            PlayerPrefs.SetString(Prefix+"Locale",Value.Locale);
            PlayerPrefs.SetFloat(Prefix+"Master",Value.Master);
            PlayerPrefs.SetFloat(Prefix+"Ambience",Value.Ambience);
            PlayerPrefs.SetFloat(Prefix+"Footsteps",Value.Footsteps);
            PlayerPrefs.SetFloat(Prefix+"Scale",Value.UiScale);
            PlayerPrefs.SetInt(Prefix+"Contrast",Value.HighContrast?1:0);
            PlayerPrefs.Save();
        }
        public void SetLocale(string locale)=>Save(new PresentationSettings(locale,Value.Master,Value.Ambience,
            Value.Footsteps,Value.UiScale,Value.HighContrast));
        public void Draw()
        {
            var locale=Value.Locale;
            GUI.Box(new Rect(20,120,420,300),LocalText.Get("settings-title",locale));
            float master=Slider("settings-master",Value.Master,0,1,160);
            float ambience=Slider("settings-ambience",Value.Ambience,0,1,208);
            float steps=Slider("settings-footsteps",Value.Footsteps,0,1,256);
            float scale=Slider("settings-scale",Value.UiScale,.8f,1.3f,304);
            bool contrast=GUI.Toggle(new Rect(35,357,390,30),Value.HighContrast,LocalText.Get("settings-contrast",locale));
            Save(new PresentationSettings(locale,master,ambience,steps,scale,contrast));
        }
        private float Slider(string key,float value,float min,float max,int y)
        {
            GUI.Label(new Rect(35,y,390,23),LocalText.Get(key,Value.Locale)+"  "+Mathf.RoundToInt(value*100)+"%");
            return GUI.HorizontalSlider(new Rect(35,y+24,385,20),value,min,max);
        }
    }
}
