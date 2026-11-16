using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    public static class KitchenChecks
    {
        public static void Require(bool condition,string message) { if(!condition) throw new Exception("Prototype check failed: "+message); }
        public static void Batter(KitchenModel m)
        {
            m.Press(Spot.BowlShelf); m.Work(Spot.Flour,5); m.Work(Spot.Water,5); m.Press(Spot.Mixing);
            m.Press(Spot.ToolShelf); m.Work(Spot.Mixing,5); m.Press(Spot.ToolShelf); m.Press(Spot.Mixing);
        }
        public static void Potato(KitchenModel m)
        {
            m.Press(Spot.PotatoShelf); m.Press(Spot.Board); m.Work(Spot.Board,5); m.Press(Spot.Board);
            m.Press(Spot.Stove); m.Work(Spot.Stove,5);
        }
        public static void Serve(KitchenModel m,bool fill=true)
        {
            if(fill) { m.Press(Spot.Stove); m.Work(Spot.Filling,5); m.Press(Spot.Spare); }
            m.Fold(Spot.Filling); m.Press(Spot.Filling); m.Press(Spot.PlateShelf); m.Press(Spot.PlateShelf); m.Press(Spot.Delivery);
        }
        public static string[] Run()
        {
            var passed=new List<string>();
            var m=new KitchenModel(); m.Press(Spot.BowlShelf); m.Work(Spot.Flour,2);
            Require(m.held.kind==Kind.Bowl && m.flourStock==8,"partial processing must not consume ingredients");
            m.Tick(60,true); Require(m.waitingTime==0,"pause must freeze business time");
            m.Work(Spot.Flour,3); Require(m.held.kind==Kind.FlourBowl && m.flourStock==7,"resume processing once");
            m.Work(Spot.Flour,5); Require(m.flourStock==7,"completed material cannot consume twice");
            passed.Add("加工中断保留进度、原料仅扣一次");

            m=new KitchenModel(); Potato(m); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf);
            Require(m.pan!=null && m.At(Spot.BowlShelf).kind==Kind.Bowl,"pour resets bowl");
            m.Press(Spot.Pan); Require(m.pan!=null && m.At(Spot.Filling)==null,"raw cake cannot leave pan");
            m.Tick(16.1f,false); m.Press(Spot.Pan); Require(m.pan==null && !m.At(Spot.Filling).burnt,"ready cake transfers");
            m.Tick(60,false); Require(!m.At(Spot.Filling).burnt,"cake stops burning after leaving pan");
            passed.Add("未熟不能出锅、熟饼离锅停止变焦");
            Serve(m); Require(m.served && m.moneyOnTable==100 && m.balance==200,"delivery and cash collection are separate");
            Require(m.stars==5,"correct fresh order gets five stars");
            m.Press(Spot.Delivery); m.Press(Spot.Delivery); Require(m.balance==300 && m.moneyOnTable==0,"cash collected exactly once");
            passed.Add("第一单正常闭环、评价与一次性收款");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(24.1f,false); m.Press(Spot.Pan); Serve(m,false);
            Require(m.served && m.stars==2 && m.review.Contains("焦"),"burnt wrong food is allowed and judged honestly");
            passed.Add("焦饼和错料允许交付、产生对应差评");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(15.5f,false);
            float before=m.bakeTime; m.Tick(60,true); Require(m.bakeTime==before,"pause freezes pan");
            m.Tick(.7f,false); Require(m.PanStage.Contains("熟了"),"resume continues the same pan phase");
            m.Tick(16,false); Require(m.IsFire,"pan catches fire at 32 seconds");
            m.Press(Spot.ExtinguisherShelf); m.Work(Spot.Pan,2); m.Tick(60,true); m.Work(Spot.Pan,3);
            Require(m.pan==null && !m.IsFire,"extinguishing restores reusable empty pan");
            passed.Add("暂停冻结烘饼、起火与灭火恢复");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan);
            var emptyBowl=m.held; emptyBowl.kind=Kind.Batter; m.Press(Spot.Pan);
            Require(m.held==emptyBowl && m.held.kind==Kind.Batter,"full pan must not consume second batter");
            passed.Add("满锅不误扣第二盆面糊");

            m=new KitchenModel(); Potato(m); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(16.1f,false); m.Press(Spot.Pan);
            m.Press(Spot.Stove); m.Work(Spot.Filling,5); Require(m.At(Spot.Filling).fillings==1 && m.held.kind==Kind.SmallBowl,"one cooked bowl adds once");
            m.Work(Spot.Filling,5); Require(m.At(Spot.Filling).fillings==1,"empty bowl cannot add again");
            m.Fold(Spot.Filling); m.held.kind=Kind.CookedPotato; m.Work(Spot.Filling,5); Require(m.At(Spot.Filling).fillings==1,"folding locks ingredients");
            passed.Add("一次加料耗完、对折锁定配料");

            m=new KitchenModel(); Potato(m); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(16.1f,false); m.Press(Spot.Pan);
            m.Tick(200,false); Serve(m); Require(m.stars==4 && m.review.Contains("等"),"long waiting is reflected without customer leaving");
            m.Reset(); Require(m.balance==200 && m.flourStock==8 && m.potatoStock==4 && !m.served && m.pan==null && m.held==null && m.review=="","restart clears round state");
            passed.Add("久等评价与完整重开");
            return passed.ToArray();
        }
    }
}
