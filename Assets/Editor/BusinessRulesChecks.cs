using System;
using System.IO;
using System.Linq;
using MeowKitchen;
using UnityEngine;

public static class BusinessRulesChecks {
 static int passed;
 static void Require(bool value,string message){if(!value)throw new Exception(message);passed++;Debug.Log("BUSINESS_RULE_PASS "+message);}
 static Item Cake(params Ingredient[] recipe){var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);return cake;}
 public static void RunReviewCopy(){
  passed=0;
  foreach(var customer in Orders.All)for(int mask=0;mask<8;mask++){
   var facts=new RatingFacts{legal=true,wrong=(mask&1)!=0,burnt=(mask&2)!=0,late=(mask&4)!=0};
   string text=BusinessReviewCopy.Compose(customer,facts,"测试店");
   Require(!string.IsNullOrWhiteSpace(text)&&text.Length>10&&!text.Contains("{")&&!text.Contains("}"),"approved review text and actual recipe placeholders "+customer.customer+" "+mask);
  }
  var visit=BusinessMenu.Generate(new KitchenModel(null,null,true,true))[0];visit.id="DAY5-ORDER-05";
  Require(BusinessReviewCopy.Compose(visit,new RatingFacts{legal=true,late=true,burnt=true},"店")==BusinessReviewCopy.Compose(Orders.All[0],new RatingFacts{legal=true,late=true,burnt=true},"店"),"review identity follows the customer across day and visit IDs");
  Debug.Log("BUSINESS_REVIEW_COPY_PASS "+passed);
 }
 public static void Run(){
  passed=0;
  var order=Orders.All[0];
  for(int mask=0;mask<8;mask++){
   bool wrong=(mask&1)!=0,burnt=(mask&2)!=0,late=(mask&4)!=0;
   var cake=Cake(wrong?Ingredient.Ham:Ingredient.Potato);cake.burnt=burnt;
   var p=BusinessRules.CalculatePayment(order,new[]{cake},late?180.01f:180f);
   int errors=(wrong?1:0)+(burnt?1:0)+(late?1:0);
   Require(p.stars==5-(wrong?2:0)-(burnt?2:0)-(late?1:0)&&p.affectionDelta==(errors==0?10:-3*errors),"eight-result stars and independent affection "+mask);
   Require(p.actual==(burnt?50:wrong?75:100),"discount per cake without late cash penalty "+mask);
  }
  var sweet=Cake(Ingredient.Strawberry,Ingredient.Cream);var cocoa=Cake(Ingredient.Chocolate,Ingredient.Cream);
  Require(BusinessRules.CalculatePayment(Orders.All[2],new[]{cocoa,sweet},300).actual==240,"reversed double order matches by ingredients");
  sweet.burnt=true;
  Require(BusinessRules.CalculatePayment(Orders.All[2],new[]{cocoa,sweet},301).actual==180,"one burnt double-order cake deducts only sixty");
  var pair=new OrderDef{id="rounding",price=260,waitSeconds=300,cakes=new[]{new[]{Ingredient.Ham,Ingredient.Potato},new[]{Ingredient.Floss,Ingredient.Potato}}};
  var a=Cake(Ingredient.Ham,Ingredient.Potato);var b=Cake(Ingredient.Floss,Ingredient.Potato);b.burnt=true;
  Require(BusinessRules.CalculatePayment(pair,new[]{a,b},0).actual==192,"135 burnt rounds deduction 67.5 to 68");
  a=Cake(Ingredient.Cream,Ingredient.Potato);b.burnt=false;
  Require(BusinessRules.CalculatePayment(pair,new[]{a,b},0).actual==229,"125 wrong rounds deduction 31.25 to 31");
  var model=new KitchenModel(null,null,true,true);var rules=new BusinessRules(model);rules.StartDay(80);
  rules.TryCash("purchase",-100,"采购");
  foreach(var spec in Orders.All){
   var payment=rules.Settle(spec,spec.cakes.Select(x=>Cake(x)).ToArray(),0);
   Require(rules.Settle(spec,spec.cakes.Select(x=>Cake(x)).ToArray(),0)==payment,"duplicate order is one settlement "+spec.id);
   Require(rules.Collect(payment.id,payment.actual)&&!rules.Collect(payment.id,payment.actual),"collect once "+spec.id);
  }
  Require(model.balance==600&&rules.Affection==30,"first-day receipts and affection before fee");
  Require(rules.TryCloseDay(true,500,100,15,65)&&model.balance==500&&rules.data.summary.profit==285,"first-day fee, consumed-cost profit and balance");
  Require(!rules.TryCloseDay(true,500,100,15,65)&&model.balance==500,"daily fee cannot repeat");
  Require(rules.RankText(BusinessBoard.Wealth)=="999"&&rules.RankText(BusinessBoard.Satisfaction)=="999","first completed day registers both at 999");
  Require(rules.Ranking(BusinessBoard.Wealth,"小店").NeedsFlip&&rules.CompleteRankFlip(BusinessBoard.Wealth,"999")&&!rules.Ranking(BusinessBoard.Wealth,"小店").NeedsFlip,"rank presentation acknowledgement is separate from business values");
  var json=JsonUtility.ToJson(rules.data);var loaded=JsonUtility.FromJson<BusinessRunData>(json);var restored=new BusinessRules(model,loaded);
  Require(JsonUtility.ToJson(restored.data)==json&&!restored.TryCloseDay(true,500,100,15,65),"restore retains NPC samples and paid-day idempotency");
  model.dayRuntime.dayIndex=2;
  int[] affection={-30,0,320,640,900,959,1481};string[] ranks={"1030","999","670","340","72","12","1"};
  for(int i=0;i<affection.Length;i++){restored.data.affection=affection[i].ToString();Require(restored.RankText(BusinessBoard.Satisfaction)==ranks[i],"satisfaction rank example "+affection[i]);}
  int[] cash={500,5000,10000,20000,23999,37001};string[] wealth={"999","810","600","179","11","1"};
  for(int i=0;i<cash.Length;i++){model.balance=cash[i];Require(restored.RankText(BusinessBoard.Wealth)==wealth[i],"wealth rank example "+cash[i]);}
  restored.data.affection="1000000000000000000000000000000000000";Require(restored.RankText(BusinessBoard.Satisfaction)=="1","affection is not limited to fixed-width integer");
  var ranking=restored.Ranking(BusinessBoard.Satisfaction,"小店");Require(ranking.topTen.Length==10&&ranking.topTen.Count(r=>r.ownShop)==1&&ranking.self.rank=="1","player takes one real top-ten slot");
  var debtModel=new KitchenModel(null,null,true,true);var debt=new BusinessRules(debtModel);
  Require(debt.TryCash("debt",-499,"采购")&&!debt.Bankrupt&&debtModel.balance==-299,"minus 299 continues business");
  Require(debt.TryCash("terminal",-1,"采购")&&debt.Bankrupt&&debtModel.balance==-300&&!debt.TryCash("late-income",100,"餐费"),"minus 300 is terminal and queued income cannot rescue it");
  Directory.CreateDirectory("D:/business-rules-core-evidence");File.WriteAllText("D:/business-rules-core-evidence/result.txt","PASS "+passed+" focused business rule checks");Debug.Log("BUSINESS_RULES_CORE_PASS "+passed);
 }
}
