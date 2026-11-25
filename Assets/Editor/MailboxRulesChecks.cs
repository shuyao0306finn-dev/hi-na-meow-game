using System;
using System.IO;
using System.Linq;
using MeowKitchen;
using UnityEngine;

public static class MailboxRulesChecks
{
    static int passed;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);passed++;Debug.Log("MAILBOX_CORE_CHECK "+message);}
    static ReviewEntry Entry(string id,string order,int score,int sequence)=>new ReviewEntry(id,order,"Customer01","周一困",score,"真实评价",null,false,false,false,0,sequence,new[]{new[]{Ingredient.Potato}},false);
    public static void Run()
    {
        Check(MailboxReplyRules.Validate("  谢谢\n光顾喵  ",out var cleaned,out _)&&cleaned=="谢谢\n光顾喵","trimmed multiline reply stays multiline");
        Check(MailboxReplyRules.Validate(new string('喵',100),out _,out _)&&!MailboxReplyRules.Validate(new string('喵',101),out _,out _),"one hundred visible characters accepted, one hundred and one rejected");
        Check(!MailboxReplyRules.Validate(" \r\n ",out _,out _)&&!MailboxReplyRules.Validate("喵\t喵",out _,out _)&&!MailboxReplyRules.Validate("喵\0",out _,out _),"empty and control-character replies rejected by host");
        Check(MailboxReplyRules.VisibleCount("👩‍🍳e\u0301\n喵")==3,"visible count handles joined emoji, accent and multiline");
        var reviews=new ReviewStore();reviews.Reset("test");reviews.BeginDay("test",1);
        Check(reviews.Add(Entry("one","order",5,1))&&!reviews.Add(Entry("different-id","order",5,2)),"same order cannot publish a second review under another ID");
        Check(!reviews.TryReply("one",new string('喵',101))&&reviews.WaitingReplyCount==1,"invalid host reply leaves waiting count intact");
        Check(reviews.TryReply("one","谢谢！")&&!reviews.TryReply("one","再回复")&&reviews.WaitingReplyCount==0,"one saved model reply removes exactly one waiting item");
        reviews.Reset("mean");
        for(int i=1;i<=21;i++){var entry=Entry("review-"+i,"order-"+i,i==1?-5:4,i);entry.channel=i%2==0?ReviewSourceChannel.Takeaway:ReviewSourceChannel.DineIn;reviews.Add(entry);}
        Check(reviews.AverageStarsText=="4.0","latest twenty across both channels exclude the oldest score");
        var ordered=new ReviewStore();ordered.Add(Entry("recent","recent",5,100));for(int i=0;i<20;i++)ordered.Add(Entry("old"+i,"old"+i,0,i));
        Check(ordered.AverageStarsText=="0.3","mean uses publication sequence rather than insertion order and rounds halves away from zero");
        var model=new KitchenModel(null,null,true,true);model.ConfigureCustomerFlow(true);model.TryOpenDay();typeof(KitchenModel).GetProperty("WaitingForCustomer").SetValue(model,false);model.book.index=2;
        model.Tick(61,false);model.Tick(100,true);
        Check(model.BusinessMinute==1,"review time follows effective business elapsed time and ignores pause");
        foreach(var recipe in model.Order.cakes){var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);var plate=new Item(Kind.Plate);plate.cakes.Add(cake);model.held=plate;Check(model.Press(Spot.Delivery),"one-plate delivery fixture accepted");if(model.reviews.Count==0)Check(model.PendingDeliveredPlateCount==1,"first double-order plate does not publish review");}
        var published=model.reviews.Latest;
        Check(model.reviews.Count==1&&published.minuteOfDay==1&&published.businessDay==1&&published.channel==ReviewSourceChannel.DineIn,"last plate publishes one immutable game-day/time/channel snapshot");
        string fingerprint=MailboxSaveStore.Fingerprint(published);published.replyText="谢谢！";published.replyRequestId="reply-id";published.replyDay=1;published.replyMinuteOfDay=2;
        Check(MailboxSaveStore.Fingerprint(published)==fingerprint,"reply metadata does not change immutable review identity");
        var copied=JsonUtility.FromJson<MeowKitchen.ReviewSnapshot>(JsonUtility.ToJson(MeowKitchen.ReviewSnapshot.From(published))).ToEntry();
        Check(copied.replyRequestId=="reply-id"&&copied.replyMinuteOfDay==2&&copied.minuteOfDay==1&&copied.replyText=="谢谢！","business snapshot retains reply receipt, game time and publication metadata");
        string root="D:/mailbox-core-evidence/"+Guid.NewGuid().ToString("N");var store=new MailboxSaveStore(root,"run");
        var state=new MailboxState{runId="run"};state.replies.Add(new SavedMailboxReply{reviewId="review",requestId="request",text="谢谢！",fingerprint=fingerprint,day=1,minuteOfDay=2,restoreEligible=true});state.commits.Add(new MailboxCommit{id="request",kind="reply",target="review",value="谢谢！"});
        Check(store.TryWrite(state,out var reason)&&store.TryRead(out var saved,out _)&&saved.replies[0].text=="谢谢！","atomic mailbox file preserves real reply and receipt: "+reason);
        state.coverKey="ShopCovers/run/cover.jpg";state.commits.Add(new MailboxCommit{id="cover",kind="cover",target="shop",value=state.coverKey});Check(store.TryWrite(state,out _),"second UI transaction creates readable backup");
        File.WriteAllText(Path.Combine(root,"Mailbox/run.json"),"damaged");
        Check(store.TryRead(out var backup,out _)&&backup.commits.Count==1,"damaged mailbox current file restores validated previous backup");
        Check(new MailboxSaveStore(root,"other-run").TryRead(out var fresh,out _)&&fresh.commits.Count==0,"different run never inherits old mailbox replies or shop cover");
        state.commits.Add(state.commits[0]);Check(!store.TryWrite(state,out _),"duplicate persisted request IDs cannot be committed");
        string blocked=root+"-blocked";File.WriteAllText(blocked,"occupied");Check(!new MailboxSaveStore(blocked,"run").TryWrite(new MailboxState{runId="run"},out _),"disk-path failure reports failed save without a successful receipt");
        Directory.CreateDirectory("D:/mailbox-core-evidence");File.WriteAllText("D:/mailbox-core-evidence/result.txt","PASS "+passed+" focused mailbox persistence and review metadata checks");
        Debug.Log("MAILBOX_CORE_PASS "+passed);
    }
}
