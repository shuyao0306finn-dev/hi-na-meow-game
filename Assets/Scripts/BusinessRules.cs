using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BigInt = System.Numerics.BigInteger;

namespace MeowKitchen {
 public enum BusinessBoard { Satisfaction, Wealth }
 [Serializable] public sealed class CashRecord { public string id, reason; public int delta, balance, day; }
 [Serializable] public sealed class PlatePayment { public int line, submittedIndex, quoted, deduction, actual, ingredientCost; public bool wrong, burnt; }
 [Serializable] public sealed class OrderPayment {
  public string id, customer;public int day, quoted, actual, stars, affectionDelta, ingredientCost;public bool wrong,burnt,late,collected;public float waitingSeconds;
  public List<PlatePayment> plates=new List<PlatePayment>();
 }
 [Serializable] public sealed class CompetitorScore {public string id,name;public int satisfaction,wealth;}
 [Serializable] public sealed class BusinessSummary {public int day,receipts,purchases,fixedExpenses,balance,soldCost,teachingCost,wasteCost,profit,customers;public float stars;}
 [Serializable] public sealed class BusinessRunData {
  public string runId=Guid.NewGuid().ToString("N"),profileSeed=Guid.NewGuid().ToString("N"),affection="0";
  public string lastSatisfaction="N",lastWealth="N";
  public bool registered,bankrupt,closed,allTeachingSkipped;
  public int npcVersion,completedDay,openingAssetValue,bowlTier=1;
  public List<int> paidFeeDays=new List<int>();
  public List<CashRecord> cash=new List<CashRecord>();
  public List<OrderPayment> payments=new List<OrderPayment>();
  public List<CompetitorScore> competitors=new List<CompetitorScore>();
  public List<string> completedNotices=new List<string>();
  public List<MailboxCommit> mailboxCommits=new List<MailboxCommit>();
  public List<IngredientLearningReceipt> learningReceipts=new List<IngredientLearningReceipt>();
  public List<OrderingReceipt> orderingReceipts=new List<OrderingReceipt>();
  public BusinessSummary summary;
 }
 public sealed class RankRow {public string id,name,score,rank;public bool ownShop;}
 public sealed class RankSnapshot {public BusinessBoard board;public int npcVersion;public string previousRank,currentRank;public RankRow self;public RankRow[] topTen;public bool NeedsFlip=>previousRank!=currentRank;}

 /// <summary>Business transactions and UI snapshots; views never calculate scores or change cash.</summary>
 public sealed class BusinessRules {
  public const int DailyFee=100,BankruptcyLine=-300;
  readonly KitchenModel model;
  public readonly BusinessRunData data;
  public bool SaveBlocked {get;set;}
  public Action MutationCompleted;
  public int Day=>Math.Max(1,model.dayRuntime.dayIndex);
  public bool Bankrupt=>data.bankrupt;
  public bool Closed=>data.closed;
  public BigInt Affection=>BigInt.Parse(data.affection,CultureInfo.InvariantCulture);
  public BusinessRules(KitchenModel owner,BusinessRunData restored=null){model=owner;data=restored??new BusinessRunData();if(data.competitors.Count==0)RefreshCompetitors(0);}
  public bool HasCash(string id)=>data.cash.Any(x=>x.id==id);
  public bool TryCash(string id,int delta,string reason,bool notify=true){
   if(string.IsNullOrEmpty(id)||HasCash(id)||Bankrupt||SaveBlocked)return false;
   long next=(long)model.balance+delta;if(next<int.MinValue||next>int.MaxValue)throw new OverflowException("Cash transaction exceeds supported currency range.");
   model.balance=(int)next;data.cash.Add(new CashRecord{id=id,reason=reason,delta=delta,balance=model.balance,day=Day});
   if(model.balance<=BankruptcyLine)data.bankrupt=true;
   if(notify&&Bankrupt)MutationCompleted?.Invoke();
   return true;
  }
  public void CompleteMutation()=>MutationCompleted?.Invoke();
  public OrderPayment Settle(OrderDef order,IReadOnlyList<Item> cakes,float waiting){
   string id=data.runId+":"+Day+":"+order.id;
   var existing=data.payments.FirstOrDefault(x=>x.id==id);if(existing!=null)return existing;
   if(Bankrupt||SaveBlocked)throw new InvalidOperationException("Business is not accepting orders.");
   var result=CalculatePayment(order,cakes,waiting);result.id=id;result.customer=order.customer;result.day=Day;
   data.payments.Add(result);data.affection=(Affection+result.affectionDelta).ToString(CultureInfo.InvariantCulture);
   if(result.actual==0)result.collected=true;
   return result;
  }
  public bool Collect(string orderId,int amount){
   var p=data.payments.FirstOrDefault(x=>x.id==orderId);
   if(p==null||p.collected||p.actual!=amount||!TryCash("income:"+orderId,amount,"餐费",false))return false;
   p.collected=true;CompleteMutation();return true;
  }
  public bool TryCloseDay(bool ordersAndPaymentsComplete,int receipts,int purchases,int teachingCost,int remainingAssetValue){
   if(!ordersAndPaymentsComplete||data.payments.Any(p=>p.day==Day&&!p.collected)||Bankrupt||SaveBlocked||Closed||data.paidFeeDays.Contains(Day))return false;
   if(!TryCash(data.runId+":day:"+Day+":fee",-DailyFee,"房租水电",false))return false;
   data.paidFeeDays.Add(Day);
   if(Bankrupt){CompleteMutation();return true;}
   var sold=data.payments.Where(p=>p.day==Day).ToArray();int soldCost=sold.Sum(p=>p.ingredientCost);
   int waste=Math.Max(0,data.openingAssetValue+purchases-remainingAssetValue-soldCost-teachingCost);
   data.summary=new BusinessSummary{day=Day,receipts=receipts,purchases=purchases,fixedExpenses=DailyFee,balance=model.balance,soldCost=soldCost,teachingCost=teachingCost,wasteCost=waste,profit=receipts-soldCost-teachingCost-waste-DailyFee,customers=sold.Length,stars=sold.Length==0?0:(float)sold.Average(p=>p.stars)};
   data.completedDay=Day;data.closed=true;data.registered=true;RefreshCompetitors(Day);CompleteMutation();return true;
  }
  public void StartDay(int openingAssets){if(Bankrupt||SaveBlocked)throw new InvalidOperationException("Cannot start business.");data.closed=false;data.openingAssetValue=openingAssets;}
  static readonly string[] ShopNames={"三花花燃面店","喵家酸菜荤豆花店","甄会烙牛肉锅贴","抄手不抄作业","担担面面俱到","钵钵鸡立喵群","串串不串岗","甜水面不加班","军屯锅盔盔有理","冰粉凉到爪爪"};
  static uint StableNumber(string text){using(var hash=SHA256.Create()){var b=hash.ComputeHash(Encoding.UTF8.GetBytes(text));return (uint)b[0]|(uint)b[1]<<8|(uint)b[2]<<16|(uint)b[3]<<24;}}
  public uint StableDayNumber(string key)=>StableNumber(data.profileSeed+"|"+data.runId+"|"+Day+"|"+key);
  void RefreshCompetitors(int version){
   if(data.competitors.Count==10&&data.npcVersion==version)return;
   data.competitors.Clear();
   for(int i=0;i<10;i++){
    string id="NPC-SHOP-"+(i+1).ToString("00"),prefix=data.profileSeed+"|"+data.runId+"|"+version+"|";
    data.competitors.Add(new CompetitorScore{id=id,name=ShopNames[i],satisfaction=960+(int)(StableNumber(prefix+"A|"+id)%521),wealth=24000+(int)(StableNumber(prefix+"W|"+id)%13001)});
   }
   data.npcVersion=version;
  }
  static BigInt Ceiling(BigInt value,BigInt divisor)=>BigInt.Divide(value+divisor-1,divisor);
  public string RankText(BusinessBoard board){
   if(!data.registered)return "N";
   if(Day==1)return "999";
   BigInt score=board==BusinessBoard.Satisfaction?Affection:model.balance;
   int threshold=board==BusinessBoard.Satisfaction?960:24000,divisor=board==BusinessBoard.Satisfaction?960:23500;
   if(score<threshold)return (10+Ceiling((threshold-score)*989,divisor)).ToString(CultureInfo.InvariantCulture);
   return (1+data.competitors.Count(n=>(board==BusinessBoard.Satisfaction?n.satisfaction:n.wealth)>=score)).ToString(CultureInfo.InvariantCulture);
  }
  public RankSnapshot Ranking(BusinessBoard board,string shopName){
   var self=new RankRow{id="PLAYER",name=shopName,score=(board==BusinessBoard.Satisfaction?Affection:new BigInt(model.balance)).ToString(CultureInfo.InvariantCulture),rank=RankText(board),ownShop=true};
   var rows=data.competitors.Select(n=>new RankRow{id=n.id,name=n.name,score=(board==BusinessBoard.Satisfaction?n.satisfaction:n.wealth).ToString(CultureInfo.InvariantCulture)}).ToList();
   if(data.registered&&Day>1)rows.Add(self);
   rows=rows.OrderByDescending(n=>BigInt.Parse(n.score,CultureInfo.InvariantCulture)).ThenBy(n=>n.id,StringComparer.Ordinal).Take(10).ToList();
   for(int i=0;i<rows.Count;i++)if(!rows[i].ownShop)rows[i].rank=(i+1).ToString(CultureInfo.InvariantCulture);
   return new RankSnapshot{board=board,npcVersion=data.npcVersion,self=self,topTen=rows.ToArray(),currentRank=self.rank,previousRank=board==BusinessBoard.Satisfaction?data.lastSatisfaction:data.lastWealth};
  }
  public bool CompleteRankFlip(BusinessBoard board,string displayedRank){
   if(displayedRank!=RankText(board))return false;
   if(board==BusinessBoard.Satisfaction)data.lastSatisfaction=displayedRank;else data.lastWealth=displayedRank;
   CompleteMutation();return true;
  }
  public static int IngredientPrice(Ingredient ingredient){switch(ingredient){case Ingredient.Potato:case Ingredient.Floss:return 35;case Ingredient.Cream:return 30;default:return 25;}}
  public static int RecipePrice(IEnumerable<Ingredient> recipe)=>65+recipe.Sum(IngredientPrice);
  static int Difference(IReadOnlyList<Ingredient> a,IReadOnlyList<Ingredient> b)=>Enum.GetValues(typeof(Ingredient)).Cast<Ingredient>().Sum(x=>Math.Abs(a.Count(y=>y==x)-b.Count(y=>y==x)));
  public static OrderPayment CalculatePayment(OrderDef order,IReadOnlyList<Item> cakes,float waiting){
   if(order==null||cakes==null||cakes.Count!=order.CakeCount||cakes.Count<1||cakes.Count>2||cakes.Any(c=>c==null||c.kind!=Kind.FoldedCake)||float.IsNaN(waiting)||float.IsInfinity(waiting)||waiting<0)throw new ArgumentException("An order requires one or two complete, folded cakes and a valid waiting time.");
   int[] assignment=Enumerable.Range(0,cakes.Count).ToArray();
   if(cakes.Count==2){
    int[] direct={Difference(order.cakes[0],cakes[0].contents),Difference(order.cakes[1],cakes[1].contents)},reverse={Difference(order.cakes[0],cakes[1].contents),Difference(order.cakes[1],cakes[0].contents)};
    if(reverse.Count(x=>x==0)>direct.Count(x=>x==0)||(reverse.Count(x=>x==0)==direct.Count(x=>x==0)&&reverse.Sum()<direct.Sum()))assignment=new[]{1,0};
   }
   var result=new OrderPayment{quoted=order.price,waitingSeconds=waiting,late=waiting>order.waitSeconds};
   int totalRecipePrice=order.cakes.Sum(RecipePrice),allocated=0;
   for(int line=0;line<cakes.Count;line++){
    var cake=cakes[assignment[line]];int quoted=line==cakes.Count-1?order.price-allocated:(int)((long)order.price*RecipePrice(order.cakes[line])/totalRecipePrice);allocated+=quoted;
    bool wrong=Difference(order.cakes[line],cake.contents)!=0;int pct=cake.burnt?50:wrong?25:0;int deduction=(int)(((long)quoted*pct+50)/100);
    var payment=new PlatePayment{line=line,submittedIndex=assignment[line],quoted=quoted,deduction=deduction,actual=Math.Max(0,quoted-deduction),wrong=wrong,burnt=cake.burnt,ingredientCost=5+10*cake.contents.Count};
    result.plates.Add(payment);result.actual+=payment.actual;result.ingredientCost+=payment.ingredientCost;result.wrong|=wrong;result.burnt|=cake.burnt;
   }
   int errors=(result.wrong?1:0)+(result.burnt?1:0)+(result.late?1:0);
   result.stars=Math.Max(-5,Math.Min(5,5-(result.wrong?2:0)-(result.burnt?2:0)-(result.late?1:0)));result.affectionDelta=errors==0?10:-3*errors;
   return result;
  }
 }
}
