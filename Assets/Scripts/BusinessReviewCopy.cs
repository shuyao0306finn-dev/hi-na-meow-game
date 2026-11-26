using System;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public static class BusinessReviewCopy {
  [Serializable] sealed class Entry {public string id,text;}
  [Serializable] sealed class Catalog {public Entry[] entries;}
  static Catalog catalog;
  static string Find(string id){
   if(catalog==null){var asset=Resources.Load<TextAsset>("BusinessReviewCopy");if(!asset)throw new InvalidOperationException("Approved business review copy is missing.");catalog=JsonUtility.FromJson<Catalog>(asset.text);}
   return catalog.entries.FirstOrDefault(e=>e.id==id)?.text;
  }
  public static string Compose(OrderDef order,RatingFacts facts,string shop){
   if(order==null||facts==null||!facts.legal)return "";
   int customer=Array.FindIndex(Orders.All,o=>o.customer==order.customer)+1;
   if(customer<1)return "感谢招待。"; // New identities and their copy await the owner's confirmation.
   string prefix="REVIEW-"+customer.ToString("00")+"-";
   bool dedicated=facts.burnt&&facts.late&&!facts.wrong;
   string text=dedicated?Find(prefix+"WAIT-BURNT"):null;
   if(string.IsNullOrEmpty(text)){
    text=Find(prefix+(facts.burnt?"BURNT":facts.wrong?"WRONG":facts.late?"WAIT":"GOOD"));
    if(facts.burnt&&facts.wrong)text+=" "+Find(prefix+"EXTRA-WRONG");
    if(facts.late&&(facts.burnt||facts.wrong))text+=" "+Find(prefix+"EXTRA-WAIT");
   }
   string recipes=string.Join("、",order.cakes.Select(c=>string.Join("＋",c.Select(i=>Ingredients.Of(i).name))));
   return text.Replace("{点单口味}",recipes).Replace("{店名}",shop??"").Replace("{分享对象}","朋友");
  }
 }
}
