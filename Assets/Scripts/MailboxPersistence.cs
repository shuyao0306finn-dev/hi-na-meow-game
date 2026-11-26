using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MeowKitchen
{
    [Serializable] public sealed class SavedMailboxReply
    {
        public string reviewId,requestId,text,fingerprint;
        public int day,minuteOfDay;
        // Mid-day replies must never resurrect an order absent from the recovery point.
        public bool restoreEligible;
    }
    [Serializable] public sealed class MailboxState
    {
        public int version=1;
        public string runId,coverKey=ShopProfile.DefaultCoverKey;
        public List<SavedMailboxReply> replies=new List<SavedMailboxReply>();
        public List<MailboxCommit> commits=new List<MailboxCommit>();
    }
    [Serializable] sealed class MailboxEnvelope {public int version=1;public string payload,sha256;}

    public sealed class MailboxSaveStore
    {
        readonly string path,runId;
        public MailboxSaveStore(string slotDirectory,string runId)
        {
            if(string.IsNullOrEmpty(runId)||runId.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'))throw new ArgumentException("Invalid mailbox run ID.");
            this.runId=runId;path=Path.Combine(slotDirectory,"Mailbox",runId+".json");
        }
        static string Hash(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");}
        MailboxState Decode(string text)
        {
            var envelope=JsonUtility.FromJson<MailboxEnvelope>(text);
            if(envelope==null||envelope.version!=1||string.IsNullOrEmpty(envelope.payload)||Hash(envelope.payload)!=envelope.sha256)throw new InvalidDataException("信箱存档校验失败。");
            var state=JsonUtility.FromJson<MailboxState>(envelope.payload);
            if(state==null||state.version!=1||state.runId!=runId||state.replies==null||state.commits==null||state.commits.Any(c=>c==null||string.IsNullOrEmpty(c.id))||state.commits.Select(c=>c.id).Distinct().Count()!=state.commits.Count)throw new InvalidDataException("信箱存档身份或事务无效。");
            foreach(var reply in state.replies)if(reply==null||string.IsNullOrEmpty(reply.reviewId)||string.IsNullOrEmpty(reply.requestId)||!MailboxReplyRules.Validate(reply.text,out _,out _))throw new InvalidDataException("信箱回复存档无效。");
            return state;
        }
        public bool TryRead(out MailboxState state,out string reason)
        {
            state=null;reason="";Exception failure=null;
            foreach(string candidate in new[]{path,path+".bak"})if(File.Exists(candidate))
            {
                try{state=Decode(File.ReadAllText(candidate,Encoding.UTF8));return true;}catch(Exception error){failure=error;}
            }
            if(failure!=null){reason="信箱存档损坏，原文件已保留，请恢复备份后重试。 "+failure.Message;return false;}
            state=new MailboxState{runId=runId};return true;
        }
        public bool TryWrite(MailboxState state,out string reason)
        {
            try
            {
                string payload=JsonUtility.ToJson(state),text=JsonUtility.ToJson(new MailboxEnvelope{payload=payload,sha256=Hash(payload)});
                Decode(text);Directory.CreateDirectory(Path.GetDirectoryName(path));string pending=path+".tmp";
                using(var stream=new FileStream(pending,FileMode.Create,FileAccess.Write,FileShare.None))
                {var bytes=new UTF8Encoding(false).GetBytes(text);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
                Decode(File.ReadAllText(pending,Encoding.UTF8));
                if(File.Exists(path))File.Replace(pending,path,path+".bak",true);else File.Move(pending,path);
                reason="";return true;
            }
            catch(Exception error){reason="信箱保存失败，请检查空间或权限后重试喵。 "+error.Message;return false;}
        }
        public static string Fingerprint(ReviewEntry review)
        {
            var data=ReviewSnapshot.From(review);data.replyText=data.replyRequestId="";data.replyDay=data.replyMinuteOfDay=0;
            return Hash(JsonUtility.ToJson(data));
        }
    }

    public partial class KitchenGame
    {
        bool CanChangeMailbox(out string reason)
        {
            reason="当前暂时不能保存信箱。";
            return model?.Business!=null&&businessSaves!=null&&!IsBankrupt&&!BusinessSaveBlocked;
        }
        bool LoadMailboxForWrite(out MailboxState state,out string reason)
        {
            state=null;if(!CanChangeMailbox(out reason))return false;
            return new MailboxSaveStore(businessSaves.SlotDirectory,model.Business.data.runId).TryRead(out state,out reason);
        }
        static bool SameCommit(MailboxCommit commit,string kind,string target,string value)=>commit.kind==kind&&commit.target==target&&commit.value==value;
        public bool SubmitMailboxReply(string requestId,string reviewId,string text,out string reason)
        {
            reason="回复没有提交。";
            if(string.IsNullOrWhiteSpace(requestId)||!MailboxReplyRules.Validate(text,out var cleaned,out reason)||!LoadMailboxForWrite(out var state,out reason))return false;
            var entry=model.reviews.Find(reviewId);if(entry==null){reason="这条评价已不在当前营业档中。";return false;}
            var existing=state.commits.FirstOrDefault(c=>c.id==requestId);
            if(existing!=null)
            {
                if(!SameCommit(existing,"reply",reviewId,cleaned)){reason="回复请求编号已被使用。";return false;}
                reason="";return entry.Replied&&entry.replyText==cleaned;
            }
            if(entry.Replied){reason="这条评价已经回复过啦。";return false;}
            bool eligible=businessSaves.TryRead(out var recovery,out _)&&recovery.rules.runId==model.Business.data.runId&&recovery.reviews.Any(r=>r.reviewId==reviewId);
            var saved=new SavedMailboxReply{reviewId=reviewId,requestId=requestId,text=cleaned,day=model.BusinessDay,minuteOfDay=model.BusinessMinute,fingerprint=MailboxSaveStore.Fingerprint(entry),restoreEligible=eligible};
            state.replies.RemoveAll(r=>r.reviewId==reviewId);state.replies.Add(saved);
            var commit=new MailboxCommit{id=requestId,kind="reply",target=reviewId,value=cleaned,day=saved.day,minuteOfDay=saved.minuteOfDay};state.commits.Add(commit);
            if(!new MailboxSaveStore(businessSaves.SlotDirectory,state.runId).TryWrite(state,out reason))return false;
            // Disk receipt precedes the in-memory reply and UI acknowledgement.
            entry.replyText=cleaned;entry.replyRequestId=requestId;entry.replyDay=saved.day;entry.replyMinuteOfDay=saved.minuteOfDay;
            model.reviews.SavedReplyChanged();
            model.Business.data.mailboxCommits=state.commits;
            BusinessStateChanged?.Invoke();reason="";return true;
        }
        internal bool CommitMailboxCover(string requestId,string relativePath,out string reason)
        {
            if(!LoadMailboxForWrite(out var state,out reason))return false;
            var existing=state.commits.FirstOrDefault(c=>c.id==requestId);
            if(existing!=null){reason="店照请求编号已使用。";return SameCommit(existing,"cover","shop",relativePath);}
            state.coverKey=relativePath;state.commits.Add(new MailboxCommit{id=requestId,kind="cover",target="shop",value=relativePath,day=model.BusinessDay,minuteOfDay=model.BusinessMinute});
            if(!new MailboxSaveStore(businessSaves.SlotDirectory,state.runId).TryWrite(state,out reason))return false;
            model.shop.coverKey=relativePath;model.Business.data.mailboxCommits=state.commits;
            BusinessStateChanged?.Invoke();reason="";return true;
        }
        bool RestoreMailboxState(KitchenModel restored,out string reason)
        {
            var store=new MailboxSaveStore(businessSaves.SlotDirectory,restored.Business.data.runId);
            if(!store.TryRead(out var state,out reason))return false;
            if(state.commits.Count==0)return true;
            foreach(var saved in state.replies.Where(r=>r.restoreEligible))
            {
                var entry=restored.reviews.Find(saved.reviewId);
                if(entry==null||MailboxSaveStore.Fingerprint(entry)!=saved.fingerprint)continue;
                entry.replyText=saved.text;entry.replyRequestId=saved.requestId;entry.replyDay=saved.day;entry.replyMinuteOfDay=saved.minuteOfDay;
            }
            if(state.commits.Any(c=>c.kind=="cover"))restored.shop.coverKey=state.coverKey;
            restored.Business.data.mailboxCommits=state.commits;return true;
        }
    }
}
