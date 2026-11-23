using UnityEngine;
namespace MeowKitchen
{
    public sealed class CatIdentity : MonoBehaviour
    {
        public string assetKey;
        public Transform handGrip;
    }

    public static class CatModels
    {
        public static PlayerId PlayerForCard(int index)
        {
            switch(index){case 0:return PlayerId.Cow;case 1:return PlayerId.Tabby;case 2:return PlayerId.OrangeWhite;case 3:return PlayerId.Siamese;default:throw new System.ArgumentOutOfRangeException(nameof(index));}
        }
        public static GameObject Player(PlayerId id)=>Resources.Load<GameObject>("Characters/"+id);
        public static GameObject Customer(string name)
        {
            string key;
            switch(name){case "周一困":key="Monday";break;case "甄会烙":key="Chef";break;case "米吃饱":key="Hungry";break;default:throw new System.InvalidOperationException("尚未接入的顾客模型："+name);}
            var model=Resources.Load<GameObject>("Characters/"+key);
            if(!model)throw new System.InvalidOperationException("顾客模型缺失："+name);
            return model;
        }
    }
}
