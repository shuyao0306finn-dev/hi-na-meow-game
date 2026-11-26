using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace NiniUI.Reviews
{
    public enum ReviewChannel { DineIn, Takeaway }
    [Serializable] public sealed class CustomerReviewProfile
    {
        public string id,displayName;
        public Sprite avatar;
        [TextArea] public string good,wait,wrong,burnt,extraWrong,extraWait,waitBurnt;
    }
    [CreateAssetMenu(menuName="妮妮UI/小喵信箱目录")]
    public sealed class ReviewCatalog:ScriptableObject
    {
        public Font font;
        public Sprite shell,back,title,shopCard,reviewCard,defaultPhoto,button,tabs,replied,waiting,star,down,channelTrack,channelSelection;
        public List<CustomerReviewProfile> customers=new List<CustomerReviewProfile>();
        public CustomerReviewProfile Find(string id)=>customers.Find(c=>c.id==id);
    }
    [Serializable] public sealed class ReviewRecord
    {
        public string id,orderId,customerId,customerName,text,reply="";
        public int day,minuteOfDay,score;
        public long sequence;
        public bool wrong,wait,burnt,valid=true;
        public ReviewChannel channel;
        public Sprite avatar,photo;
        public ReviewRecord Clone()=>(ReviewRecord)MemberwiseClone();
    }
    public sealed class ReviewSnapshot
    {
        public string shopName;
        // Presentation value supplied by the host. Rating calculation awaits the updated design.
        public float? shopRating;
        public Sprite shopPhoto;
        public List<ReviewRecord> reviews=new List<ReviewRecord>();
        public string[] shopLabels={"明厨亮灶","开业优惠"};
    }
    public sealed class SavedPhoto
    {
        public string id,label;
        public Sprite preview;
        public bool available=true;
    }
    public sealed class ReplyRequest
    {
        public string RequestId {get;}=Guid.NewGuid().ToString("N");
        public string ReviewId {get;}
        public string Text {get;}
        public ReplyRequest(string reviewId,string text){ReviewId=reviewId;Text=text;}
    }
    public sealed class ShopPhotoRequest
    {
        public string RequestId {get;}=Guid.NewGuid().ToString("N");
        public string PhotoId {get;}
        public ShopPhotoRequest(string id){PhotoId=id;}
    }
    public static class ReviewRules
    {
        public static int Score(bool wrong,bool wait,bool burnt)=>Mathf.Clamp(5-(wrong?2:0)-(wait?1:0)-(burnt?2:0),-5,5);
        public static string Result(bool wrong,bool wait,bool burnt)
        {
            if(!wrong&&!wait&&!burnt)return "GOOD";
            return string.Join("-",new[]{wrong?"WRONG":null,wait?"WAIT":null,burnt?"BURNT":null}.Where(s=>s!=null));
        }
        public static string Compose(CustomerReviewProfile p,bool wrong,bool wait,bool burnt,string flavor,string shop,string sharing="朋友")
        {
            string value;
            if(p==null)value="这次点的是{点单口味}。"+(burnt?"饼烤焦了。":"")+(wrong?"配料和订单不符。":"")+(wait?"等餐时间有些长。":"")+(!wrong&&!wait&&!burnt?"味道很好，下次再来喵！":"希望下次能改善喵。");
            else if(wait&&burnt&&!wrong&&!string.IsNullOrEmpty(p.waitBurnt))value=p.waitBurnt;
            else
            {
                value=burnt?p.burnt:wrong?p.wrong:wait?p.wait:p.good;
                if(string.IsNullOrWhiteSpace(value))return Compose(null,wrong,wait,burnt,flavor,shop,sharing);
                if(burnt&&wrong)value+="\n"+(string.IsNullOrWhiteSpace(p.extraWrong)?"配料也与订单不符。":p.extraWrong);
                if(wait&&(burnt||wrong))value+="\n"+(string.IsNullOrWhiteSpace(p.extraWait)?"另外等餐时间有些长。":p.extraWait);
            }
            return (value??"").Replace("{点单口味}",flavor??"蛋烘糕").Replace("{店名}",shop??"").Replace("{分享对象}",sharing??"朋友");
        }
        public static IEnumerable<ReviewRecord> Valid(IEnumerable<ReviewRecord> records)
        {return records.Where(r=>r!=null&&r.valid&&!string.IsNullOrEmpty(r.id)).GroupBy(r=>r.id).Select(g=>g.First()).GroupBy(r=>string.IsNullOrEmpty(r.orderId)?r.id:r.orderId).Select(g=>g.First());}
        public static string Mean(IEnumerable<ReviewRecord> records)
        {
            var values=records.ToList();if(values.Count==0)return "暂无评分";
            decimal mean=values.Sum(r=>(decimal)r.score)/values.Count;
            return Math.Round(mean,1,MidpointRounding.AwayFromZero).ToString("0.0",CultureInfo.InvariantCulture);
        }
        public static string ShopMean(IEnumerable<ReviewRecord> records)=>Mean(Valid(records).OrderByDescending(r=>r.sequence).ThenByDescending(r=>r.day).ThenByDescending(r=>r.minuteOfDay).ThenBy(r=>r.id,StringComparer.Ordinal).Take(20));
        public static int VisibleCount(string value)
        {
            int count=0,regional=0;bool joinNext=false;
            var elements=StringInfo.GetTextElementEnumerator(value??"");
            while(elements.MoveNext())
            {
                string element=(string)elements.Current;int cp=char.ConvertToUtf32(element,0);
                if(cp==0x200d){joinNext=true;continue;}
                if(char.IsWhiteSpace(element,0)){if(element!="\r"&&element!="\n"&&element!="\t")count++;continue;}
                if(cp==0xfe0f||cp==0xfe0e||(cp>=0x1f3fb&&cp<=0x1f3ff))continue;
                if(cp>=0x1f1e6&&cp<=0x1f1ff){if(regional++%2==0)count++;continue;}regional=0;
                if(joinNext){joinNext=false;continue;}
                if(char.GetUnicodeCategory(element,0)==UnicodeCategory.Format)continue;
                count++;
            }
            return count;
        }
        public static bool ValidateReply(string input,out string trimmed,out string reason)
        {
            trimmed=(input??"").Trim();int count=VisibleCount(trimmed);
            reason=count<1?"先写点想说的话喵。":count>100?"回复最多100个可见字符喵。":"";
            if(trimmed.Any(c=>char.IsControl(c)&&c!='\n'&&c!='\r'))reason="回复中有不能使用的字符喵。";
            return reason.Length==0;
        }
    }
}
