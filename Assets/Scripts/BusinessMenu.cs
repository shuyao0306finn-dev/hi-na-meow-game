using System;
using System.Collections.Generic;
using System.Linq;
namespace MeowKitchen {
 public static class BusinessMenu {
  sealed class Recipe {public int day;public Ingredient[] items;public Recipe(int day,params Ingredient[] items){this.day=day;this.items=items;}}
  static readonly Recipe[] Recipes={
   new Recipe(1,Ingredient.Potato),new Recipe(1,Ingredient.Ham,Ingredient.Potato,Ingredient.Floss),new Recipe(1,Ingredient.Strawberry,Ingredient.Cream),new Recipe(1,Ingredient.Chocolate,Ingredient.Cream),
   new Recipe(2,Ingredient.Ham),new Recipe(2,Ingredient.Floss),new Recipe(3,Ingredient.Ham,Ingredient.Potato),new Recipe(3,Ingredient.Floss,Ingredient.Potato),new Recipe(4,Ingredient.Strawberry),new Recipe(4,Ingredient.Chocolate),new Recipe(6,Ingredient.Cream,Ingredient.Cream),new Recipe(6,Ingredient.Strawberry,Ingredient.Chocolate,Ingredient.Cream)
  };
  public static OrderDef[] Generate(KitchenModel model){
   if(model.BusinessDay==1)return Orders.All;
   var rules=model.Business;var recipes=Recipes.Where(r=>r.day<=model.BusinessDay&&r.items.All(model.commerce.Unlocked)).ToArray();
   if(recipes.Length==0)recipes=new[]{Recipes[0]};
   int count=3+(int)(rules.StableDayNumber("customers")%3),doubles=0;var result=new List<OrderDef>();
   for(int i=0;i<count;i++){
    // New customer identities and models are explicitly deferred by the owner.
    var customer=Orders.All[(int)(rules.StableDayNumber("customer:"+i)%3)];
    var first=recipes[(int)(rules.StableDayNumber("recipe:"+i)%recipes.Length)];
    bool two=doubles<2&&rules.StableDayNumber("double:"+i)%4==0; if(two)doubles++;
    var second=recipes[(int)(rules.StableDayNumber("recipe2:"+i)%recipes.Length)];
    var cakes=two?new[]{first.items,second.items}:new[]{first.items};
    var order=new OrderDef{id="DAY"+model.BusinessDay+"-ORDER-"+(i+1).ToString("00"),customer=customer.customer,cakes=cakes,price=cakes.Sum(BusinessRules.RecipePrice),waitSeconds=two?300:first.items.Length==1?180:225,takeLine=customer.takeLine,goodLine=customer.goodLine,waitLine=customer.waitLine,wrongLine=customer.wrongLine,burntLine=customer.burntLine};
    order.orderLine="我想要"+order.RequestLine()+"。谢谢老板喵！";result.Add(order);
   }
   return result.ToArray();
  }
 }
}
