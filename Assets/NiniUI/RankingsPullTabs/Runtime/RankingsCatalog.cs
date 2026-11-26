using System;
using System.Collections.Generic;
using UnityEngine;

namespace NiniUI.RankingsPullTabs
{
    public enum RankBoard { Affection, Money }
    [Serializable] public sealed class CompetitionShop {public string id,displayName;}
    [CreateAssetMenu(menuName="妮妮UI/排行榜目录")]
    public sealed class RankingsCatalog:ScriptableObject
    {
        public Font font;
        public Sprite shell,back,title,cat,affectionTab,moneyTab,lockedTab,affectionIcon,moneyIcon;
        public Sprite goldRow,silverRow,bronzeRow,playerRow,goldBadge,silverBadge,bronzeBadge,playerBadge;
        public List<CompetitionShop> shops=new List<CompetitionShop>();
    }
    [Serializable] public sealed class NpcRankValue {public string id,affection,money;}
    [Serializable] public sealed class RankState
    {
        public int version=1,currentDay=1,npcVersionDay;
        public string archiveSeed,runId,npcRunId,shopName,affection="0",balance="200";
        public bool registered;
        public string lastAffectionRank="N",lastMoneyRank="N";
        public List<string> processedOrders=new List<string>(),processedTransactions=new List<string>();
        public List<int> settledDays=new List<int>();
        public List<NpcRankValue> npc=new List<NpcRankValue>();
    }
    public sealed class RankedShop
    {
        public string id,name,value,rank;
        public bool player;
    }
}
