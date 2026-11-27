using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace MeowKitchen {
 [Serializable] public sealed class ItemSnapshot {
  // Unity serializes null inline classes as empty objects. Presence must be explicit,
  // otherwise an empty hand or pan becomes a phantom ingredient after loading.
  public BowlType bowlType;public int bowlCapacity=1;public string instanceId;public bool exists;public Kind kind;public float progress;public string task;public bool burnt,coldRaw,sharedBowl;public int stock,batchServings=1,selectedServings=1;public Ingredient[] contents;public List<ItemSnapshot> cakes=new List<ItemSnapshot>();
  public static ItemSnapshot From(Item item)=>item==null?new ItemSnapshot():new ItemSnapshot{exists=true,bowlType=item.bowlType,bowlCapacity=item.bowlCapacity,instanceId=item.instanceId,kind=item.kind,progress=item.progress,task=item.task,burnt=item.burnt,coldRaw=item.coldRaw,sharedBowl=item.sharedBowl,stock=item.stock,batchServings=item.batchServings,selectedServings=item.selectedServings,contents=item.contents.ToArray(),cakes=item.cakes.Select(From).ToList()};
  public Item ToItem(){if(!exists)return null;bool legacyDough=sharedBowl&&(kind==Kind.FlourBowl||kind==Kind.WetBowl||kind==Kind.Batter);var item=new Item(kind,sharedBowl&&!legacyDough){progress=progress,task=task,burnt=burnt,coldRaw=coldRaw,stock=stock,batchServings=batchServings,selectedServings=selectedServings};item.bowlCapacity=Math.Max(1,bowlCapacity);if(bowlType!=BowlType.None)item.bowlType=bowlType;if(!string.IsNullOrEmpty(instanceId))item.instanceId=instanceId;if(contents!=null)item.contents.AddRange(contents);item.cakes.AddRange(cakes.Select(c=>c.ToItem()));return item;}
 }
 [Serializable] public sealed class RecipeSnapshot {public Ingredient[] items;}
 [Serializable] public sealed class OrderSnapshot {
  public string id,customer,orderLine,takeLine,goodLine,waitLine,wrongLine,burntLine;public int price;public float waitSeconds;public RecipeSnapshot[] recipes;
  public static OrderSnapshot From(OrderDef o)=>new OrderSnapshot{id=o.id,customer=o.customer,orderLine=o.orderLine,takeLine=o.takeLine,goodLine=o.goodLine,waitLine=o.waitLine,wrongLine=o.wrongLine,burntLine=o.burntLine,price=o.price,waitSeconds=o.waitSeconds,recipes=o.cakes.Select(c=>new RecipeSnapshot{items=c.ToArray()}).ToArray()};
  public OrderDef ToOrder()=>new OrderDef{id=id,customer=customer,orderLine=orderLine,takeLine=takeLine,goodLine=goodLine,waitLine=waitLine,wrongLine=wrongLine,burntLine=burntLine,price=price,waitSeconds=waitSeconds,cakes=recipes.Select(r=>r.items.ToArray()).ToArray()};
 }
 [Serializable] public sealed class StockSnapshot {public SupplySku sku;public int units;}
 [Serializable] public sealed class SlotSnapshot {public Spot spot;public ItemSnapshot item;}
 [Serializable] public sealed class PanSnapshot {public Spot spot;public ItemSnapshot cake;public float elapsed;}
 [Serializable] public sealed class SupplyLineSnapshot {public SupplySku sku;public int packs;}
 [Serializable] public sealed class SupplySnapshot {public string id,roundId;public int paid,sequence,quantityVersion;public List<SupplyLineSnapshot> lines=new List<SupplyLineSnapshot>();public Ingredient[] unlocked;}
 [Serializable] public sealed class ReviewSnapshot {
  public string reviewId,orderId,customerId,customerName,comment,photoKey,replyText;public int stars,sequence,day;public bool wrong,burnt,late;public float waiting;public RecipeSnapshot[] ingredients;
  public int minuteOfDay,replyDay,replyMinuteOfDay;public string replyRequestId;public ReviewSourceChannel channel;
  public static ReviewSnapshot From(ReviewEntry r)=>new ReviewSnapshot{reviewId=r.reviewId,orderId=r.orderId,customerId=r.customerId,customerName=r.customerName,comment=r.comment,photoKey=r.photoKey,replyText=r.replyText,stars=r.stars,sequence=r.deliveredSequence,day=r.businessDay,wrong=r.wrong,burnt=r.burnt,late=r.late,waiting=r.waitingSeconds,ingredients=r.copiedCakeIngredients.Select(c=>new RecipeSnapshot{items=c.ToArray()}).ToArray(),minuteOfDay=r.minuteOfDay,replyDay=r.replyDay,replyMinuteOfDay=r.replyMinuteOfDay,replyRequestId=r.replyRequestId,channel=r.channel};
  public ReviewEntry ToEntry()=>new ReviewEntry(reviewId,orderId,customerId,customerName,stars,comment,photoKey,wrong,burnt,late,waiting,sequence,ingredients.Select(i=>i.items).ToArray(),false){replyText=replyText,businessDay=day,minuteOfDay=minuteOfDay,replyDay=replyDay,replyMinuteOfDay=replyMinuteOfDay,replyRequestId=replyRequestId,channel=channel};
 }
 [Serializable] public sealed class PlacedItemSnapshot {public ItemSnapshot item;public Vector3 position;public Quaternion rotation;public bool onCounter;}
 [Serializable] public sealed class BusinessCheckpoint {
  public int version=1,day=1,balance,startingBalance=200,flour,orderIndex,purchases,teachingCost;public long receipts;public string phase,reviewRoundId,supersedesRunId;public PlayerId player=PlayerId.OrangeWhite;public ShopProfile shop;
  public BusinessRunData rules;public List<StockSnapshot> stocks=new List<StockSnapshot>();public SupplySnapshot supplies;
  public List<ReviewSnapshot> reviews=new List<ReviewSnapshot>();public List<SlotSnapshot> slots=new List<SlotSnapshot>();public List<PanSnapshot> pans=new List<PanSnapshot>();public ItemSnapshot held;public List<PlacedItemSnapshot> placed=new List<PlacedItemSnapshot>();public OrderSnapshot[] orders;
  public string[] tutorialRead=new string[0];public bool openingDone,introPracticeRead,supplyPageSeen;public float explorationElapsed;
  public MagicFridgePhase magicPhase;public float magicProgress;
  public float businessElapsedSeconds;
 }
 [Serializable] sealed class BusinessSaveEnvelope {public int version=1;public string payload,sha256;}
 public sealed class BusinessSaveStore {
  public const string SaveFailure="存档没写好，先别急着打烊喵！请检查磁盘空间或权限，再点重试。";
  readonly string directory;
  public string SlotDirectory=>directory;
  string Main=>Path.Combine(directory,"checkpoint.json");string Terminal=>Path.Combine(directory,"terminal.json");
  public bool HasFiles=>File.Exists(Main)||File.Exists(Main+".bak")||File.Exists(Terminal)||File.Exists(Terminal+".bak");
  public BusinessSaveStore(string root,string profile="main"){
   if(string.IsNullOrEmpty(profile)||profile.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'))throw new ArgumentException("Invalid save slot.");
   directory=Path.GetFullPath(Path.Combine(root,"BusinessSaves",profile));
  }
  static string Hash(string value){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();}
  public static void Validate(BusinessCheckpoint c){
   if(c==null||c.version!=1||c.rules==null||c.day<1||c.shop==null||string.IsNullOrEmpty(c.rules.runId)||!Enum.IsDefined(typeof(PlayerId),c.player)||c.orders==null||c.orders.Length<1)throw new InvalidDataException("存档版本或档案内容无效，原文件已保留。");
   System.Numerics.BigInteger.Parse(c.rules.affection,System.Globalization.CultureInfo.InvariantCulture);
   if(c.flour<0||c.stocks.Any(s=>s.units<0)||c.rules.cash.Select(x=>x.id).Distinct().Count()!=c.rules.cash.Count||c.rules.payments.Select(x=>x.id).Distinct().Count()!=c.rules.payments.Count)throw new InvalidDataException("存档库存或事务记录无效。");
   foreach(var stock in c.stocks){Ingredient ingredient;if(CommerceState.TryIngredientOf(stock.sku,out ingredient)&&IntroduceAndFridgeContract.IsCold(ingredient)&&stock.units>KitchenModel.ColdCapacityPerItem)throw new InvalidDataException("冷冻柜库存超出容量。");}
   long cash=c.startingBalance;foreach(var record in c.rules.cash){cash+=record.delta;if(cash!=record.balance)throw new InvalidDataException("存档现金流水不连续。");}
   if(cash!=c.balance||c.balance<=BusinessRules.BankruptcyLine&&!c.rules.bankrupt)throw new InvalidDataException("存档现金或破产状态不一致。");
   if(c.phase=="Closing"&&(!c.rules.closed||c.rules.bankrupt))throw new InvalidDataException("收工检查点状态不一致。");
   if(c.rules.bankrupt&&c.phase!="Bankrupt")throw new InvalidDataException("破产终止状态丢失。");
  }
  static BusinessCheckpoint Decode(string text){
   var envelope=JsonUtility.FromJson<BusinessSaveEnvelope>(text);
   if(envelope==null||envelope.version!=1||string.IsNullOrEmpty(envelope.payload)||Hash(envelope.payload)!=envelope.sha256)throw new InvalidDataException("存档校验失败。");
   var result=JsonUtility.FromJson<BusinessCheckpoint>(envelope.payload);Validate(result);return result;
  }
  static void AtomicWrite(string path,string text){
   string pending=path+".tmp";
   using(var stream=new FileStream(pending,FileMode.Create,FileAccess.Write,FileShare.None)){
    var bytes=new UTF8Encoding(false).GetBytes(text);stream.Write(bytes,0,bytes.Length);stream.Flush(true);
   }
   Decode(File.ReadAllText(pending,Encoding.UTF8));
   if(File.Exists(path))File.Replace(pending,path,path+".bak",true);else File.Move(pending,path);
  }
  public bool TryWrite(BusinessCheckpoint checkpoint,out string reason){
   try{
    Validate(checkpoint);Directory.CreateDirectory(directory);string payload=JsonUtility.ToJson(checkpoint),text=JsonUtility.ToJson(new BusinessSaveEnvelope{payload=payload,sha256=Hash(payload)});
    if(checkpoint.rules.bankrupt)AtomicWrite(Terminal,text);
    AtomicWrite(Main,text);
    if(!checkpoint.rules.bankrupt&&!string.IsNullOrEmpty(checkpoint.supersedesRunId)){
     var oldTerminal=ReadBest(Terminal,out _);
     if(oldTerminal!=null&&oldTerminal.rules.runId==checkpoint.supersedesRunId){File.Delete(Terminal);if(File.Exists(Terminal+".bak"))File.Delete(Terminal+".bak");}
    }
    reason="";return true;
   }catch(Exception error){reason=SaveFailure+" "+error.Message;return false;}
  }
  static BusinessCheckpoint ReadBest(string file,out bool recovered){
   recovered=false;Exception failure=null;
   foreach(string path in new[]{file,file+".bak"})if(File.Exists(path)){
    try{var c=Decode(File.ReadAllText(path,Encoding.UTF8));recovered=path!=file;return c;}catch(Exception e){failure=e;}
   }
   if(failure!=null)throw failure;return null;
  }
  public bool TryRead(out BusinessCheckpoint checkpoint,out string reason){
   checkpoint=null;reason="";
   try{
    BusinessCheckpoint normal=null,terminal=null;Exception normalError=null,terminalError=null;bool recovered=false,terminalRecovered=false;
    try{normal=ReadBest(Main,out recovered);}catch(Exception e){normalError=e;}
    try{terminal=ReadBest(Terminal,out terminalRecovered);}catch(Exception e){terminalError=e;}
    if(terminal!=null&&(normal==null||normal.supersedesRunId!=terminal.rules.runId)){checkpoint=terminal;reason=terminalRecovered?"破产记录已从备份恢复。":"";return true;}
    if(terminalError!=null){reason="破产记录损坏，已保留原文件，请恢复备份后重试。 "+terminalError.Message;return false;}
    if(normal!=null){checkpoint=normal;reason=recovered?"已从上一个有效备份恢复。":"";return true;}
    reason=normalError!=null?"存档损坏，原文件已保留。 "+normalError.Message:"还没有可继续的营业档。";return false;
   }catch(Exception error){reason="存档读取失败，原文件已保留。 "+error.Message;return false;}
  }
 }
}
