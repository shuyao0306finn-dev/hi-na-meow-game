using UnityEngine;
using MeowKitchen;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.NewItems
{
    public sealed class NewItemsBackMotion : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        public RectTransform visual;
        public NewItemsPage page;
        bool hover,busy;float elapsed;
        public void OnPointerEnter(PointerEventData _) {hover=true;}
        public void OnPointerExit(PointerEventData _) {hover=false;}
        public void Click()
        {
            if(busy || !KitchenAudioUi.CanAccept(GetComponent<Button>())) return;
            KitchenAudioUi.PlayAccepted(GetComponent<Button>(),"newitems.back");
            busy=true;elapsed=0;
        }
        void Update()
        {
            float target=hover?1.06f:1;
            if(busy)
            {
                elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/.22f);
                visual.localScale=Vector3.one*(target+.06f*Mathf.Sin(t*Mathf.PI));
                if(t>=1){busy=false;page.Back();}
            }
            else visual.localScale=Vector3.Lerp(visual.localScale,Vector3.one*target,1-Mathf.Exp(-22*Time.unscaledDeltaTime));
        }
        void OnDisable(){busy=false;hover=false;if(visual)visual.localScale=Vector3.one;}
    }
}
