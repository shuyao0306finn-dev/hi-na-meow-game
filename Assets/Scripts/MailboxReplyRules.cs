using System;
using System.Globalization;
using System.Linq;

namespace MeowKitchen
{
    [Serializable] public sealed class MailboxCommit
    {
        public string id,kind,target,value;
        public int day,minuteOfDay;
    }

    public static class MailboxReplyRules
    {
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
        public static bool Validate(string input,out string cleaned,out string reason)
        {
            cleaned=(input??"").Trim();int count=VisibleCount(cleaned);
            reason=count<1?"先写点想说的话喵。":count>100?"回复最多100个可见字符喵。":"";
            if(cleaned.Any(c=>char.IsControl(c)&&c!='\n'&&c!='\r'))reason="回复中有不能使用的字符喵。";
            return reason.Length==0;
        }
    }
}
