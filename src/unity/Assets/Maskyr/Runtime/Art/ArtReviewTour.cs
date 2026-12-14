using System.Collections;
using System.IO;
using Maskyr.Localization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Maskyr.Art
{
    // Review scene only: fixed compositions, no matchmaking or authority.
    [RequireComponent(typeof(Camera))]
    public sealed class ArtReviewTour : MonoBehaviour
    {
        private static readonly Vector3[] Positions=
        {
            new Vector3(0,4.2f,-8.7f),new Vector3(-6,2.7f,-3.3f),
            new Vector3(6,2.6f,3.8f),new Vector3(0,2.1f,1.8f),
            new Vector3(-3.6f,2.5f,6.6f)
        };
        private static readonly Vector3[] Targets=
        {
            new Vector3(0,1.2f,3),new Vector3(-9.8f,2.1f,-4),
            new Vector3(4.5f,1.7f,7),new Vector3(0,.8f,0),
            new Vector3(-1,1.1f,4.5f)
        };
        private static readonly string[] Names={"arrival","facade","market","fountain","characters"};
        private int index;
        private string locale;
        private bool capturing;
        private string message;
        private void Start()
        {
            locale=Application.systemLanguage==SystemLanguage.Italian?"it":"en";
            Apply();
        }
        private void Apply()
        {
            transform.position=Positions[index];transform.LookAt(Targets[index]);
        }
        private void Update()
        {
            var keyboard=Keyboard.current;
            if(keyboard==null||capturing)return;
            if(keyboard.tabKey.wasPressedThisFrame){index=(index+1)%Positions.Length;Apply();}
            if(keyboard.f8Key.wasPressedThisFrame)StartCoroutine(Capture());
        }
        private IEnumerator Capture()
        {
            capturing=true;message=null;
            yield return new WaitForEndOfFrame();
            string folder=Path.Combine(Application.persistentDataPath,"ArtReview");
            Directory.CreateDirectory(folder);
            string filename=Path.Combine(folder,Names[index]+"-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+".png");
            ScreenCapture.CaptureScreenshot(filename);
            // CaptureScreenshot writes asynchronously. Confirm the file rather than asserting success on request.
            float deadline=Time.realtimeSinceStartup+10;
            while(Time.realtimeSinceStartup<deadline&&(!File.Exists(filename)||new FileInfo(filename).Length==0))yield return null;
            message=File.Exists(filename)&&new FileInfo(filename).Length>0?filename:LocalText.Get("review-capture-failed",locale);
            capturing=false;
        }
        private void OnGUI()
        {
            if(capturing)return;
            GUI.Box(new Rect(16,16,650,88),"MASKYR — "+LocalText.Get("review-title",locale));
            GUI.Label(new Rect(30,40,620,24),LocalText.Get("review-"+Names[index],locale)+"  |  "+(index+1)+"/"+Names.Length);
            GUI.Label(new Rect(30,65,620,24),LocalText.Get("review-controls",locale));
            if(!string.IsNullOrEmpty(message))GUI.Label(new Rect(20,114,Screen.width-40,25),message);
        }
    }
}
