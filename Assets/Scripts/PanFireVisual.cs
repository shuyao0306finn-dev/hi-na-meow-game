using UnityEngine;
namespace MeowKitchen
{
 public sealed class PanFireVisual:MonoBehaviour
 {
  public Animation authoredMotion;
  public ParticleSystem flame;
  bool burning,paused;
  public bool Visible=>burning&&gameObject.activeSelf;
  public bool Frozen=>paused;
  public void Present(bool value,bool freeze)
  {
   if(burning!=value){
    burning=value;gameObject.SetActive(value);
    if(value){authoredMotion.enabled=true;authoredMotion.Stop();authoredMotion.Play();flame.Play(true);flame.Emit(36);}
    else{authoredMotion.Stop();flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
   }
   if(!value){gameObject.SetActive(false);return;}
   paused=freeze;authoredMotion.enabled=!freeze;
   if(freeze)flame.Pause(true);else if(flame.isPaused)flame.Play(true);
  }
 }
}
