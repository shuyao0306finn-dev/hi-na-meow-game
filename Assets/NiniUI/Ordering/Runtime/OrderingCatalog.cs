using System.Collections.Generic;
using UnityEngine;
namespace NiniUI.Ordering
{
    [CreateAssetMenu(menuName="妮妮UI/订货原料表")]
    public sealed class OrderingCatalog:ScriptableObject
    {
        public List<OrderingIngredient> ingredients=new List<OrderingIngredient>();
    }
}
