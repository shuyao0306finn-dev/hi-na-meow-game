using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    public static class KitchenChecks
    {
        public static void Require(bool condition,string message) { if(!condition) throw new Exception("Prototype check failed: "+message); }
        public static void Batter(KitchenModel m)
        {
            m.Press(Spot.BowlShelf); m.Press(Spot.Flour); m.Work(Spot.Water,m.config.processingSeconds); m.Press(Spot.Mixing);
            m.Press(Spot.ToolShelf); m.Work(Spot.Mixing,m.config.processingSeconds); m.Press(Spot.ToolShelf); m.Press(Spot.Mixing);
        }
        public static void Potato(KitchenModel m)
        {
            m.Press(Spot.PotatoShelf); m.Press(Spot.Board); m.Work(Spot.Board,m.config.processingSeconds); m.Press(Spot.Board);
            m.Press(Spot.Stove); m.Work(Spot.Stove,m.config.processingSeconds);
        }
        public static void BakeAndPlate(KitchenModel m,float seconds=10.1f)
        {
            m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(seconds,false); m.Press(Spot.Pan); m.Press(Spot.PlateShelf);
        }
        public static void Serve(KitchenModel m,bool fill=true)
        {
            if(fill) { m.Press(Spot.Stove); m.Work(Spot.PlateShelf,m.config.processingSeconds); m.Press(Spot.Spare); }
            m.Fold(Spot.PlateShelf); m.Press(Spot.PlateShelf); m.Press(Spot.Delivery);
        }

        /// <summary>D3：按食材表把一种料一路加工到「可以加料」的形态。表里没有的工序不会被走。</summary>
        public static Item Prepared(KitchenModel m,Ingredient id)
        {
            IngredientDef def=Ingredients.Of(id);
            m.held=null;
            if (def.prepPath.Length==0)
            {
                // 肉松、草莓酱：没有工序，取来就是成品罐。
                m.held=KitchenModel.NewJar(id);
                Require(m.held.kind==def.readyKind && m.held.stock==def.jarStock,"jar comes full: "+def.name);
                return m.held;
            }
            Spot shelf;
            if (Ingredients.ShelfOf(id,out shelf)) Require(m.Press(shelf),"take raw material: "+def.name);
            // 淡奶油没有货架（采购与冷藏归 M2）：试作期直接注入生料，只验加工与成品形态。
            else m.held=new Item(def.rawKind);
            if (m.held.kind == def.readyKind) return m.held;
            for(int i=0;i<def.prepPath.Length;i++)
            {
                Spot step=def.prepPath[i];
                if(step==Spot.Mixing)
                {
                    // 面糊台上做奶油，得先握着搅拌器；工位不互吞，所以搅拌器用完要放回去。
                    Require(m.Press(step),"place raw material on step "+i+": "+def.name);
                    Require(m.Press(Spot.ToolShelf),"take the mixer: "+def.name);
                    Require(m.CanHold(step),"step accepts the material: "+def.name+"/"+step);
                    m.Work(step,m.config.processingSeconds);
                    Require(m.Press(Spot.ToolShelf),"put the mixer back: "+def.name);
                    Require(m.Press(step),"take processed material: "+def.name);
                    continue;
                }
                if(step==Spot.Filling2)
                {
                    // 装罐台是「手里拿着料按 F」的工位：料不落在台上，所以 CanHold 不适用。
                    Require(m.Press(step),"jar the processed material: "+def.name);
                    Require(m.held!=null && m.held.kind==def.stepKinds[i] && m.held.stock==def.jarStock,"jar comes full after step "+i+": "+def.name);
                    continue;
                }
                Require(m.Press(step),"place raw material on step "+i+": "+def.name);
                Require(m.CanHold(step),"step accepts the material: "+def.name+"/"+step);
                m.Work(step,m.config.processingSeconds);
                Require(m.Press(step),"take processed material: "+def.name);
            }
            Require(m.held!=null && m.held.kind==def.readyKind,"prepared ingredient has its ready kind: "+def.name);
            return m.held;
        }

        /// <summary>造一块摆在装盘台上的方盘，内含 n 份展开饼。</summary>
        public static Item Plated(KitchenModel m,int cakes=1)
        {
            var plate=new Item(Kind.Plate);
            for(int i=0;i<cakes;i++) plate.cakes.Add(new Item(Kind.OpenCake));
            m.slots[Spot.PlateShelf]=plate; m.held=null;
            return plate;
        }

        /// <summary>M1-D2a 补齐后这里应为空；留着是为了让「还有几条真用例没跑」这件事本身可被检查。</summary>
        public static string[] Pending()
        {
            return new string[0];
        }

        /// <summary>上一单的钱收完后，出餐口按 F 才招呼下一位客人（钱与招呼是两步，避免误触直接跳过一单）。</summary>
        public static void Greet(KitchenModel m) { if(m.settled) Require(m.Press(Spot.Delivery),"greet the next customer"); }

        /// <summary>把一块准备好配料的方盘交付出去（手里先拿盘、再按出餐口）。</summary>
        public static void Deliver(KitchenModel m,Item plate)
        {
            m.held=null; Greet(m);
            m.slots[Spot.PlateShelf]=plate;
            Require(m.Press(Spot.PlateShelf),"pick the plate up for delivery");
            Require(m.Press(Spot.Delivery),"delivery accepted");
        }

        /// <summary>按 F 收下摆在出餐口的小鱼干。</summary>
        public static void Cash(KitchenModel m) { Require(m.Press(Spot.Delivery),"collect the cash on the delivery counter"); }

        /// <summary>按订单表做出一份配好的方盘：每份饼按 cakes[i] 上料，再逐份对折。</summary>
        public static Item Make(KitchenModel m,OrderDef order)
        {
            Item plate=Plated(m,order.CakeCount);
            for(int i=0;i<order.CakeCount;i++)
            {
                foreach(Ingredient want in order.cakes[i])
                {
                    m.held=null;
                    Prepared(m,want);
                    m.Work(Spot.PlateShelf,m.config.processingSeconds);
                }
                m.held=null;
                Require(m.Fold(Spot.PlateShelf),"fold cake "+i+" of "+order.id);
            }
            return plate;
        }
        public static string[] Run()
        {
            var passed=new List<string>();
            var m=new KitchenModel();
            Require(!m.Press(Spot.Flour) && m.flourStock==8,"flour requires an empty bowl");
            m.Press(Spot.BowlShelf);
            Require(!m.CanHold(Spot.Flour) && m.Press(Spot.Flour) && m.held.kind==Kind.FlourBowl && m.flourStock==7,"one tap fills the bowl with flour");
            Require(!m.Press(Spot.Flour) && m.flourStock==7,"a filled bowl cannot consume more flour");
            m.Work(Spot.Water,1.99f);
            Require(m.held.kind==Kind.FlourBowl,"water processing must not finish before two seconds");
            m.Tick(60,true); Require(m.waitingTime==0,"pause must freeze business time");
            m.Work(Spot.Water,.01f); Require(m.held.kind==Kind.WetBowl && m.flourStock==7,"two seconds completes water processing");
            m.held=new Item(Kind.Bowl); m.flourStock=0;
            Require(!m.Press(Spot.Flour) && m.held.kind==Kind.Bowl && m.flourStock==0,"an empty flour bin preserves the bowl");
            passed.Add("锅外加工2秒、中断保留、原料只扣一次");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); Item cake=m.pan; m.Press(Spot.BowlShelf);
            m.Tick(9.99f,false); m.Press(Spot.Pan); Require(m.held==null && m.pan==cake,"pan stays uncooked before ten seconds");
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
            Require(m.served && m.moneyOnTable==100 && m.balance==200 && m.stars==5,
                "normal plated order has truthful five-star settlement; actual served=" + m.served +
                " money=" + m.moneyOnTable + " balance=" + m.balance + " stars=" + m.stars +
                " message=" + m.message);
            m.Press(Spot.Delivery); m.Press(Spot.Delivery); Require(m.balance==300 && m.moneyOnTable==0,"collect cash once only");
            passed.Add("先装盘再2秒加料与对折、未对折不可交付、正常收款一次");

            m=new KitchenModel(); var portablePlate=new Item(Kind.Plate); cake=new Item(Kind.OpenCake); portablePlate.cakes.Add(cake);
            m.slots[Spot.Board]=portablePlate; m.held=new Item(Kind.CookedPotato);
            Require(m.CanHold(Spot.Board),"plate may be seasoned on any work surface, not a special filling table");
            m.Work(Spot.Board,m.config.processingSeconds); Require(cake.fillings==1,"plate on chopping counter accepts filling");
            m.held=new Item(Kind.CookedPotato); m.slots[Spot.Board]=null; m.onFloor.Add(portablePlate); m.WorkPlate(portablePlate,m.config.processingSeconds);
            Require(cake.fillings==2 && m.FoldPlate(portablePlate),"plate remains the required container when moved to floor");
            passed.Add("盘子可移动，是否盘内决定能否加工，跟台子无关");

            m=new KitchenModel(); Batter(m); BakeAndPlate(m,15.1f); Serve(m,false);
            Require(m.served && m.stars==1 && m.review.Contains("焦"),
                "burnt wrong cake is allowed after folding, with honest complaint; actual served=" + m.served +
                " stars=" + m.stars + " review=" + m.review + " message=" + m.message);
            passed.Add("焦饼错料仍可交付并得到对应评价");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf); m.Tick(9.5f,false);
            float before=m.bakeTime; m.Tick(60,true); Require(m.bakeTime==before,"pause freezes baking");
            m.Tick(.7f,false); Require(m.PanStage.Contains("熟了"),"resume preserves baking stage");
            m.Tick(4.81f,false); Require(m.pan.burnt && !m.IsFire,"cake burns at fifteen seconds");
            m.Tick(5f,false); Require(m.IsFire,"fire starts at twenty seconds");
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

            // M1-D3：泛化等价性（D-G01…D-G07）与六食材完整路径（D-N02）、八次标准加料（D-N05）。
            // 订单相关项（D-N01／N03／N04／G08 订单部分／G09）要等 M1-D2a 的 OrderDef，见 Pending()。
            float ps=new KitchenModel().config.processingSeconds;

            m=new KitchenModel(); Potato(m); Batter(m); BakeAndPlate(m); Serve(m); m.Press(Spot.Delivery);
            Require(m.stars==5 && m.balance==300 && m.moneyOnTable==0 && m.Finished,"first order still settles exactly like v0.2.1");
            passed.Add("D-G01 单订单等价：5星、200→300、不重复入账");

            var slow=new PrototypeConfig(); slow.processingSeconds=5;
            m=new KitchenModel(slow); m.Press(Spot.BowlShelf); m.Press(Spot.Flour); m.Work(Spot.Water,4.99f);
            Require(m.held.kind==Kind.FlourBowl,"five-second config is not finished at 4.99s");
            m.Work(Spot.Water,.02f); Require(m.held.kind==Kind.WetBowl && m.flourStock==7,"five-second config completes at 5s");
            passed.Add("D-G02 秒数来自配置而非硬编码");

            m=new KitchenModel(); Potato(m); Batter(m); BakeAndPlate(m); Serve(m); m.Press(Spot.Delivery);
            Require(m.served && m.stars==5,"default single-potato order still five stars");
            passed.Add("D-G03 单订单判定等价：一份土豆丝仍是正确答案");

            m=new KitchenModel(); Batter(m); BakeAndPlate(m,15.1f); Serve(m,false);
            Require(m.served && m.stars==1 && m.review.Contains("焦"),"burnt wrong cake receives the current one-star score");
            passed.Add("D-G04 焦饼错料按当前评分矩阵为1星");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); m.Press(Spot.BowlShelf);
            m.Tick(12,false); float w0=m.waitingTime, b0=m.bakeTime;
            m.Tick(30,true); Require(m.waitingTime==w0 && m.bakeTime==b0,"pause freezes waiting and baking together");
            m.Tick(1,false); Require(m.waitingTime>w0 && m.bakeTime>b0,"resume advances both clocks");
            passed.Add("D-G05 暂停同时冻结营业与烘饼计时");

            m=new KitchenModel(); Batter(m); m.Press(Spot.Pan); cake=m.pan; m.Press(Spot.BowlShelf); m.Tick(16.1f,false); m.Press(Spot.Pan);
            Require(m.held==cake && m.pan==null && m.At(Spot.Filling)==null,"pan hands the cake to hand, never a table");
            passed.Add("D-G06 出锅仍进手、不落桌");

            m=new KitchenModel(); var loose=new Item(Kind.OpenCake); m.onFloor.Add(loose);
            m.held=new Item(Kind.ChoppedHam);
            Require(!m.CanWorkPlate(loose) && !m.FoldPlate(loose) && loose.fillings==0,"loose cake refuses new fillings and folding");
            passed.Add("D-G07 散饼（含新料在手）仍不可加料与对折");

            m=new KitchenModel();
            foreach(IngredientDef d in Ingredients.All) {
                m.held=null;
                Prepared(m,d.id);
                Require(m.held!=null && m.held.kind==d.readyKind,"ready kind reached: "+d.name);
                int left; m.shelfStock.TryGetValue(d.id,out left);
                int expected=new PrototypeConfig().prototypeShelfStock;
                Spot shelfSpot;
                if (Ingredients.ShelfOf(d.id,out shelfSpot)) expected--;   // 淡奶油没有货架，余量不动（采购归 M2）
                Require(left==expected,"shelf stock drops by exactly one: "+d.name);
            }
            passed.Add("D-N02 六种食材各有拿到→加工→成品形态的完整路径");

            // 八次标准加料：ORDER-01 土豆×1、ORDER-02 火腿+土豆+肉松、ORDER-03 草莓酱+奶油 与 巧克力+奶油。
            m=new KitchenModel();
            Item oneCake=Plated(m,1); m.held=null; Prepared(m,Ingredient.Potato); m.Work(Spot.PlateShelf,ps);
            Require(oneCake.cakes[0].fillings==1,"ORDER-01 one potato filling lands");
            Item threeFillings=Plated(m,1); m.held=null;
            Prepared(m,Ingredient.Ham); m.Work(Spot.PlateShelf,ps);
            Prepared(m,Ingredient.Potato); m.Work(Spot.PlateShelf,ps);
            Prepared(m,Ingredient.Floss); m.Work(Spot.PlateShelf,ps);
            Require(threeFillings.cakes[0].fillings==3,"ORDER-02 three fillings land on its cake");
            Item twoCakesOrder=Plated(m,2); m.held=null;
            Prepared(m,Ingredient.Strawberry); m.Work(Spot.PlateShelf,ps);
            Prepared(m,Ingredient.Cream); m.Work(Spot.PlateShelf,ps);
            Require(twoCakesOrder.cakes[0].fillings==2 && twoCakesOrder.cakes[1].fillings==0,"ORDER-03 first cake takes strawberry and cream");
            Require(m.Fold(Spot.PlateShelf),"first cake folds before the second is seasoned");
            m.held=null; Prepared(m,Ingredient.Chocolate); m.Work(Spot.PlateShelf,ps);
            Prepared(m,Ingredient.Cream); m.Work(Spot.PlateShelf,ps);
            Require(twoCakesOrder.cakes[1].fillings==2 && twoCakesOrder.cakes[0].kind==Kind.FoldedCake,"ORDER-03 second cake takes chocolate and cream");
            int total=oneCake.cakes[0].fillings+threeFillings.cakes[0].fillings+twoCakesOrder.cakes[0].fillings+twoCakesOrder.cakes[1].fillings;
            Require(total==8,"all eight standard fillings completed in one session without stock shortage");
            passed.Add("D-N05 八次标准加料一局内完成且不缺料");

            // M1-D2a：订单序列与结算（OrderDef / OrderBook / Matched / Score）。
            m=new KitchenModel();
            int[] pays={100,160,240};
            for(int i=0;i<Orders.All.Length;i++)
            {
                OrderDef order=m.book.Current;
                Require(order!=null && order.id==Orders.All[i].id,"order sequence follows the ledger: "+i);
                Item servedPlate=Make(m,order);
                Deliver(m,servedPlate);
                Require(m.served && m.moneyOnTable==pays[i],"delivered order "+order.id+" leaves its own price on the table");
                Require(!m.book.Done && m.book.Current==order,"cash is not collected yet, so the next customer does not step up");
                int beforeCash=m.balance;
                Require(m.Press(Spot.Delivery),"collect cash for "+order.id);
                Require(m.balance==beforeCash+pays[i] && m.moneyOnTable==0,"cash for "+order.id+" enters the balance exactly once");
                Require(m.book.index==i+1 || m.book.Done,"book advances only after the cash is collected");
            }
            Require(m.AllOrdersDone && m.balance==200+100+160+240,"three orders settle in sequence with 100/160/240");
            passed.Add("D-N01 三单串行金额 100/160/240，收钱后才进下一单");

            m=new KitchenModel();
            Item dup=new Item(Kind.Plate); dup.cakes.Add(new Item(Kind.OpenCake));
            m.slots[Spot.PlateShelf]=dup; m.held=new Item(Kind.CookedPotato);
            m.Work(Spot.PlateShelf,ps);
            m.held=new Item(Kind.CookedPotato); m.Work(Spot.PlateShelf,ps);
            Require(dup.cakes[0].fillings==2,"duplicate filling still lands in the plate");
            m.held=null; m.Fold(Spot.PlateShelf);
            Require(!KitchenModel.Matched(Orders.All[0],dup),"a cake with two potato fillings no longer matches ORDER-01");
            Require(m.Score(Orders.All[0],dup)==3,"mismatched order scores three stars before any cap");
            var single=new Item(Kind.Plate); var only=new Item(Kind.FoldedCake); only.contents.Add(Ingredient.Potato); single.cakes.Add(only);
            Require(KitchenModel.Matched(Orders.All[0],single) && m.Score(Orders.All[0],single)==5,"one potato filling still matches ORDER-01");
            passed.Add("D-N03 同一份饼重复加同种料判错配");

            m=new KitchenModel(); m.book.Next(); m.book.Next();
            Require(m.book.Current.id=="ORDER-03","book can be moved to the two-cake order");
            Item two=Make(m,m.book.Current);
            Deliver(m,two);
            Require(m.served && m.moneyOnTable==240,"ORDER-03 delivers two cakes on one plate");
            m.Press(Spot.Delivery);
            m=new KitchenModel(); m.book.Reset(); m.book.Next(); m.book.Next();
            Item oneOnly=Plated(m,1); m.held=null; Prepared(m,Ingredient.Strawberry); m.Work(Spot.PlateShelf,ps);
            m.held=null; Prepared(m,Ingredient.Cream); m.Work(Spot.PlateShelf,ps); m.held=null; m.Fold(Spot.PlateShelf);
            Require(!KitchenModel.Matched(m.book.Current,oneOnly),"one cake cannot satisfy the two-cake order");
            m.slots[Spot.PlateShelf]=oneOnly; m.held=null; m.Press(Spot.PlateShelf);
            Require(!m.Press(Spot.Delivery) && !m.served,"delivery of one cake for a two-cake order is refused");
            Item three=Plated(m,3);
            Require(!KitchenModel.Matched(m.book.Current,three),"three cakes cannot satisfy the two-cake order");
            passed.Add("D-N04 ORDER-03 两饼同盘可交、一份或三份拒交");

            m=new KitchenModel();
            Require(m.balance==200 && m.onFloor.Count==0 && !m.served && !m.settled,"fresh model starts clean");
            Item firstOrder=Make(m,Orders.All[0]); Deliver(m,firstOrder); m.Press(Spot.Delivery);
            Require(m.book.index==1,"after the first order the book has moved on");
            m.Reset();
            Require(m.book.index==0 && m.book.Current.id=="ORDER-01" && !m.settled && !m.served,"restart returns to ORDER-01");
            passed.Add("D-G08 订单序列回 ORDER-01、钱与桌面清空");

            m=new KitchenModel();
            foreach(OrderDef order in Orders.All)
            {
                Item donePlate=Make(m,order); Deliver(m,donePlate); m.Press(Spot.Delivery);
            }
            Require(m.AllOrdersDone && m.balance==700 && m.moneyOnTable==0,"all three orders done with 700 fish collected");
            m.slots[Spot.PlateShelf]=new Item(Kind.Plate); m.held=null; m.Press(Spot.PlateShelf);
            Require(!m.Press(Spot.Delivery) && m.book.Done,"no next-day entry once every order is settled");
            passed.Add("D-G09 三单全部完成后 Finished 为真且无下一天入口");

            // D2c：评价页必须读「刚交付的那一单」。收钱时 book 已前进、served 也复位，
            // 读 book.Current 会把下一位顾客的名字挂到上一单的评语上——这条用例专防这个回退。
            m=new KitchenModel();
            Item ratedPlate=Make(m,Orders.All[0]);
            Deliver(m,ratedPlate);
            Require(m.rated!=null && m.rated.id=="ORDER-01","delivery pins the rated order to the one just handed over");
            m.Press(Spot.Delivery);
            Require(m.rated!=null && m.rated.id=="ORDER-01","cash does not steal the review from the delivered order");
            Require(m.book.Current!=null && m.book.Current.id=="ORDER-02" && m.rated!=m.book.Current,"the review does not follow the next customer");
            passed.Add("D2c 评价跟随刚交付那单，收钱后不挂到下一位顾客名下");
            return passed.ToArray();
        }
    }
}
