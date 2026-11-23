using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using Spine.Unity;

namespace NiniUI.Settings
{
    public sealed class FishSettingsMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public SkeletonAnimation animationComponent;
        public bool isToggle;
        public int completedAnimations;
        public string lastAnimation;
        [Range(0,1)] public float rootScaleWeight=1;
        bool toggleValue = true;
        bool hover;
        public SkeletonGraphic Graphic => GetComponentInChildren<SkeletonGraphic>();

        public Spine.TrackEntry Play(string name, bool loop = false)
        {
            var data = animationComponent.SkeletonDataAsset.GetSkeletonData(false);
            if (data.FindAnimation(name) == null) throw new InvalidOperationException("Missing fish animation " + name);
            animationComponent.AnimationState.ClearTracks();
            animationComponent.Skeleton.SetupPose();
            var entry = animationComponent.AnimationState.SetAnimation(0, name, loop);
            lastAnimation = name;
            entry.Complete += _ => { completedAnimations++; };
            return entry;
        }

        public void SetToggle(bool value, bool animate)
        {
            toggleValue = value;
            var entry = Play(value ? (animate ? "ON1" : "On") : "ON2");
            if (!animate) entry.TrackTime = entry.AnimationEnd;
        }

        public void Highlight() { if (!isToggle) Play("highlight"); }
        public void Rest() { if (isToggle) SetToggle(toggleValue, false); else Play("animation"); }
        public void OnPointerEnter(PointerEventData e) { hover = true; if (!isToggle) Highlight(); }
        public void OnPointerExit(PointerEventData e) { hover = false; if (!isToggle) Rest(); }
        void DampenScale(Spine.Unity.ISkeletonRenderer renderer) { var pose=renderer.Skeleton.RootBone.Pose;pose.ScaleX=1+(pose.ScaleX-1)*rootScaleWeight;pose.ScaleY=1+(pose.ScaleY-1)*rootScaleWeight; }
        void OnDisable() { hover = false;var graphic=Graphic;if(graphic)graphic.UpdateLocal-=DampenScale; }
        void OnEnable() { var graphic=Graphic;if(graphic){graphic.UpdateLocal-=DampenScale;graphic.UpdateLocal+=DampenScale;}if (animationComponent != null && Application.isPlaying) Rest(); }
    }
}
