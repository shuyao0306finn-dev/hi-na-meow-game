using UnityEngine;
using UnityEngine.EventSystems;
using Spine.Unity;
namespace NiniUI {
public class FishSpineButton:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,IPointerDownHandler,IPointerUpHandler {
 public SkeletonAnimation animationComponent;public GameObject selectionMark;public Material cardMaterial;bool selected,hover;
 public bool pointerFeedback=true;
 public Spine.TrackEntry Play(string name,bool loop){if(animationComponent.SkeletonDataAsset.GetSkeletonData(false).FindAnimation(name)==null)return null;return animationComponent.AnimationState.SetAnimation(0,name,loop);}
 public void SetSelected(bool value){selected=value;if(selectionMark!=null){selectionMark.SetActive(value);selectionMark.transform.SetAsLastSibling();}if(cardMaterial!=null)cardMaterial.SetFloat("_Selected",value?1:0);ResetPose();}
 public void ResetPose(){animationComponent.AnimationState.ClearTracks();animationComponent.Skeleton.SetupPose();if(selected)Play("selected",false);else if(hover)Play("highlighted",false);}
 public void OnPointerEnter(PointerEventData e){if(!pointerFeedback)return;hover=true;if(!selected)Play("highlighted",true);}
 public void OnPointerExit(PointerEventData e){if(!pointerFeedback)return;hover=false;ResetPose();}
 public void OnPointerDown(PointerEventData e){if(pointerFeedback)Play("pressed",false);}
 public void OnPointerUp(PointerEventData e){if(pointerFeedback)ResetPose();}
}
}
