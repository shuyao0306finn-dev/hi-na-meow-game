using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    public static class KitchenChecks
    {
        public static void Require(bool condition,string message) { if(!condition) throw new Exception("Prototype check failed: "+message); }
        public static void Batter(KitchenModel m)
        {
            m.Press(Spot.BowlShelf); m.Work(Spot.Flour,m.config.processingSeconds); m.Work(Spot.Water,m.config.processingSeconds); m.Press(Spot.Mixing);
            m.Press(Spot.ToolShelf); m.Work(Spot.Mixing,m.config.processingSeconds); m.Press(Spot.ToolShelf); m.Press(Spot.Mixing);
        }
        public static void Potato(KitchenModel m)
        {
            m.Press(Spot.PotatoShelf); m.Press(Spot.Board); m.Work(Spot.Board,m.config.processingSeconds); m.Press(Spot.Board);
            m.Press(Spot.Stove); m.Work(Spot.Stove,m.config.processingSeconds);
        }
        public static void BakeAndPlate(KitchenModel m,float seconds=16.1f)
        {
            m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(seconds,false); m.Press(Spot.Pan); m.Press(Spot.PlateShelf);
        }
        public static void Serve(KitchenModel m,bool fill=true)
        {
            if(fill) { m.Press(Spot.Stove); m.Work(Spot.PlateShelf,m.config.processingSeconds); m.Press(Spot.Spare); }
            m.Fold(Spot.PlateShelf); m.Press(Spot.PlateShelf); m.Press(Spot.Delivery);
        }
        public static string[] Run()
        {
            var passed=new List<string>();
            var m=new KitchenModel(); m.Press(Spot.BowlShelf); m.Work(Spot.Flour,1.99f);
            Require(m.held.kind==Kind.Bowl && m.flourStock==8,"processing must not finish before two seconds");
            m.Tick(60,true); Require(m.waitingTime==0,"pause must freeze business time");
            m.Work(Spot.Flour,.01f); Require(m.held.kind==Kind.FlourBowl && m.flourStock==7,"two seconds completes processing once");
            m.Work(Spot.Flour,m.config.processingSeconds); Require(m.flourStock==7,"finished processing cannot consume twice");
            passed.Add("锅外加工2秒、中断保留、原料只扣一次");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); Item cake=m.pan; m.Press(Spot.BowlShelf);
            m.Tick(15.99f,false); m.Press(Spot.Pan); Require(m.held==null && m.pan==cake,"pan stays uncooked before sixteen seconds");
            m.Tick(.02f,false); m.Press(Spot.Pan);
            Require(m.held==cake && m.pan==null && m.At(Spot.Filling)==null,"pan hands the same cake to player, never to a table");
            m.Tick(60,false); Require(!cake.burnt,"cake stops burning after leaving pan");
            passed.Add("烘饼时间不变、出锅先拿在手上、不自动放桌");

            Require(!m.FoldPlate(m.held),"a hand-held loose cake cannot fold");
            m.Press(Spot.Filling); Require(m.At(Spot.Filling)==cake && m.held==null,"loose cake may be placed on a table");
            m.held=new Item(Kind.CookedPotato); m.Work(Spot.Filling,m.config.processingSeconds);
            Require(cake.fillings==0 && m.held.kind==Kind.CookedPotato && !m.Fold(Spot.Filling),"loose table cake cannot be filled or folded");
            m.held=null; m.Press(Spot.Filling); m.onFloor.Add(m.held); m.held=null;
            m.held=new Item(Kind.CookedPotato); m.WorkPlate(cake,m.config.processingSeconds);
            Require(!m.CanWorkPlate(cake) && !m.FoldPlate(cake) && cake.fillings==0,"loose floor cake cannot be filled or folded");
            passed.Add("手上、桌上、地上散饼均不能加料或对折");

            m=new KitchenModel(); Potato(m); Batter(m); BakeAndPlate(m);
            Item plate=m.At(Spot.PlateShelf); cake=plate.cakes[0];
            Require(cake.kind==Kind.OpenCake && m.held==null && m.pan==null,"unfolded cake can be put in plate");
            m.Press(Spot.PlateShelf); m.Press(Spot.Delivery);
            Require(!m.served && m.moneyOnTable==0 && m.held==plate,"unfolded plated cake cannot be delivered");
            m.Press(Spot.PlateShelf);
            m.Press(Spot.Stove); m.Work(Spot.PlateShelf,1.99f); Require(cake.fillings==0,"adding also takes two seconds");
            m.Work(Spot.PlateShelf,.01f); Require(cake.fillings==1 && m.held.kind==Kind.SmallBowl,"only plated cake receives filling once");
            m.Work(Spot.PlateShelf,m.config.processingSeconds); Require(cake.fillings==1,"empty bowl cannot add twice");
            m.Press(Spot.Spare); m.Fold(Spot.PlateShelf);
            Require(plate.cakes[0]==cake && cake.kind==Kind.FoldedCake,"folding keeps same cake inside same plate");
            m.held=new Item(Kind.CookedPotato); m.Work(Spot.PlateShelf,m.config.processingSeconds); Require(cake.fillings==1,"folded cake locks ingredients");
            m.held=null; m.Press(Spot.PlateShelf); m.Press(Spot.Delivery);
            Require(m.served && m.moneyOnTable==100 && m.balance==200 && m.stars==5,"normal plated order has truthful five-star settlement");
            m.Press(Spot.Delivery); m.Press(Spot.Delivery); Require(m.balance==300 && m.moneyOnTable==0,"collect cash once only");
            passed.Add("先装盘再2秒加料与对折、未对折不可交付、正常收款一次");

            m=new KitchenModel(); var portablePlate=new Item(Kind.Plate); cake=new Item(Kind.OpenCake); portablePlate.cakes.Add(cake);
            m.slots[Spot.Board]=portablePlate; m.held=new Item(Kind.CookedPotato);
            Require(m.CanHold(Spot.Board),"plate may be seasoned on any work surface, not a special filling table");
            m.Work(Spot.Board,m.config.processingSeconds); Require(cake.fillings==1,"plate on chopping counter accepts filling");
            m.held=new Item(Kind.CookedPotato); m.slots[Spot.Board]=null; m.onFloor.Add(portablePlate); m.WorkPlate(portablePlate,m.config.processingSeconds);
            Require(cake.fillings==2 && m.FoldPlate(portablePlate),"plate remains the required container when moved to floor");
            passed.Add("盘子可移动，是否盘内决定能否加工，跟台子无关");

            m=new KitchenModel(); Batter(m); BakeAndPlate(m,24.1f); Serve(m,false);
            Require(m.served && m.stars==2 && m.review.Contains("焦"),"burnt wrong cake is allowed after folding, with honest complaint");
            passed.Add("焦饼错料仍可交付并得到对应评价");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(15.5f,false);
            float before=m.bakeTime; m.Tick(60,true); Require(m.bakeTime==before,"pause freezes baking");
            m.Tick(.7f,false); Require(m.PanStage.Contains("熟了"),"resume preserves baking stage");
            m.Tick(7.9f,false); Require(m.pan.burnt && !m.IsFire,"cake burns at twenty-four seconds");
            m.Tick(8,false); Require(m.IsFire,"fire starts at thirty-two seconds");
            m.Press(Spot.ExtinguisherShelf); m.Work(Spot.Pan,1); Require(m.IsFire,"fire suppression must not finish after one second"); m.Tick(60,true); m.Work(Spot.Pan,1);
            Require(m.pan==null && !m.IsFire,"two second fire suppression recovers pan");
            passed.Add("暂停冻结、24秒焦、32秒火、灭火2秒恢复");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); var bowl=m.held; bowl.kind=Kind.Batter; m.Press(Spot.Pan);
            Require(m.held==bowl && bowl.kind==Kind.Batter,"full pan cannot consume extra batter");
            portablePlate=m.At(Spot.PlateShelf); portablePlate.cakes.Add(new Item(Kind.OpenCake)); portablePlate.cakes.Add(new Item(Kind.OpenCake));
            cake=new Item(Kind.OpenCake); m.held=cake; m.Press(Spot.PlateShelf);
            Require(m.held==cake && portablePlate.cakes.Count==2,"full plate rejects third cake without losing it");
            passed.Add("满锅和满盘不吞掉手持食物");

            m=new KitchenModel(); Potato(m); Batter(m); BakeAndPlate(m); m.Tick(200,false); Serve(m);
            Require(m.stars==4 && m.review.Contains("等"),"waiting affects review but does not remove customer");
            m.onFloor.Add(new Item(Kind.OpenCake)); m.Reset();
            Require(m.onFloor.Count==0 && m.balance==200 && m.flourStock==8 && m.potatoStock==4 && !m.served && m.pan==null && m.held==null && m.review=="","restart clears plate, floor, cooking and settlement states");
            passed.Add("久等反馈与重开清理桌面、盘内和地面状态");

            // M1-D1c：加料目标锁定与重复加料提醒（ORDER-03 两饼同盘可测的前提）。
            m=new KitchenModel(); var twoCakes=new Item(Kind.Plate);
            twoCakes.cakes.Add(new Item(Kind.OpenCake)); twoCakes.cakes.Add(new Item(Kind.OpenCake));
            m.slots[Spot.PlateShelf]=twoCakes;
            Require(KitchenModel.TargetIndex(twoCakes)==1 && KitchenModel.TargetIndex(new Item(Kind.Plate))==0,"filling target is the first unfolded cake");
            m.held=new Item(Kind.CookedPotato); m.Work(Spot.PlateShelf,m.config.processingSeconds);
            Require(twoCakes.cakes[0].fillings==1 && twoCakes.cakes[1].fillings==0,"filling lands on the first cake only");
            m.held=new Item(Kind.SmallBowl); Require(m.Fold(Spot.PlateShelf),"first unfolded cake can fold");
            Require(twoCakes.cakes[0].kind==Kind.FoldedCake && KitchenModel.TargetIndex(twoCakes)==2,"target advances to the second cake");
            Require(m.Fold(Spot.PlateShelf) && KitchenModel.TargetIndex(twoCakes)==0,"second cake folds and no target remains");
            m.held=new Item(Kind.CookedPotato);
            Require(m.AddFillingReason(twoCakes)=="盘里的饼都折好了，不能再加料。","folded plate explains why filling is refused");
            var dupPlate=new Item(Kind.Plate); dupPlate.cakes.Add(new Item(Kind.OpenCake));
            m.slots[Spot.PlateShelf]=dupPlate; m.held=new Item(Kind.CookedPotato);
            Require(m.DuplicateWarning(dupPlate)==null && m.CanWorkPlate(dupPlate),"first helping is neither blocked nor warned");
            m.Work(Spot.PlateShelf,m.config.processingSeconds);
            m.held=new Item(Kind.CookedPotato);
            Require(m.DuplicateWarning(dupPlate)!=null && m.CanWorkPlate(dupPlate),"duplicate filling warns but is still allowed");
            m.Work(Spot.PlateShelf,m.config.processingSeconds);
            Require(dupPlate.cakes[0].fillings==2,"duplicate filling still lands, frozen M0 assertions rely on it");
            passed.Add("加料锁第一份未对折饼、重复加料只提醒不拦");
            return passed.ToArray();
        }
    }
}
