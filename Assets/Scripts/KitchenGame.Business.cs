using System;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
  internal BusinessSaveStore businessSaves;
  BusinessRules boundBusiness;
  ReviewStore boundBusinessReviews;
  bool businessSavePending,businessSummaryDismissed,businessPresentationCleared;
  bool closingExploration;
  internal bool ClosingExploring=>CurrentDayPhase==DayPhase.Closing&&closingExploration;
  internal bool ExploreAfterClosing(){
   if(CurrentDayPhase!=DayPhase.Closing||IsBankrupt||BusinessSaveBlocked)return false;
   closingExploration=true;processingLocked=false;activeProcessingSpot=null;artistTutorial?.Sync();RefreshCursor();return true;
  }
  internal bool ReturnToClosingOptions(){
   if(!ClosingExploring)return false;closingExploration=false;artistTutorial?.Sync();RefreshCursor();return true;
  }
  string savedBusinessRun,supersededBusinessRun,businessSaveError="";
  int savedBusinessDay;
  BusinessCheckpoint pendingBusinessRestart;
  string retryBusinessPhase="Opening";
  public bool HasBusinessSave=>businessSaves!=null&&businessSaves.HasFiles;
  public bool BusinessSaveBlocked=>model?.Business!=null&&model.Business.SaveBlocked;
  public string BusinessSaveError=>businessSaveError;
  public BusinessSummary CurrentBusinessSummary=>model?.Business?.data.summary;
  public bool IsBankrupt=>model?.Business!=null&&model.Business.Bankrupt;
  public string PendingBusinessNotice=>model?.Business!=null&&!IsBankrupt&&!BusinessSaveBlocked&&!model.Business.data.allTeachingSkipped&&model.BusinessDay==1&&model.Business.Closed&&!model.Business.data.completedNotices.Contains("TXT-END-FEE-01")?"TXT-END-FEE-01":null;
  public bool CompleteBusinessNotice(string id){
   if(string.IsNullOrEmpty(id)||id!=PendingBusinessNotice)return false;
   model.Business.data.completedNotices.Add(id);model.Business.CompleteMutation();return true;
  }
  public event Action BusinessStateChanged;
  public RankSnapshot BusinessRanking(BusinessBoard board)=>model.Business.Ranking(board,ShopDisplayName);
  public bool AcknowledgeBusinessRank(BusinessBoard board,string displayedRank){
   bool accepted=model.Business!=null&&model.Business.CompleteRankFlip(board,displayedRank);
   if(accepted&&board==BusinessBoard.Satisfaction)artistTutorial?.NotifyFirstRankDisplayed();
   return accepted;
  }

  void InitializeBusinessPersistence(){
   if(model.Business==null)return;
   bool audioVerification=Array.IndexOf(Environment.GetCommandLineArgs(),"-audio-smoke")>=0;
   string root=tutorialIntegrationCheck||audioVerification?EvidenceDirectory:Application.persistentDataPath;
   businessSaves=new BusinessSaveStore(root);BindBusinessSignals();
   RoundResetCompleted+=_=>{closingExploration=false;businessSummaryDismissed=false;businessPresentationCleared=false;businessSavePending=false;pendingBusinessRestart=null;BindBusinessSignals();};
  }
  void BindBusinessSignals(){
   if(boundBusiness!=null)boundBusiness.MutationCompleted-=OnBusinessMutation;
   if(boundBusinessReviews!=null)boundBusinessReviews.Changed-=OnBusinessMutation;
   boundBusiness=model.Business;boundBusinessReviews=model.reviews;
   if(boundBusiness!=null)boundBusiness.MutationCompleted+=OnBusinessMutation;
   boundBusinessReviews.Changed+=OnBusinessMutation;
  }
  void OnBusinessMutation(){
   BusinessStateChanged?.Invoke();
   if(model.Business==null)return;
   if(model.Business.Bankrupt){
    ResetCookbook();
    tabletPhotos?.Close();tablet.Close();if(ColdStorageOpen)CloseColdStorage();menuOpen=confirmRestart=false;
    if(settingsUi&&settingsUi.page)settingsUi.page.gameObject.SetActive(false);
    artistTutorial?.Adapter.Hide();customerArrival?.Reset();processingLocked=false;activeProcessingSpot=null;
    if(panWorkEffects)panWorkEffects.Present(world,null,false,false);
    SaveBusinessCheckpoint("Bankrupt");RefreshCursor();
   }else if(model.Business.Closed){businessSavePending=true;RefreshCursor();}
  }
  void TickBusinessPersistence(){
   if(!businessSavePending||model.Business==null)return;
   businessSavePending=false;
   if(model.Business.Closed&&!businessPresentationCleared){
    ClearBusinessPlacedItems();processingLocked=false;activeProcessingSpot=null;
    if(panWorkEffects)panWorkEffects.Present(world,null,false,false);
    businessPresentationCleared=true;RefreshVisuals(true);
   }
   SaveBusinessCheckpoint(model.Business.Bankrupt?"Bankrupt":"Closing");
  }
  void ClearBusinessPlacedItems(){foreach(var item in floorItems)if(item){item.gameObject.SetActive(false);Destroy(item.gameObject);}floorItems.Clear();}
  BusinessCheckpoint CaptureBusinessCheckpoint(string phase){
   var save=model.CaptureBusiness(ConfirmedPlayerId??SelectedPlayerId,phase);
   save.supersedesRunId=supersededBusinessRun;
   foreach(var item in floorItems)if(item)save.placed.Add(new PlacedItemSnapshot{item=ItemSnapshot.From(item.item),position=item.transform.position,rotation=item.transform.rotation,onCounter=item.onCountertop});
   artistTutorial?.CaptureBusinessTutorial(save);save.explorationElapsed=explorationElapsed;
   return save;
  }
  bool SaveBusinessCheckpoint(string phase){
   retryBusinessPhase=phase;
   if(businessSaves==null)return false;
   // A successful retry must not persist the transient previous write-failure gate.
   model.Business.SaveBlocked=false;
   if(!businessSaves.TryWrite(CaptureBusinessCheckpoint(phase),out businessSaveError)){
    model.Business.SaveBlocked=true;model.message=businessSaveError;BusinessStateChanged?.Invoke();return false;
   }
   model.Business.SaveBlocked=false;savedBusinessRun=model.Business.data.runId;savedBusinessDay=model.BusinessDay;businessSaveError="";BusinessStateChanged?.Invoke();return true;
  }
  public bool RetryBusinessSave(){
   if(model.Business==null||!model.Business.SaveBlocked)return false;
   bool saved=SaveBusinessCheckpoint(model.Business.Bankrupt?"Bankrupt":model.Business.Closed?"Closing":retryBusinessPhase);
   if(saved&&pendingBusinessRestart!=null){var checkpoint=pendingBusinessRestart;pendingBusinessRestart=null;ApplyRestoredBusiness(KitchenModel.RestoreBusiness(checkpoint,settings),checkpoint);}
   return saved;
  }
  public bool DismissBusinessSummary(){
   if(model.Business==null||!model.Business.Closed||model.Business.Bankrupt||model.Business.SaveBlocked)return false;
   businessSummaryDismissed=true;RefreshCursor();BusinessStateChanged?.Invoke();return true;
  }
  internal bool CloseDayLedger(){
   if(CurrentDayPhase!=DayPhase.EndOptions||PendingBusinessNotice!=null)return false;
   return DismissBusinessSummary();
  }
  internal bool ReopenDayLedger(){
   if(CurrentDayPhase!=DayPhase.Closing||IsBankrupt||BusinessSaveBlocked)return false;
   closingExploration=false;businessSummaryDismissed=false;RefreshCursor();return true;
  }
  public bool SubmitBusinessReply(string reviewId,string text,out string reason){
   return SubmitMailboxReply(Guid.NewGuid().ToString("N"),reviewId,text,out reason);
  }
  public bool CanStartNextBusinessDay=>model.Business!=null&&model.Business.Closed&&!model.Business.Bankrupt&&!model.Business.SaveBlocked&&!businessSavePending&&savedBusinessRun==model.Business.data.runId&&savedBusinessDay==model.BusinessDay;
  public bool TryContinueBusiness(out string reason){
   reason="还没有可继续的营业档。";
   if(businessSaves==null||!businessSaves.TryRead(out var checkpoint,out reason))return false;
   if(!CatModels.Player(checkpoint.player)){reason="存档对应的玩家模型缺失。";return false;}
   var restored=KitchenModel.RestoreBusiness(checkpoint,settings);
   if(!RestoreMailboxState(restored,out reason))return false;
   ApplyRestoredBusiness(restored,checkpoint);return true;
  }
  void ApplyRestoredBusiness(KitchenModel restored,BusinessCheckpoint checkpoint){
   ResetCookbook();
   customerArrival?.Reset();ClearBusinessPlacedItems();tablet.Close();if(ColdStorageOpen)CloseColdStorage();
   model=restored;model.useChilledFoodLayout=true;model.AutoCustomerFlow=true;
   namedPlayer=model.shop.ownerName;SelectedPlayerId=checkpoint.player;ConfirmedPlayerId=checkpoint.player;
   SelectedFishCat=checkpoint.player==PlayerId.Cow?FishCatChoice.Cow:checkpoint.player==PlayerId.Tabby?FishCatChoice.Tabby:checkpoint.player==PlayerId.Siamese?FishCatChoice.Siamese:FishCatChoice.OrangeWhite;ConfirmedFishCat=SelectedFishCat;
   started=true;PlayerStartsAccepted=1;openingSelectionShown=false;menuOpen=confirmRestart=false;
   firstDay.Reset();businessTutorial.Reset();closingExploration=false;playerStartInputGate=blockHeldKey=true;businessSummaryDismissed=checkpoint.phase=="Closing";businessPresentationCleared=checkpoint.phase=="Closing";
   supersededBusinessRun=checkpoint.supersedesRunId;savedBusinessRun=model.Business.data.runId;savedBusinessDay=model.BusinessDay;businessSavePending=false;BindBusinessSignals();ReplaceIntegratedPlayer(checkpoint.player);
   int restoredPlaced=0;
   foreach(var saved in checkpoint.placed){
    var root=new GameObject("恢复的暂放物品");root.transform.SetPositionAndRotation(saved.position,saved.rotation);var item=model.onFloor[restoredPlaced++];world.ItemVisual(item,root.transform,Vector3.zero);
    var target=root.AddComponent<FloorTarget>();target.item=item;target.onCountertop=saved.onCounter;FitLooseItemCollider(target);floorItems.Add(target);
   }
   explorationElapsed=checkpoint.explorationElapsed;artistTutorial?.RestoreBusinessTutorial(checkpoint);
   if(checkpoint.phase=="Named"||checkpoint.phase=="ReadyToOpen")
   {
    firstDay.Begin();firstDay.TryConfirmNames(model.shop.ownerName,model.shop.shopName,out _);
    if(checkpoint.phase=="ReadyToOpen"){firstDay.ObserveMovement(1,90,true);firstDay.RequestSkipPractice();firstDay.ConfirmSkipPractice();firstDay.MarkPracticeCleanupApplied();}
    practiceLedgerSnapshot=false;
   }
   if(world.door)world.door.SetOpened(checkpoint.phase=="Opening");
   if(checkpoint.phase=="Opening")BeginCustomerArrival();
   ResetAudioScene("business-restore");RefreshVisuals(true);RefreshCursor();BusinessStateChanged?.Invoke();
  }
  internal void SavePreOpenStage(string phase){if(model.Business!=null&&!model.Business.data.allTeachingSkipped&&businessSaves!=null)SaveBusinessCheckpoint(phase);}
  public bool RestartAfterBankruptcy(){
   if(!IsBankrupt||model.Business.SaveBlocked)return false;
   var player=ConfirmedPlayerId??SelectedPlayerId;string previous=model.Business.data.runId;
   var profile=new ShopProfile(model.shop.shopName,ShopProfile.DefaultCoverKey){ownerName=model.shop.ownerName};
   model.Reset();model.shop=profile;model.Business.data.allTeachingSkipped=true;
   foreach(var ingredient in Ingredients.All)if(ingredient.id!=Ingredient.Potato)model.commerce.TryUnlock(ingredient.id,out _);
   supersededBusinessRun=previous;BindBusinessSignals();model.TryOpenDay();model.WaitingForCustomer=true;
   var checkpoint=model.CaptureBusiness(player,"Opening");checkpoint.supersedesRunId=previous;checkpoint.openingDone=checkpoint.introPracticeRead=true;
   if(!businessSaves.TryWrite(checkpoint,out businessSaveError)){pendingBusinessRestart=checkpoint;model.Business.SaveBlocked=true;model.message=businessSaveError;return false;}
   ApplyRestoredBusiness(KitchenModel.RestoreBusiness(checkpoint,settings),checkpoint);return true;
  }
 }
}
