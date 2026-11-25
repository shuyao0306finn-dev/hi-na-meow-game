using System;
using System.Collections.Generic;
using UnityEngine;
namespace NiniUI.FoodIcons
{
    [Serializable] public sealed class FoodIconEntry
    {
        public string key,rawName,readyName;
        public Sprite raw,intermediate,ready,plated;
        public string missingReadyReason;
    }
    [CreateAssetMenu(menuName="妮妮UI/原料与加工产物图标表")]
    public sealed class FoodIconCatalog:ScriptableObject
    {
        public List<FoodIconEntry> entries=new List<FoodIconEntry>();
        public FoodIconEntry Find(string key)=>entries.Find(e=>e.key==key);
        // Order UI must use ready. Missing art stays null, never silently falls back to raw/plated.
        public Sprite OrderIcon(string key)=>Find(key)?.ready;
        public Sprite RawIcon(string key)=>Find(key)?.raw;
    }
}
