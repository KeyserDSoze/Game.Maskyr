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
        private int page;
        private readonly bool ranked;
        private readonly RankedRatingMessage rating;
        private readonly RankedRatingStandingMessage standing;
        private readonly RankedRatingHistoryMessage ratingHistory;
        private Vector2 ratingHistoryScroll;
        private readonly RankedSeasonMessage season;
        private readonly RankedSeasonMessage[] seasonHistory;
        private Vector2 seasonHistoryScroll;
        private readonly ModeStatisticsMessage[] statistics;
        private Vector2 statisticsScroll;
        private Vector2 historyScroll;
        public bool Confirmed {get;private set;}
        public LoadoutMessage Selection=>new LoadoutMessage{characterId=character,skills=skills.ToArray()};
        public ProfilePanel(ProgressionMessage profile,LoadoutMessage saved,MatchHistoryMessage recent=null,PlayerStatisticsMessage stats=null,RankedSeasonMessage rankedSeason=null,RankedSeasonHistoryMessage archivedSeasons=null,bool ranked=false,RankedRatingMessage competitiveRating=null,
            RankedRatingStandingMessage ratingStanding=null,RankedRatingHistoryMessage recentRatingHistory=null)
        {
            this.ranked=ranked;
            if(competitiveRating!=null)SnapshotValidation.ValidateRating(competitiveRating);
            if(ratingStanding!=null)SnapshotValidation.ValidateRatingStanding(ratingStanding);
            if(recentRatingHistory!=null)SnapshotValidation.ValidateRatingHistory(recentRatingHistory,20);
            standing=ratingStanding;
            rating=standing==null?competitiveRating:new RankedRatingMessage{policyVersion=standing.policyVersion,
                rating=standing.rating,played=standing.played,tier=standing.tier};
            ratingHistory=recentRatingHistory;
            if(rankedSeason!=null)SnapshotValidation.ValidateSeason(rankedSeason);
            season=rankedSeason;
            if(archivedSeasons!=null)SnapshotValidation.ValidateSeasonHistory(archivedSeasons);
            seasonHistory=archivedSeasons?.items??Array.Empty<RankedSeasonMessage>();
            this.profile=profile??throw new ArgumentNullException(nameof(profile));
            if(saved==null||!Contains(profile.unlockedCharacters,saved.characterId)||saved.skills==null||
                saved.skills.Length<1||saved.skills.Length>2||saved.skills.Distinct().Count()!=saved.skills.Length||
                saved.skills.Any(id=>!Contains(profile.unlockedSkills,id)))
                throw new InvalidOperationException("Invalid saved profile selection.");
            character=saved.characterId;skills.AddRange(saved.skills);
            history=(recent?.items??Array.Empty<MatchHistoryItem>()).Where(i=>i!=null).Take(20).ToArray();
            statistics=(stats?.modes??Array.Empty<ModeStatisticsMessage>()).Where(i=>i!=null).Take(16).ToArray();
        }
        private static bool Contains(string[] values,string id)=>values!=null&&Array.IndexOf(values,id)>=0;
        public void Draw(string locale)
        {
            GUI.Box(new Rect(20,120,640,340),LocalText.Get("profile-title",locale));
            GUI.Label(new Rect(35,148,390,24),LocalText.Get("profile-level",locale)+": "+profile.level+
                "   |   XP: "+profile.totalXp);
            if(GUI.Button(new Rect(440,148,205,28),LocalText.Get(page==0?"history-title":page==1?"stats-title":page==2?"season-title":page==3?"season-history":page==4?"rating-title":page==5?"rating-history-title":"history-back",locale)))
                page=(page+1)%7;
            if(page==1){DrawHistory(locale);return;}
            if(page==2){DrawStatistics(locale);return;}
            if(page==3){DrawSeason(locale);return;}
            if(page==4){DrawSeasonHistory(locale);return;}
            if(page==5){DrawRating(locale);return;}
            if(page==6){DrawRatingHistory(locale);return;}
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
            if(GUI.Button(new Rect(35,392,390,28),LocalText.Get(ranked?"profile-ranked-save":"profile-save",locale)))Confirmed=true;
            GUI.enabled=original;
            GUI.Label(new Rect(35,422,390,28),LocalText.Get(ranked?"profile-ranked-note":"profile-practice",locale));
        }
        private void DrawRating(string locale)
        {
            GUI.Label(new Rect(35,184,610,28),LocalText.Get("rating-title",locale));
            if(rating==null)
            {
                GUI.Label(new Rect(35,216,610,28),LocalText.Get("rating-unavailable",locale));return;
            }
            GUI.Label(new Rect(35,216,610,30),"MMR: "+rating.rating+" | "+LocalText.Get("rating-"+rating.tier,locale));
            GUI.Label(new Rect(35,250,610,28),LocalText.Get("rating-played",locale)+": "+rating.played);
            if(rating.played<10)
                GUI.Label(new Rect(35,284,610,28),LocalText.Get("rating-placement",locale)+": "+rating.played+"/10");
            if(standing!=null)
            {
                GUI.Label(new Rect(35,318,610,28),LocalText.Get("rating-peak",locale)+": "+standing.peakRating);
                GUI.Label(new Rect(35,352,610,28),LocalText.Get("rating-position",locale)+": "+
                    (standing.hasPosition?standing.position+"/"+standing.participants:LocalText.Get("rating-provisional",locale)));
                GUI.Label(new Rect(35,384,610,28),LocalText.Get("rating-population",locale)+": "+standing.participants);
            }
            GUI.Label(new Rect(35,420,610,28),LocalText.Get("rating-note",locale));
        }

        private void DrawRatingHistory(string locale)
        {
            GUI.Label(new Rect(35,180,610,28),LocalText.Get("rating-history-title",locale));
            if(ratingHistory==null)
            {
                GUI.Label(new Rect(35,216,610,28),LocalText.Get("rating-unavailable",locale));return;
            }
            var items=ratingHistory.items;
            if(items.Length==0)
            {
                GUI.Label(new Rect(35,216,610,28),LocalText.Get("rating-history-empty",locale));return;
            }
            var culture=System.Globalization.CultureInfo.GetCultureInfo(locale=="it"?"it-IT":"en-US");
            ratingHistoryScroll=GUI.BeginScrollView(new Rect(35,208,610,208),ratingHistoryScroll,new Rect(0,0,585,items.Length*56));
            for(int i=0;i<items.Length;i++)
            {
                var item=items[i];float y=i*56;
                GUI.Box(new Rect(0,y,580,52),"");
                string date=DateTimeOffset.Parse(item.closedAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime().ToString("g",culture);
                GUI.Label(new Rect(8,y+2,565,24),"#"+item.playedAfter+" | "+date);
                GUI.Label(new Rect(8,y+25,565,24),"MMR: "+item.before+" → "+item.after+" ("+(item.delta>0?"+":"")+item.delta+")");
            }
            GUI.EndScrollView();
            if(ratingHistory.hasMore)GUI.Label(new Rect(35,422,610,28),LocalText.Get("rating-history-recent",locale));
        }

        private void DrawSeason(string locale)
        {
            GUI.Label(new Rect(35,184,610,25),LocalText.Get("season-title",locale));
            if(season==null||season.state!="active")
            {
                GUI.Label(new Rect(35,216,610,28),LocalText.Get("season-inactive",locale));return;
            }
            GUI.Label(new Rect(35,216,610,28),season.seasonKey);
            GUI.Label(new Rect(35,250,610,28),LocalText.Get("season-points",locale)+": "+season.points+
                " | "+(season.hasPosition?LocalText.Get("season-rank",locale)+": "+season.position:LocalText.Get("season-unranked",locale)));
            GUI.Label(new Rect(35,284,610,28),LocalText.Get("stats-completed",locale)+": "+season.played+
                " | "+LocalText.Get("season-participants",locale)+": "+season.participants);
            GUI.Label(new Rect(35,318,610,28),LocalText.Get("history-victory",locale)+": "+season.victories+" | "+
                LocalText.Get("history-defeat",locale)+": "+season.defeats+" | "+LocalText.Get("history-draw",locale)+": "+season.draws);
            if(DateTimeOffset.TryParse(season.endsAt,System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind,out var end))
                GUI.Label(new Rect(35,352,610,28),LocalText.Get("season-ends",locale)+": "+
                    end.ToLocalTime().ToString("g",System.Globalization.CultureInfo.GetCultureInfo(locale=="it"?"it-IT":"en-US")));
            GUI.Label(new Rect(35,391,610,28),LocalText.Get("season-preview",locale));
        }

        private void DrawSeasonHistory(string locale)
        {
            if(seasonHistory.Length==0)
            {
                GUI.Label(new Rect(35,188,610,25),LocalText.Get("season-history-empty",locale));return;
            }
            GUI.Label(new Rect(35,180,610,25),LocalText.Get("season-history-provisional",locale));
            seasonHistoryScroll=GUI.BeginScrollView(new Rect(35,210,610,230),seasonHistoryScroll,
                new Rect(0,0,585,seasonHistory.Length*110));
            var culture=System.Globalization.CultureInfo.GetCultureInfo(locale=="it"?"it-IT":"en-US");
            string Date(string value)=>DateTimeOffset.Parse(value,System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime().ToString("d",culture);
            for(int i=0;i<seasonHistory.Length;i++)
            {
                var item=seasonHistory[i];float y=i*110;
                GUI.Box(new Rect(0,y,580,105),"");
                GUI.Label(new Rect(8,y+3,565,24),item.seasonKey+" | "+Date(item.startsAt)+" – "+Date(item.endsAt));
                GUI.Label(new Rect(8,y+27,565,24),LocalText.Get("season-points",locale)+": "+item.points+
                    " | "+LocalText.Get("season-rank",locale)+": "+item.position+"/"+item.participants);
                GUI.Label(new Rect(8,y+51,565,24),LocalText.Get("stats-completed",locale)+": "+item.played);
                GUI.Label(new Rect(8,y+75,565,24),LocalText.Get("history-victory",locale)+": "+item.victories+
                    " | "+LocalText.Get("history-defeat",locale)+": "+item.defeats+" | "+LocalText.Get("history-draw",locale)+": "+item.draws);
            }
            GUI.EndScrollView();
        }

        private void DrawStatistics(string locale)
        {
            if(statistics.Length==0){GUI.Label(new Rect(35,188,610,25),LocalText.Get("stats-empty",locale));return;}
            statisticsScroll=GUI.BeginScrollView(new Rect(35,184,610,255),statisticsScroll,new Rect(0,0,585,statistics.Length*110));
            for(int i=0;i<statistics.Length;i++)
            {
                var m=statistics[i];float y=i*110;
                string mode=PracticeModeCatalog.Supports(m.mode)?LocalText.Get("mode-"+m.mode,locale):LocalText.Get("history-unknown-mode",locale);
                GUI.Box(new Rect(0,y,580,105),"");
                GUI.Label(new Rect(8,y+3,565,24),mode+" | "+LocalText.Get(m.kind=="ranked"?"history-ranked":"history-practice",locale));
                GUI.Label(new Rect(8,y+27,565,24),LocalText.Get("stats-completed",locale)+": "+m.completed+" | "+
                    LocalText.Get("stats-aborted",locale)+": "+m.aborted+" | "+LocalText.Get("stats-scored",locale)+": "+m.scored);
                GUI.Label(new Rect(8,y+51,565,24),LocalText.Get("history-victory",locale)+": "+m.victories+" | "+
                    LocalText.Get("history-defeat",locale)+": "+m.defeats+" | "+LocalText.Get("history-draw",locale)+": "+m.draws);
                GUI.Label(new Rect(8,y+75,565,24),LocalText.Get("stats-best",locale)+": "+(m.hasBestScore?m.bestScore.ToString():"—")+
                    " | "+LocalText.Get("stats-total",locale)+": "+m.totalScore+" | XP: "+m.awardedXp);
            }
            GUI.EndScrollView();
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
