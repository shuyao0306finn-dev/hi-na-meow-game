using System;
using System.Collections.Generic;
using UnityEngine;

namespace NiniUI.Ordering
{
    [Serializable] public sealed class OrderingIngredient
    {
        public string id,displayName;
        public Sprite icon;
        public bool alwaysAvailable,missingRawIcon;
        public int order;
        public long defaultUnitPrice;
        public int defaultCapacity;
    }
    [Serializable] public sealed class OrderingStock
    {
        public string id;
        public bool unlocked=true,available=true,priceConfigured;
        public int units,capacity=-1,reservedUnits;
        public long unitPrice;
        public string unavailableReason;
    }
    [Serializable] public sealed class OrderingSnapshot
    {
        public long revision,balance;
        public bool hasUnclaimedBox;
        public string purchaseBlockReason;
        public List<OrderingStock> stock=new List<OrderingStock>();
        public OrderingStock Find(string id)=>stock.Find(x=>x.id==id);
    }
    [Serializable] public sealed class OrderingLine
    {
        public string ingredientId;
        public int quantity;
        public long unitPrice;
    }
    public sealed class OrderingPurchaseRequest
    {
        public string requestId;
        public long snapshotRevision,total;
        public OrderingLine[] lines;
    }
    public sealed class OrderingCart
    {
        readonly Dictionary<string,int> quantities=new Dictionary<string,int>();
        public int Quantity(string id)=>quantities.TryGetValue(id,out int n)?n:0;
        public int MaxQuantity(OrderingIngredient item,OrderingStock stock)
        {
            if(stock==null||(!item.alwaysAvailable&&!stock.unlocked)||!stock.available)return 0;
            if(stock.capacity<0)return 0;
            long free=(long)stock.capacity-Math.Max(0,stock.units)-Math.Max(0,stock.reservedUnits);
            return (int)Math.Max(0,Math.Min(int.MaxValue,free));
        }
        public void Reconcile(OrderingCatalog catalog,OrderingSnapshot data)
        {
            var valid=new HashSet<string>();
            foreach(var item in catalog.ingredients){valid.Add(item.id);quantities[item.id]=Math.Min(Quantity(item.id),MaxQuantity(item,data.Find(item.id)));}
            foreach(var id in new List<string>(quantities.Keys))if(!valid.Contains(id))quantities.Remove(id);
        }
        public bool Change(OrderingIngredient item,OrderingStock stock,int delta)
        {
            int old=Quantity(item.id),next=Math.Max(0,Math.Min(MaxQuantity(item,stock),(int)Math.Max(0,Math.Min(int.MaxValue,(long)old+delta))));
            quantities[item.id]=next;return next!=old;
        }
        public string PlusReason(OrderingIngredient item,OrderingStock stock)
        {
            if(stock==null)return "库存数据待接入";
            if(!item.alwaysAvailable&&!stock.unlocked)return "先去【上新】学会这项原料喵";
            if(!stock.available)return string.IsNullOrEmpty(stock.unavailableReason)?"暂时缺少供货喵":stock.unavailableReason;
            if(MaxQuantity(item,stock)<=Quantity(item.id))return "这份原料快住不下啦，先腾点位置再来喵！";
            return "";
        }
        public int Kinds(OrderingCatalog catalog){int n=0;foreach(var item in catalog.ingredients)if(Quantity(item.id)>0)n++;return n;}
        public int TotalUnits(OrderingCatalog catalog){int n=0;foreach(var item in catalog.ingredients)n+=Quantity(item.id);return n;}
        public bool TryTotal(OrderingCatalog catalog,OrderingSnapshot data,out long total,out string reason)
        {
            total=0;reason="";
            try
            {
                foreach(var item in catalog.ingredients)
                {
                    int count=Quantity(item.id);if(count==0)continue;var s=data.Find(item.id);
                    if(s==null||!s.priceConfigured||s.unitPrice<0){reason="价格待配置";return false;}
                    total=checked(total+checked(s.unitPrice*count));
                }
            }
            catch(OverflowException){reason="金额超出可处理范围，请减少数量";return false;}
            return true;
        }
        public string SubmitReason(OrderingCatalog catalog,OrderingSnapshot data)
        {
            if(data==null)return "库存数据待接入";
            if(!string.IsNullOrEmpty(data.purchaseBlockReason))return data.purchaseBlockReason;
            if(Kinds(catalog)==0)return "先选一点原料，再请它们来店里上班喵！";
            if(!TryTotal(catalog,data,out _,out string reason))return reason;
            foreach(var item in catalog.ingredients)if(Quantity(item.id)>MaxQuantity(item,data.Find(item.id)))return "库存已变化，请重新选择";
            return "";
        }
        public OrderingPurchaseRequest Request(OrderingCatalog catalog,OrderingSnapshot data)
        {
            if(SubmitReason(catalog,data)!="")return null;
            TryTotal(catalog,data,out long total,out _);var lines=new List<OrderingLine>();
            foreach(var item in catalog.ingredients)if(Quantity(item.id)>0)lines.Add(new OrderingLine{ingredientId=item.id,quantity=Quantity(item.id),unitPrice=data.Find(item.id).unitPrice});
            return new OrderingPurchaseRequest{requestId=Guid.NewGuid().ToString("N"),snapshotRevision=data.revision,total=total,lines=lines.ToArray()};
        }
        public void Clear()=>quantities.Clear();
    }
}
