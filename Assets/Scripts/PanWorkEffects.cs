
using UnityEngine;

namespace MeowKitchen
{
    public sealed class PanWorkEffects : MonoBehaviour
    {
        [SerializeField] ParticleSystem food, foam, water, splash, cutCloud;
        Spot? activeSpot;
        bool washing;
        bool frozen;
        PanFireVisual[] fires;
        static bool SpraysFood(Spot? spot)=>spot.HasValue&&spot!=Spot.Water&&spot!=Spot.Mixing&&!KitchenModel.IsBakingSpot(spot.Value);

        public void Present(KitchenWorld world, Spot? work, bool wash, bool paused, Vector3? workOrigin = null)
        {
            if (work != activeSpot)
            {
                activeSpot = work;
                cutCloud.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                food.Stop(true, work.HasValue ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                if (work.HasValue)
                {
                    Vector3 origin=workOrigin ?? world.stations[work.Value].Placement();
                    Vector3 cloudCenter=origin;
                    if(work.Value==Spot.Board && world.placedVisuals.TryGetValue(Spot.Board,out var visual))
                    {
                        var renderers=visual.GetComponentsInChildren<Renderer>();
                        Bounds bounds=renderers[0].bounds;
                        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                        origin=new Vector3(bounds.center.x,bounds.max.y+.015f,bounds.center.z);
                        cloudCenter=bounds.center;
                    }
                    else origin+=Vector3.up*.095f;
                    Transform fixture=world.stations[work.Value].binding.transform.parent;
                    var fixtureRenderer=fixture.GetComponent<MeshRenderer>();
                    Bounds fixtureBounds=fixtureRenderer ? fixtureRenderer.bounds : new Bounds(origin,Vector3.one*.6f);
                    float coverWidth=work==Spot.Board
                        ? Mathf.Max(fixtureBounds.size.x,fixtureBounds.size.z)*1.55f
                        : Mathf.Min(fixtureBounds.size.x,fixtureBounds.size.z)*1.50f;
                    if(work==Spot.Mixing)coverWidth=1.05f;
                    if(work==Spot.Water)coverWidth=1.65f;
                    if(KitchenModel.IsBakingSpot(work.Value))coverWidth=1.65f;
                    food.transform.position=origin;
                    var shape=food.shape;
                    shape.radius=coverWidth*.18f;
                    if(SpraysFood(work)) { food.Play(); food.Emit(32); }
                    if(work!=Spot.Board)
                        cloudCenter=origin+Vector3.up*.045f;
                    var cloudMain=cutCloud.main;
                    cloudMain.startColor=Color.white;
                    cloudMain.startSize=new ParticleSystem.MinMaxCurve(coverWidth*.40f,coverWidth*.52f);
                    var cloudShape=cutCloud.shape;
                    cloudShape.radius=coverWidth*.26f;
                    cloudShape.scale=new Vector3(1f,.45f,1f);
                    cutCloud.transform.position=cloudCenter;
                    cutCloud.Play();
                    cutCloud.Emit(work==Spot.Water?56:36);
                }
            }
            if (wash != washing)
            {
                washing = wash;
                foam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (wash)
                {
                    Transform sink=world.stations[Spot.DishSink].binding.transform.parent;
                    foam.transform.position=sink.Find("Pan wash foam").position;
                    water.transform.position=sink.Find("Pan wash water").position;
                    water.transform.rotation=Quaternion.Euler(90f,0f,0f);
                    Debug.Log("PAN_WASH_PLACEMENT foam="+foam.transform.position.ToString("F3")+" water="+water.transform.position.ToString("F3"));
                    splash.transform.position=foam.transform.position+Vector3.up*.025f;
                    foam.Play(); water.Play(); splash.Play();
                }
            }
            SetPaused(paused);
        }

        public void SetPaused(bool paused)
        {
            if (frozen == paused) return;
            frozen = paused;
            foreach (ParticleSystem particles in new[] { food, foam, water, splash, cutCloud })
            {
                if (paused) particles.Pause();
                else if (particles == cutCloud ? activeSpot.HasValue : particles == food ? SpraysFood(activeSpot) : washing) particles.Play();
            }
        }

        public Vector3 WashImpactPosition => foam.transform.position;
        public Vector3 WaterPosition => water.transform.position;
        public int LiveFoodCount => food.particleCount;
        public bool FoodCovered => cutCloud.isEmitting && cutCloud.particleCount>=12;
        public float WorkCoverWidth => cutCloud.shape.radius/.26f;
        public int LiveFoamCount => foam.particleCount;
        public bool FoodPlaying => SpraysFood(activeSpot) && food.isEmitting;
        public Vector3 WorkOrigin => cutCloud.transform.position;
        public bool WashPlaying => foam.isPlaying && water.isPlaying && splash.isPlaying;
        public void PresentFires(KitchenWorld world,KitchenModel model,bool paused)
        {
            if(fires==null){
                var prefab=Resources.Load<GameObject>("Art/PanFireEffect");if(!prefab)return;
                fires=new PanFireVisual[KitchenModel.BakingSpots.Length];
                for(int i=0;i<fires.Length;i++)fires[i]=Instantiate(prefab,transform).GetComponent<PanFireVisual>();
            }
            for(int i=0;i<fires.Length;i++){
                var spot=KitchenModel.BakingSpots[i];fires[i].transform.position=world.stations[spot].Placement()+Vector3.up*.06f;
                fires[i].Present(model.FireAt(spot),paused);
            }
        }
        public PanFireVisual FireVisual(int index)=>fires!=null?fires[index]:null;
    }
}
