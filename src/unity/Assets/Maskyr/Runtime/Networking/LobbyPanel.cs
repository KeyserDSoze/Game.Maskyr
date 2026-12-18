using System;
using Maskyr.Localization;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Networking
{
    internal enum LobbyAction { None, PublicQueue, Create, Join, Start, Leave }

    // Invite is in memory only, visible to creator and copied only by explicit action.
    internal sealed class LobbyPanel
    {
        private LobbyAction action;
        private string input="",invite="",error;
        public LobbyMessage Current{get;private set;}
        public bool Busy{get;set;}
        public string Input=>input.Trim();
        public void SetLobby(LobbyMessage lobby,string newInvite=null)
        {
            if(lobby!=null)SnapshotValidation.ValidateLobby(lobby);
            if(lobby==null||Current?.lobbyId!=lobby.lobbyId)invite="";
            Current=lobby;
            if(newInvite!=null)
            {
                if(lobby==null||!lobby.isOwner||newInvite.Length!=32||!System.Linq.Enumerable.All(newInvite,Uri.IsHexDigit))
                    throw new System.IO.InvalidDataException("Invalid invite response.");
                invite=newInvite;
            }
        }
        public LobbyAction TakeAction(){var value=action;action=LobbyAction.None;return value;}
        public void SetError(string key)=>error=key;
        private void Button(Rect rect,string key,string locale,LobbyAction next,bool allowed=true)
        {
            bool enabled=GUI.enabled;GUI.enabled=enabled&&!Busy&&allowed&&action==LobbyAction.None;
            if(GUI.Button(rect,LocalText.Get(key,locale))){action=next;error=null;}
            GUI.enabled=enabled;
        }
        public void Draw(string locale,string mode)
        {
            GUI.Box(new Rect(20,120,640,300),LocalText.Get("lobby-title",locale));
            if(Current==null)
            {
                GUI.Label(new Rect(35,150,610,25),LocalText.Get("mode-"+mode,locale));
                Button(new Rect(35,180,295,36),"lobby-public",locale,LobbyAction.PublicQueue);
                Button(new Rect(345,180,295,36),"lobby-create",locale,LobbyAction.Create);
                GUI.Label(new Rect(35,232,610,25),LocalText.Get("lobby-code",locale));
                input=GUI.TextField(new Rect(35,260,440,32),input,32);
                Button(new Rect(485,260,155,32),"lobby-join",locale,LobbyAction.Join,Input.Length==32);
            }
            else
            {
                GUI.Label(new Rect(35,150,610,25),LocalText.Get("mode-"+Current.mode,locale)+" | "+
                    LocalText.Get("lobby-members",locale)+": "+Current.memberCount+"/4");
                GUI.Label(new Rect(35,180,610,25),LocalText.Get(Current.isOwner?"lobby-owner":"lobby-wait-owner",locale));
                if(Current.isOwner&&!string.IsNullOrEmpty(invite))
                {
                    GUI.Label(new Rect(35,218,610,25),LocalText.Get("lobby-share",locale));
                    GUI.TextField(new Rect(35,244,440,32),invite);
                    if(GUI.Button(new Rect(485,244,155,32),LocalText.Get("lobby-copy",locale)))
                        GUIUtility.systemCopyBuffer=invite;
                }
                else if(Current.isOwner)
                    GUI.Label(new Rect(35,218,610,25),LocalText.Get("lobby-code-lost",locale));
                if(Current.isOwner)Button(new Rect(35,310,295,36),"lobby-start",locale,LobbyAction.Start,Current.memberCount==4);
                Button(new Rect(345,310,295,36),"lobby-leave",locale,LobbyAction.Leave);
            }
            if(error!=null)GUI.Label(new Rect(35,374,610,25),LocalText.Get(error,locale));
        }
    }
}
