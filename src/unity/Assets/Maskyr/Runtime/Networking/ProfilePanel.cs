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
        private readonly MatchHistoryItem[] history;
        private bool showHistory;
        private Vector2 historyScroll;
        public bool Confirmed {get;private set;}
        public LoadoutMessage Selection=>new LoadoutMessage{characterId=character,skills=skills.ToArray()};
        public ProfilePanel(ProgressionMessage profile,LoadoutMessage saved,MatchHistoryMessage recent=null)
        {
            this.profile=profile??throw new ArgumentNullException(nameof(profile));
            if(saved==null||!Contains(profile.unlockedCharacters,saved.characterId)||saved.skills==null||
                saved.skills.Length<1||saved.skills.Length>2||saved.skills.Distinct().Count()!=saved.skills.Length||
                saved.skills.Any(id=>!Contains(profile.unlockedSkills,id)))
                throw new InvalidOperationException("Invalid saved profile selection.");
            character=saved.characterId;skills.AddRange(saved.skills);
            history=(recent?.items??Array.Empty<MatchHistoryItem>()).Where(i=>i!=null).Take(20).ToArray();
        }
        private static bool Contains(string[] values,string id)=>values!=null&&Array.IndexOf(values,id)>=0;
        public void Draw(string locale)
        {
            GUI.Box(new Rect(20,120,640,340),LocalText.Get("profile-title",locale));
            GUI.Label(new Rect(35,148,390,24),LocalText.Get("profile-level",locale)+": "+profile.level+
                "   |   XP: "+profile.totalXp);
            if(GUI.Button(new Rect(452,148,193,28),LocalText.Get(showHistory?"history-back":"history-title",locale)))
                showHistory=!showHistory;
            if(showHistory){DrawHistory(locale);return;}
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
        private void DrawHistory(string locale)
        {
            if(history.Length==0){GUI.Label(new Rect(35,188,610,25),LocalText.Get("history-empty",locale));return;}
            historyScroll=GUI.BeginScrollView(new Rect(35,184,610,255),historyScroll,
                new Rect(0,0,585,history.Length*56));
            for(int i=0;i<history.Length;i++)
            {
                var item=history[i];float y=i*56;
                string outcome=item.state=="aborted"?"history-aborted":
                    item.outcome=="Victory"?"history-victory":item.outcome=="Defeat"?"history-defeat":
                    item.outcome=="Draw"?"history-draw":"history-completed";
                string mode=PracticeModeCatalog.Supports(item.mode)?LocalText.Get("mode-"+item.mode,locale):LocalText.Get("history-unknown-mode",locale);
                string date=DateTimeOffset.TryParse(item.closedAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out var timestamp)?timestamp.ToLocalTime().ToString("g",
                    System.Globalization.CultureInfo.GetCultureInfo(locale=="it"?"it-IT":"en-US")):"—";
                GUI.Box(new Rect(0,y,580,52),"");
                GUI.Label(new Rect(8,y+2,565,24),mode+" | "+LocalText.Get(item.kind=="ranked"?"history-ranked":"history-practice",locale)+" | "+LocalText.Get(outcome,locale));
                GUI.Label(new Rect(8,y+25,565,24),date+"   |   "+LocalText.Get("match-score",locale)+": "+
                    (item.hasScore?item.score.ToString():"—")+"   |   XP: +"+item.awardedXp);
            }
            GUI.EndScrollView();
        }
    }
}
