using System;
using System.Collections.Generic;
using System.Linq;
using Maskyr.Localization;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Networking
{
    // Development UI only: server is the sole authority for unlocked content.
    public sealed class ProfilePanel
    {
        private readonly ProgressionMessage profile;
        private readonly List<string> skills=new();
        private string character;
        public bool Confirmed {get;private set;}
        public LoadoutMessage Selection=>new LoadoutMessage{characterId=character,skills=skills.ToArray()};
        public ProfilePanel(ProgressionMessage profile,LoadoutMessage saved)
        {
            this.profile=profile??throw new ArgumentNullException(nameof(profile));
            if(saved==null||!Contains(profile.unlockedCharacters,saved.characterId)||saved.skills==null||
                saved.skills.Length<1||saved.skills.Length>2||saved.skills.Distinct().Count()!=saved.skills.Length||
                saved.skills.Any(id=>!Contains(profile.unlockedSkills,id)))
                throw new InvalidOperationException("Invalid saved profile selection.");
            character=saved.characterId;skills.AddRange(saved.skills);
        }
        private static bool Contains(string[] values,string id)=>values!=null&&Array.IndexOf(values,id)>=0;
        public void Draw(string locale)
        {
            GUI.Box(new Rect(20,120,420,340),LocalText.Get("profile-title",locale));
            GUI.Label(new Rect(35,148,390,24),LocalText.Get("profile-level",locale)+": "+profile.level+
                "   |   XP: "+profile.totalXp);
            GUI.Label(new Rect(35,178,390,24),LocalText.Get("profile-character",locale));
            for(int i=0;i<AvatarCatalog.Count;i++)
            {
                string id=AvatarCatalog.At(i).Id;
                bool allowed=Contains(profile.unlockedCharacters,id);
                var rect=new Rect(35+(i%2)*190,204+(i/2)*28,184,26);
                bool wasEnabled=GUI.enabled;
                GUI.enabled=wasEnabled&&allowed&&!Confirmed;
                if(GUI.Button(rect,(character==id?"* ":"")+LocalText.Get(id,locale)+
                    (allowed?"":" ("+LocalText.Get("profile-locked",locale)+")")))character=id;
                GUI.enabled=wasEnabled;
            }
            GUI.Label(new Rect(35,264,390,24),LocalText.Get("profile-skills",locale));
            for(int i=0;i<ArenaSkillCatalog.Count;i++)
            {
                string id=ArenaSkillCatalog.Id(i+1);
                bool allowed=Contains(profile.unlockedSkills,id),selected=skills.Contains(id);
                bool wasEnabled=GUI.enabled;
                GUI.enabled=wasEnabled&&allowed&&!Confirmed&&(selected||skills.Count<2);
                bool next=GUI.Toggle(new Rect(35+(i%2)*190,288+(i/2)*25,185,24),selected,
                    LocalText.Get(id,locale)+(allowed?"":" ("+LocalText.Get("profile-locked",locale)+")"));
                GUI.enabled=wasEnabled;
                if(next!=selected){if(next)skills.Add(id);else skills.Remove(id);}
            }
            bool original=GUI.enabled;
            GUI.enabled=original&&!Confirmed&&skills.Count>=1&&skills.Count<=2;
            if(GUI.Button(new Rect(35,392,390,28),LocalText.Get("profile-save",locale)))Confirmed=true;
            GUI.enabled=original;
            GUI.Label(new Rect(35,422,390,28),LocalText.Get("profile-practice",locale));
        }
    }
}
