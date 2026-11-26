using UnityEngine;
namespace NiniUI.BakingTimer
{
    // Owner-confirmed 2026-11-24. Each pan owns its own elapsed value in gameplay.
    public static class BakingTiming
    {
        public const float StageSeconds=5f,FireSeconds=20f;
        public static float Clean(float seconds)=>float.IsNaN(seconds)||float.IsInfinity(seconds)||seconds<0?0:seconds;
        public static BakingStage StageAt(float seconds){seconds=Clean(seconds);return seconds>=FireSeconds?BakingStage.Fire:(BakingStage)Mathf.FloorToInt(seconds/StageSeconds);}
        public static BakingTimerSnapshot FromElapsed(string panId,float elapsed,bool visible=true,bool paused=false)
        {elapsed=Clean(elapsed);return new BakingTimerSnapshot{panId=panId,elapsedSeconds=elapsed,visible=visible,paused=paused,displayDuration=FireSeconds,stage=StageAt(elapsed)};}
    }
}
