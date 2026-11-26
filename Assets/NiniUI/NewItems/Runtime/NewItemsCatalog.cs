using System;
using System.Collections.Generic;
using UnityEngine;

namespace NiniUI.NewItems
{
    [Serializable] public sealed class NewItemDefinition
    {
        public string key, copyId, displayName;
        [TextArea(3,8)] public string description;
        public Sprite icon, grayIcon;
        public string ingredientId, productId, unlockSource;
        public int sortOrder;
        public bool initiallyKnown, placeholderArt;
    }
    [CreateAssetMenu(menuName="妮妮UI/上新配料目录")]
    public sealed class NewItemsCatalog : ScriptableObject
    {
        public List<NewItemDefinition> items = new List<NewItemDefinition>();
        public void Validate()
        {
            var keys=new HashSet<string>();
            foreach(var item in items)
            {
                if(item==null || string.IsNullOrWhiteSpace(item.key) || !keys.Add(item.key)) throw new InvalidOperationException("上新目录的小料键为空或重复");
                if(!item.icon || !item.grayIcon || string.IsNullOrWhiteSpace(item.displayName)) throw new InvalidOperationException("上新目录缺少图标或名称: "+item.key);
            }
        }
    }
    public sealed class LearnRequest
    {
        public string RequestId {get; private set;}
        public string Key {get; private set;}
        public string Source {get; private set;}
        internal LearnRequest(string key,string source) {RequestId=Guid.NewGuid().ToString("N");Key=key;Source=source;}
    }
}
