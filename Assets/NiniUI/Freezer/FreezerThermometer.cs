using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    public sealed class FreezerThermometer : MonoBehaviour,IPointerDownHandler,IDragHandler
    {
        public RawImage image;
        public ScrollRect scroll;
        public float Progress {get;private set;}
        Material runtime;
        void Awake(){runtime=new Material(image.material);image.material=runtime;SetProgress(0);}
        public void SetProgress(float value){Progress=Mathf.Clamp01(value);if(runtime)runtime.SetFloat("_Progress",Progress);}
        public void OnPointerDown(PointerEventData e)=>Drag(e);
        public void OnDrag(PointerEventData e)=>Drag(e);
        void Drag(PointerEventData e)
        {
            if(!scroll)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform,e.position,e.pressEventCamera,out var point);
            var rect=image.rectTransform.rect;
            float position=Mathf.InverseLerp(rect.yMax-20,rect.yMin+120,point.y);
            scroll.StopMovement();scroll.verticalNormalizedPosition=1-position;SetProgress(position);
        }
        void OnDestroy(){if(runtime)Destroy(runtime);}
    }
}
